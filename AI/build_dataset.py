"""
Dựng 3 bộ dữ liệu cho 3 mô hình CNN riêng biệt của Rune & Math Mage:

  1) digits  (10 lớp: 0–9)   — MNIST (LeCun, Cortes, Burges), tải qua torchvision. Dùng toàn bộ 70.000 ảnh.
  2) letters (26 lớp: A–Z)   — EMNIST Letters (Cohen et al., 2017, NIST), tải qua torchvision.
                               Mỗi lớp gộp cả chữ HOA và chữ thường. Ảnh EMNIST lưu dạng chuyển vị → phải transpose.
  3) runes   (7 lớp ấn kí)   — Tam giác, tia sét, hình vuông, hình tròn, ngôi sao: Google Quick, Draw! (CC BY 4.0,
                               tải phần đầu file bằng HTTP Range); Xoắn ốc, trái tim: TỰ SINH (Quick Draw không có).

Vì sao 3 mô hình? Game luôn biết đang chờ loại ký hiệu nào (câu tự luận → chữ số, câu trắc nghiệm → chữ cái,
kết ấn → ấn kí), nên mỗi mô hình chỉ phân biệt trong nhóm của mình: không nhầm chéo 0↔O↔hình tròn, 1↔tia sét, 8↔B.

Mọi ảnh đều đi qua preprocess.process() (giống hệt Unity). Mỗi bộ chia train/val/test = 80/10/10, phân tầng theo lớp.

Chạy:  python AI/build_dataset.py [digits|letters|runes|all]
Đầu ra: AI/data/<model>.npz, AI/report/<model>_samples.png, AI/report/<model>_dataset.json
"""
import json
import math
import os
import struct
import sys
import time
import urllib.request

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from preprocess import process, draw_polyline  # noqa: E402

RAW = os.path.join(HERE, "data", "raw")
OUT = os.path.join(HERE, "data")
REPORT = os.path.join(HERE, "report")
os.makedirs(RAW, exist_ok=True)
os.makedirs(REPORT, exist_ok=True)

MODELS = {
    "digits": {"classes": [str(d) for d in range(10)], "vi": [f"Số {d}" for d in range(10)]},
    "letters": {"classes": [chr(ord("A") + i) for i in range(26)], "vi": [f"Chữ {chr(ord('A') + i)}" for i in range(26)]},
    # Thứ tự ấn kí PHẢI khớp Unity (Glyphs.cs)
    "runes": {"classes": ["triangle", "lightning", "spiral", "square", "circle", "star", "heart"],
              "vi": ["Tam giác", "Tia sét", "Xoắn ốc", "Hình vuông", "Hình tròn", "Ngôi sao", "Trái tim"]},
}
QUICKDRAW = {0: "triangle", 1: "lightning", 3: "square", 4: "circle", 5: "star"}
RUNES_PER_CLASS = 6000
SEED = 42
SPLIT = (0.8, 0.1, 0.1)


# ---------------------------------------------------------------------------
def load_mnist():
    from torchvision import datasets
    tr = datasets.MNIST(RAW, train=True, download=True)
    te = datasets.MNIST(RAW, train=False, download=True)
    x = np.concatenate([tr.data.numpy(), te.data.numpy()])
    y = np.concatenate([tr.targets.numpy(), te.targets.numpy()])
    return x, y


def load_emnist_letters():
    """EMNIST Letters: nhãn 1..26 (a/A..z/Z). Ảnh lưu chuyển vị → transpose về đúng chiều."""
    cache = os.path.join(RAW, "emnist_letters_all.npz")
    if os.path.exists(cache):
        d = np.load(cache); return d["x"], d["y"]
    from torchvision import datasets
    tr = datasets.EMNIST(RAW, split="letters", train=True, download=True)
    te = datasets.EMNIST(RAW, split="letters", train=False, download=True)
    x = np.concatenate([tr.data.numpy(), te.data.numpy()]).transpose(0, 2, 1).copy()
    y = np.concatenate([tr.targets.numpy(), te.targets.numpy()]) - 1  # về 0..25
    np.savez_compressed(cache, x=x, y=y)
    return x, y


