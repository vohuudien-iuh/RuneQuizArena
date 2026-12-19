"""Máy chủ phòng học của Rune & Math Mage (FastAPI).

Chạy ở máy:   uvicorn app.main:app --reload
Bằng Docker:  docker compose up --build
Tài liệu API: http://localhost:8000/docs
"""
import os
import secrets
import threading
from contextlib import asynccontextmanager
from typing import Any

from fastapi import Depends, FastAPI, Header, HTTPException, Request
from fastapi.middleware.cors import CORSMiddleware
from fastapi.concurrency import run_in_threadpool
from fastapi.responses import HTMLResponse, JSONResponse, RedirectResponse, Response
from urllib.parse import parse_qs, quote
from fastapi.security import HTTPBasic, HTTPBasicCredentials
from pydantic import BaseModel, Field
from sqlalchemy import func, select

from . import accounts as A
from . import aio, importer, pages, play, tunnel
from . import rooms as R
from .db import DATABASE_URL, Player, Room, SessionLocal, init_db

VERSION = "1.0.0"
# Một khoá cho mọi thao tác ghi: đủ cho một lớp ~30 em trên một máy chủ, tránh hai em ghi đè điểm của nhau.
_lock = threading.Lock()


@asynccontextmanager
async def lifespan(_: FastAPI):
    init_db()
    aio.start(_live_stats)          # Adafruit IO (tự tắt nếu chưa đặt AIO_USERNAME / AIO_KEY)
    tunnel.start()                  # Cloudflare Tunnel (chỉ khi chạy bằng docker-compose có container tunnel)
    yield
    tunnel.stop()
    aio.stop()


def _live_stats() -> dict:
    """Số liệu tổng đẩy lên Adafruit IO mỗi phút."""
    def q(db, now):
        in_rooms = db.scalar(select(func.count(Player.id)).join(Room).where(
            Room.state != R.CLOSED, Player.status != R.P_LEFT, Player.last_seen_ms > now - 60_000)) or 0
        open_rooms = db.scalar(select(func.count(Room.id)).where(Room.state != R.CLOSED)) or 0
        day0 = play.day_start_ms(now)
        rooms_today = db.scalar(select(func.count(Room.id)).where(Room.created_ms >= day0)) or 0
        joins_today = db.scalar(select(func.count(Player.id)).where(Player.joined_ms >= day0)) or 0
        solo = play.online_count(exclude_room=True)    # máy đang trong phòng đã được đếm ở in_rooms
        return {
            "rune-online": in_rooms + solo,
            "rune-room-online": in_rooms,
            "rune-solo-online": solo,
            "rune-summary": play.summary(in_rooms, solo, open_rooms, rooms_today, joins_today,
                                         tunnel.status().get("reachable")),
        }
    return run(q)


def _spaced(code: str) -> str:
    return code[:3] + " " + code[3:]


def _with_announce(d: dict) -> dict:
    """Gắn thông báo cô gõ trên dashboard Adafruit IO vào dữ liệu phòng (game hiện lên)."""
    text, ms = aio.announcement()
    if ms and isinstance(d, dict) and "id" in d:
        d["announce"], d["announceMs"] = text, ms
    return d


app = FastAPI(
    title="Rune Quiz Arena — Máy chủ phòng học",
    version=VERSION,
    description="Ai cũng tạo được phòng (mã 6 số) cho lớp học hoặc nhóm ôn bài; người khác vào phòng, làm bài và gửi điểm; "
                "chủ phòng xem bảng xếp hạng và thống kê từng câu.\n\n"
                "**Tài khoản** (không bắt buộc): đăng ký / đăng nhập nhận `token` → gửi trong header `X-Account-Token`. "
                "Mọi tài khoản như nhau. Mỗi tài khoản có `ownerKey`, game dùng làm khoá chủ phòng nên đổi máy vẫn thấy phòng của mình.\n\n"
                "Chủ phòng gửi khoá trong header `X-Teacher-Key`, người chơi gửi `X-Player-Token` (nhận được khi vào phòng).",
    lifespan=lifespan,
)


# Bản web (WebGL, đặt trên itch.io) gọi máy chủ từ trình duyệt → cho phép mọi nguồn (không dùng cookie;
# chủ phòng/người chơi xác thực bằng header X-Teacher-Key / X-Player-Token)
app.add_middleware(CORSMiddleware, allow_origins=["*"], allow_methods=["*"], allow_headers=["*"],
                   allow_credentials=False, max_age=86400)

# Bản web của game đặt ngay trên máy chủ (thư mục build WebGL gắn vào container ở WEB_DIR) → link mời phòng
# mở được game trên máy chưa cài app: /play/?r=join/<mã>&server=<địa chỉ máy chủ>
WEB_DIR = os.environ.get("WEB_DIR", "").strip()
HAS_WEB = bool(WEB_DIR) and os.path.isfile(os.path.join(WEB_DIR, "index.html"))
if HAS_WEB:
    from fastapi.staticfiles import StaticFiles
    app.mount("/play", StaticFiles(directory=WEB_DIR, html=True), name="play")


