"""
Bản tham chiếu (Python + onnxruntime) của pipeline theo dõi bàn tay MediaPipe Hands (BlazeHand),
dùng để KIỂM CHỨNG bản C# trong Unity (Assets/Scripts/Hand/BlazeHandTracker.cs) cho ra cùng kết quả.

Pipeline (theo mẫu chính chủ của Unity: sentis-samples/BlazeDetectionSample/Hand, Apache-2.0 model):
 1) Ảnh gốc → đặt vào hình vuông cạnh = max(W, H) → lấy mẫu affine thành 192×192×3 (RGB 0..1) → hand_detector
 2) Chọn anchor có điểm cao nhất trong 2016 anchor (sigmoid(score) ≥ ngưỡng)
 3) Khung tay: tâm = anchor + (dx, dy), cạnh = max(w, h); xoay theo vector cổ tay(kp0) → gốc ngón giữa(kp2);
    dời tâm lên nửa cạnh theo hướng đó, phóng cạnh ×2.6
 4) Lấy mẫu affine vùng đã xoay thành 224×224×3 → hand_landmarks_detector → 21 điểm (x, y, z) trong ảnh 224
 5) Đổi về toạ độ ảnh gốc bằng ma trận affine.
Chạy:  python AI/handtracking/blazehand_reference.py AI/handtracking/hand.jpg
"""
import math
import os
import sys

import numpy as np
import onnxruntime as ort
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.join(HERE, "..", "..", "Assets", "AI", "Resources", "HandTracking")
DET, LMK = 192, 224
NUM_ANCHORS = 2016
CONNECTIONS = [(0, 1), (1, 2), (2, 3), (3, 4), (0, 5), (5, 6), (6, 7), (7, 8), (5, 9), (9, 10), (10, 11), (11, 12),
               (9, 13), (13, 14), (14, 15), (15, 16), (13, 17), (0, 17), (17, 18), (18, 19), (19, 20)]


# Ma trận affine 2×3: [[a, b, c], [d, e, f]] áp dụng (x, y) → (a x + b y + c, d x + e y + f)
def T(dx, dy): return np.array([[1, 0, dx], [0, 1, dy]], np.float64)
def S(sx, sy): return np.array([[sx, 0, 0], [0, sy, 0]], np.float64)
def R(t): c, s = math.cos(t), math.sin(t); return np.array([[c, -s, 0], [s, c, 0]], np.float64)
def mul(a, b): return (np.vstack([a, [0, 0, 1]]) @ np.vstack([b, [0, 0, 1]]))[:2]
def apply(m, p): return m @ np.array([p[0], p[1], 1.0])


def sample_affine(img_bl, out_size, m):
    """img_bl: ảnh (H, W, 3) 0..1 với HÀNG 0 Ở DƯỚI (giống texture Unity). m: toạ độ tensor (x, y) → toạ độ ảnh (pixel).
    Trả về tensor (out, out, 3); pixel ngoài ảnh = 0 (giống shader mẫu)."""
    h, w, _ = img_bl.shape
    ys, xs = np.mgrid[0:out_size, 0:out_size].astype(np.float64)
    px = m[0, 0] * xs + m[0, 1] * ys + m[0, 2]
    py = m[1, 0] * xs + m[1, 1] * ys + m[1, 2]
    u, v = px / w, py / h
    mask = (u >= 0) & (u <= 1) & (v >= 0) & (v <= 1)
    fx = np.clip(u * w - 0.5, 0, w - 1); fy = np.clip(v * h - 0.5, 0, h - 1)
    x0 = np.floor(fx).astype(int); y0 = np.floor(fy).astype(int)
    x1 = np.minimum(x0 + 1, w - 1); y1 = np.minimum(y0 + 1, h - 1)
    ax = (fx - x0)[..., None]; ay = (fy - y0)[..., None]
    c = (img_bl[y0, x0] * (1 - ax) * (1 - ay) + img_bl[y0, x1] * ax * (1 - ay) +
         img_bl[y1, x0] * (1 - ax) * ay + img_bl[y1, x1] * ax * ay)
    return (c * mask[..., None]).astype(np.float32)