def load_quickdraw(cat: str, n: int) -> np.ndarray:
    """Tải n hình đầu tiên của file numpy_bitmap bằng HTTP Range (định dạng .npy v1/v2)."""
    path = os.path.join(RAW, f"quickdraw_{cat}_first{n}.npy")
    if os.path.exists(path):
        return np.load(path)
    url = f"https://storage.googleapis.com/quickdraw_dataset/full/numpy_bitmap/{cat}.npy"
    head = urllib.request.urlopen(urllib.request.Request(url, headers={"Range": "bytes=0-511"}), timeout=60).read()
    assert head[:6] == b"\x93NUMPY", "không phải file .npy"
    major = head[6]
    if major == 1:
        hlen = struct.unpack("<H", head[8:10])[0]; offset = 10 + hlen
    else:
        hlen = struct.unpack("<I", head[8:12])[0]; offset = 12 + hlen
    end = offset + 784 * n - 1
    data = urllib.request.urlopen(urllib.request.Request(url, headers={"Range": f"bytes={offset}-{end}"}), timeout=300).read()
    arr = np.frombuffer(data, dtype=np.uint8)[: 784 * n].reshape(-1, 28, 28)
    np.save(path, arr)
    return arr


# ---------------------------------------------------------------------------
#  Dữ liệu tổng hợp: vẽ như người thật (rung tay, lệch, méo, nét dày mỏng khác nhau)
# ---------------------------------------------------------------------------
def smooth_noise(rng, n, amp, freq):
    k = max(2, int(n / max(1, freq)))
    ctrl = rng.normal(0, amp, size=(k + 1, 2))
    t = np.linspace(0, k, n)
    i = np.floor(t).astype(int).clip(0, k - 1)
    f = (t - i)[:, None]
    f = f * f * (3 - 2 * f)
    return ctrl[i] * (1 - f) + ctrl[i + 1] * f


def transform(pts, rng, size):
    pts = np.asarray(pts, dtype=np.float64)
    ang = math.radians(rng.uniform(-18, 18))
    sx, sy = rng.uniform(0.8, 1.2), rng.uniform(0.8, 1.2)
    shear = rng.uniform(-0.15, 0.15)
    rot = np.array([[math.cos(ang), -math.sin(ang)], [math.sin(ang), math.cos(ang)]])
    m = rot @ np.array([[sx, shear], [0, sy]])
    pts = pts @ m.T
    pts = pts - pts.mean(0)
    extent = max(np.ptp(pts[:, 0]), np.ptp(pts[:, 1]), 1e-6)
    s = size * rng.uniform(0.45, 0.8) / extent
    return pts * s + size / 2 + rng.uniform(-size * 0.1, size * 0.1, 2)


def render(strokes, rng, size=256):
    ink = np.zeros((size, size), np.float32)
    radius = rng.uniform(4.5, 11)
    for s in strokes:
        draw_polyline(ink, [tuple(p) for p in s], radius)
    return ink


def make_spiral(rng):
    turns = rng.uniform(1.6, 3.4)
    n = int(rng.uniform(90, 180))
    t = np.linspace(0, 1, n)
    theta = t * turns * 2 * math.pi
    r = rng.uniform(0.0, 0.12) + t ** rng.uniform(0.75, 1.25)
    if rng.random() < 0.5:
        theta = -theta
    theta += rng.uniform(0, 2 * math.pi)
    if rng.random() < 0.5:  # vẽ từ ngoài vào trong
        theta, r = theta[::-1], r[::-1]
    pts = np.stack([np.cos(theta) * r, np.sin(theta) * r], 1)
    pts += smooth_noise(rng, n, rng.uniform(0.01, 0.05), rng.uniform(8, 25))
    pts = transform(pts * [1, -1], rng, 256)
    return render([pts], rng)


def make_heart(rng):
    n = int(rng.uniform(80, 140))
    t0 = rng.uniform(0, 2 * math.pi)
    gap = rng.uniform(0, 0.08) * 2 * math.pi  # đôi khi không khép kín
    t = np.linspace(t0, t0 + 2 * math.pi - gap, n)
    dip = rng.uniform(3.5, 6.5)
    x = 16 * np.sin(t) ** 3
    y = 13 * np.cos(t) - dip * np.cos(2 * t) - 2 * np.cos(3 * t) - np.cos(4 * t)
    pts = np.stack([x, -y], 1) / 16.0
    pts += smooth_noise(rng, n, rng.uniform(0.01, 0.05), rng.uniform(8, 20))
    pts = transform(pts, rng, 256)
    if rng.random() < 0.35:  # vẽ 2 nét: nửa trái + nửa phải
        k = n // 2
        return render([pts[:k + 2], pts[k - 2:]], rng)
    return render([pts], rng)


