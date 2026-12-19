"""Luật của phòng học (giống bản giả lập MockRoomService trong game, nhưng chạy trên máy chủ).

Mọi giờ giấc lấy theo đồng hồ máy chủ (mili giây UTC), nên học sinh chỉnh giờ điện thoại không gian lận được.
Trạng thái dùng số nguyên trùng với enum bên Unity (RoomKind, RoomState, PlayerStatus).
"""
import json
import secrets
import time

from sqlalchemy import select
from sqlalchemy.orm import Session

from .db import Player, Room

# Trùng với Unity
LIVE, ASSIGNMENT = 0, 1
WAITING, PLAYING, FINISHED, CLOSED = 0, 1, 2, 3
P_WAITING, P_PLAYING, P_DONE, P_LEFT = 0, 1, 2, 3

MAX_PLAYERS = 30
MAX_OPEN_ROOMS = 10
LIVE_IDLE_MS = 2 * 3600 * 1000      # phòng trực tiếp không hoạt động 2 giờ → tự đóng
MAX_DAYS = 30
MAX_QUESTIONS = 60
DAY_MS = 24 * 3600 * 1000


class RoomError(Exception):
    """Lỗi có mã (khớp JoinError bên game) và câu báo cho người dùng."""

    def __init__(self, status: int, code: str, message: str = ""):
        super().__init__(message or code)
        self.status, self.code, self.message = status, code, message or code


def now_ms() -> int:
    return int(time.time() * 1000)


def clean(text, limit: int, fallback: str = "") -> str:
    text = " ".join(str(text or "").split())   # bỏ xuống dòng / khoảng trắng thừa
    return (text[:limit].strip()) or fallback


# ---------------------------------------------------------------- chuyển sang JSON cho game
def player_json(p: Player) -> dict:
    return {
        "id": p.id, "name": p.name, "status": p.status, "score": p.score,
        "bossesDefeated": p.bosses_defeated, "answered": p.answered, "correct": p.correct,
        "victory": bool(p.victory), "seconds": round(p.seconds, 2), "attempts": p.attempts,
        "mistakes": json.loads(p.mistakes_json or "[]"),
    }


def room_json(r: Room, now: int, me: Player | None = None, with_set: bool = True) -> dict:
    """Dạng giống hệt RoomInfo của Unity (JsonUtility đọc thẳng được). Giờ gửi dạng mili giây kèm giờ máy chủ."""
    if r.state == PLAYING:
        start = r.started_ms
        if r.kind == ASSIGNMENT:
            start = me.attempt_started_ms if me is not None and me.status == P_PLAYING else now
        elapsed = max(0.0, (now - start) / 1000.0) if start else 0.0
    else:
        elapsed = 0.0
    d = {
        "id": r.id, "code": r.code, "title": r.title, "teacher": r.teacher,
        "kind": r.kind, "bossCount": r.boss_count, "questionGoal": r.question_goal,
        "state": r.state, "round": r.round, "elapsed": round(elapsed, 2),
        "players": [player_json(p) for p in r.players],
        "attemptLimit": r.attempt_limit,
        "qAsked": json.loads(r.q_asked_json or "[]"), "qWrong": json.loads(r.q_wrong_json or "[]"),
        "createdMs": r.created_ms, "closesAtMs": r.closes_at_ms, "closedMs": r.closed_ms,
        "lastActiveMs": r.last_active_ms, "nowMs": now,
    }
    if with_set:
        d["set"] = json.loads(r.set_json)
    return d


# ---------------------------------------------------------------- tiện ích
def _new_code(db: Session) -> str:
    for _ in range(200):
        c = str(secrets.randbelow(900000) + 100000)
        if c in ("123456", "234567", "000000", "999999"):   # mã thử của bản giả lập
            continue
        if db.scalar(select(Room.id).where(Room.code == c)) is None:
            return c
    raise RoomError(503, "Busy", "Hết mã phòng, thử lại sau.")


def _check_set(qset) -> tuple[str, int]:
    if not isinstance(qset, dict) or not isinstance(qset.get("questions"), list):
        raise RoomError(422, "BadSet", "Bộ câu hỏi không hợp lệ.")
    n = len(qset["questions"])
    if n == 0 or n > MAX_QUESTIONS:
        raise RoomError(422, "BadSet", f"Bộ câu hỏi phải có từ 1 đến {MAX_QUESTIONS} câu.")
    for q in qset["questions"]:
        if not isinstance(q, dict) or not isinstance(q.get("prompt"), str):
            raise RoomError(422, "BadSet", "Có câu hỏi thiếu đề bài.")
    text = json.dumps(qset, ensure_ascii=False)
    if len(text) > 300_000:
        raise RoomError(413, "TooLarge", "Bộ câu hỏi quá lớn.")
    return text, n


