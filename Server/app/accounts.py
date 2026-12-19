"""Tài khoản người chơi: đăng ký, đăng nhập, đăng xuất, lưu hồ sơ (tên, sao, nhân vật).

- Mọi tài khoản như nhau, không chia vai giáo viên / học sinh.
- Mật khẩu băm bằng scrypt (thư viện chuẩn của Python), chỉ lưu muối + mã băm.
- Mỗi tài khoản có một khoá chủ phòng (owner_key). Game dùng khoá này làm X-Teacher-Key, nên đăng nhập ở máy
  nào cũng thấy và quản lý được các phòng mình đã tạo. Lúc đăng ký, khoá máy hiện tại được gắn vào tài khoản
  để không mất các phòng đã tạo khi còn chơi không cần tài khoản.
- Sai mật khẩu 5 lần trong 5 phút → khoá đăng nhập tên đó 5 phút.
"""
from __future__ import annotations

import hashlib
import hmac
import re
import secrets
import unicodedata

from sqlalchemy import select
from sqlalchemy.orm import Session

from .db import Account, AccountSession
from .rooms import RoomError

USERNAME_RE = re.compile(r"^[a-z0-9_.]{3,24}$")
MIN_PASSWORD, MAX_PASSWORD = 6, 72
SESSION_IDLE_MS = 60 * 24 * 3600 * 1000     # 60 ngày không dùng thì phải đăng nhập lại
MAX_SESSIONS = 10                           # mỗi tài khoản giữ tối đa 10 máy đăng nhập cùng lúc
FAIL_LIMIT, FAIL_WINDOW_MS = 5, 5 * 60 * 1000
MAX_STARS = 1_000_000

_fails: dict[str, list[int]] = {}


def _hash(password: str, salt: bytes) -> str:
    return hashlib.scrypt(password.encode("utf-8"), salt=salt, n=2 ** 14, r=8, p=1, dklen=32).hex()


def _fold(s: str) -> str:
    s = unicodedata.normalize("NFD", s or "").replace("đ", "d").replace("Đ", "D")
    return "".join(ch for ch in s if unicodedata.category(ch) != "Mn")


def clean_username(raw: str) -> str:
    """'Minh Anh' → không hợp lệ; 'MinhAnh' → 'minhanh'; 'Đức' → 'duc' (bỏ dấu cho dễ gõ trên mọi máy)."""
    return _fold((raw or "").strip()).lower()


def _clean_name(raw: str, fallback: str) -> str:
    name = " ".join((raw or "").split())[:40]
    return name or fallback


def _check_password(pw: str) -> None:
    if not MIN_PASSWORD <= len(pw or "") <= MAX_PASSWORD:
        raise RoomError(422, "BadPassword", f"Mật khẩu cần từ {MIN_PASSWORD} đến {MAX_PASSWORD} ký tự.")


def _new_session(db: Session, acc: Account, now: int) -> str:
    live = sorted(acc.sessions, key=lambda s: s.last_ms)
    for old in live[: max(0, len(live) - MAX_SESSIONS + 1)]:
        db.delete(old)
    token = secrets.token_hex(32)
    db.add(AccountSession(token=token, account_id=acc.id, created_ms=now, last_ms=now))
    acc.last_login_ms = now
    return token


def account_json(acc: Account, token: str | None = None) -> dict:
    d = {"username": acc.username, "displayName": acc.display_name, "ownerKey": acc.owner_key,
         "stars": acc.stars, "character": acc.character, "createdMs": acc.created_ms}
    if token:
        d["token"] = token
    return d


def register(db: Session, body: dict, now: int) -> tuple[Account, str]:
    username = clean_username(body.get("username", ""))
    if not USERNAME_RE.match(username):
        raise RoomError(422, "BadUsername", "Tên đăng nhập dài 3–24 ký tự, chỉ gồm chữ, số, dấu chấm hoặc gạch dưới, không cách.")
    _check_password(body.get("password", ""))
    if db.scalar(select(Account).where(Account.username == username)):
        raise RoomError(409, "Taken", "Tên đăng nhập này đã có người dùng. Chọn tên khác nhé.")
    # Gắn khoá máy hiện tại (các phòng đã tạo khi chưa có tài khoản) nếu chưa thuộc tài khoản nào
    key = (body.get("deviceKey") or "").strip()
    if not (16 <= len(key) <= 64) or db.scalar(select(Account).where(Account.owner_key == key)):
        key = secrets.token_hex(24)
    salt = secrets.token_bytes(16)
    acc = Account(id="a" + secrets.token_hex(7), username=username,
                  display_name=_clean_name(body.get("displayName", ""), username),
                  pw_salt=salt.hex(), pw_hash=_hash(body["password"], salt), owner_key=key,
                  stars=max(0, min(MAX_STARS, int(body.get("stars") or 0))),
                  character=(body.get("character") or "")[:32], created_ms=now)
    db.add(acc)
    db.flush()
    return acc, _new_session(db, acc, now)


def login(db: Session, username_raw: str, password: str, now: int) -> tuple[Account, str]:
    username = clean_username(username_raw)
    recent = [t for t in _fails.get(username, []) if now - t < FAIL_WINDOW_MS]
    if len(recent) >= FAIL_LIMIT:
        wait = (FAIL_WINDOW_MS - (now - recent[0])) // 60000 + 1
        raise RoomError(429, "TooMany", f"Sai mật khẩu quá nhiều lần. Thử lại sau {wait} phút nhé.")
    acc = db.scalar(select(Account).where(Account.username == username))
    ok = acc is not None and hmac.compare_digest(acc.pw_hash, _hash(password or "", bytes.fromhex(acc.pw_salt)))
    if not ok:
        recent.append(now)
        _fails[username] = recent
        if len(_fails) > 10_000:
            _fails.clear()
        raise RoomError(401, "WrongLogin", "Sai tên đăng nhập hoặc mật khẩu.")
    _fails.pop(username, None)
    return acc, _new_session(db, acc, now)


