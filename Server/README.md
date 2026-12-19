# Máy chủ phòng học — Rune & Math Mage

Máy chủ nhỏ viết bằng **Python FastAPI**, chạy bằng **Docker** trên máy tính. **Cloudflare Tunnel** (một container trong cùng `docker-compose`) mở máy chủ ra Internet, nên điện thoại ở mạng nào cũng vào được: 4G hay Wi-Fi khác nhau đều được. Máy chủ nối với **Adafruit IO** (cloud IoT). Tất cả miễn phí, không cần thẻ.

```
Điện thoại (4G / Wi-Fi bất kỳ) ─HTTPS─▶ Cloudflare ─▶ container "tunnel" ─▶ container "server" (FastAPI + SQLite)
        │                                          (máy tính, docker compose)       │
        └──── đọc địa chỉ máy chủ ◀──── Adafruit IO ◀──── feed, nhật ký, điểm ────────┘
                                         ▲ thông báo cô gõ trên dashboard ──▶ máy chủ ──▶ game
```

**Ứng với bảng điểm:**
- **Docker use:** `docker compose up` chạy 2 container, `server` (build từ `Dockerfile`) và `tunnel` (cloudflared). Có healthcheck, volume dữ liệu, chạy bằng user thường (không phải root).
- **IO cloud integration:** dữ liệu đi hai chiều với Adafruit IO.
  - Chiều ra: số học sinh online, điểm nộp bài, nhật ký.
  - Chiều vào: cô gõ thông báo trên dashboard, điện thoại học sinh hiện lên.
  - Máy chủ đăng địa chỉ công khai lên feed `rune-server-url`, và game tự đọc từ đó để tìm máy chủ.

Mọi giờ giấc lấy theo đồng hồ máy chủ, nên học sinh chỉnh giờ điện thoại không gian lận được.

## Thư mục

| File | Nội dung |
|---|---|
| `app/main.py` | Các API (đường dẫn), trang `/docs`, `/j/<mã>`, `/admin` |
| `app/rooms.py` | Luật phòng học, giống bản giả lập trong game |
| `app/db.py` | Bảng `rooms` và `players` (SQLAlchemy). Ở máy dùng SQLite, trên cloud dùng Postgres |
| `app/pages.py` | Trang mời vào phòng và trang quản trị |
| `app/tunnel.py` | Hỏi cloudflared địa chỉ công khai, đăng lên Adafruit IO |
| `app/aio.py` | Nối Adafruit IO: tạo feed và dashboard, gửi số liệu (có giới hạn 20 lần mỗi phút), đọc thông báo |
| `tests/test_api.py`, `tests/test_aio.py` | Bài thử toàn bộ luồng; bài thử Adafruit IO với máy chủ Adafruit giả |
| `Dockerfile`, `docker-compose.yml` | Đóng gói và chạy bằng Docker |
| `deploy/tao_goi_tai_len.sh` | Gom file để đưa lên GitHub, dùng khi chuyển sang cloud trả phí (Render) |
| `render.yaml` | Cách khác: Render (cần thẻ) |

## 1. Chạy bằng Docker (cách dùng chính)

Cần cài Docker Desktop.

```bash
cd Server
cp .env.example .env        # lần đầu: điền AIO_USERNAME, AIO_KEY (Adafruit IO)
docker compose up --build -d
docker ps                   # thấy rune-server (healthy) và rune-tunnel
```

- Địa chỉ công khai: mở http://localhost:8000/health và xem mục `"publicUrl"`, dạng `https://….trycloudflare.com`. Địa chỉ này đổi mỗi lần chạy lại, nhưng game tự tìm qua Adafruit IO nên không cần nhập tay.
- Tài liệu API: http://localhost:8000/docs
- Trang quản trị: http://localhost:8000/admin (tài khoản `admin`, mật khẩu `ADMIN_PASSWORD` tự đặt trong `.env`, bắt buộc)
- Tắt máy chủ: `docker compose down`. Dữ liệu nằm trong volume `rune-data` nên không mất.

**Trong game:**
1. Vào **Phòng học → Máy chủ**, nhập tên tài khoản Adafruit IO, bấm **Tự tìm**, rồi **LƯU**.
2. Những lần sau, mỗi khi vào **Phòng học**, game tự tìm lại địa chỉ mới.

## 2. Chạy ở máy không cần Docker

```bash
cd Server
python3 -m venv .venv && source .venv/bin/activate
pip install -r requirements-dev.txt
uvicorn app.main:app --reload --host 0.0.0.0
python tests/test_api.py
```

## 3. Adafruit IO

**a) Adafruit IO**
1. Đăng ký https://io.adafruit.com (miễn phí, chỉ cần email).
2. Bấm nút **Key** (biểu tượng chìa khoá) ở góc trên, ghi lại **Username** và **Active Key**. Không gửi khoá cho ai, không nộp kèm bài.
3. Không cần tạo feed bằng tay. Máy chủ tự tạo 5 feed khi khởi động. Gói miễn phí tối đa 10 feed, nên chừa 5 chỗ cho phần khác:

   | Feed | Chiều | Nội dung |
   |---|---|---|
   | `rune-online` | ra | Số học sinh đang trong phòng |
   | `rune-score` | ra | Điểm mỗi lần nộp bài |
   | `rune-log` | ra | Nhật ký: mở phòng, vào phòng, bắt đầu, nộp bài |
   | `rune-announce` | **vào** | Thông báo cô gõ, game hiện lên |
   | `rune-server-url` | ra (công khai) | Địa chỉ công khai của máy chủ, game đọc để tự tìm |

   Máy chủ cũng thử tự tạo dashboard **Rune & Math Mage** có đủ 5 ô. Nếu không thấy, tạo tay ở **Dashboards → New Dashboard**, rồi thêm các ô:
   - Gauge → `rune-online`
   - Line Chart → `rune-score`
   - Stream → `rune-log`
   - Text → `rune-announce`
   - Text → `rune-server-url`