@app.exception_handler(R.RoomError)
async def room_error(_: Request, e: R.RoomError):
    return JSONResponse(status_code=e.status, content={"error": e.code, "message": e.message})


# ---------------------------------------------------------------- dữ liệu gửi lên
class CreateRoom(BaseModel):
    set: dict[str, Any] = Field(description="Bộ câu hỏi (QuestionSet của Unity)")
    title: str = ""
    teacher: str = ""
    kind: int = Field(0, description="0 = trực tiếp, 1 = giao bài")
    bossCount: int = 3
    questionGoal: int = 9
    days: int = Field(3, description="Giao bài: hạn nộp sau bao nhiêu ngày")
    attemptLimit: int = Field(1, description="Giao bài: số lần làm, 0 = không giới hạn")


class Register(BaseModel):
    username: str = Field(examples=["minhanh"], description="3–24 ký tự: chữ, số, dấu chấm, gạch dưới (tự bỏ dấu, viết thường)")
    password: str = Field(examples=["matkhau123"], description="6–72 ký tự")
    displayName: str = Field("", examples=["Minh Anh"], description="Tên hiện trong game (để trống = tên đăng nhập)")
    deviceKey: str = Field("", description="Khoá chủ phòng hiện tại của máy, để giữ các phòng đã tạo khi chưa có tài khoản")
    stars: int = Field(0, description="Sao đang có trên máy (chuyển vào tài khoản mới)")
    character: str = Field("", description="Nhân vật đang dùng trên máy")


class Login(BaseModel):
    username: str = Field(examples=["minhanh"])
    password: str = Field(examples=["matkhau123"])


class ProfileUpdate(BaseModel):
    displayName: str | None = None
    stars: int | None = None
    character: str | None = None


class PasswordChange(BaseModel):
    old: str
    new: str


class Length(BaseModel):
    bossCount: int
    questionGoal: int


class Kick(BaseModel):
    playerId: str


class Days(BaseModel):
    days: int = 3


class Questions(BaseModel):
    set: dict[str, Any]


class Join(BaseModel):
    code: str = Field(examples=["123456"])
    name: str = Field("", examples=["Minh"])
    token: str = Field("", description="Khoá cũ của máy này (nếu có) để vào lại với kết quả cũ")


class Progress(BaseModel):
    score: int = 0
    answered: int = 0
    correct: int = 0
    bossesDefeated: int = 0


class Finish(Progress):
    victory: bool = False
    mistakes: list[str] = Field(default_factory=list, description="Đề bài các câu trả lời sai")
    asked: list[str] = Field(default_factory=list, description="Đề bài các câu đã gặp")


class PlayPing(BaseModel):
    deviceId: str = Field(description="Mã ngẫu nhiên của máy (game tự tạo, không phải khoá chủ phòng)")
    name: str = ""
    mode: str = Field("menu", description="menu = ở sảnh, battle = đang đánh trận, room = trong phòng học")
    platform: str = Field("", examples=["Android"])


class PlayResult(BaseModel):
    deviceId: str
    name: str = ""
    platform: str = ""
    setTitle: str = Field("", description="Tên bộ câu hỏi đang chơi")
    victory: bool = False
    score: int = 0
    answered: int = 0
    correct: int = 0
    bossesDefeated: int = 0
    bossCount: int = 3
    stars: int = 0
    seconds: int = 0
    maxCombo: int = 0


# ---------------------------------------------------------------- tiện ích
def teacher_key(x_teacher_key: str = Header("", description="Khoá chủ phòng: khoá máy, hoặc ownerKey của tài khoản đang đăng nhập")) -> str:
    key = x_teacher_key.strip()
    if not 16 <= len(key) <= 64:
        raise R.RoomError(401, "NoKey", "Thiếu khoá chủ phòng.")
    return key


def player_token(x_player_token: str = Header("", description="Khoá nhận được khi vào phòng")) -> str:
    return x_player_token.strip()


def run(fn):
    """Mở phiên database, tự đóng phòng hết hạn, chạy fn(db, now), lưu lại."""
    with _lock, SessionLocal() as db:
        now = R.now_ms()
        R.close_expired(db, now)
        result = fn(db, now)
        db.commit()
        return result


# ---------------------------------------------------------------- chung
@app.get("/", include_in_schema=False)
def home():
    return RedirectResponse("/docs")


