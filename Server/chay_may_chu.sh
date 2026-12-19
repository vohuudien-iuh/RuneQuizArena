#!/bin/bash
# =====================================================================
#  Bật máy chủ phòng học Rune Quiz Arena bằng MỘT lệnh:
#     ./chay_may_chu.sh          bật (hoặc kiểm tra lại) máy chủ
#     ./chay_may_chu.sh dung     tắt canh gác + dừng máy chủ
#
#  Lệnh này:
#   1. Mở Docker Desktop nếu chưa chạy, rồi `docker compose up -d` (db PostgreSQL + server + tunnel).
#   2. Chờ tới khi máy chủ vào được từ Internet, in ra địa chỉ công khai.
#   3. Chạy "canh gác" nền: mỗi phút hỏi /health; tunnel chết (vd. "Tunnel not found")
#      thì tự `docker compose restart tunnel` → địa chỉ mới tự đăng lên Adafruit IO, game tự tìm lại.
#      Máy chủ không trả lời thì tự `docker compose up -d`.
#   4. Giữ Mac không ngủ khi canh gác đang chạy (caffeinate), để học sinh luôn vào được.
# =====================================================================
set -u
cd "$(dirname "$0")" || exit 1
mkdir -p logs
PIDFILE="logs/canh_gac.pid"
HEALTH="http://127.0.0.1:8000/health"

dung_canh_gac() {
  if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
    kill "$(cat "$PIDFILE")" 2>/dev/null
    echo "• Đã tắt canh gác."
  fi
  rm -f "$PIDFILE"
}

if [ "${1:-}" = "dung" ]; then
  dung_canh_gac
  docker compose stop
  echo "• Đã dừng máy chủ."
  exit 0
fi

# 1. Docker
if ! docker info >/dev/null 2>&1; then
  echo "• Đang mở Docker Desktop…"
  open -a Docker
  for _ in $(seq 1 60); do docker info >/dev/null 2>&1 && break; sleep 2; done
  docker info >/dev/null 2>&1 || { echo "✗ Docker chưa chạy được. Mở Docker Desktop rồi chạy lại lệnh."; exit 1; }
fi
docker compose up -d || { echo "✗ docker compose up thất bại."; exit 1; }

# 2. Chờ vào được từ Internet
echo "• Đang chờ máy chủ mở ra Internet…"
URL=""
for _ in $(seq 1 60); do
  J=$(curl -s -m 4 "$HEALTH")
  if echo "$J" | grep -Eq '"reachable": ?true'; then
    URL=$(echo "$J" | grep -Eo '"publicUrl": ?"[^"]*"' | grep -Eo 'https://[^"]*')
    break
  fi
  sleep 3
done
if [ -n "$URL" ]; then
  echo "✓ Máy chủ đã online: $URL"
  echo "  Game tự tìm địa chỉ này qua Adafruit IO, không cần nhập tay."
else
  echo "! Máy chủ đã chạy nhưng chưa vào được từ Internet. Canh gác sẽ tự thử sửa tunnel."
fi

# 3. Canh gác nền (chỉ một bản)
if [ -f "$PIDFILE" ] && kill -0 "$(cat "$PIDFILE")" 2>/dev/null; then
  echo "• Canh gác đang chạy (PID $(cat "$PIDFILE"))."
else
  nohup ./canh_gac_tunnel.sh >> logs/canh_gac.log 2>&1 &
  echo $! > "$PIDFILE"
  echo "• Đã bật canh gác (PID $!). Nhật ký: Server/logs/canh_gac.log"
fi
echo "  Tắt hẳn: ./chay_may_chu.sh dung"
