"""Thử khung Tài khoản trong trang quản trị: danh sách, tìm, xem chi tiết, sửa, đặt lại mật khẩu, đăng xuất máy,
xoá, tạo hộ, xuất CSV và sao lưu database. Chạy:  python tests/test_admin_accounts.py"""
import os
import re
import sys
import tempfile
from urllib.parse import urlencode

os.environ["DATA_DIR"] = tempfile.mkdtemp(prefix="rune_admin_acc_")
os.environ.pop("DATABASE_URL", None)
os.environ.pop("AIO_USERNAME", None)
os.environ.pop("AIO_KEY", None)
os.environ["ADMIN_PASSWORD"] = "pw"
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from fastapi.testclient import TestClient  # noqa: E402

from app.main import app  # noqa: E402

AUTH = ("admin", "pw")
FORM = {"Content-Type": "application/x-www-form-urlencoded"}


def csrf(html: str) -> str:
    return re.search(r'name="csrf" value="([0-9a-f]+)"', html).group(1)


def post(c, path, data, token):
    return c.post(path, content=urlencode(dict(data, csrf=token)), headers=FORM, auth=AUTH)


def acc_id(html: str, username: str) -> str:
    return re.search(r"href='/admin/accounts/(a[0-9a-f]+)'><b>" + re.escape(username), html).group(1)