**b) Chạy thử ở máy với Adafruit**
1. Copy `.env.example` thành `.env`, điền `AIO_USERNAME` và `AIO_KEY`.
2. Chạy `docker compose up -d`.
3. Mở http://localhost:8000/health. Thấy `"adafruitIO": {"enabled": true, "feedsReady": true}` là đã nối được.

Lưu ý:
- Gói miễn phí của Adafruit IO cho 30 lần gửi mỗi phút. Máy chủ tự giới hạn ở 20 lần, quá thì bỏ bớt nhật ký cũ chứ không treo.
- Feed `rune-server-url` được đặt **công khai** để game đọc được mà không cần khoá. Feed này chỉ chứa địa chỉ máy chủ, không có dữ liệu học sinh. Các feed khác vẫn riêng tư.

**Vì sao không đặt máy chủ trên cloud (Render, Hugging Face, Google Cloud…)?** Các dịch vụ chạy Docker miễn phí hiện đều đòi thẻ (Render, Google Cloud) hoặc gói trả phí (Hugging Face). Code vẫn sẵn sàng: `render.yaml`, `deploy/tao_goi_tai_len.sh`, và repo GitHub `runemathmage-server`. Có thẻ thì tạo Web Service trên Render từ repo đó là chạy.

## 4. Các API chính

Giáo viên gửi header `X-Teacher-Key`: khoá ngẫu nhiên do game tạo, lưu trên máy giáo viên.
Học sinh gửi header `X-Player-Token`: khoá nhận được khi vào phòng.

| Lệnh | Việc |
|---|---|
| `POST /api/rooms` | Tạo phòng (bộ đề, kiểu trực tiếp hoặc giao bài, số boss, hạn nộp, số lần làm) |
| `GET /api/rooms` | Các phòng của tôi |
| `GET /api/rooms/{id}` | Bảng điểm trực tiếp (game hỏi lại mỗi 1,5 giây) |
| `POST /api/rooms/{id}/start` · `/end` · `/new-round` | Bắt đầu, kết thúc trận, chơi ván mới |
| `POST /api/rooms/{id}/kick` · `/length` | Mời học sinh ra, đổi độ dài trận |
| `POST /api/rooms/{id}/close` · `/reopen` · `/extend` | Đóng, mở lại, gia hạn |
| `PUT /api/rooms/{id}/questions` · `DELETE /api/rooms/{id}` | Sửa câu hỏi (khi chưa ai làm), xoá phòng |
| `POST /api/join` | Học sinh vào phòng bằng mã |
| `GET /api/play/{id}` | Học sinh xem phòng (biết cô đã bấm bắt đầu chưa) |
| `POST /api/play/{id}/attempt` · `/progress` · `/finish` · `/quit` · `/leave` | Bắt đầu lượt, gửi tiến độ, nộp kết quả, bỏ trận, rời phòng |
| `GET /j/{mã}` | Trang mời vào phòng, có nút **Mở game** (mở app và điền sẵn mã) |

Lỗi trả về dạng `{"error": "NotFound", "message": "..."}`. Mã lỗi khớp với `JoinError` bên game.

## 4b. Nhập đề từ file Word / Excel (kiểu Azota)

Trong game: **Giáo viên → Tạo phòng mới → Nhập từ Word, Excel → Tải file lên**. Trang `/nhap/<mã>` mở trên trình duyệt,
thầy cô chọn file `.docx` hoặc `.xlsx`, máy chủ (`app/importer.py`, chỉ dùng thư viện chuẩn Python) tách câu hỏi rồi game tự nhận về màn soạn câu.

- **Word:** mỗi câu bắt đầu bằng `Câu 1:` (hoặc `1.`), có đủ `A. B. C. D.`. Đáp án đúng: dấu `*` → dòng `Đáp án: B` → bảng đáp án cuối file
  → phương án **duy nhất** in đậm / gạch chân / tô màu / tô nền. Câu tự luận: `Đáp án: 7`.
- **Excel:** mỗi dòng một câu, cột `Đề bài | A | B | C | D | Đáp án` (hàng tiêu đề và cột STT có hay không đều được; câu tự luận để trống A–D).
- Câu có hình, thiếu phương án, không rõ đáp án → bỏ qua và báo lại. File `.doc`/`.xls` đời cũ và PDF không nhận (báo rõ cách lưu lại).
- File mẫu: `/nhap/mau.docx`, `/nhap/mau.xlsx`. Thử: `python tests/test_import.py`.

**Bật máy chủ bằng một lệnh (khuyên dùng):** `./chay_may_chu.sh` — mở Docker nếu chưa chạy, `docker compose up -d`, chờ tới khi
vào được từ Internet rồi in địa chỉ công khai, và bật **canh gác** chạy nền (`canh_gac_tunnel.sh`):
- địa chỉ `trycloudflare.com` là tunnel tạm, có thể hết hạn khi máy chạy lâu ("Tunnel not found"). Máy chủ tự kiểm tra mỗi phút; hỏng 3 lần
  liền thì canh gác tự `docker compose restart tunnel` → địa chỉ mới tự đăng lên Adafruit IO, game tự tìm lại, không cần gõ lệnh;
- máy chủ không trả lời thì canh gác tự `docker compose up -d`;
- giữ Mac không ngủ khi canh gác đang chạy (`caffeinate`), để học sinh luôn vào được phòng.
Nhật ký: `logs/canh_gac.log`. Tắt hẳn: `./chay_may_chu.sh dung`. Mac tắt máy thì máy chủ cũng tắt: bật lại máy thì chạy lại lệnh trên.