def _clamp_length(boss_count, question_goal) -> tuple[int, int]:
    b = max(1, min(7, int(boss_count or 3)))
    g = max(b, min(60, int(question_goal or b * 3)))
    return b, g


def open_count(db: Session, owner: str) -> int:
    return len(db.scalars(select(Room.id).where(Room.owner_key == owner, Room.state != CLOSED)).all())


def _reset(p: Player, status: int) -> None:
    p.status = status
    p.score = p.bosses_defeated = p.answered = p.correct = 0
    p.victory = False
    p.seconds = 0.0
    p.mistakes_json = "[]"


def _finish_playing(r: Room, now: int) -> None:
    for p in r.players:
        if p.status == P_PLAYING:
            p.status = P_DONE
            start = r.started_ms if r.kind == LIVE else p.attempt_started_ms
            p.seconds = max(0.0, (now - start) / 1000.0) if start else 0.0


def _check_all_done(r: Room, now: int) -> None:
    if r.kind != LIVE or r.state != PLAYING:
        return
    if any(p.status == P_PLAYING for p in r.players):
        return
    r.state = FINISHED
    r.last_active_ms = now


def _active(r: Room) -> int:
    return sum(1 for p in r.players if p.status != P_LEFT)


def close_room(r: Room, now: int) -> None:
    if r.state == CLOSED:
        return
    _finish_playing(r, now)
    r.state = CLOSED
    r.closed_ms = now


def close_expired(db: Session, now: int) -> int:
    """Bài giao quá hạn nộp, phòng trực tiếp 2 giờ không hoạt động → tự đóng."""
    n = 0
    for r in db.scalars(select(Room).where(Room.state != CLOSED)).all():
        expired = (r.state != PLAYING and now - r.last_active_ms > LIVE_IDLE_MS) if r.kind == LIVE \
            else (r.closes_at_ms > 0 and now >= r.closes_at_ms)
        if expired:
            close_room(r, now)
            n += 1
    return n


def _record(r: Room, asked: list, wrong: list) -> None:
    """Thống kê từng câu: tìm vị trí câu trong bộ đề theo đề bài."""
    prompts = [q.get("prompt") for q in json.loads(r.set_json)["questions"]]
    index = {}
    for i, pr in enumerate(prompts):
        index.setdefault(pr, i)
    qa = json.loads(r.q_asked_json or "[]")
    qw = json.loads(r.q_wrong_json or "[]")
    if len(qa) != len(prompts):
        qa = [0] * len(prompts)
    if len(qw) != len(prompts):
        qw = [0] * len(prompts)
    for pr in asked or []:
        if pr in index:
            qa[index[pr]] += 1
    for pr in wrong or []:
        if pr in index:
            qw[index[pr]] += 1
    r.q_asked_json, r.q_wrong_json = json.dumps(qa), json.dumps(qw)


# ---------------------------------------------------------------- giáo viên
def create_room(db: Session, owner: str, body: dict, now: int) -> Room:
    if open_count(db, owner) >= MAX_OPEN_ROOMS:
        raise RoomError(409, "TooManyRooms",
                        f"Thầy cô đang mở {MAX_OPEN_ROOMS} phòng. Đóng bớt một phòng rồi tạo phòng mới nhé.")
    qset = body.get("set")
    set_text, n = _check_set(qset)
    kind = ASSIGNMENT if int(body.get("kind") or 0) == ASSIGNMENT else LIVE
    title = clean(body.get("title"), 60) or clean(qset.get("title"), 60, "Phòng học")
    qset["title"] = title
    set_text = json.dumps(qset, ensure_ascii=False)
    b, g = _clamp_length(body.get("bossCount"), body.get("questionGoal"))
    days = max(1, min(MAX_DAYS, int(body.get("days") or 3)))
    r = Room(
        id=secrets.token_hex(16), code=_new_code(db), owner_key=owner,
        title=title, teacher=clean(body.get("teacher"), 40, "Giáo viên"),
        kind=kind, state=WAITING if kind == LIVE else PLAYING,
        boss_count=b, question_goal=g, round=1,
        attempt_limit=max(0, min(20, int(body.get("attemptLimit") or 0))),
        created_ms=now, last_active_ms=now, closes_at_ms=now + days * DAY_MS if kind == ASSIGNMENT else 0,
        closed_ms=0, started_ms=0, question_count=n, set_json=set_text,
        q_asked_json=json.dumps([0] * n), q_wrong_json=json.dumps([0] * n),
    )
    db.add(r)
    return r


def owned(db: Session, owner: str, room_id: str) -> Room:
    r = db.get(Room, room_id)
    if r is None or r.owner_key != owner:
        raise RoomError(404, "NotFound", "Không tìm thấy phòng.")
    return r


