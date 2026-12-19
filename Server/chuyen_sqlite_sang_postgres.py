"""Chép toàn bộ dữ liệu từ SQLite cũ (volume rune-data) sang PostgreSQL (dịch vụ db). Chạy một lần khi chuyển:

    docker compose run --rm --no-deps -v server_rune-data:/old:ro -v "$PWD/chuyen_sqlite_sang_postgres.py:/srv/chuyen.py:ro" \
        server python chuyen.py /old/rune_math_mage.db

- Tạo bảng trên Postgres theo app/db.py (giống lúc máy chủ khởi động).
- Bảng nào trên Postgres đã có dữ liệu thì bỏ qua, không chép đè (chạy lại nhiều lần cũng an toàn).
- Chép theo thứ tự cha → con (accounts → account_sessions, rooms → players) để khoá ngoại không báo lỗi.
"""
import sys

from sqlalchemy import create_engine, func, insert, select

from app.db import Base, engine as pg

src_path = sys.argv[1] if len(sys.argv) > 1 else "/old/rune_math_mage.db"
if pg.dialect.name != "postgresql":
    sys.exit("DATABASE_URL chưa trỏ tới PostgreSQL.")
src = create_engine(f"sqlite:///{src_path}")
Base.metadata.create_all(pg)

with src.connect() as s, pg.begin() as d:
    for table in Base.metadata.sorted_tables:        # sắp theo khoá ngoại: bảng cha trước
        have = d.scalar(select(func.count()).select_from(table)) or 0
        if have:
            print(f"- {table.name}: Postgres đã có {have} dòng → bỏ qua")
            continue
        try:
            rows = [dict(r._mapping) for r in s.execute(select(table))]
        except Exception as e:                       # SQLite cũ chưa có bảng này
            print(f"- {table.name}: không đọc được từ SQLite ({type(e).__name__}) → bỏ qua")
            continue
        if rows:
            d.execute(insert(table), rows)
        print(f"- {table.name}: chép {len(rows)} dòng")
print("Xong.")
