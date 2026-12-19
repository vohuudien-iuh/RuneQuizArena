"""Người chơi chế độ thường (không vào phòng): đang mở game và kết quả từng trận.

Game gửi:
    POST /api/play/ping    mỗi ~30 giây khi đang mở game: mã máy, tên, đang ở đâu (sảnh / trận / phòng), nền tảng
    POST /api/play/result  khi chơi xong một trận thường

Máy chủ giữ trong bộ nhớ (tắt máy chủ là mất, không cần lưu lâu):
    - danh sách máy đang mở game → cộng vào số "Học sinh online" trên Adafruit IO
    - 50 trận thường gần nhất → trang /admin
và đẩy lên Adafruit IO: nhật ký riêng (rune-play-log) khi có người mở game / chơi xong, điểm trận lên feed rune-play,
cùng một bảng "Tổng hợp hôm nay" (rune-summary) gộp cả phòng học lẫn chơi thường.
"""
import threading
import time
from collections import deque

from . import aio

ONLINE_MS = 90_000          # không ping trong 90 giây → coi như đã tắt game
NEW_SESSION_MS = 10 * 60_000  # tắt game hơn 10 phút rồi mở lại → ghi "mở game" lần nữa
RESULT_GAP_MS = 8_000       # một máy gửi kết quả cách nhau ít nhất 8 giây (chặn gửi dồn)
MAX_DEVICES = 2000
MODES = {"menu": "ở sảnh", "battle": "đang đánh trận", "room": "trong phòng học"}

_lock = threading.Lock()
_devices: dict[str, dict] = {}      # mã máy → {name, mode, platform, seen, since, lastResult}
_recent: deque = deque(maxlen=50)   # các trận thường gần nhất (mới nhất ở đầu)
_totals = {"matches": 0, "wins": 0}
VN_OFFSET_MS = 7 * 3600_000
# Số liệu trong ngày (giờ Việt Nam), sang ngày mới thì đặt lại
_day = {"key": "", "solo": 0, "soloWins": 0, "players": set(), "bestSolo": None, "roomSubmits": 0, "bestRoom": None}


def _now() -> int:
    return int(time.time() * 1000)


def day_start_ms(now: int | None = None) -> int:
    now = _now() if now is None else now
    return (now + VN_OFFSET_MS) // 86_400_000 * 86_400_000 - VN_OFFSET_MS


def _today(now: int) -> dict:
    """Gọi trong _lock."""
    key = time.strftime("%d/%m", time.gmtime((now + VN_OFFSET_MS) / 1000))
    if _day["key"] != key:
        _day.update(key=key, solo=0, soloWins=0, players=set(), bestSolo=None, roomSubmits=0, bestRoom=None)
    return _day


def _clean_name(name: str) -> str:
    name = " ".join((name or "").split())[:40]
    return name or "Pháp sư"


def _clean_id(device: str) -> str:
    device = "".join(ch for ch in (device or "") if ch.isalnum() or ch in "-_")[:64]
    return device if len(device) >= 8 else ""


def _prune(now: int) -> None:
    if len(_devices) <= MAX_DEVICES:
        return
    for k in sorted(_devices, key=lambda k: _devices[k]["seen"])[: len(_devices) - MAX_DEVICES]:
        _devices.pop(k, None)


def ping(device: str, name: str, mode: str, platform: str) -> dict:
    """Máy đang mở game báo một lần. Trả số người đang online (chế độ thường)."""
    device, name = _clean_id(device), _clean_name(name)
    mode = mode if mode in MODES else "menu"
    platform = (platform or "")[:20]
    if not device:
        return {"ok": False, "online": online_count()}
    now = _now()
    with _lock:
        d = _devices.get(device)
        fresh = d is None or now - d["seen"] > NEW_SESSION_MS
        if fresh:
            d = _devices[device] = {"since": now, "lastResult": 0}
        d.update(name=name, mode=mode, platform=platform, seen=now)
        _prune(now)
    if fresh:
        aio.play_event(f"[Mở game] {name}" + (f" · {platform}" if platform else ""))
    return {"ok": True, "online": online_count()}


def online_count(exclude_room: bool = False) -> int:
    """Số máy đang mở game. exclude_room: bỏ máy đang ở trong phòng (đã được đếm theo phòng)."""
    now = _now()
    with _lock:
        return sum(1 for d in _devices.values()
                   if now - d["seen"] <= ONLINE_MS and not (exclude_room and d["mode"] == "room"))


def online_list() -> list[dict]:
    now = _now()
    with _lock:
        rows = [dict(d) for d in _devices.values() if now - d["seen"] <= ONLINE_MS]
    rows.sort(key=lambda d: d["since"])
    return rows


def _clamp(v, lo, hi) -> int:
    try:
        return max(lo, min(hi, int(v)))
    except (TypeError, ValueError):
        return lo


