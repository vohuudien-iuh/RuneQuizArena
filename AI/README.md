# AI — 3 mô hình CNN nhận diện nét vẽ (Rune & Math Mage)

| Mô hình | Lớp | Dữ liệu | Test accuracy |
|---|---|---|---|
| `digits` | 0–9 | MNIST (70.000 ảnh) | 99,57% |
| `letters` | A–Z (hoa + thường) | EMNIST Letters (145.600 ảnh) | 94,82% (A–D khi giới hạn: 99,73%) |
| `runes` | tam giác, tia sét, xoắn ốc, vuông, tròn, sao, tim | Quick, Draw! + tự sinh (42.000 ảnh) | 98,10% |

Chia dữ liệu **80/10/10** (train/val/test), phân tầng theo lớp, seed 42. Chi tiết, bảng từng lớp, phân tích lỗi: xem thư mục `report`.

## Cấu trúc
```
AI/
├─ preprocess.py      # bản port từng dòng của Assets/Scripts/AI/DrawingPreprocessor.cs (+ bút vẽ giống bảng vẽ)
├─ build_dataset.py   # tải MNIST / EMNIST / Quick Draw, sinh xoắn ốc + trái tim, tiền xử lý, chia 80/10/10
├─ train.py           # CNN (PyTorch), augmentation, đánh giá, vẽ biểu đồ, xuất + kiểm chứng ONNX
├─ requirements.txt
├─ data/              # <model>.npz (đã tiền xử lý) + raw/ (dữ liệu gốc đã tải)
├─ models/            # <model>.pt (PyTorch) và <model>.onnx (dùng trong Unity)
└─ report/            # biểu đồ + số liệu cho báo cáo
```

## Chạy lại
```bash
pip install -r AI/requirements.txt
python AI/build_dataset.py all
python AI/train.py digits
python AI/train.py letters
python AI/train.py runes
cp AI/models/{digits,letters,runes}.onnx Assets/AI/Resources/AIModels/
```

## Kiến trúc (chung cho 3 mô hình)
`Conv(1→32)-BN-ReLU · Conv(32→32)-BN-ReLU · MaxPool · Conv(32→64)-BN-ReLU · Conv(64→64)-BN-ReLU · MaxPool · Dropout 0.25 · Linear(3136→128)-ReLU · Dropout 0.4 · Linear(128→K) · Softmax`
— khoảng 467–470 nghìn tham số, file ONNX ~1,8 MB.

## Hợp đồng với Unity
- Đầu vào `[1,1,28,28]` float 0..1, nét trắng nền đen, hàng 0 ở trên — tạo bởi `DrawingPreprocessor` (bounding box → 20 px → tương phản ×1,6 → căn trọng tâm).
- Đầu ra: xác suất softmax. Thứ tự lớp runes: `triangle, lightning, spiral, square, circle, star, heart` (khớp `Glyphs.cs`).
- Unity: gói `com.unity.ai.inference` 2.6.1, lớp `InferenceRecognizer`.

## Nguồn dữ liệu & giấy phép
- MNIST — Y. LeCun, C. Cortes, C. Burges. http://yann.lecun.com/exdb/mnist/
- EMNIST — G. Cohen, S. Afshar, J. Tapson, A. van Schaik (2017), *EMNIST: an extension of MNIST to handwritten letters*. https://www.nist.gov/itl/products-and-services/emnist-dataset
- Quick, Draw! — Google, **CC BY 4.0**. https://github.com/googlecreativelab/quickdraw-dataset
- Xoắn ốc, trái tim — dữ liệu tự sinh của nhóm (`build_dataset.py`).
