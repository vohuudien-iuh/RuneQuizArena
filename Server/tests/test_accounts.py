"""Thử tài khoản: đăng ký, đăng nhập, hồ sơ, đổi mật khẩu, khoá sau nhiều lần sai, giữ phòng cũ.
Gọi thẳng các hàm của máy chủ (không cần httpx). Chạy:  python -m pytest -q tests/test_accounts.py"""
import os
import sys
import tempfile

os.environ["DATA_DIR"] = tempfile.mkdtemp(prefix="rune_acc_test_")
os.environ.pop("DATABASE_URL", None)
os.environ.pop("AIO_USERNAME", None)
os.environ.pop("AIO_KEY", None)
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from app import accounts as A  # noqa: E402
from app import main as M  # noqa: E402
from app import rooms as R  # noqa: E402
from app.db import init_db  # noqa: E402

init_db()
SET = {"title": "Ôn Toán", "teacher": "", "questions": [
    {"prompt": f"{i} + 1 = ?", "answer": (i + 1) % 10, "type": 0, "options": [], "image": ""} for i in range(10)]}


def err(fn):
    try:
        fn()
    except R.RoomError as e:
        return e.status, e.code
    raise AssertionError("không báo lỗi")


def reg(name, pw="matkhau1", **kw):
    return M.register(M.Register(username=name, password=pw, **kw))


def test_register_and_login():
    a = reg("MinhAnh", displayName="  Minh   Anh ", stars=12, character="moclinh")
    assert a["username"] == "minhanh" and a["displayName"] == "Minh Anh"
    assert a["stars"] == 12 and a["character"] == "moclinh"
    assert len(a["token"]) == 64 and 16 <= len(a["ownerKey"]) <= 64
    b = M.login(M.Login(username="minhanh", password="matkhau1"))
    assert b["ownerKey"] == a["ownerKey"] and b["token"] != a["token"]
    assert M.me(token=b["token"])["displayName"] == "Minh Anh"
    assert M.me(token=a["token"])["username"] == "minhanh"     # hai máy cùng đăng nhập


def test_username_rules_and_duplicates():
    assert err(lambda: reg("ab")) == (422, "BadUsername")
    assert err(lambda: reg("minh anh2")) == (422, "BadUsername")
    assert err(lambda: reg("hople", pw="123")) == (422, "BadPassword")
    reg("Đức.Huy")
    assert M.login(M.Login(username="duc.huy", password="matkhau1"))["username"] == "duc.huy"
    assert err(lambda: reg("DUC.HUY")) == (409, "Taken")


def test_wrong_password_and_lockout():
    reg("khoathu")
    for _ in range(A.FAIL_LIMIT):
        assert err(lambda: M.login(M.Login(username="khoathu", password="sai_roi"))) == (401, "WrongLogin")
    assert err(lambda: M.login(M.Login(username="khoathu", password="matkhau1"))) == (429, "TooMany")
    A._fails.clear()
    assert M.login(M.Login(username="khoathu", password="matkhau1"))["username"] == "khoathu"
    assert err(lambda: M.login(M.Login(username="khongco", password="matkhau1"))) == (401, "WrongLogin")


def test_profile_logout_and_password():
    a = reg("hoso")
    t = a["token"]
    p = M.update_me(M.ProfileUpdate(displayName="Bé Na", stars=35, character="bangtam"), token=t)
    assert (p["displayName"], p["stars"], p["character"]) == ("Bé Na", 35, "bangtam")
    p = M.update_me(M.ProfileUpdate(stars=-5), token=t)
    assert p["stars"] == 0 and p["displayName"] == "Bé Na"      # trường bỏ trống giữ nguyên
    other = M.login(M.Login(username="hoso", password="matkhau1"))["token"]
    assert err(lambda: M.change_password(M.PasswordChange(old="sai", new="moi12345"), token=t)) == (401, "WrongLogin")
    assert M.change_password(M.PasswordChange(old="matkhau1", new="moi12345"), token=t)["ok"]
    assert err(lambda: M.me(token=other)) == (401, "NotLoggedIn")   # máy khác bị đăng xuất
    assert M.me(token=t)["username"] == "hoso"
    assert M.login(M.Login(username="hoso", password="moi12345"))["username"] == "hoso"
    assert M.logout(token=t)["ok"]
    assert err(lambda: M.me(token=t)) == (401, "NotLoggedIn")
    assert M.logout(token=t)["ok"]                                  # đăng xuất lần nữa không lỗi
    assert err(lambda: M.me(token="")) == (401, "NotLoggedIn")


def test_device_rooms_follow_account():
    device = "device-key-guest-0001-abcdef"
    room = M.create_room(M.CreateRoom(set=SET, title="Nhóm ôn", teacher="Minh"), key=device)
    a = reg("giuphong", deviceKey=device)
    assert a["ownerKey"] == device                                  # phòng tạo lúc chưa đăng nhập vẫn là của mình
    rooms = M.my_rooms(key=a["ownerKey"])["rooms"]
    assert [r["id"] for r in rooms] == [room["id"]]
    b = reg("nguoikhac", deviceKey=device)                         # khoá đã thuộc tài khoản khác → cấp khoá mới
    assert b["ownerKey"] != device and M.my_rooms(key=b["ownerKey"])["rooms"] == []


def test_session_expiry():
    a = reg("hethan")
    from app.db import AccountSession, SessionLocal
    with SessionLocal() as db:
        s = db.get(AccountSession, a["token"])
        s.last_ms -= A.SESSION_IDLE_MS + 1
        db.commit()
    assert err(lambda: M.me(token=a["token"])) == (401, "NotLoggedIn")


def test_session_cap():
    reg("nhieumay")
    tokens = [M.login(M.Login(username="nhieumay", password="matkhau1"))["token"] for _ in range(A.MAX_SESSIONS + 2)]
    assert M.me(token=tokens[-1])["username"] == "nhieumay"
    assert err(lambda: M.me(token=tokens[0])) == (401, "NotLoggedIn")


if __name__ == "__main__":
    for n, f in list(globals().items()):
        if n.startswith("test_"):
            f(); print("PASS", n)