def load_anchors():
    rows = open(os.path.join(MODELS, "hand_anchors.csv")).read().strip().split("\n")
    return np.array([[float(v) for v in r.split(",")[:4]] for r in rows[:NUM_ANCHORS]])


def track(img_path, threshold=0.5):
    rgb = np.asarray(Image.open(img_path).convert("RGB"), np.float32) / 255.0
    img_bl = rgb[::-1]  # hàng 0 ở dưới như Unity
    h, w, _ = img_bl.shape
    size = max(w, h)
    scale = size / DET
    M = mul(T(0.5 * (w - size), 0.5 * (h + size)), S(scale, -scale))
    det_in = sample_affine(img_bl, DET, M)[None]

    det = ort.InferenceSession(os.path.join(MODELS, "hand_detector.onnx"), providers=["CPUExecutionProvider"])
    boxes, scores = det.run(None, {"input_1": det_in})
    scores = scores[0, :, 0]
    idx = int(np.argmax(scores))
    score = 1 / (1 + math.exp(-np.clip(scores[idx], -100, 100)))
    if score < threshold:
        return None
    anchors = load_anchors()
    b = boxes[0, idx]
    anchor = DET * anchors[idx, :2]
    centre = anchor + b[0:2]
    box = max(b[2], b[3])
    kp0 = anchor + b[4:6]; kp2 = anchor + b[8:10]
    delta = kp2 - kp0
    up = delta / np.linalg.norm(delta)
    theta = math.atan2(delta[1], delta[0])
    rot = 0.5 * math.pi - theta
    centre = centre + 0.5 * box * up
    box *= 2.6
    origin = 0.5 * LMK
    s2 = box / LMK
    M2 = mul(M, mul(mul(mul(T(*centre), S(s2, -s2)), R(rot)), T(-origin, -origin)))
    lmk_in = sample_affine(img_bl, LMK, M2)[None]
    lmk = ort.InferenceSession(os.path.join(MODELS, "hand_landmarks_detector.onnx"), providers=["CPUExecutionProvider"])
    out = {o.name: v for o, v in zip(lmk.get_outputs(), lmk.run(None, {"input_1": lmk_in}))}
    pts = out["Identity"][0].reshape(21, 3)
    img_pts = np.array([apply(M2, p[:2]) for p in pts])  # toạ độ ảnh, gốc dưới-trái
    return {"det_score": score, "presence": float(out["Identity_1"][0, 0]), "handedness": float(out["Identity_2"][0, 0]),
            "points_bl": img_pts, "z": pts[:, 2], "world": out["Identity_3"][0].reshape(21, 3), "size": (w, h)}


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "hand.jpg")
    r = track(path)
    if r is None:
        print("Không thấy bàn tay"); return
    w, h = r["size"]
    print(f"det score {r['det_score']:.3f} · presence {r['presence']:.3f} · handedness {r['handedness']:.3f}")
    for i, p in enumerate(r["points_bl"]):
        print(f"kp{i:2d}: x={p[0]:7.1f}  y_top={h - p[1]:7.1f}")
    im = Image.open(path).convert("RGB"); d = ImageDraw.Draw(im)
    pt = [(p[0], h - p[1]) for p in r["points_bl"]]
    for a, b in CONNECTIONS: d.line([pt[a], pt[b]], fill=(0, 255, 180), width=3)
    for i, p in enumerate(pt): d.ellipse([p[0] - 5, p[1] - 5, p[0] + 5, p[1] + 5], fill=(255, 60, 60) if i == 8 else (255, 220, 0))
    out = os.path.join(HERE, "reference_result.png"); im.save(out); print("ảnh:", out)
    np.save(os.path.join(HERE, "reference_points.npy"), np.array(pt))


if __name__ == "__main__":
    main()