# ---------------------------------------------------------------------------
def stratified_split(Y, n_classes, rng):
    split = np.zeros(len(Y), np.int8)  # 0 train, 1 val, 2 test
    for c in range(n_classes):
        idx = rng.permutation(np.nonzero(Y == c)[0])
        n_tr = int(len(idx) * SPLIT[0]); n_va = int(len(idx) * SPLIT[1])
        split[idx[n_tr:n_tr + n_va]] = 1
        split[idx[n_tr + n_va:]] = 2
    return split


def build(name):
    t_start = time.time()
    rng = np.random.default_rng(SEED)
    cfg = MODELS[name]
    X, Y, SRC = [], [], []
    if name == "digits":
        mx, my = load_mnist()
        for i in range(len(my)):
            X.append(process(mx[i].astype(np.float32) / 255.0)); Y.append(int(my[i])); SRC.append("MNIST")
    elif name == "letters":
        ex, ey = load_emnist_letters()
        for i in range(len(ey)):
            X.append(process(ex[i].astype(np.float32) / 255.0)); Y.append(int(ey[i])); SRC.append("EMNIST Letters")
    else:
        for cls, cat in QUICKDRAW.items():
            print("  Quick Draw:", cat)
            arr = load_quickdraw(cat, RUNES_PER_CLASS + 500)
            for i in rng.choice(len(arr), RUNES_PER_CLASS, replace=False):
                X.append(process(arr[i].astype(np.float32) / 255.0)); Y.append(cls); SRC.append("Quick, Draw!")
        for cls, fn in ((2, make_spiral), (6, make_heart)):
            print("  Tổng hợp:", cfg["classes"][cls])
            for _ in range(RUNES_PER_CLASS):
                X.append(process(fn(rng))); Y.append(cls); SRC.append("Tự sinh (synthetic)")

    X = np.clip(np.stack(X) * 255.0 + 0.5, 0, 255).astype(np.uint8)
    Y = np.asarray(Y, np.int64)
    n_classes = len(cfg["classes"])
    split = stratified_split(Y, n_classes, rng)
    np.savez_compressed(os.path.join(OUT, f"{name}.npz"), x=X, y=Y, split=split, classes=np.array(cfg["classes"]))

    counts = {cfg["classes"][c]: int((Y == c).sum()) for c in range(n_classes)}
    sources = {}
    for c in range(n_classes):
        sources[cfg["classes"][c]] = SRC[int(np.nonzero(Y == c)[0][0])]
    stats = {
        "model": name, "classes": cfg["classes"], "vi_names": cfg["vi"], "total": int(len(Y)),
        "per_class": counts, "sources": sources,
        "split_ratio": {"train": SPLIT[0], "val": SPLIT[1], "test": SPLIT[2]},
        "split_counts": {"train": int((split == 0).sum()), "val": int((split == 1).sum()), "test": int((split == 2).sum())},
        "seconds": round(time.time() - t_start, 1),
    }
    with open(os.path.join(REPORT, f"{name}_dataset.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=2)

    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    cols = 10
    fig, axes = plt.subplots(n_classes, cols, figsize=(cols * 0.9, n_classes * 0.95))
    for c in range(n_classes):
        idx = rng.choice(np.nonzero(Y == c)[0], cols, replace=False)
        for j, i in enumerate(idx):
            ax = axes[c, j]; ax.imshow(X[i], cmap="gray", vmin=0, vmax=255); ax.set_xticks([]); ax.set_yticks([])
            if j == 0:
                ax.set_ylabel(cfg["classes"][c], rotation=0, ha="right", va="center", fontsize=8)
    fig.suptitle(f"Mẫu dữ liệu '{name}' sau tiền xử lý (28×28, giống Unity)", fontsize=10)
    fig.tight_layout()
    fig.savefig(os.path.join(REPORT, f"{name}_samples.png"), dpi=100)
    plt.close(fig)
    print(json.dumps({k: stats[k] for k in ("model", "total", "split_counts", "seconds")}, ensure_ascii=False))


def main():
    which = sys.argv[1] if len(sys.argv) > 1 else "all"
    for name in (MODELS if which == "all" else [which]):
        print("==>", name)
        build(name)


if __name__ == "__main__":
    main()