def test_admin_accounts():
    with TestClient(app) as c:
        # Không có mật khẩu quản trị → không vào được
        assert c.get("/admin/accounts").status_code == 401
        assert c.get("/admin/export/accounts.csv").status_code == 401

        page = c.get("/admin/accounts", auth=AUTH).text
        assert "Chưa có tài khoản nào" in page and "Tài khoản người chơi" in page
        tok = csrf(page)

        # Hai người tự đăng ký trong game, một người tạo phòng
        a = c.post("/api/account/register", json={"username": "minhanh", "password": "matkhau1",
                                                  "displayName": "Minh Anh", "stars": 25, "character": "nhatly"}).json()
        c.post("/api/account/register", json={"username": "baochau", "password": "matkhau2", "displayName": "Bảo Châu"})
        c.post("/api/account/login", json={"username": "minhanh", "password": "matkhau1"})   # máy thứ hai
        room = c.post("/api/rooms", headers={"X-Teacher-Key": a["ownerKey"]}, json={
            "set": {"title": "Ôn Toán", "questions": [{"prompt": "1+1", "answer": 2, "type": 0, "options": [], "image": ""}] * 5},
            "title": "Lớp 3A"}).json()

        page = c.get("/admin/accounts", auth=AUTH).text
        assert "minhanh" in page and "Bảo Châu" in page and "Nhật Ly" in page and "⭐ 25" in page
        assert '<b>2</b>tài khoản' in page and '<b>1</b>đã tạo phòng' in page
        assert a["ownerKey"] not in page                       # khoá chủ phòng không lộ ra danh sách
        # Tìm không phân biệt dấu
        found = c.get("/admin/accounts", params={"q": "chau"}, auth=AUTH).text
        assert "<b>baochau</b>" in found and "<b>minhanh</b>" not in found and "1/2" in found
        mid = acc_id(page, "minhanh")

        # Trang chi tiết: hồ sơ, 2 máy đăng nhập, phòng đã tạo, mật khẩu chỉ hiện mã băm rút gọn
        d = c.get(f"/admin/accounts/{mid}", auth=AUTH).text
        assert "Minh Anh" in d and "Lớp 3A" in d and room["code"][:3] in d
        assert d.count("Đăng xuất máy này") == 2 and "matkhau1" not in d and a["ownerKey"] not in d

        # Sửa hồ sơ → game nhận lại qua /api/account/me
        r = post(c, f"/admin/accounts/{mid}/update", {"displayName": "Minh Anh 3A", "stars": "40", "character": "hacde"}, tok)
        assert r.status_code == 200 and "Đã lưu" in r.text and "sao 25 → 40" in r.text
        me = c.get("/api/account/me", headers={"X-Account-Token": a["token"]}).json()
        assert me["displayName"] == "Minh Anh 3A" and me["stars"] == 40 and me["character"] == "hacde"
        assert "Không có gì thay đổi" in post(c, f"/admin/accounts/{mid}/update",
                                               {"displayName": "Minh Anh 3A", "stars": "40", "character": "hacde"}, tok).text
        assert "Số sao phải là số nguyên" in post(c, f"/admin/accounts/{mid}/update", {"stars": "abc"}, tok).text

        # Form không có mã chống giả mạo → từ chối
        assert c.post(f"/admin/accounts/{mid}/update", content="stars=1", headers=FORM, auth=AUTH).status_code == 403

        # Đăng xuất một máy, rồi đặt lại mật khẩu (tự tạo) → mọi máy bị đăng xuất, mật khẩu mới đăng nhập được
        d = c.get(f"/admin/accounts/{mid}", auth=AUTH).text
        one = re.search(r"name='session' value='([0-9a-f]{8})'", d).group(1)
        assert "Đã đăng xuất 1 máy" in post(c, f"/admin/accounts/{mid}/logout", {"session": one}, tok).text
        r = post(c, f"/admin/accounts/{mid}/password", {"password": ""}, tok)
        new_pw = re.search(r'<span class="pw">([a-z0-9]{8})</span>', r.text).group(1)
        assert "đăng xuất 1 máy" in r.text
        assert c.get("/api/account/me", headers={"X-Account-Token": a["token"]}).status_code == 401
        assert c.post("/api/account/login", json={"username": "minhanh", "password": "matkhau1"}).status_code == 401
        assert c.post("/api/account/login", json={"username": "minhanh", "password": new_pw}).status_code == 200
        assert "Mật khẩu cần từ 6" in post(c, f"/admin/accounts/{mid}/password", {"password": "123"}, tok).text

        # Tạo hộ tài khoản: mật khẩu tạm hiện một lần, đăng nhập được
        r = post(c, "/admin/accounts/create", {"username": "Đức Huy", "displayName": "Đức Huy", "password": ""}, tok)
        assert "Tên đăng nhập dài 3–24" in r.text          # có dấu cách → báo lỗi, không tạo
        r = post(c, "/admin/accounts/create", {"username": "DucHuy", "displayName": "Đức Huy", "password": ""}, tok)
        pw = re.search(r'<span class="pw">([a-z0-9]{8})</span>', r.text).group(1)
        assert "Đã tạo tài khoản duchuy" in r.text
        assert c.post("/api/account/login", json={"username": "duchuy", "password": pw}).status_code == 200
        assert "Tên đăng nhập này đã có" in post(c, "/admin/accounts/create", {"username": "duchuy", "password": "abcdef"}, tok).text

        # Xuất CSV cho Excel: có BOM, tiếng Việt đúng, không có mã băm / khoá
        r = c.get("/admin/export/accounts.csv", auth=AUTH)
        assert r.status_code == 200 and r.content.startswith(b"\xef\xbb\xbf")
        text = r.content.decode("utf-8-sig")
        assert "Tên đăng nhập" in text and "Minh Anh 3A" in text and "Hắc Diệt" in text and "Đức Huy" in text
        assert a["ownerKey"] not in text and "scrypt" not in text and len(text.strip().splitlines()) == 4

        # Sao lưu database: đúng file SQLite
        r = c.get("/admin/export/database", auth=AUTH)
        if os.environ.get("DATABASE_URL", "").startswith("postgres"):
            sql = r.content.decode("utf-8")
            assert r.status_code == 200 and "CREATE TABLE accounts" in sql and "INSERT INTO \"accounts\"" in sql
            assert "FOREIGN KEY(account_id) REFERENCES accounts (id) ON DELETE CASCADE" in sql
        else:
            assert r.status_code == 200 and r.content.startswith(b"SQLite format 3")

        # Xoá: gõ sai tên → không xoá; gõ đúng → mất tài khoản, phòng vẫn còn
        page = c.get("/admin/accounts", auth=AUTH).text
        bid = acc_id(page, "baochau")
        assert "Gõ đúng tên đăng nhập" in post(c, f"/admin/accounts/{bid}/delete", {"confirm": "minhanh"}, tok).text
        r = post(c, f"/admin/accounts/{mid}/delete", {"confirm": "MinhAnh"}, tok)
        assert "Đã xoá tài khoản minhanh" in r.text and "minhanh</b>" not in r.text
        assert c.get(f"/admin/accounts/{mid}", auth=AUTH).status_code == 404
        assert c.post("/api/account/login", json={"username": "minhanh", "password": new_pw}).status_code == 401
        assert "Lớp 3A" in c.get("/admin", auth=AUTH).text           # phòng vẫn giữ

        # Nhật ký quản trị ghi lại các thao tác
        page = c.get("/admin/accounts", auth=AUTH).text
        for s in ("Sửa minhanh", "Đặt lại mật khẩu minhanh", "Tạo tài khoản duchuy", "Xoá tài khoản minhanh",
                  "Xuất danh sách tài khoản", "Tải bản sao lưu database"):
            assert s in page, s
        assert new_pw not in page and pw not in page                    # mật khẩu không nằm trong nhật ký


if __name__ == "__main__":
    test_admin_accounts()
    print("OK: khung Tài khoản trong trang quản trị qua hết", flush=True)
    os._exit(0)
