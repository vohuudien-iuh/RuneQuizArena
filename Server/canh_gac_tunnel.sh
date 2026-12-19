#!/bin/bash
# Canh gác máy chủ phòng học (do chay_may_chu.sh bật chạy nền).
# Mỗi 60 giây hỏi /health:
#  • máy chủ không trả lời 2 lần liền  → docker compose up -d
#  • tunnel báo không vào được ("reachable": false, máy chủ đã thử 3 lần) → docker compose restart tunnel
# Trong lúc chạy giữ Mac không ngủ (caffeinate gắn với tiến trình này, tự thôi khi canh gác tắt).
cd "$(dirname "$0")" || exit 1
HEALTH="http://127.0.0.1:8000/health"
caffeinate -dims -w $$ &

log() { echo "$(date '+%Y-%m-%d %H:%M:%S')  $*"; }
log "Bắt đầu canh gác."
down=0
while true; do
  J=$(curl -s -m 8 "$HEALTH")
  if [ -z "$J" ]; then
    down=$((down + 1))
    if [ $down -ge 2 ]; then
      log "Máy chủ không trả lời → docker compose up -d"
      docker compose up -d >/dev/null 2>&1
      down=0
      sleep 60
    fi
  else
    down=0
    if echo "$J" | grep -Eq '"reachable": ?false'; then
      log "Tunnel không vào được → docker compose restart tunnel"
      docker compose restart tunnel >/dev/null 2>&1
      sleep 90   # chờ cloudflared nhận địa chỉ mới và máy chủ đăng lên Adafruit
      URL=$(curl -s -m 8 "$HEALTH" | grep -Eo '"publicUrl": ?"[^"]*"' | grep -Eo 'https://[^"]*')
      log "Địa chỉ mới: ${URL:-chưa có}"
    fi
  fi
  sleep 60
done
