# Kết quả mô hình `digits`

- Số lớp: **10** (0, 1, 2, 3, 4, 5, 6, 7, 8, 9)
- Tham số: **468,010** · Epoch: 12 · Batch: 256 · AdamW(lr=0.003, weight_decay=0.0001) + OneCycleLR · thiết bị mps
- Chia dữ liệu: train **55996** / val **6996** / test **7008** (80/10/10, phân tầng)
- Thời gian huấn luyện: 214.4 s
- **Độ chính xác test: 99.57%** (đúng 6978, sai 30) · val tốt nhất 99.6% · macro-F1 99.57%
- ONNX: 1830.4 KB · lệch so với PyTorch 4.77e-07 · trùng nhãn 100.0% · 0.579 ms/ảnh (CPU, onnxruntime)

| Lớp | Precision % | Recall % | F1 % | Số mẫu test |
|---|---|---|---|---|
| 0 | 99.86 | 100.0 | 99.93 | 691 |
| 1 | 99.75 | 99.62 | 99.68 | 789 |
| 2 | 99.86 | 99.71 | 99.79 | 699 |
| 3 | 99.72 | 99.86 | 99.79 | 715 |
| 4 | 99.27 | 99.56 | 99.42 | 683 |
| 5 | 99.53 | 99.53 | 99.53 | 632 |
| 6 | 99.85 | 99.42 | 99.64 | 689 |
| 7 | 98.91 | 99.73 | 99.32 | 730 |
| 8 | 99.85 | 99.27 | 99.56 | 683 |
| 9 | 99.14 | 99.0 | 99.07 | 697 |

Cặp nhầm nhiều nhất (thật → đoán: số lần):

- 9 → 4: 3
- 1 → 7: 3
- 9 → 7: 2
- 8 → 9: 2
- 6 → 5: 2
- 4 → 9: 2
- 9 → 2: 1
- 9 → 1: 1

Độ tin cậy:
- Trung bình khi đúng 99.8%, khi sai 74.6%
- Đoán đúng có độ tin cậy > 85% (chí mạng): 99.6% · < 50% (xịt): 0.00%
- Đoán sai có độ tin cậy < 50%: 3.3% · > 85%: 36.7%
