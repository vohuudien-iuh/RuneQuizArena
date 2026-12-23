# Rune Quiz Arena

**Tác giả: Võ Hữu Điền** · [@vohuudien-iuh](https://github.com/vohuudien-iuh)

Game nhập vai học tập cho học sinh tiểu học, làm bằng **Unity**. Người chơi trả lời câu hỏi bằng cách **vẽ đáp án** bằng chuột, màn hình cảm ứng hoặc **ngón tay trước camera**, rồi vẽ ấn kí để tung phép đánh boss. AI nhận diện nét vẽ chạy ngay trên máy người chơi.

🎮 **[Chơi thử trên trình duyệt](https://vohuudien-iuh.github.io/RuneQuizArena/)** · ▶️ **[Xem video demo](https://youtu.be/4jWqSZwKHuo)**

> Vào game, bấm **Chơi không cần tài khoản** để chơi ngay (lần đầu tải khoảng 90 MB). Đăng nhập và phòng học online cần máy chủ riêng nên không mở sẵn trong bản chơi thử.

![Trận đấu](docs/images/tran-dau.jpg)

| Chế độ AR | Phòng học |
|---|---|
| ![Chế độ AR](docs/images/che-do-ar.jpg) | ![Phòng học](docs/images/phong-hoc.jpg) |

## Tính năng

- **Vẽ để trả lời:** chữ số 0–9, đáp án A–D và 7 ấn kí phép thuật.
- **Điều khiển bằng tay qua camera:** chỉ tay để vẽ, xoè tay để thi triển, chụm tay để bấm.
- **Chế độ AR (Android):** đánh boss trên mặt bàn, sàn nhà thật.
- **Phòng học online:** tạo phòng bằng mã 6 số, thi đấu trực tiếp hoặc giao bài, có bảng xếp hạng và thống kê từng câu.
- **Nhập đề từ Word, Excel**, kèm ngân hàng 2.771 câu hỏi lớp 1–5 theo chương trình GDPT 2018 được soạn riêng cho game.

## AI nhận diện nét vẽ

Game dùng 3 mạng CNN tự huấn luyện bằng PyTorch (4 lớp tích chập, 2 lớp kết nối đầy đủ, khoảng 470.000 tham số mỗi mạng), xuất ONNX và chạy bằng Unity Inference Engine.

| Mô hình | Số lớp | Dữ liệu | Số ảnh | Độ chính xác (tập test) |
|---|---|---|---|---|
| `digits` | 10 | MNIST | 70.000 | **99,57%** |
| `letters` | 26 | EMNIST Letters | 145.600 | **94,82%** (99,73% khi chỉ xét A–D như trong game) |
| `runes` | 7 | Quick, Draw! + dữ liệu tự sinh | 42.000 | **98,10%** |

Dữ liệu chia 80/10/10 theo từng lớp. Biểu đồ huấn luyện và ma trận nhầm lẫn nằm trong [`AI/report`](AI/report).

Phần theo dõi bàn tay dùng mô hình có sẵn **MediaPipe Hands** của Google (21 khớp), được tích hợp vào Unity và thêm bộ lọc One Euro để giảm rung.

![21 khớp bàn tay](docs/images/ban-tay-21-khop.jpg)

## Kiến trúc

```mermaid
flowchart LR
  subgraph G["Game Unity (Android, Web, máy tính)"]
    V["Nét vẽ hoặc ngón tay"] --> P["Tiền xử lý 28×28"] --> C["CNN (ONNX)"] --> B["Trận đấu"]
  end
  B <-->|REST API| T["Cloudflare Tunnel"]
  subgraph D["Docker Compose"]
    T <--> S["FastAPI"]
    S <--> DB[("PostgreSQL")]
  end
  S <--> A["Adafruit IO: dashboard, thông báo"]
```

Chơi thường không cần máy chủ. Máy chủ chỉ dùng cho tài khoản và phòng học.

## Cấu trúc thư mục

| Thư mục | Nội dung |
|---|---|
| [`Assets/Scripts`](Assets/Scripts) | Code game C#: AI, bàn tay, bảng vẽ, trận đấu, phòng học, giao diện |
| [`AI`](AI) | Dựng dữ liệu, huấn luyện, đánh giá, xuất ONNX |
| [`Server`](Server) | Máy chủ FastAPI, Dockerfile, Docker Compose, kiểm thử |
| [`Tools`](Tools) | Công cụ dựng ngân hàng câu hỏi, script Blender, kiểm thử logic trận đấu |

## Chạy thử

**Game:** cài Unity **6000.5.6f1**, mở thư mục này bằng Unity Hub, mở `Assets/Scenes/SampleScene.unity` rồi bấm Play.

**Máy chủ (cần Docker):**

```bash
cd Server
cp .env.example .env   # đặt ADMIN_PASSWORD; AIO_USERNAME và AIO_KEY có thể để trống
docker compose up --build -d
```

Tài liệu API ở `http://localhost:8000/docs`. Trong game, vào **Phòng học → Máy chủ** để nhập địa chỉ. Chi tiết: [`Server/README.md`](Server/README.md).

**Huấn luyện lại AI:**

```bash
pip install -r AI/requirements.txt
python AI/build_dataset.py all
python AI/train.py digits   # hoặc letters, runes
```

## Tác giả

**Võ Hữu Điền**, Trường Đại học Công nghiệp TP.HCM (IUH).
GitHub: [@vohuudien-iuh](https://github.com/vohuudien-iuh)

## Ghi công

- Mô hình 3D: Quaternius, KayKit (Kay Lousberg), Kenney, giấy phép CC0.
- Âm thanh: leohpaz và JC Sounds, CC BY 4.0. Chi tiết ở [`Assets/Audio/CREDITS.txt`](Assets/Audio/CREDITS.txt).
- Nhân vật 3D tạo bằng Tripo, dựng xương và hoạt ảnh bằng Blender. Nhạc nền tạo bằng Suno.
- MediaPipe Hands (Google, Apache 2.0). Dữ liệu MNIST, EMNIST và Quick, Draw! (Google, CC BY 4.0).
- Font Be Vietnam Pro và Noto, giấy phép OFL.

Bộ câu hỏi Toán 3 và Tiếng Anh 5 dùng trong đồ án được thu thập từ nguồn bên ngoài nên **không đăng kèm** ở đây.

Đây là đồ án môn học. Các tài nguyên bên thứ ba giữ nguyên giấy phép của tác giả.