def by_token(db: Session, token: str, now: int) -> tuple[Account, AccountSession]:
    s = db.get(AccountSession, token) if token and len(token) <= 64 else None
    if s is None or now - s.last_ms > SESSION_IDLE_MS:
        if s is not None:
            db.delete(s)
        raise RoomError(401, "NotLoggedIn", "Phiên đăng nhập đã hết. Đăng nhập lại nhé.")
    s.last_ms = now
    return s.account, s


def update_profile(acc: Account, body: dict) -> None:
    if body.get("displayName") is not None:
        acc.display_name = _clean_name(body["displayName"], acc.display_name)
    if body.get("stars") is not None:
        acc.stars = max(0, min(MAX_STARS, int(body["stars"])))
    if body.get("character") is not None:
        acc.character = str(body["character"])[:32]


def change_password(acc: Account, old: str, new: str) -> None:
    if not hmac.compare_digest(acc.pw_hash, _hash(old or "", bytes.fromhex(acc.pw_salt))):
        raise RoomError(401, "WrongLogin", "Mật khẩu cũ chưa đúng.")
    _check_password(new)
    salt = secrets.token_bytes(16)
    acc.pw_salt, acc.pw_hash = salt.hex(), _hash(new, salt)


# ================================================================ quản trị (trang /admin/accounts)
CHARACTERS = {"hoalong": "Hoả Long", "moclinh": "Mộc Linh", "nhatly": "Nhật Ly", "bangtam": "Băng Tâm", "hacde": "Hắc Diệt"}
SORTS = {
    "new": ("Mới tạo trước", lambda a: -a.created_ms),
    "login": ("Đăng nhập gần nhất", lambda a: -(a.last_login_ms or 0)),
    "stars": ("Nhiều sao nhất", lambda a: (-a.stars, a.username)),
    "name": ("Tên đăng nhập A→Z", lambda a: a.username),
}


def character_name(cid: str) -> str:
    return CHARACTERS.get(cid or "", cid or "—")


def admin_list(db: Session, query: str = "", sort: str = "new") -> list[Account]:
    """Tìm theo tên đăng nhập hoặc tên hiển thị (không phân biệt dấu, hoa thường)."""
    accs = list(db.scalars(select(Account)).all())
    q = _fold(query).lower().strip()
    if q:
        accs = [a for a in accs if q in a.username or q in _fold(a.display_name).lower()]
    accs.sort(key=SORTS.get(sort, SORTS["new"])[1])
    return accs


def live_sessions(acc: Account, now: int) -> list[AccountSession]:
    return sorted((s for s in acc.sessions if now - s.last_ms <= SESSION_IDLE_MS), key=lambda s: -s.last_ms)


def admin_get(db: Session, acc_id: str) -> Account:
    acc = db.get(Account, acc_id) if acc_id and len(acc_id) <= 16 else None
    if acc is None:
        raise RoomError(404, "NoAccount", "Không tìm thấy tài khoản này (có thể đã bị xoá).")
    return acc


def admin_create(db: Session, username: str, password: str, display_name: str, now: int) -> Account:
    acc, _token = register(db, {"username": username, "password": password, "displayName": display_name}, now)
    for s in list(acc.sessions):        # tạo hộ: không giữ phiên đăng nhập nào
        db.delete(s)
    acc.last_login_ms = 0
    return acc


def admin_set_password(db: Session, acc: Account, new: str) -> int:
    """Đặt mật khẩu mới và đăng xuất mọi máy. Trả số máy bị đăng xuất."""
    _check_password(new)
    salt = secrets.token_bytes(16)
    acc.pw_salt, acc.pw_hash = salt.hex(), _hash(new, salt)
    _fails.pop(acc.username, None)
    return admin_logout(db, acc)


def admin_logout(db: Session, acc: Account, token_prefix: str = "") -> int:
    """Đăng xuất mọi máy (hoặc một máy theo 8 ký tự đầu của mã phiên). Game sẽ báo "Phiên đăng nhập đã hết"."""
    n = 0
    for s in list(acc.sessions):
        if not token_prefix or s.token.startswith(token_prefix):
            db.delete(s)
            n += 1
    return n


def admin_update(acc: Account, display_name: str, stars: str, character: str) -> None:
    if display_name is not None:
        acc.display_name = _clean_name(display_name, acc.display_name)
    if stars not in (None, ""):
        try:
            acc.stars = max(0, min(MAX_STARS, int(stars)))
        except ValueError:
            raise RoomError(422, "BadStars", "Số sao phải là số nguyên.")
    if character is not None and (character == "" or character in CHARACTERS):
        acc.character = character


def admin_delete(db: Session, acc: Account) -> None:
    db.delete(acc)      # phiên đăng nhập xoá theo; phòng đã tạo vẫn giữ (dùng khoá chủ phòng riêng)


def random_password() -> str:
    """Mật khẩu tạm dễ đọc cho học sinh: 8 ký tự, bỏ các chữ dễ nhầm (0/O, 1/l/I)."""
    alphabet = "abcdefghjkmnpqrstuvwxyz23456789"
    return "".join(secrets.choice(alphabet) for _ in range(8))
