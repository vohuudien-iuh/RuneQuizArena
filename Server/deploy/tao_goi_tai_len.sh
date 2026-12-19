#!/bin/sh
# Gom các file cần thiết vào Builds/MayChu_TaiLen để kéo thả lên một repo GitHub (Render build từ đó).
# Không chép .env, data/, logs/ → không lộ khoá Adafruit hay dữ liệu.
set -e
cd "$(dirname "$0")/.."                       # thư mục Server
OUT="../Builds/MayChu_TaiLen"
rm -rf "${OUT:?}"
mkdir -p "$OUT/app"
cp Dockerfile requirements.txt "$OUT/"
cp deploy/README_repo.md "$OUT/README.md"
cp app/*.py "$OUT/app/"
grep -v '^    rootDir:' render.yaml > "$OUT/render.yaml"     # repo chỉ chứa máy chủ → gốc repo là thư mục máy chủ
echo "Đã tạo $(cd "$OUT" && pwd):"
find "$OUT" -type f | sed "s|$OUT/|  |" | sort