@app.get("/health", tags=["Chung"], summary="Kiểm tra máy chủ còn sống")
def health():
    def q(db, now):
        return {
            "ok": True, "version": VERSION, "nowMs": now,
            "database": "sqlite" if DATABASE_URL.startswith("sqlite") else "postgres",
            "rooms": db.scalar(select(func.count(Room.id))) or 0,
            "players": db.scalar(select(func.count(Player.id))) or 0,
            "publicUrl": tunnel.public_url(),
            "tunnel": tunnel.status(),
            "adafruitIO": aio.status(),
        }
    return run(q)


@app.get("/j/{code}", response_class=HTMLResponse, include_in_schema=False)
def join_page(code: str, request: Request):
    base = str(request.base_url).rstrip("/")
    def q(db, now):
        r = db.scalar(select(Room).where(Room.code == code)) if code.isdigit() and len(code) == 6 else None
        return pages.join_page(code, r, base, HAS_WEB)
    return run(q)


# ---------------------------------------------------------------- nhập đề từ file Word / Excel
# Game (máy giáo viên) xin một mã nhập → mở trang /nhap/<mã> trên trình duyệt → giáo viên chọn file → máy chủ tách câu
# → game hỏi lại /api/import/<mã> mỗi 2 giây, có kết quả thì mở màn soạn câu hỏi để thầy cô xem lại trước khi tạo phòng.
_imports: dict[str, dict] = {}
_IMPORT_TTL_MS = 60 * 60 * 1000


def _import_slot(token: str) -> dict:
    now = R.now_ms()
    for k in [k for k, v in _imports.items() if now - v["created"] > _IMPORT_TTL_MS]:
        _imports.pop(k, None)
    slot = _imports.get(token)
    if slot is None:
        raise HTTPException(404, "Mã nhập file đã hết hạn. Bấm lại nút Tải file lên trong game.")
    return slot


@app.post("/api/import/start", tags=["Nhập đề"], summary="Xin mã để tải file đề (Word/Excel) lên từ trình duyệt")
def import_start(key: str = Depends(teacher_key)):
    if len(_imports) > 500:
        _imports.pop(next(iter(_imports)))
    token = secrets.token_urlsafe(9)
    _imports[token] = {"created": R.now_ms(), "teacher": key, "status": "waiting", "result": None, "error": "", "filename": ""}
    return {"token": token, "page": f"/nhap/{token}", "sample": "/nhap/mau.docx"}


@app.get("/api/import/{token}", tags=["Nhập đề"], summary="Game hỏi kết quả đọc file")
def import_state(token: str):
    slot = _import_slot(token)
    out = {"status": slot["status"], "filename": slot["filename"], "error": slot["error"]}
    if slot["result"]:
        out.update(slot["result"])
    return out


async def _read_upload(request: Request, name: str) -> dict:
    data = await request.body()
    try:
        return await run_in_threadpool(importer.read_file, data, name)
    except importer.ImportError_ as e:
        raise HTTPException(422, str(e))
    except Exception:
        raise HTTPException(422, "Không đọc được file này. Thử lưu lại bằng Word (.docx) rồi tải lên.")


@app.post("/api/import/{token}/file", tags=["Nhập đề"], summary="Trang web gửi file (thân yêu cầu = nội dung file)")
async def import_file(token: str, request: Request, name: str = ""):
    slot = _import_slot(token)
    try:
        result = await _read_upload(request, name)
    except HTTPException as e:
        slot.update(status="error", error=e.detail, filename=name)
        raise
    slot.update(status="done" if result["count"] else "error", result=result, filename=name,
                error="" if result["count"] else "Không lấy được câu hỏi nào từ file.")
    aio.event(f"[Nhập đề] File {name}: {result['count']} câu")
    return result


@app.post("/api/import/parse", tags=["Nhập đề"], summary="Đọc file đề ngay (thân yêu cầu = nội dung file)")
async def import_parse(request: Request, name: str = "", key: str = Depends(teacher_key)):
    return await _read_upload(request, name)


