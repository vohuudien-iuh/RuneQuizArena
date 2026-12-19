"""
Huấn luyện 1 trong 3 mô hình CNN (digits / letters / runes), đánh giá, xuất ONNX cho Unity.

Chạy:  python AI/train.py digits     (hoặc letters, runes)

Kiến trúc (giống nhau cho cả 3, chỉ khác số lớp đầu ra):
  Input [1,1,28,28]
  ├─ Conv2d(1→32, 3×3, pad 1) → BatchNorm → ReLU
  ├─ Conv2d(32→32, 3×3, pad 1) → BatchNorm → ReLU → MaxPool2d(2)        → 32×14×14
  ├─ Conv2d(32→64, 3×3, pad 1) → BatchNorm → ReLU
  ├─ Conv2d(64→64, 3×3, pad 1) → BatchNorm → ReLU → MaxPool2d(2)        → 64×7×7
  ├─ Dropout(0.25) → Flatten → Linear(3136→128) → ReLU → Dropout(0.4)
  └─ Linear(128→K) → (Softmax khi xuất ONNX)

Đầu ra cho báo cáo (AI/report/):
  <m>_curves.png, <m>_confusion.png, <m>_errors.png, <m>_confidence.png, <m>_metrics.json, <m>_report.md
Mô hình: AI/models/<m>.pt (PyTorch) và AI/models/<m>.onnx (Unity Inference Engine).
"""
import json
import math
import os
import sys
import time

import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "data")
REPORT = os.path.join(HERE, "report")
MODELS_DIR = os.path.join(HERE, "models")
os.makedirs(REPORT, exist_ok=True)
os.makedirs(MODELS_DIR, exist_ok=True)

EPOCHS = {"digits": 12, "letters": 16, "runes": 12}
BATCH = 256
LR = 3e-3
WEIGHT_DECAY = 1e-4
SEED = 42
CRIT, FIZZLE = 0.85, 0.50  # ngưỡng của game: > 85% chí mạng, < 50% xịt


class GlyphCNN(nn.Module):
    def __init__(self, n_classes: int):
        super().__init__()
        def block(cin, cout):
            return [nn.Conv2d(cin, cout, 3, padding=1, bias=False), nn.BatchNorm2d(cout), nn.ReLU(inplace=True)]
        self.features = nn.Sequential(
            *block(1, 32), *block(32, 32), nn.MaxPool2d(2),
            *block(32, 64), *block(64, 64), nn.MaxPool2d(2),
        )
        self.classifier = nn.Sequential(
            nn.Dropout(0.25), nn.Flatten(), nn.Linear(64 * 7 * 7, 128), nn.ReLU(inplace=True),
            nn.Dropout(0.4), nn.Linear(128, n_classes),
        )

    def forward(self, x):
        return self.classifier(self.features(x))


class WithSoftmax(nn.Module):
    """Bọc mô hình để file ONNX trả về xác suất (Unity đọc trực tiếp làm độ tin cậy)."""
    def __init__(self, m):
        super().__init__(); self.m = m

    def forward(self, x):
        return torch.softmax(self.m(x), dim=1)


def augment(x: torch.Tensor) -> torch.Tensor:
    """Tăng cường dữ liệu trên GPU: xoay ±12°, co giãn 0.88–1.12, lệch ±2 px, nghiêng ±8°, dày/mỏng nét."""
    n = x.shape[0]
    dev = x.device
    ang = (torch.rand(n, device=dev) * 2 - 1) * math.radians(12)
    sc = 1.0 / (0.88 + torch.rand(n, device=dev) * 0.24)
    sh = (torch.rand(n, device=dev) * 2 - 1) * math.radians(8)
    tx = (torch.rand(n, device=dev) * 2 - 1) * (2 / 14)
    ty = (torch.rand(n, device=dev) * 2 - 1) * (2 / 14)
    cos, sin = torch.cos(ang) * sc, torch.sin(ang) * sc
    theta = torch.stack([
        torch.stack([cos, -sin + torch.tan(sh) * cos, tx], 1),
        torch.stack([sin, cos, ty], 1)], 1)
    grid = F.affine_grid(theta, x.shape, align_corners=False)
    x = F.grid_sample(x, grid, align_corners=False, padding_mode="zeros")
    r = torch.rand(n, 1, 1, 1, device=dev)
    dil = F.max_pool2d(x, 3, 1, 1)
    ero = -F.max_pool2d(-x, 3, 1, 1)
    x = torch.where(r < 0.25, 0.5 * x + 0.5 * dil, torch.where(r > 0.85, 0.5 * x + 0.5 * ero, x))
    return x.clamp(0, 1)


