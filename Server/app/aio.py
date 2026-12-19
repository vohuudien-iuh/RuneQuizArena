"""Nối máy chủ phòng học với Adafruit IO (cloud IoT): đẩy số liệu lên feed, đọc thông báo từ dashboard.

Bật bằng 2 biến môi trường: AIO_USERNAME và AIO_KEY (lấy ở io.adafruit.com → nút "Key"). Thiếu thì tự tắt,
máy chủ vẫn chạy bình thường.

Feed (tự tạo khi khởi động, đổi tên cho khớp nếu đã có):
    rune-online       tổng số người đang online (phòng học + chơi thường)   (máy chủ → cloud, mỗi phút nếu đổi)
    rune-room-online  số người đang ở trong phòng học
    rune-solo-online  số người đang mở game ở chế độ thường
    rune-score        điểm mỗi lần nộp bài trong phòng học
    rune-play         điểm mỗi trận chơi thường
    rune-log          nhật ký phòng học & hệ thống, có nhãn [Phòng 123 456] / [Tài khoản] / [Nhập đề] / [Máy chủ]
    rune-play-log     nhật ký chơi thường: [Mở game] / [Thắng] / [Thua]
    rune-summary      bảng "Tổng hợp hôm nay" (chữ nhiều dòng)
    rune-announce     thông báo cô gõ trên dashboard (cloud → máy chủ → game hiện lên màn học sinh)
    rune-server-url   địa chỉ công khai của máy chủ (Cloudflare Tunnel), feed CÔNG KHAI: game đọc để tự tìm máy chủ

Gói miễn phí cho tối đa 10 feed (dùng đủ 10) và 30 lần gửi dữ liệu mỗi phút, nên mọi lần gửi đi qua một hàng đợi có giới hạn:
điểm và nhật ký xếp hàng (đầy thì bỏ bớt cái cũ), số liệu tổng chỉ gửi khi đổi.
"""
import json
import logging
import os
import threading
import time
import urllib.error
import urllib.request
from collections import deque
from datetime import datetime

log = logging.getLogger("aio")

FEEDS = {
    "rune-online": "Tổng đang online",
    "rune-room-online": "Đang trong phòng học",
    "rune-solo-online": "Đang chơi thường",
    "rune-score": "Điểm nộp bài phòng học",
    "rune-play": "Điểm trận chơi thường",
    "rune-log": "Nhật ký phòng học & hệ thống",
    "rune-play-log": "Nhật ký chơi thường",
    "rune-summary": "Tổng hợp hôm nay",
    "rune-announce": "Thông báo cho cả lớp",
    "rune-server-url": "Địa chỉ máy chủ",
}
URL_FEED = "rune-server-url"
WRITES_PER_MIN = 20        # chừa chỗ cho lần đọc thông báo (gói miễn phí: 30/phút)
ANNOUNCE_EVERY = 15.0      # giây
STATS_EVERY = 60.0
ANNOUNCE_MAX = 120         # ký tự

_q: deque = deque(maxlen=40)   # (feed, value)
_cv = threading.Condition()
_state = {"enabled": False, "user": "", "sent": 0, "dropped": 0, "lastError": "", "lastSentMs": 0,
          "feedsReady": False, "dashboard": "", "missingFeeds": []}
_announce = {"text": "", "ms": 0}
_stats_fn = None
_last_stats: dict = {}
_thread: threading.Thread | None = None
_stop = threading.Event()


def _cfg():
    return (os.environ.get("AIO_USERNAME", "").strip(), os.environ.get("AIO_KEY", "").strip(),
            os.environ.get("AIO_BASE_URL", "https://io.adafruit.com").rstrip("/"))


def enabled() -> bool:
    return _state["enabled"]


def status() -> dict:
    """Cho /health và /admin (không lộ khoá)."""
    return {k: _state[k] for k in ("enabled", "user", "sent", "dropped", "lastError", "lastSentMs",
                                   "feedsReady", "dashboard", "missingFeeds")}