def set_length(r: Room, body: dict) -> None:
    if r.kind != LIVE or r.state != WAITING:
        raise RoomError(409, "WrongState", "Chỉ đổi độ dài khi phòng đang chờ.")
    r.boss_count, r.question_goal = _clamp_length(body.get("bossCount"), body.get("questionGoal"))


def kick(db: Session, r: Room, player_id: str) -> None:
    if r.state != WAITING:
        raise RoomError(409, "WrongState", "Chỉ mời ra khi phòng đang chờ.")
    for p in list(r.players):
        if p.id == player_id:
            r.players.remove(p)
            db.delete(p)


def start(r: Room, now: int) -> None:
    if r.kind != LIVE or r.state != WAITING or _active(r) == 0:
        raise RoomError(409, "WrongState", "Phòng chưa có học sinh hoặc không ở trạng thái chờ.")
    for p in [p for p in r.players if p.status == P_LEFT]:
        r.players.remove(p)
    r.state = PLAYING
    r.started_ms = now
    r.last_active_ms = now
    for p in r.players:
        _reset(p, P_PLAYING)


def end(r: Room, now: int) -> None:
    if r.kind != LIVE or r.state != PLAYING:
        raise RoomError(409, "WrongState", "Trận chưa bắt đầu.")
    _finish_playing(r, now)
    r.state = FINISHED
    r.last_active_ms = now


def new_round(r: Room, now: int) -> None:
    if r.state != FINISHED:
        raise RoomError(409, "WrongState", "Ván hiện tại chưa xong.")
    r.state = WAITING
    r.round += 1
    r.last_active_ms = now
    for p in [p for p in r.players if p.status == P_LEFT]:
        r.players.remove(p)
    for p in r.players:
        _reset(p, P_WAITING)


def reopen(db: Session, owner: str, r: Room, days: int, now: int) -> None:
    if r.state != CLOSED:
        raise RoomError(409, "WrongState", "Phòng đang mở.")
    if open_count(db, owner) >= MAX_OPEN_ROOMS:
        raise RoomError(409, "TooManyRooms", f"Đang mở {MAX_OPEN_ROOMS} phòng. Đóng bớt một phòng trước nhé.")
    r.last_active_ms = now
    r.closed_ms = 0
    if r.kind == LIVE:
        r.state = WAITING
        r.round += 1
        r.started_ms = 0
        r.players.clear()       # ván mới, các em vào lại bằng mã cũ; thống kê câu hỏi giữ nguyên
    else:
        r.state = PLAYING
        r.closes_at_ms = now + max(1, min(MAX_DAYS, int(days or 3))) * DAY_MS


def extend(r: Room, days: int, now: int) -> None:
    if r.kind == LIVE or r.state == CLOSED:
        raise RoomError(409, "WrongState", "Chỉ gia hạn bài giao đang mở.")
    base = r.closes_at_ms if r.closes_at_ms > now else now
    r.closes_at_ms = min(base + max(1, min(MAX_DAYS, int(days or 1))) * DAY_MS, now + 60 * DAY_MS)


def has_results(r: Room) -> bool:
    if any(p.answered > 0 or p.attempts > 0 for p in r.players):
        return True
    return any(a > 0 for a in json.loads(r.q_asked_json or "[]"))


def update_questions(r: Room, qset) -> None:
    if has_results(r):
        raise RoomError(409, "HasResults", "Đã có học sinh làm bài nên không sửa câu hỏi được nữa.")
    qset["title"] = r.title
    text, n = _check_set(qset)
    r.set_json, r.question_count = text, n
    r.q_asked_json = r.q_wrong_json = json.dumps([0] * n)


# ---------------------------------------------------------------- học sinh
def join(db: Session, code: str, name: str, token: str, now: int) -> tuple[Room, Player]:
    code = (code or "").strip().replace(" ", "")
    if len(code) != 6 or not code.isdigit():
        raise RoomError(400, "BadCode", "Mã phòng gồm 6 chữ số.")
    name = clean(name, 24, "Pháp sư")
    r = db.scalar(select(Room).where(Room.code == code))
    if r is None:
        raise RoomError(404, "NotFound", "Không có phòng nào mang mã này.")
    if r.state == CLOSED:
        raise RoomError(410, "Closed", "Phòng đã đóng.")

    me = None
    if token:   # cùng máy vào lại → chơi tiếp với kết quả cũ
        me = next((p for p in r.players if p.token == token), None)
    if me is None:   # vào lại bằng đúng tên cũ (khi đổi máy): chỉ với bạn đã rời / đã làm xong, tránh nhập hai bạn trùng tên
        me = next((p for p in r.players if p.status in (P_DONE, P_LEFT) and p.name.lower() == name.lower()), None)
    if me is None:
        if r.kind == LIVE and r.state == PLAYING:
            raise RoomError(409, "AlreadyStarted", "Trận đã bắt đầu.")
        if _active(r) >= MAX_PLAYERS:
            raise RoomError(409, "Full", "Phòng đã đủ người.")
        unique, k = name, 2
        taken = {p.name.lower() for p in r.players}
        while unique.lower() in taken:
            unique, k = f"{name} {k}", k + 1
        me = Player(id="p" + secrets.token_hex(6), token=secrets.token_hex(24), name=unique,
                    status=P_WAITING, joined_ms=now, last_seen_ms=now, mistakes_json="[]", best_json="")
        r.players.append(me)
    elif me.status == P_LEFT:
        me.status = P_WAITING if r.kind == LIVE and r.state == WAITING else P_DONE
    if r.kind == LIVE and r.state == WAITING:
        me.status = P_WAITING
    me.last_seen_ms = now
    r.last_active_ms = now
    return r, me