def result(device: str, body: dict) -> dict:
    """Một trận thường vừa xong → nhật ký + điểm lên Adafruit IO, lưu vào danh sách gần đây."""
    device, name = _clean_id(device), _clean_name(body.get("name", ""))
    now = _now()
    with _lock:
        d = _devices.get(device) if device else None
        if d is not None and now - d.get("lastResult", 0) < RESULT_GAP_MS:
            return {"ok": False, "reason": "Gửi quá nhanh."}
        if d is not None:
            d["lastResult"] = now
            d["seen"] = now
            d["name"] = name
    boss_count = _clamp(body.get("bossCount"), 1, 10)
    rec = {
        "ms": now,
        "name": name,
        "platform": (body.get("platform") or "")[:20],
        "set": " ".join(str(body.get("setTitle") or "").split())[:60],
        "victory": bool(body.get("victory")),
        "score": _clamp(body.get("score"), 0, 1_000_000),
        "answered": _clamp(body.get("answered"), 0, 500),
        "correct": _clamp(body.get("correct"), 0, 500),
        "bosses": _clamp(body.get("bossesDefeated"), 0, boss_count),
        "bossCount": boss_count,
        "stars": _clamp(body.get("stars"), 0, 30),
        "seconds": _clamp(body.get("seconds"), 0, 24 * 3600),
        "combo": _clamp(body.get("maxCombo"), 0, 500),
    }
    rec["correct"] = min(rec["correct"], rec["answered"])
    with _lock:
        _recent.appendleft(rec)
        _totals["matches"] += 1
        _totals["wins"] += 1 if rec["victory"] else 0
        t = _today(now)
        t["solo"] += 1
        t["soloWins"] += 1 if rec["victory"] else 0
        t["players"].add(device or name)
        if t["bestSolo"] is None or rec["score"] > t["bestSolo"][1]:
            t["bestSolo"] = (name, rec["score"])
    aio.send("rune-play", rec["score"])
    aio.play_event(describe(rec))
    return {"ok": True}


def _duration(sec: int) -> str:
    return f"{sec // 60} phút {sec % 60:02d} giây" if sec >= 60 else f"{sec} giây"


def describe(r: dict) -> str:
    head = f"[{'Thắng' if r['victory'] else 'Thua'}] {r['name']}"
    if r["platform"]:
        head += f" · {r['platform']}"
    if r["set"]:
        head += f" \"{r['set']}\""
    parts = [f"{r['score']} điểm",
             f"hạ {r['bosses']}/{r['bossCount']} boss",
             f"đúng {r['correct']}/{r['answered']} câu"]
    if r["stars"]:
        parts.append(f"+{r['stars']} sao")
    if r["seconds"]:
        parts.append(_duration(r["seconds"]))
    return head + ": " + ", ".join(parts)


def room_submit(name: str, code: str, score: int, victory: bool) -> None:
    """Một bài nộp trong phòng học (cho bảng tổng hợp hôm nay)."""
    with _lock:
        t = _today(_now())
        t["roomSubmits"] += 1
        if t["bestRoom"] is None or score > t["bestRoom"][1]:
            t["bestRoom"] = (_clean_name(name), int(score), code[:3] + " " + code[3:])


def _n(v: int) -> str:
    return f"{v:,}".replace(",", ".")


def summary(in_rooms: int, solo_online: int, open_rooms: int, rooms_today: int, joins_today: int, reachable) -> str:
    """Bảng "Tổng hợp hôm nay" trên dashboard (chỉ đổi khi số liệu đổi → không tốn lượt gửi)."""
    with _lock:
        t = _today(_now())
        solo, wins, players = t["solo"], t["soloWins"], len(t["players"])
        best_solo, best_room, submits = t["bestSolo"], t["bestRoom"], t["roomSubmits"]
        key = t["key"]
    lines = [
        f"HÔM NAY {key}",
        f"Đang online: {in_rooms + solo_online} người ({in_rooms} trong phòng học · {solo_online} chơi thường)",
        f"Chơi thường: {solo} trận · {wins} thắng · {players} người chơi"
        + (f" · cao nhất {best_solo[0]} {_n(best_solo[1])} điểm" if best_solo else ""),
        f"Phòng học: {rooms_today} phòng mới · {open_rooms} đang mở · {joins_today} lượt vào · {submits} bài nộp"
        + (f" · cao nhất {best_room[0]} {_n(best_room[1])} điểm (phòng {best_room[2]})" if best_room else ""),
        "Máy chủ: " + ("vào được qua Internet" if reachable is not False else "KHÔNG vào được qua Internet"),
    ]
    return "\n".join(lines)


def recent() -> list[dict]:
    with _lock:
        return list(_recent)


def totals() -> dict:
    with _lock:
        return dict(_totals)


def reset() -> None:
    """Cho test."""
    with _lock:
        _devices.clear()
        _recent.clear()
        _totals.update(matches=0, wins=0)
        _day["key"] = ""