def announcement() -> tuple[str, int]:
    return _announce["text"], _announce["ms"]


# ---------------------------------------------------------------- gọi từ các API (không bao giờ chặn)
# Tài khoản hết chỗ (gói miễn phí 10 feed) nên không tạo được feed mới → gửi vào feed cũ gần nghĩa nhất (None = bỏ)
FALLBACK = {"rune-play": "rune-score", "rune-play-log": "rune-log"}


def send(feed: str, value) -> None:
    if not _state["enabled"]:
        return
    if feed in _state["missingFeeds"]:
        feed = FALLBACK.get(feed)
        if feed is None:
            return
    with _cv:
        if len(_q) == _q.maxlen:
            _state["dropped"] += 1
        _q.append((feed, str(value)[:1000]))
        _cv.notify()


def event(text: str) -> None:
    send("rune-log", text)


def play_event(text: str) -> None:
    send("rune-play-log", text)


def score(value: int, text: str) -> None:
    send("rune-score", value)
    event(text)


# ---------------------------------------------------------------- HTTP
def _call(method: str, path: str, body=None, timeout=10.0):
    user, key, base = _cfg()
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(f"{base}/api/v2/{user}{path}", data=data, method=method,
                                 headers={"X-AIO-Key": key, "Content-Type": "application/json",
                                          "User-Agent": "rune-math-mage-server"})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        raw = r.read()
        return json.loads(raw) if raw else None


def _err(e: Exception) -> str:
    if isinstance(e, urllib.error.HTTPError):
        try:
            detail = e.read().decode()[:200]
        except Exception:
            detail = ""
        return f"HTTP {e.code} {detail}".strip()
    return f"{type(e).__name__}: {e}"


def _ensure_feeds() -> bool:
    try:
        missing = []
        feeds = {f.get("key"): f for f in (_call("GET", "/feeds") or [])}
        have = set(feeds)
        for key, name in FEEDS.items():
            if key in have:
                if feeds[key].get("name") != name:     # bản cũ đặt tên khác → đổi cho khớp ô trên dashboard
                    try:
                        _call("PUT", f"/feeds/{key}", {"feed": {"name": name}})
                    except Exception as e:
                        log.warning("Adafruit IO: không đổi tên feed %s: %s", key, _err(e))
                continue
            try:
                _call("POST", "/feeds", {"feed": {"name": name, "key": key}})
                have.add(key)
            except urllib.error.HTTPError as e:     # vd. hết chỗ (gói miễn phí tối đa 10 feed) → chạy với feed đang có
                missing.append(key)
                _state["lastError"] = f"Không tạo được feed {key}: " + _err(e)
        if URL_FEED in have:
            # game đọc địa chỉ máy chủ không cần khoá → feed này phải công khai (chỉ chứa địa chỉ, không có dữ liệu học sinh)
            _call("PUT", f"/feeds/{URL_FEED}", {"feed": {"visibility": "public"}})
        _state["missingFeeds"] = missing
        _state["feedsReady"] = True
        if missing:
            log.warning("Adafruit IO: thiếu feed %s (tài khoản hết chỗ?)", ", ".join(missing))
        return True
    except Exception as e:  # sai tên/khoá, mất mạng... → thử lại sau
        _state["lastError"] = "Tạo feed: " + _err(e)
        log.warning("Adafruit IO: %s", _state["lastError"])
        return False


_GAUGE = {"minValue": "0", "maxValue": "30", "label": "người", "decimalPlaces": "0"}
_CHART = {"xAxisLabel": "Giờ", "yAxisLabel": "Điểm", "historyHours": "24", "rawDataOnly": "yes",
          "steppedLine": "no", "gridLines": "yes"}
_STREAM = {"fontSize": "14", "fontColor": "#63de00", "showName": "no", "showGroupName": "no",
           "showTimestamp": "yes"}