def evaluate(model, x, y, dev, bs=1024):
    model.eval()
    probs = []
    with torch.no_grad():
        for i in range(0, len(x), bs):
            probs.append(torch.softmax(model(x[i:i + bs].to(dev)), 1).cpu())
    p = torch.cat(probs)
    loss = F.nll_loss(torch.log(p.clamp_min(1e-9)), y).item()
    acc = (p.argmax(1) == y).float().mean().item()
    return loss, acc, p.numpy()


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "digits"
    torch.manual_seed(SEED); np.random.seed(SEED)
    d = np.load(os.path.join(DATA, f"{name}.npz"))
    classes = [str(c) for c in d["classes"]]
    K = len(classes)
    x = torch.from_numpy(d["x"]).float().div(255).unsqueeze(1)
    y = torch.from_numpy(d["y"]).long()
    split = d["split"]
    xtr, ytr = x[split == 0], y[split == 0]
    xva, yva = x[split == 1], y[split == 1]
    xte, yte = x[split == 2], y[split == 2]
    dev = torch.device("mps" if torch.backends.mps.is_available() else "cpu")
    print(f"[{name}] {K} lớp · train {len(ytr)} · val {len(yva)} · test {len(yte)} · thiết bị {dev}")

    model = GlyphCNN(K).to(dev)
    n_params = sum(p.numel() for p in model.parameters())
    epochs = EPOCHS.get(name, 12)
    opt = torch.optim.AdamW(model.parameters(), lr=LR, weight_decay=WEIGHT_DECAY)
    steps = math.ceil(len(ytr) / BATCH)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=LR, total_steps=epochs * steps, pct_start=0.2)

    hist = {"train_loss": [], "train_acc": [], "val_loss": [], "val_acc": [], "lr": []}
    best_acc, best_state = -1.0, None
    t0 = time.time()
    xtr_dev, ytr_dev = xtr.to(dev), ytr.to(dev)
    for ep in range(1, epochs + 1):
        model.train()
        perm = torch.randperm(len(ytr), device=dev)
        tl, tc, tn = 0.0, 0, 0
        for i in range(steps):
            idx = perm[i * BATCH:(i + 1) * BATCH]
            xb, yb = augment(xtr_dev[idx]), ytr_dev[idx]
            out = model(xb)
            loss = F.cross_entropy(out, yb)
            opt.zero_grad(set_to_none=True); loss.backward(); opt.step(); sched.step()
            tl += loss.item() * len(idx); tc += (out.argmax(1) == yb).sum().item(); tn += len(idx)
        vl, va, _ = evaluate(model, xva, yva, dev)
        hist["train_loss"].append(tl / tn); hist["train_acc"].append(tc / tn)
        hist["val_loss"].append(vl); hist["val_acc"].append(va); hist["lr"].append(sched.get_last_lr()[0])
        if va > best_acc:
            best_acc = va
            best_state = {k: v.detach().cpu().clone() for k, v in model.state_dict().items()}
        print(f"  epoch {ep:2d}/{epochs}  train loss {tl / tn:.4f} acc {tc / tn:.4f} | val loss {vl:.4f} acc {va:.4f}")
    train_sec = time.time() - t0

    model.load_state_dict(best_state)
    model.to(dev)
    te_loss, te_acc, p = evaluate(model, xte, yte, dev)
    pred = p.argmax(1); conf = p.max(1); yt = yte.numpy()
    torch.save(best_state, os.path.join(MODELS_DIR, f"{name}.pt"))

    # ---------------- Chỉ số chi tiết ----------------
    from sklearn.metrics import classification_report, confusion_matrix
    rep = classification_report(yt, pred, target_names=classes, output_dict=True, zero_division=0)
    cm = confusion_matrix(yt, pred, labels=list(range(K)))
    correct = pred == yt
    conf_stats = {
        "correct_mean_conf": float(conf[correct].mean()),
        "wrong_mean_conf": float(conf[~correct].mean()) if (~correct).any() else None,
        "correct_above_crit_pct": float((conf[correct] > CRIT).mean() * 100),
        "correct_below_fizzle_pct": float((conf[correct] < FIZZLE).mean() * 100),
        "wrong_below_fizzle_pct": float((conf[~correct] < FIZZLE).mean() * 100) if (~correct).any() else None,
        "wrong_above_crit_pct": float((conf[~correct] > CRIT).mean() * 100) if (~correct).any() else None,
    }
    # Cặp nhầm lẫn nhiều nhất
    off = cm.copy(); np.fill_diagonal(off, 0)
    pairs = sorted(((int(off[i, j]), classes[i], classes[j]) for i in range(K) for j in range(K) if off[i, j] > 0), reverse=True)[:8]

    # ---------------- Xuất ONNX + đối chiếu onnxruntime ----------------
    onnx_path = os.path.join(MODELS_DIR, f"{name}.onnx")
    export = WithSoftmax(GlyphCNN(K)); export.m.load_state_dict(best_state); export.eval()
    dummy = torch.zeros(1, 1, 28, 28)
    torch.onnx.export(export, dummy, onnx_path, input_names=["input"], output_names=["probs"],
                      opset_version=15, dynamic_axes={"input": {0: "batch"}, "probs": {0: "batch"}}, dynamo=False)
    import onnxruntime as ort
    sess = ort.InferenceSession(onnx_path, providers=["CPUExecutionProvider"])
    sample = xte[:1000].numpy()
    ort_p = sess.run(None, {"input": sample})[0]
    with torch.no_grad():
        torch_p = export(torch.from_numpy(sample)).numpy()
    onnx_diff = float(np.abs(ort_p - torch_p).max())
    onnx_agree = float((ort_p.argmax(1) == torch_p.argmax(1)).mean() * 100)
    one = sample[:1]
    for _ in range(20): sess.run(None, {"input": one})
    ts = time.perf_counter()
    for _ in range(500): sess.run(None, {"input": one})
    ort_ms = (time.perf_counter() - ts) / 500 * 1000

    metrics = {
        "model": name, "classes": classes, "params": int(n_params), "epochs": epochs, "batch": BATCH,
        "optimizer": f"AdamW(lr={LR}, weight_decay={WEIGHT_DECAY}) + OneCycleLR", "device": str(dev),
        "train_seconds": round(train_sec, 1),
        "split": {"train": int(len(ytr)), "val": int(len(yva)), "test": int(len(yte))},
        "best_val_acc": round(best_acc * 100, 2), "test_acc": round(te_acc * 100, 2), "test_loss": round(te_loss, 4),
        "test_correct": int(correct.sum()), "test_wrong": int((~correct).sum()),
        "macro_f1": round(rep["macro avg"]["f1-score"] * 100, 2),
        "per_class": {c: {"precision": round(rep[c]["precision"] * 100, 2), "recall": round(rep[c]["recall"] * 100, 2),
                          "f1": round(rep[c]["f1-score"] * 100, 2), "support": int(rep[c]["support"])} for c in classes},
        "top_confusions": [{"true": t, "pred": pr, "count": n} for n, t, pr in pairs],
        "confidence": conf_stats,
        "onnx": {"file": f"models/{name}.onnx", "opset": 15, "max_abs_diff_vs_pytorch": onnx_diff,
                 "argmax_agreement_pct": onnx_agree, "cpu_ms_per_image": round(ort_ms, 3),
                 "size_kb": round(os.path.getsize(onnx_path) / 1024, 1)},
        "history": hist,
    }
    with open(os.path.join(REPORT, f"{name}_metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, ensure_ascii=False, indent=2)

    plots(name, classes, hist, cm, xte.numpy(), yt, pred, conf)
    write_md(metrics)
    print(f"[{name}] TEST ACC {te_acc * 100:.2f}% · sai {int((~correct).sum())}/{len(yt)} · ONNX lệch {onnx_diff:.2e} · {ort_ms:.3f} ms/ảnh")


def plots(name, classes, hist, cm, x, yt, pred, conf):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    K = len(classes)
    ep = range(1, len(hist["train_loss"]) + 1)
    fig, ax = plt.subplots(1, 2, figsize=(11, 4))
    ax[0].plot(ep, hist["train_loss"], "o-", label="train"); ax[0].plot(ep, hist["val_loss"], "s-", label="val")
    ax[0].set_title("Loss (cross-entropy)"); ax[0].set_xlabel("epoch"); ax[0].legend(); ax[0].grid(alpha=.3)
    ax[1].plot(ep, [a * 100 for a in hist["train_acc"]], "o-", label="train"); ax[1].plot(ep, [a * 100 for a in hist["val_acc"]], "s-", label="val")
    ax[1].set_title("Độ chính xác (%)"); ax[1].set_xlabel("epoch"); ax[1].legend(); ax[1].grid(alpha=.3)
    fig.suptitle(f"Quá trình huấn luyện — mô hình '{name}'"); fig.tight_layout()
    fig.savefig(os.path.join(REPORT, f"{name}_curves.png"), dpi=110); plt.close(fig)

    size = max(5, K * 0.45)
    fig, ax = plt.subplots(figsize=(size + 1.5, size))
    cmn = cm / cm.sum(1, keepdims=True).clip(min=1)
    im = ax.imshow(cmn, cmap="Blues", vmin=0, vmax=1)
    ax.set_xticks(range(K)); ax.set_yticks(range(K)); ax.set_xticklabels(classes, rotation=60, fontsize=8); ax.set_yticklabels(classes, fontsize=8)
    for i in range(K):
        for j in range(K):
            if cm[i, j] > 0:
                ax.text(j, i, str(cm[i, j]), ha="center", va="center", fontsize=6 if K > 12 else 8,
                        color="white" if cmn[i, j] > 0.5 else "black")
    ax.set_xlabel("Dự đoán"); ax.set_ylabel("Thực tế"); ax.set_title(f"Ma trận nhầm lẫn (tập test) — '{name}'")
    fig.colorbar(im, fraction=0.046); fig.tight_layout()
    fig.savefig(os.path.join(REPORT, f"{name}_confusion.png"), dpi=110); plt.close(fig)

    wrong = np.nonzero(pred != yt)[0]
    wrong = wrong[np.argsort(-conf[wrong])][:32]
    if len(wrong):
        cols = 8; rows = math.ceil(len(wrong) / cols)
        fig, axes = plt.subplots(rows, cols, figsize=(cols * 1.4, rows * 1.6))
        axes = np.atleast_2d(axes)
        for k in range(rows * cols):
            a = axes[k // cols, k % cols]; a.axis("off")
            if k < len(wrong):
                i = wrong[k]
                a.imshow(x[i, 0], cmap="gray", vmin=0, vmax=1)
                a.set_title(f"thật {classes[yt[i]]}\nđoán {classes[pred[i]]} {conf[i] * 100:.0f}%", fontsize=7)
        fig.suptitle(f"Các mẫu đoán SAI (sắp theo độ tin cậy giảm dần) — '{name}'", fontsize=10); fig.tight_layout()
        fig.savefig(os.path.join(REPORT, f"{name}_errors.png"), dpi=110); plt.close(fig)

    fig, ax = plt.subplots(figsize=(7, 3.6))
    bins = np.linspace(0, 1, 41)
    ax.hist(conf[pred == yt], bins=bins, alpha=.7, label="đoán đúng", color="#3a8")
    ax.hist(conf[pred != yt], bins=bins, alpha=.8, label="đoán sai", color="#d44")
    ax.axvline(FIZZLE, color="k", ls="--"); ax.axvline(CRIT, color="#c80", ls="--")
    ax.text(FIZZLE, ax.get_ylim()[1] * 0.9, " 50% xịt", fontsize=8); ax.text(CRIT, ax.get_ylim()[1] * 0.9, " 85% chí mạng", fontsize=8)
    ax.set_yscale("log"); ax.set_xlabel("Độ tin cậy (xác suất softmax lớn nhất)"); ax.set_ylabel("số mẫu (log)")
    ax.set_title(f"Phân bố độ tin cậy trên tập test — '{name}'"); ax.legend(); fig.tight_layout()
    fig.savefig(os.path.join(REPORT, f"{name}_confidence.png"), dpi=110); plt.close(fig)


def write_md(m):
    lines = [f"# Kết quả mô hình `{m['model']}`", "",
             f"- Số lớp: **{len(m['classes'])}** ({', '.join(m['classes'])})",
             f"- Tham số: **{m['params']:,}** · Epoch: {m['epochs']} · Batch: {m['batch']} · {m['optimizer']} · thiết bị {m['device']}",
             f"- Chia dữ liệu: train **{m['split']['train']}** / val **{m['split']['val']}** / test **{m['split']['test']}** (80/10/10, phân tầng)",
             f"- Thời gian huấn luyện: {m['train_seconds']} s",
             f"- **Độ chính xác test: {m['test_acc']}%** (đúng {m['test_correct']}, sai {m['test_wrong']}) · val tốt nhất {m['best_val_acc']}% · macro-F1 {m['macro_f1']}%",
             f"- ONNX: {m['onnx']['size_kb']} KB · lệch so với PyTorch {m['onnx']['max_abs_diff_vs_pytorch']:.2e} · trùng nhãn {m['onnx']['argmax_agreement_pct']}% · {m['onnx']['cpu_ms_per_image']} ms/ảnh (CPU, onnxruntime)",
             "", "| Lớp | Precision % | Recall % | F1 % | Số mẫu test |", "|---|---|---|---|---|"]
    for c, v in m["per_class"].items():
        lines.append(f"| {c} | {v['precision']} | {v['recall']} | {v['f1']} | {v['support']} |")
    lines += ["", "Cặp nhầm nhiều nhất (thật → đoán: số lần):", ""]
    lines += [f"- {p['true']} → {p['pred']}: {p['count']}" for p in m["top_confusions"]] or ["- (không có)"]
    c = m["confidence"]
    lines += ["", "Độ tin cậy:",
              f"- Trung bình khi đúng {c['correct_mean_conf'] * 100:.1f}%" + (f", khi sai {c['wrong_mean_conf'] * 100:.1f}%" if c['wrong_mean_conf'] is not None else ""),
              f"- Đoán đúng có độ tin cậy > 85% (chí mạng): {c['correct_above_crit_pct']:.1f}% · < 50% (xịt): {c['correct_below_fizzle_pct']:.2f}%"]
    if c["wrong_below_fizzle_pct"] is not None:
        lines.append(f"- Đoán sai có độ tin cậy < 50%: {c['wrong_below_fizzle_pct']:.1f}% · > 85%: {c['wrong_above_crit_pct']:.1f}%")
    with open(os.path.join(REPORT, f"{m['model']}_report.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


if __name__ == "__main__":
    main()
