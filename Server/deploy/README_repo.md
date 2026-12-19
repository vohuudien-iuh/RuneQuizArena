# Rune & Math Mage — Máy chủ phòng học

Máy chủ **FastAPI** chạy trong **Docker**, đặt trên **Render** (cloud). Máy chủ nối với **Adafruit IO** để:
- đẩy số liệu lớp học lên feed và dashboard;
- đọc thông báo cô gõ trên dashboard rồi chuyển xuống game.

| Đường dẫn | Việc |
|---|---|
| `/health` | Kiểm tra máy chủ, trạng thái Adafruit IO |
| `/docs` | Tài liệu API, bấm thử được |
| `/admin` | Trang quản trị (tài khoản `admin`, mật khẩu ở biến `ADMIN_PASSWORD`) |
| `/j/<mã>` | Trang mời vào phòng, có nút mở game |

Biến môi trường:
- `AIO_USERNAME`, `AIO_KEY`: tài khoản Adafruit IO.
- `ADMIN_PASSWORD`: mật khẩu trang quản trị.
- `DATABASE_URL`: chuỗi kết nối Postgres của Neon (giữ dữ liệu khi Render khởi động lại).
- `PORT`: Render tự đặt.

Chạy ở máy: `docker build -t rune-server . && docker run -p 8000:8000 rune-server`
