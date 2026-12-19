"""
Tiền xử lý ảnh nét vẽ → tensor 28×28 — PORT TỪNG DÒNG từ Assets/Scripts/AI/DrawingPreprocessor.cs.

Mọi ảnh huấn luyện (MNIST, Quick Draw, dữ liệu tổng hợp) đều đi qua hàm `process()` này,
nên mô hình "nhìn thấy" đúng dạng ảnh mà game Unity đưa vào lúc chơi.

Quy trình (giống Unity):
  1) Dò khung bao (bounding box) các pixel có mực > 0.05
  2) Thu nhỏ giữ tỉ lệ, cạnh dài nhất = 20 px, lấy mẫu TRUNG BÌNH VÙNG (area averaging)
  3) Tăng tương phản ×1.6 (clamp 0..1)
  4) Đặt vào khung 28×28 sao cho TRỌNG TÂM KHỐI LƯỢNG nằm ở (14, 14)
Đầu ra: float32 [28, 28], giá trị 0..1, nét trắng trên nền đen, hàng 0 ở trên.
"""
import math
import numpy as np

SIZE = 28
FIT = 20
INK_THRESHOLD = 0.05
CONTRAST = 1.6


def process(canvas: np.ndarray) -> np.ndarray:
    """canvas: mảng 2D float (h, w), 0..1, hàng 0 ở trên. Trả về (28, 28) float32."""
    h, w = canvas.shape
    out = np.zeros((SIZE, SIZE), dtype=np.float32)

    # 1) Bounding box
    ys, xs = np.nonzero(canvas > INK_THRESHOLD)
    if len(xs) == 0:
        return out
    min_x, max_x, min_y, max_y = xs.min(), xs.max(), ys.min(), ys.max()
    bw, bh = max_x - min_x + 1, max_y - min_y + 1

    # 2) Thu nhỏ giữ tỉ lệ (y hệt vòng lặp trong C#: khối nguồn [x0, x1) × [y0, y1))
    scale = FIT / max(bw, bh)
    sw = max(1, int(round_half_away(bw * scale)))
    sh = max(1, int(round_half_away(bh * scale)))
    small = np.zeros((sh, sw), dtype=np.float32)
    step_x, step_y = bw / sw, bh / sh
    for ty in range(sh):
        y0 = min_y + math.floor(ty * step_y)
        y1 = max(y0 + 1, min_y + math.floor((ty + 1) * step_y))
        y1 = min(y1, max_y + 1)
        for tx in range(sw):
            x0 = min_x + math.floor(tx * step_x)
            x1 = max(x0 + 1, min_x + math.floor((tx + 1) * step_x))
            x1 = min(x1, max_x + 1)
            block = canvas[y0:y1, x0:x1]
            small[ty, tx] = block.mean() if block.size else 0.0

    # 3) Tăng tương phản
    small = np.clip(small * CONTRAST, 0.0, 1.0)

    # 4) Căn trọng tâm khối lượng về (14, 14)
    mass = small.sum()
    if mass > 0:
        yy, xx = np.mgrid[0:sh, 0:sw]
        cx = float((small * (xx + 0.5)).sum() / mass)
        cy = float((small * (yy + 0.5)).sum() / mass)
    else:
        cx, cy = sw / 2.0, sh / 2.0
    off_x = int(round_half_even(SIZE / 2.0 - cx))
    off_y = int(round_half_even(SIZE / 2.0 - cy))
    off_x = min(max(off_x, 0), SIZE - sw)
    off_y = min(max(off_y, 0), SIZE - sh)
    out[off_y:off_y + sh, off_x:off_x + sw] = small
    return out


def round_half_away(v: float) -> float:
    # Mathf.RoundToInt dùng làm tròn "banker" (về số chẵn) — giữ đúng hành vi C#
    return round_half_even(v)


def round_half_even(v: float) -> float:
    return float(np.round(v))  # numpy làm tròn .5 về số chẵn, giống Mathf.RoundToInt


# ---------------------------------------------------------------------------
#  Bút vẽ giống bảng vẽ trong game (DrawingBoard.cs): đóng dấu hình tròn mép mềm
# ---------------------------------------------------------------------------
def stamp(ink: np.ndarray, cx: float, cy: float, radius: float) -> None:
    h, w = ink.shape
    r = int(math.ceil(radius + 1))
    x0, x1 = max(0, int(round(cx)) - r), min(w - 1, int(round(cx)) + r)
    y0, y1 = max(0, int(round(cy)) - r), min(h - 1, int(round(cy)) + r)
    if x0 > x1 or y0 > y1:
        return
    yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    a = np.clip((radius - d) / 1.5 + 0.5, 0.0, 1.0)
    region = ink[y0:y1 + 1, x0:x1 + 1]
    np.maximum(region, a, out=region)


def draw_polyline(ink: np.ndarray, pts, radius: float) -> None:
    """Vẽ một nét (danh sách điểm pixel) bằng cách đóng dấu dọc đoạn thẳng như DrawingBoard.Line."""
    if len(pts) == 0:
        return
    stamp(ink, pts[0][0], pts[0][1], radius)
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        dist = math.hypot(bx - ax, by - ay)
        steps = max(1, int(math.ceil(dist / (radius * 0.35))))
        for i in range(1, steps + 1):
            t = i / steps
            stamp(ink, ax + (bx - ax) * t, ay + (by - ay) * t, radius)