# (tên ô, kiểu, feed, thuộc tính, x, y, rộng, cao) — lưới dashboard Adafruit rộng 16 cột
BLOCKS = [
    ("Tổng đang online", "gauge", "rune-online", _GAUGE, 0, 0, 5, 4),
    ("Đang trong phòng học", "gauge", "rune-room-online", _GAUGE, 5, 0, 5, 4),
    ("Đang chơi thường", "gauge", "rune-solo-online", _GAUGE, 10, 0, 6, 4),
    ("Tổng hợp hôm nay", "text", "rune-summary", {"fontSize": "16"}, 0, 4, 16, 4),
    ("Điểm nộp bài — phòng học", "line_chart", "rune-score", _CHART, 0, 8, 8, 5),
    ("Điểm từng trận — chơi thường", "line_chart", "rune-play", _CHART, 8, 8, 8, 5),
    ("Nhật ký phòng học & hệ thống", "stream", "rune-log", _STREAM, 0, 13, 8, 7),
    ("Nhật ký chơi thường", "stream", "rune-play-log", _STREAM, 8, 13, 8, 7),
    ("Thông báo cho cả lớp (gõ vào đây)", "text", "rune-announce", {"fontSize": "16"}, 0, 20, 8, 2),
    ("Địa chỉ máy chủ", "text", URL_FEED, {"fontSize": "14"}, 8, 20, 8, 2),
]
DASH = "rune-math-mage"


def _block_feed(b: dict) -> str:
    for bf in b.get("block_feeds") or []:
        f = bf.get("feed") or {}
        if f.get("key"):
            return f["key"]
    return ""


def _ensure_dashboard() -> None:
    """Dựng dashboard "Rune & Math Mage" đúng theo BLOCKS: ô sai tên / kiểu / feed / thuộc tính thì xoá tạo lại,
    ô thừa (bản cũ) thì xoá, rồi xếp chỗ. Ô đã đúng thì giữ nguyên. Lỗi thì bỏ qua (máy chủ vẫn chạy)."""
    try:
        boards = _call("GET", "/dashboards") or []
        if not any(b.get("key") == DASH for b in boards):
            _call("POST", "/dashboards", {"dashboard": {"name": "Rune & Math Mage", "key": DASH}})
            existing = []
        else:
            existing = _call("GET", f"/dashboards/{DASH}/blocks") or []
        feeds = {f.get("key"): f.get("id") for f in (_call("GET", "/feeds") or [])}
        want = {name: (kind, feed, props) for name, kind, feed, props, *_ in BLOCKS}
        ids = {}
        for b in existing:
            spec = want.get(b.get("name"))
            ok = (spec is not None and b.get("name") not in ids and b.get("visual_type") == spec[0]
                  and _block_feed(b) in ("", spec[1]) and (b.get("properties") or {}) == spec[2])
            if ok:
                ids[b["name"]] = b["id"]
                continue
            try:
                _call("DELETE", f"/dashboards/{DASH}/blocks/{b['id']}")
            except Exception as e:
                log.warning("Adafruit IO: không xoá được ô cũ %s: %s", b.get("name"), _err(e))
        for name, kind, feed, props, x, y, w, h in BLOCKS:
            if name in ids or feeds.get(feed) is None:
                continue
            try:
                made = _call("POST", f"/dashboards/{DASH}/blocks", {"block": {
                    "name": name, "visual_type": kind, "properties": props, "size_x": w, "size_y": h,
                    "column": x, "row": y, "block_feeds": [{"feed_id": feeds.get(feed)}]}}) or {}
                if made.get("id"):
                    ids[name] = made["id"]
            except Exception as e:
                log.warning("Adafruit IO: không tạo được ô %s: %s", name, _err(e))
        cells = [{"x": x, "y": y, "w": w, "h": h, "i": str(ids[name])}
                 for name, _k, _f, _p, x, y, w, h in BLOCKS if name in ids]
        try:
            _call("POST", f"/dashboards/{DASH}/update_layouts",
                  {"layouts": {size: cells for size in ("xl", "lg", "md", "sm", "xs")}})
        except Exception as e:
            log.warning("Adafruit IO: không xếp được chỗ các ô: %s", _err(e))
        _state["dashboard"] = DASH
    except Exception as e:
        log.warning("Adafruit IO: không tự tạo được dashboard: %s", _err(e))