def player_of(db: Session, room_id: str, token: str) -> tuple[Room, Player]:
    r = db.get(Room, room_id)
    if r is None:
        raise RoomError(404, "NotFound", "Phòng không còn nữa.")
    me = next((p for p in r.players if p.token == token), None) if token else None
    if me is None:
        raise RoomError(410, "Kicked", "Cô/thầy đã mời em ra khỏi phòng.")
    return r, me


def begin_attempt(r: Room, me: Player, now: int) -> None:
    if r.kind == LIVE or r.state == CLOSED:
        raise RoomError(409, "WrongState", "Phòng không nhận bài.")
    if r.attempt_limit > 0 and me.attempts >= r.attempt_limit:
        raise RoomError(409, "NoAttempts", "Em đã dùng hết lượt làm bài.")
    me.best_json = json.dumps({
        "score": me.score, "bosses": me.bosses_defeated, "answered": me.answered, "correct": me.correct,
        "victory": bool(me.victory), "seconds": me.seconds, "mistakes": me.mistakes_json,
    }) if me.attempts > 0 else ""
    me.attempts += 1
    _reset(me, P_PLAYING)
    me.attempt_started_ms = now


def _copy(me: Player, body: dict, r: Room) -> None:
    me.score = max(0, min(1_000_000, int(body.get("score") or 0)))
    me.answered = max(0, min(1000, int(body.get("answered") or 0)))
    me.correct = max(0, min(me.answered, int(body.get("correct") or 0)))
    me.bosses_defeated = max(0, min(r.boss_count, int(body.get("bossesDefeated") or 0)))


def progress(r: Room, me: Player, body: dict, now: int) -> None:
    me.last_seen_ms = now
    if me.status != P_PLAYING or r.state != PLAYING:
        return
    _copy(me, body, r)


def _end_attempt(r: Room, me: Player, now: int) -> None:
    me.status = P_DONE
    start = r.started_ms if r.kind == LIVE else me.attempt_started_ms
    me.seconds = max(0.0, (now - start) / 1000.0) if start else 0.0
    if r.kind == ASSIGNMENT and me.best_json:    # giao bài: giữ lượt có điểm cao nhất
        best = json.loads(me.best_json)
        if best["score"] > me.score:
            me.score, me.bosses_defeated = best["score"], best["bosses"]
            me.answered, me.correct = best["answered"], best["correct"]
            me.victory, me.seconds, me.mistakes_json = best["victory"], best["seconds"], best["mistakes"]
    me.best_json = ""
    r.last_active_ms = now
    _check_all_done(r, now)


def finish(r: Room, me: Player, body: dict, now: int) -> None:
    me.last_seen_ms = now
    if me.status != P_PLAYING or r.state != PLAYING:
        return
    _copy(me, body, r)
    me.victory = bool(body.get("victory"))
    mistakes = [clean(m, 300) for m in (body.get("mistakes") or [])][:MAX_QUESTIONS]
    me.mistakes_json = json.dumps(list(dict.fromkeys(mistakes)), ensure_ascii=False)
    asked = [str(a) for a in (body.get("asked") or [])][:500]
    _record(r, asked, mistakes)
    _end_attempt(r, me, now)


def quit_match(r: Room, me: Player, now: int) -> None:
    me.last_seen_ms = now
    if me.status == P_PLAYING:
        _end_attempt(r, me, now)    # bỏ trận nhưng vẫn ở trong phòng, giữ điểm đang có


def leave(db: Session, r: Room, me: Player, now: int) -> None:
    if r.kind == LIVE and r.state == WAITING:
        r.players.remove(me)       # chưa chơi: rời hẳn
        db.delete(me)
    elif me.status == P_PLAYING:
        me.status = P_LEFT         # đang chơi: giữ kết quả, báo đã rời
        _check_all_done(r, now)