@app.get("/nhap/mau.docx", include_in_schema=False)
def import_sample():
    return Response(importer.sample_docx(), media_type="application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    headers={"Content-Disposition": 'attachment; filename="de_mau_rune_math_mage.docx"'})


@app.get("/nhap/mau.xlsx", include_in_schema=False)
def import_sample_xlsx():
    return Response(importer.sample_xlsx(), media_type="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    headers={"Content-Disposition": 'attachment; filename="de_mau_rune_math_mage.xlsx"'})


@app.get("/nhap/mau_phan_bac.xlsx", include_in_schema=False)
def import_sample_tiered_xlsx():
    return Response(importer.sample_tiered_xlsx(), media_type="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    headers={"Content-Disposition": 'attachment; filename="de_mau_phan_bac.xlsx"'})


@app.get("/nhap/{token}", response_class=HTMLResponse, include_in_schema=False)
def import_page(token: str):
    ok = token in _imports and R.now_ms() - _imports[token]["created"] <= _IMPORT_TTL_MS
    return pages.import_page(token, ok)


# ---------------------------------------------------------------- chơi thường (không vào phòng)
@app.post("/api/play/ping", tags=["Chơi thường"], summary="Game đang mở: báo mỗi ~30 giây (đếm người online)")
def play_ping(body: PlayPing):
    return play.ping(body.deviceId, body.name, body.mode, body.platform)


@app.post("/api/play/result", tags=["Chơi thường"], summary="Kết quả một trận thường (ghi nhật ký + điểm lên Adafruit IO)")
def play_result(body: PlayResult):
    return play.result(body.deviceId, body.model_dump())


@app.get("/api/play/stats", tags=["Chơi thường"], summary="Số người đang mở game và số trận thường từ lúc máy chủ bật")
def play_stats():
    return {"online": play.online_count(), **play.totals()}


# ---------------------------------------------------------------- tài khoản
def account_token(x_account_token: str = Header("", description="Mã nhận được khi đăng ký / đăng nhập")) -> str:
    return x_account_token.strip()


@app.post("/api/account/register", tags=["Tài khoản"], summary="Tạo tài khoản mới (trả về token đăng nhập luôn)")
def register(body: Register):
    def q(db, now):
        acc, token = A.register(db, body.model_dump(), now)
        aio.event(f"[Tài khoản] {acc.display_name} vừa tạo tài khoản")
        return A.account_json(acc, token)
    return run(q)


@app.post("/api/account/login", tags=["Tài khoản"], summary="Đăng nhập")
def login(body: Login):
    def q(db, now):
        acc, token = A.login(db, body.username, body.password, now)
        aio.event(f"[Tài khoản] {acc.display_name} đăng nhập")
        return A.account_json(acc, token)
    return run(q)


@app.get("/api/account/me", tags=["Tài khoản"], summary="Thông tin tài khoản đang đăng nhập")
def me(token: str = Depends(account_token)):
    return run(lambda db, now: A.account_json(A.by_token(db, token, now)[0]))


@app.put("/api/account/me", tags=["Tài khoản"], summary="Lưu hồ sơ: tên hiển thị, số sao, nhân vật đang dùng")
def update_me(body: ProfileUpdate, token: str = Depends(account_token)):
    def q(db, now):
        acc, _ = A.by_token(db, token, now)
        A.update_profile(acc, body.model_dump())
        return A.account_json(acc)
    return run(q)


@app.post("/api/account/password", tags=["Tài khoản"], summary="Đổi mật khẩu (các máy khác bị đăng xuất)")
def change_password(body: PasswordChange, token: str = Depends(account_token)):
    def q(db, now):
        acc, cur = A.by_token(db, token, now)
        A.change_password(acc, body.old, body.new)
        for s in list(acc.sessions):
            if s.token != cur.token:
                db.delete(s)
        return {"ok": True}
    return run(q)


@app.post("/api/account/logout", tags=["Tài khoản"], summary="Đăng xuất máy này")
def logout(token: str = Depends(account_token)):
    def q(db, now):
        try:
            _, s = A.by_token(db, token, now)
            db.delete(s)
        except R.RoomError:
            pass                         # đã hết phiên thì coi như đã đăng xuất
        return {"ok": True}
    return run(q)


# ---------------------------------------------------------------- chủ phòng
@app.post("/api/rooms", tags=["Chủ phòng"], summary="Tạo phòng mới")
def create_room(body: CreateRoom, key: str = Depends(teacher_key)):
    def q(db, now):
        r = R.create_room(db, key, body.model_dump(), now)
        db.flush()
        db.refresh(r)
        kind = "giao bài" if r.kind == R.ASSIGNMENT else "trực tiếp"
        aio.event(f"[Phòng {_spaced(r.code)}] {r.teacher or 'Chủ phòng'} mở phòng {kind} \"{r.title}\" ({r.question_count} câu)")
        return R.room_json(r, now)
    return run(q)


@app.get("/api/rooms", tags=["Chủ phòng"], summary="Các phòng của tôi (mới nhất trước)")
def my_rooms(full: bool = False, key: str = Depends(teacher_key)):
    """`full=true` gửi kèm bộ câu hỏi; hỏi lại định kỳ thì để false cho nhẹ."""
    def q(db, now):
        rs = db.scalars(select(Room).where(Room.owner_key == key).order_by(Room.created_ms.desc())).all()
        return {"nowMs": now, "rooms": [R.room_json(r, now, with_set=full) for r in rs]}
    return run(q)


@app.get("/api/rooms/{room_id}", tags=["Chủ phòng"], summary="Xem một phòng (bảng điểm trực tiếp)")
def get_room(room_id: str, full: bool = False, key: str = Depends(teacher_key)):
    def q(db, now):
        r = R.owned(db, key, room_id)
        if r.state != R.CLOSED:
            r.last_active_ms = now     # cô đang mở màn quản lý = phòng còn hoạt động
        return _with_announce(R.room_json(r, now, with_set=full))
    return run(q)


def _teacher_action(room_id: str, key: str, act, note: str = ""):
    def q(db, now):
        r = R.owned(db, key, room_id)
        act(db, r, now)
        db.flush()
        db.refresh(r)
        if note:
            aio.event(f"[Phòng {_spaced(r.code)}] {note}")
        return _with_announce(R.room_json(r, now, with_set=False))
    return run(q)


@app.post("/api/rooms/{room_id}/length", tags=["Chủ phòng"], summary="Đổi độ dài trận (số boss)")
def set_length(room_id: str, body: Length, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.set_length(r, body.model_dump()))


@app.post("/api/rooms/{room_id}/kick", tags=["Chủ phòng"], summary="Mời một học sinh ra khỏi phòng")
def kick(room_id: str, body: Kick, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.kick(db, r, body.playerId))


@app.post("/api/rooms/{room_id}/start", tags=["Chủ phòng"], summary="Bắt đầu trận (trực tiếp)")
def start(room_id: str, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.start(r, now), "cô bấm Bắt đầu")


@app.post("/api/rooms/{room_id}/end", tags=["Chủ phòng"], summary="Kết thúc trận, chốt điểm")
def end(room_id: str, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.end(r, now), "kết thúc trận")


@app.post("/api/rooms/{room_id}/new-round", tags=["Chủ phòng"], summary="Chơi ván mới")
def new_round(room_id: str, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.new_round(r, now), "chơi ván mới")


@app.post("/api/rooms/{room_id}/close", tags=["Chủ phòng"], summary="Đóng phòng")
def close(room_id: str, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.close_room(r, now), "đã đóng")


@app.post("/api/rooms/{room_id}/reopen", tags=["Chủ phòng"], summary="Mở lại phòng đã đóng")
def reopen(room_id: str, body: Days, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.reopen(db, key, r, body.days, now))


@app.post("/api/rooms/{room_id}/extend", tags=["Chủ phòng"], summary="Gia hạn bài giao")
def extend(room_id: str, body: Days, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.extend(r, body.days, now))


@app.put("/api/rooms/{room_id}/questions", tags=["Chủ phòng"], summary="Sửa câu hỏi (khi chưa ai làm)")
def update_questions(room_id: str, body: Questions, key: str = Depends(teacher_key)):
    return _teacher_action(room_id, key, lambda db, r, now: R.update_questions(r, body.set))


@app.delete("/api/rooms/{room_id}", tags=["Chủ phòng"], summary="Xoá phòng và kết quả")
def delete_room(room_id: str, key: str = Depends(teacher_key)):
    def q(db, now):
        db.delete(R.owned(db, key, room_id))
        return {"ok": True}
    return run(q)


# ---------------------------------------------------------------- học sinh
@app.post("/api/join", tags=["Người chơi"], summary="Vào phòng bằng mã 6 số")
def join(body: Join):
    def q(db, now):
        r, me = R.join(db, body.code, body.name, body.token.strip(), now)
        db.flush()
        db.refresh(r)
        aio.event(f"[Phòng {_spaced(r.code)}] {me.name} vào phòng ({len([p for p in r.players if p.status != R.P_LEFT])} em)")
        return {"roomId": r.id, "playerId": me.id, "token": me.token, "room": _with_announce(R.room_json(r, now, me))}
    return run(q)


def _student(room_id: str, token: str, act=None, full: bool = False):
    def q(db, now):
        r, me = R.player_of(db, room_id, token)
        if act is not None:
            act(db, r, me, now)
            db.flush()
            db.refresh(r)
            if me not in r.players:          # vừa rời phòng
                return {"ok": True}
        else:
            me.last_seen_ms = now
        return _with_announce(R.room_json(r, now, me, with_set=full))
    return run(q)


@app.get("/api/play/{room_id}", tags=["Người chơi"], summary="Xem phòng đang ở trong (hỏi lại mỗi 1–2 giây)")
def play_state(room_id: str, full: bool = False, token: str = Depends(player_token)):
    return _student(room_id, token, full=full)


@app.post("/api/play/{room_id}/attempt", tags=["Người chơi"], summary="Giao bài: bắt đầu một lượt làm")
def attempt(room_id: str, token: str = Depends(player_token)):
    return _student(room_id, token, lambda db, r, me, now: R.begin_attempt(r, me, now))


@app.post("/api/play/{room_id}/progress", tags=["Người chơi"], summary="Gửi tiến độ đang làm")
def progress(room_id: str, body: Progress, token: str = Depends(player_token)):
    return _student(room_id, token, lambda db, r, me, now: R.progress(r, me, body.model_dump(), now))


@app.post("/api/play/{room_id}/finish", tags=["Người chơi"], summary="Gửi kết quả khi đánh xong")
def finish(room_id: str, body: Finish, token: str = Depends(player_token)):
    def act(db, r, me, now):
        R.finish(r, me, body.model_dump(), now)
        play.room_submit(me.name, r.code, body.score, body.victory)
        aio.score(body.score, f"[Phòng {_spaced(r.code)}] {me.name} nộp bài: {body.score} điểm, "
                              f"đúng {body.correct}/{body.answered}, hạ {body.bossesDefeated} boss"
                              + (" — CHIẾN THẮNG" if body.victory else ""))
    return _student(room_id, token, act)


@app.post("/api/play/{room_id}/quit", tags=["Người chơi"], summary="Bỏ trận giữa chừng (vẫn ở trong phòng)")
def quit_match(room_id: str, token: str = Depends(player_token)):
    return _student(room_id, token, lambda db, r, me, now: R.quit_match(r, me, now))


@app.post("/api/play/{room_id}/leave", tags=["Người chơi"], summary="Rời phòng")
def leave(room_id: str, token: str = Depends(player_token)):
    return _student(room_id, token, lambda db, r, me, now: R.leave(db, r, me, now))


# ---------------------------------------------------------------- trang quản trị (demo khi chấm)
_basic = HTTPBasic(auto_error=False)


def admin_auth(cred: HTTPBasicCredentials | None = Depends(_basic)):
    want = os.environ.get("ADMIN_PASSWORD", "")
    if not want:
        raise HTTPException(404)          # chưa đặt mật khẩu → tắt trang quản trị
    ok = cred is not None and secrets.compare_digest(cred.username, "admin") \
        and secrets.compare_digest(cred.password.encode(), want.encode())
    if not ok:
        raise HTTPException(401, headers={"WWW-Authenticate": 'Basic realm="admin"'})


@app.get("/admin", response_class=HTMLResponse, include_in_schema=False, dependencies=[Depends(admin_auth)])
def admin():
    def q(db, now):
        rs = db.scalars(select(Room).order_by(Room.created_ms.desc()).limit(200)).all()
        return pages.admin_page(rs, now, "SQLite" if DATABASE_URL.startswith("sqlite") else "PostgreSQL", aio.status(), tunnel.public_url(), tunnel.status().get("reachable"),
                                play.online_list(), play.recent(), play.totals())
    return run(q)


# ---------------------------------------------------------------- quản trị tài khoản (/admin/accounts)
import csv          # noqa: E402
import hmac as _hmac  # noqa: E402
import io           # noqa: E402
import sqlite3      # noqa: E402
import tempfile     # noqa: E402
from collections import deque  # noqa: E402

_admin_log: deque = deque(maxlen=40)    # (ms, việc đã làm) — hiện ở trang tài khoản
_flash: dict[str, tuple[int, str, bool]] = {}


def _csrf() -> str:
    """Mã chống giả mạo form, suy ra từ mật khẩu quản trị (đổi mật khẩu là đổi mã)."""
    return _hmac.new(os.environ.get("ADMIN_PASSWORD", "").encode(), b"rune-admin-form", "sha256").hexdigest()[:32]


async def _form(request: Request) -> dict[str, str]:
    raw = (await request.body()).decode("utf-8", "replace")
    data = {k: v[0] for k, v in parse_qs(raw, keep_blank_values=True).items()}
    if not _hmac.compare_digest(data.get("csrf", ""), _csrf()):
        raise HTTPException(403, "Form đã cũ, tải lại trang rồi thử lại.")
    return data


def _note(text: str) -> None:
    _admin_log.appendleft((R.now_ms(), text))
    aio.event(f"[Quản trị] {text}")


def _back(url: str, msg: str, ok: bool = True) -> RedirectResponse:
    now = R.now_ms()
    for k in [k for k, v in _flash.items() if now - v[0] > 600_000]:
        _flash.pop(k, None)
    fid = secrets.token_urlsafe(6)
    _flash[fid] = (now, msg, ok)
    return RedirectResponse(f"{url}{'&' if '?' in url else '?'}f={fid}", status_code=303)


def _take_flash(fid: str) -> tuple[str, bool] | None:
    v = _flash.pop(fid, None) if fid else None
    return (v[1], v[2]) if v else None


def _rooms_by_owner(db) -> dict[str, int]:
    return dict(db.execute(select(Room.owner_key, func.count(Room.id)).group_by(Room.owner_key)).all())


@app.get("/admin/accounts", response_class=HTMLResponse, include_in_schema=False, dependencies=[Depends(admin_auth)])
def admin_accounts(q: str = "", sort: str = "new", f: str = ""):
    def run_q(db, now):
        accs = A.admin_list(db, q, sort)
        everyone = A.admin_list(db) if q else accs
        return pages.accounts_page(accs, everyone, now, q, sort, _rooms_by_owner(db), list(_admin_log),
                                   _csrf(), _take_flash(f), "sqlite" if DATABASE_URL.startswith("sqlite") else "postgres")
    return run(run_q)


def _detail(acc_id: str, flash=None, new_password: str = ""):
    def run_q(db, now):
        acc = A.admin_get(db, acc_id)
        rooms = db.scalars(select(Room).where(Room.owner_key == acc.owner_key).order_by(Room.created_ms.desc())).all()
        log_lines = [x for x in _admin_log if acc.username in x[1]]
        return pages.account_detail_page(acc, rooms, A.live_sessions(acc, now), now, _csrf(), flash, new_password, log_lines)
    return run(run_q)


@app.get("/admin/accounts/{acc_id}", response_class=HTMLResponse, include_in_schema=False, dependencies=[Depends(admin_auth)])
def admin_account(acc_id: str, f: str = ""):
    return _detail(acc_id, _take_flash(f))


@app.post("/admin/accounts/create", response_class=HTMLResponse, include_in_schema=False, dependencies=[Depends(admin_auth)])
async def admin_account_create(request: Request):
    d = await _form(request)
    pw = d.get("password", "").strip() or A.random_password()
    try:
        acc_id, uname = run(lambda db, now: (lambda a: (a.id, a.username))(
            A.admin_create(db, d.get("username", ""), pw, d.get("displayName", ""), now)))
    except R.RoomError as e:
        return _back("/admin/accounts", e.message, ok=False)
    _note(f"Tạo tài khoản {uname}")
    # Mật khẩu chỉ hiện một lần ngay trên trang này (không đưa vào địa chỉ trang, không lưu lại)
    return _detail(acc_id, (f"Đã tạo tài khoản {uname}.", True), pw)


@app.post("/admin/accounts/{acc_id}/update", include_in_schema=False, dependencies=[Depends(admin_auth)])
async def admin_account_update(acc_id: str, request: Request):
    d = await _form(request)
    url = f"/admin/accounts/{quote(acc_id)}"
    def q(db, now):
        acc = A.admin_get(db, acc_id)
        before = (acc.display_name, acc.stars, acc.character)
        A.admin_update(acc, d.get("displayName"), d.get("stars"), d.get("character"))
        changes = []
        if before[0] != acc.display_name:
            changes.append(f"tên \"{before[0]}\" → \"{acc.display_name}\"")
        if before[1] != acc.stars:
            changes.append(f"sao {before[1]} → {acc.stars}")
        if before[2] != acc.character:
            changes.append(f"nhân vật {A.character_name(before[2])} → {A.character_name(acc.character)}")
        return acc.username, changes
    try:
        uname, changes = run(q)
    except R.RoomError as e:
        return _back(url, e.message, ok=False)
    if not changes:
        return _back(url, "Không có gì thay đổi.")
    _note(f"Sửa {uname}: " + ", ".join(changes))
    return _back(url, "Đã lưu: " + ", ".join(changes) + ". Máy đang đăng nhập sẽ nhận trong lần mở game tới.")


@app.post("/admin/accounts/{acc_id}/password", response_class=HTMLResponse, include_in_schema=False, dependencies=[Depends(admin_auth)])
async def admin_account_password(acc_id: str, request: Request):
    d = await _form(request)
    pw = d.get("password", "").strip() or A.random_password()
    try:
        uname, n = run(lambda db, now: (lambda a: (a.username, A.admin_set_password(db, a, pw)))(A.admin_get(db, acc_id)))
    except R.RoomError as e:
        return _back(f"/admin/accounts/{quote(acc_id)}", e.message, ok=False)
    _note(f"Đặt lại mật khẩu {uname} (đăng xuất {n} máy)")
    return _detail(acc_id, (f"Đã đặt mật khẩu mới cho {uname} và đăng xuất {n} máy.", True), pw)


@app.post("/admin/accounts/{acc_id}/logout", include_in_schema=False, dependencies=[Depends(admin_auth)])
async def admin_account_logout(acc_id: str, request: Request):
    d = await _form(request)
    prefix = "".join(ch for ch in d.get("session", "") if ch in "0123456789abcdef")[:8]
    url = f"/admin/accounts/{quote(acc_id)}"
    try:
        uname, n = run(lambda db, now: (lambda a: (a.username, A.admin_logout(db, a, prefix)))(A.admin_get(db, acc_id)))
    except R.RoomError as e:
        return _back(url, e.message, ok=False)
    what = f"máy {prefix}" if prefix else "mọi máy"
    _note(f"Đăng xuất {uname} khỏi {what}")
    return _back(url, f"Đã đăng xuất {n} máy. Game trên máy đó sẽ báo phiên đăng nhập đã hết.")


@app.post("/admin/accounts/{acc_id}/delete", include_in_schema=False, dependencies=[Depends(admin_auth)])
async def admin_account_delete(acc_id: str, request: Request):
    d = await _form(request)
    def q(db, now):
        acc = A.admin_get(db, acc_id)
        if A.clean_username(d.get("confirm", "")) != acc.username:
            raise R.RoomError(422, "Confirm", f"Gõ đúng tên đăng nhập \"{acc.username}\" để xác nhận xoá.")
        uname = acc.username
        A.admin_delete(db, acc)
        return uname
    try:
        uname = run(q)
    except R.RoomError as e:
        return _back(f"/admin/accounts/{quote(acc_id)}", e.message, ok=False)
    _note(f"Xoá tài khoản {uname}")
    return _back("/admin/accounts", f"Đã xoá tài khoản {uname}. Các phòng tài khoản này đã tạo vẫn còn.")


@app.get("/admin/export/accounts.csv", include_in_schema=False, dependencies=[Depends(admin_auth)])
def admin_export_accounts():
    """Danh sách tài khoản cho Excel (UTF-8 có BOM để Excel đọc đúng tiếng Việt). Không có mật khẩu / khoá."""
    def q(db, now):
        rooms = _rooms_by_owner(db)
        out = io.StringIO()
        w = csv.writer(out)
        w.writerow(["STT", "Tên đăng nhập", "Tên hiển thị", "Sao", "Nhân vật", "Phòng đã tạo",
                    "Máy đang đăng nhập", "Ngày tạo", "Đăng nhập gần nhất"])
        for i, a in enumerate(A.admin_list(db, "", "name"), 1):
            w.writerow([i, a.username, a.display_name, a.stars, A.character_name(a.character), rooms.get(a.owner_key, 0),
                        len(A.live_sessions(a, now)), pages.when(a.created_ms), pages.when(a.last_login_ms)])
        return out.getvalue()
    stamp = pages.stamp(R.now_ms())
    _note("Xuất danh sách tài khoản (CSV)")
    return Response(("\ufeff" + run(q)).encode("utf-8"), media_type="text/csv; charset=utf-8",
                    headers={"Content-Disposition": f'attachment; filename="tai_khoan_{stamp}.csv"'})


def _export_sql() -> Response:
    """PostgreSQL: xuất file .sql (CREATE TABLE + INSERT, cha trước con sau). Mở bằng DBeaver / psql để khôi phục."""
    from sqlalchemy.schema import CreateIndex, CreateTable
    from .db import Base, engine
    from datetime import datetime as _dt
    dialect = engine.dialect
    out = [f"-- Sao lưu Rune Quiz Arena · {pages.when(R.now_ms())} · PostgreSQL",
           "-- Khôi phục: tạo database trống rồi chạy file này (DBeaver: chuột phải database → SQL Editor → mở file → Execute script).",
           "BEGIN;"]
    with _lock, engine.connect() as conn:
        for table in Base.metadata.sorted_tables:
            out.append(f"\n-- Bảng {table.name}")
            out.append(str(CreateTable(table).compile(dialect=dialect)).strip() + ";")
            for idx in table.indexes:
                out.append(str(CreateIndex(idx).compile(dialect=dialect)).strip() + ";")
            for row in conn.execute(select(table)):
                vals = []
                for v in row:
                    if v is None:
                        vals.append("NULL")
                    elif isinstance(v, bool):
                        vals.append("TRUE" if v else "FALSE")
                    elif isinstance(v, (int, float)):
                        vals.append(repr(v))
                    else:
                        vals.append("'" + str(v).replace("'", "''") + "'")
                cols = ", ".join(f'"{c.name}"' for c in table.columns)
                out.append(f'INSERT INTO "{table.name}" ({cols}) VALUES ({", ".join(vals)});')
    out.append("COMMIT;")
    _note("Tải bản sao lưu database (.sql)")
    return Response("\n".join(out).encode("utf-8"), media_type="application/sql; charset=utf-8",
                    headers={"Content-Disposition": f'attachment; filename="rune_math_mage_{pages.stamp(R.now_ms())}.sql"'})


@app.get("/admin/export/database", include_in_schema=False, dependencies=[Depends(admin_auth)])
def admin_export_database():
    """Bản sao lưu toàn bộ database SQLite (chụp an toàn khi máy chủ đang chạy)."""
    if not DATABASE_URL.startswith("sqlite"):
        return _export_sql()
    path = DATABASE_URL.replace("sqlite:///", "", 1)
    with _lock, tempfile.NamedTemporaryFile(suffix=".db") as tmp:
        src, dst = sqlite3.connect(path), sqlite3.connect(tmp.name)
        try:
            src.backup(dst)
        finally:
            dst.close(); src.close()
        data = open(tmp.name, "rb").read()
    _note("Tải bản sao lưu database")
    return Response(data, media_type="application/octet-stream",
                    headers={"Content-Disposition": f'attachment; filename="rune_math_mage_{pages.stamp(R.now_ms())}.db"'})