def _poll_announce() -> None:
    try:
        rows = _call("GET", "/feeds/rune-announce/data?limit=1") or []
        if not rows:
            return
        row = rows[0]
        ms = int(float(row.get("created_epoch") or 0) * 1000)
        if not ms and row.get("created_at"):
            ms = int(datetime.fromisoformat(row["created_at"].replace("Z", "+00:00")).timestamp() * 1000)
        if ms and ms != _announce["ms"]:
            _announce["text"] = str(row.get("value", "")).strip()[:ANNOUNCE_MAX]
            _announce["ms"] = ms
    except Exception as e:
        _state["lastError"] = "Đọc thông báo: " + _err(e)


def _push_stats() -> None:
    if _stats_fn is None:
        return
    try:
        stats = _stats_fn()
    except Exception as e:
        log.warning("Adafruit IO: đếm số liệu lỗi: %s", e)
        return
    for feed, value in stats.items():
        if _last_stats.get(feed) != value:
            _last_stats[feed] = value
            send(feed, value)


def _worker() -> None:
    sent_times: deque = deque()
    next_announce = next_stats = 0.0
    while not _stop.is_set():
        now = time.monotonic()
        if not _state["feedsReady"]:
            if _ensure_feeds():
                _ensure_dashboard()
            else:
                _stop.wait(60)
                continue
        if now >= next_announce:
            next_announce = now + ANNOUNCE_EVERY
            _poll_announce()
        if now >= next_stats:
            next_stats = now + STATS_EVERY
            _push_stats()
        while sent_times and now - sent_times[0] > 60:
            sent_times.popleft()
        item = None
        with _cv:
            if _q and len(sent_times) < WRITES_PER_MIN:
                item = _q.popleft()
            else:
                wait = 60 - (now - sent_times[0]) if _q and sent_times else 1.0
                _cv.wait(timeout=max(0.2, min(wait, 1.0)))
        if item is None:
            continue
        feed, value = item
        try:
            _call("POST", f"/feeds/{feed}/data", {"value": value})
            sent_times.append(time.monotonic())
            _state["sent"] += 1
            _state["lastSentMs"] = int(time.time() * 1000)
        except Exception as e:
            sent_times.append(time.monotonic())   # lỗi cũng tính một lượt, tránh dội máy chủ Adafruit
            _state["lastError"] = f"Gửi {feed}: " + _err(e)
            if isinstance(e, urllib.error.HTTPError) and e.code == 429:   # quá giới hạn → nghỉ một chút
                _stop.wait(10)


def start(stats_fn=None) -> None:
    """Gọi một lần khi máy chủ khởi động. stats_fn() trả {feed: giá trị} cho các số liệu tổng."""
    global _thread, _stats_fn
    user, key, _ = _cfg()
    _stats_fn = stats_fn
    if not user or not key or _thread is not None:
        return
    _state.update(enabled=True, user=user)
    _stop.clear()
    _thread = threading.Thread(target=_worker, name="adafruit-io", daemon=True)
    _thread.start()
    log.warning("Adafruit IO: đã bật cho tài khoản %s", user)


def stop() -> None:
    global _thread
    _stop.set()
    with _cv:
        _cv.notify_all()
    if _thread is not None:
        _thread.join(timeout=3)
    _thread = None
    _state.update(enabled=False, feedsReady=False)
