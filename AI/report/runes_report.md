# Kết quả mô hình `runes`

- Số lớp: **7** (triangle, lightning, spiral, square, circle, star, heart)
- Tham số: **467,623** · Epoch: 12 · Batch: 256 · AdamW(lr=0.003, weight_decay=0.0001) + OneCycleLR · thiết bị mps
- Chia dữ liệu: train **33600** / val **4200** / test **4200** (80/10/10, phân tầng)
- Thời gian huấn luyện: 95.3 s
- **Độ chính xác test: 98.1%** (đúng 4120, sai 80) · val tốt nhất 98.21% · macro-F1 98.1%
- ONNX: 1828.9 KB · lệch so với PyTorch 9.54e-07 · trùng nhãn 100.0% · 0.687 ms/ảnh (CPU, onnxruntime)

| Lớp | Precision % | Recall % | F1 % | Số mẫu test |
|---|---|---|---|---|
| triangle | 99.15 | 97.0 | 98.06 | 600 |
| lightning | 93.94 | 98.17 | 96.01 | 600 |
| spiral | 99.5 | 99.83 | 99.67 | 600 |
| square | 98.65 | 97.17 | 97.9 | 600 |
| circle | 97.99 | 97.33 | 97.66 | 600 |
| star | 97.65 | 97.17 | 97.41 | 600 |
| heart | 100.0 | 100.0 | 100.0 | 600 |

Cặp nhầm nhiều nhất (thật → đoán: số lần):

- star → lightning: 14
- triangle → lightning: 11
- square → lightning: 7
- lightning → star: 7
- square → circle: 6
- circle → lightning: 6
- triangle → circle: 3
- circle → star: 3

Độ tin cậy:
- Trung bình khi đúng 98.9%, khi sai 59.8%
- Đoán đúng có độ tin cậy > 85% (chí mạng): 97.7% · < 50% (xịt): 0.63%
- Đoán sai có độ tin cậy < 50%: 38.8% · > 85%: 20.0%
