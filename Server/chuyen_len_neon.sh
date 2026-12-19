#!/bin/sh
# Chép toàn bộ dữ liệu (tài khoản, phòng, người chơi, phiên đăng nhập) từ Postgres trên máy (container rune-db)
# lên Postgres của Neon. Chạy MỘT lần lúc chuyển máy chủ lên Render:   sh chuyen_len_neon.sh
# - Hỏi chuỗi kết nối Neon (gõ không hiện ra màn hình, không lưu vào đâu).
# - Bảng trên Neon (nếu đã có) bị XOÁ rồi tạo lại bằng dữ liệu trên máy. Dữ liệu trên máy giữ nguyên làm bản sao lưu.
set -eu
docker exec rune-db pg_isready -U rune -d rune >/dev/null || { echo "Container rune-db chưa chạy (docker compose up -d db)."; exit 1; }
printf "Dán chuỗi kết nối Neon (postgresql://...neon.tech/...): "
stty -echo 2>/dev/null || true
read -r NEON_URL
stty echo 2>/dev/null || true
echo
case "$NEON_URL" in
  postgres://*|postgresql://*) ;;
  *) echo "Chuỗi không đúng dạng postgresql://..."; exit 1 ;;
esac
export NEON_URL
echo "Đang chép..."
docker exec rune-db pg_dump -U rune -d rune --clean --if-exists --no-owner --no-privileges \
  | docker exec -i -e NEON_URL rune-db sh -c 'psql "$NEON_URL" -q -v ON_ERROR_STOP=1 --single-transaction >/dev/null'
echo "Xong. Số dòng trên Neon:"
docker exec -e NEON_URL rune-db sh -c 'psql "$NEON_URL" -Atc "select '"'"'accounts'"'"', count(*) from accounts union all select '"'"'rooms'"'"', count(*) from rooms union all select '"'"'players'"'"', count(*) from players union all select '"'"'account_sessions'"'"', count(*) from account_sessions"'
