"""Thử phần Adafruit IO với một máy chủ Adafruit giả chạy ngay trên máy (không cần tài khoản thật).
Chạy:  python tests/test_aio.py"""
import json
import os
import sys
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

os.environ["DATA_DIR"] = tempfile.mkdtemp(prefix="rune_aio_")
os.environ.pop("DATABASE_URL", None)
os.environ["ADMIN_PASSWORD"] = "pw"
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))


class Fake:
    feeds: dict = {}          # key -> {"id", "key", "name"}
    data: dict = {}           # key -> [ {value, created_epoch} ]
    dashboards: list = []
    public: set = set()
    blocks: list = []
    layouts: dict = {}
    bad_key = 0


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def _send(self, code, obj=None):
        raw = json.dumps(obj).encode() if obj is not None else b""
        self.send_response(code)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def _ok(self):
        if self.path == "/quicktunnel":
            return ""
        if self.headers.get("X-AIO-Key") != "fake-key" or not self.path.startswith("/api/v2/lop3a/"):
            Fake.bad_key += 1
            self._send(401, {"error": "bad key"})
            return None
        return self.path[len("/api/v2/lop3a"):]

    def do_GET(self):
        p = self._ok()
        if p is None:
            return
        if self.path == "/quicktunnel":           # giả cloudflared
            return self._send(200, {"hostname": "thu-lop-3a.trycloudflare.com"})
        if p == "/feeds":
            return self._send(200, list(Fake.feeds.values()))
        if p == "/dashboards":
            return self._send(200, Fake.dashboards)
        if p.startswith("/dashboards/") and p.endswith("/blocks"):
            return self._send(200, Fake.blocks)
        if p.startswith("/feeds/") and "/data" in p:
            key = p.split("/")[2]
            rows = list(reversed(Fake.data.get(key, [])))[:1]
            return self._send(200, rows)
        self._send(404, {"error": "not found"})

    def do_DELETE(self):
        p = self._ok()
        if p is None:
            return
        if "/blocks/" in p:
            bid = int(p.rsplit("/", 1)[1])
            Fake.blocks[:] = [b for b in Fake.blocks if b.get("id") != bid]
            return self._send(200, {})
        self._send(404, {"error": "not found"})

    def do_PUT(self):
        p = self._ok()
        if p is None:
            return
        body = json.loads(self.rfile.read(int(self.headers.get("Content-Length") or 0)) or b"{}")
        key = p.split("/")[2]
        if body.get("feed", {}).get("visibility") == "public":
            Fake.public.add(key)
        if body.get("feed", {}).get("name") and key in Fake.feeds:
            Fake.feeds[key]["name"] = body["feed"]["name"]
        return self._send(200, Fake.feeds.get(key, {}))

    def do_POST(self):
        p = self._ok()
        if p is None:
            return
        body = json.loads(self.rfile.read(int(self.headers.get("Content-Length") or 0)) or b"{}")
        if p == "/feeds":
            f = body["feed"]
            Fake.feeds[f["key"]] = {"id": len(Fake.feeds) + 100, "key": f["key"], "name": f["name"]}
            return self._send(201, Fake.feeds[f["key"]])
        if p == "/dashboards":
            Fake.dashboards.append(body["dashboard"])
            return self._send(201, body["dashboard"])
        if p.endswith("/blocks"):
            b = dict(body["block"], id=len(Fake.blocks) + 1000 + int(time.time() * 1000) % 100000)
            b["block_feeds"] = [{"feed_id": bf["feed_id"],
                                 "feed": next(({"key": f["key"]} for f in Fake.feeds.values() if f["id"] == bf["feed_id"]), {})}
                                for bf in body["block"]["block_feeds"]]
            Fake.blocks.append(b)
            return self._send(201, b)
        if p.endswith("/update_layouts"):
            Fake.layouts = body["layouts"]
            return self._send(200, {})
        if p.startswith("/feeds/") and p.endswith("/data"):
            key = p.split("/")[2]
            Fake.data.setdefault(key, []).append({"value": body["value"], "created_epoch": time.time()})
            return self._send(201, {"value": body["value"]})
        self._send(404, {"error": "not found"})


srv = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
threading.Thread(target=srv.serve_forever, daemon=True).start()
os.environ["AIO_USERNAME"] = "lop3a"
os.environ["AIO_KEY"] = "fake-key"
os.environ["AIO_BASE_URL"] = f"http://127.0.0.1:{srv.server_port}"
os.environ["TUNNEL_METRICS"] = f"http://127.0.0.1:{srv.server_port}"

from fastapi.testclient import TestClient  # noqa: E402

from app import aio  # noqa: E402
from app.main import app  # noqa: E402

aio.ANNOUNCE_EVERY = 0.3      # cho bài thử chạy nhanh
aio.STATS_EVERY = 0.5
_REAL_LIMIT = aio.WRITES_PER_MIN
aio.WRITES_PER_MIN = 200      # dashboard có nhiều ô → bài thử gửi nhiều; phần cuối thử lại giới hạn thật

T = {"X-Teacher-Key": "teacher-key-aio-000001"}
SET = {"title": "Toán", "questions": [{"prompt": f"{i} + 1 = ?", "answer": i + 1} for i in range(6)]}


def wait(cond, sec=8.0):
    t0 = time.time()
    while time.time() - t0 < sec:
        if cond():
            return True
        time.sleep(0.05)
    return cond()


def values(feed):
    return [d["value"] for d in Fake.data.get(feed, [])]


def test_adafruit_flow():
    with TestClient(app) as c:
        assert wait(lambda: aio.status()["feedsReady"]), aio.status()
        assert set(aio.FEEDS) <= set(Fake.feeds), Fake.feeds
        assert wait(lambda: len(Fake.layouts.get("xl", [])) == len(aio.BLOCKS)), Fake.layouts   # dựng xong cả dashboard
        assert Fake.dashboards and len(Fake.blocks) == len(aio.BLOCKS), (Fake.dashboards, Fake.blocks)
        assert Fake.public == {"rune-server-url"}, Fake.public      # chỉ feed địa chỉ là công khai
        # Tunnel: máy chủ biết địa chỉ công khai và đăng lên Adafruit
        assert wait(lambda: values("rune-server-url") == ["https://thu-lop-3a.trycloudflare.com"]), values("rune-server-url")
        assert c.get("/health").json()["publicUrl"] == "https://thu-lop-3a.trycloudflare.com"
        assert all(b["block_feeds"][0]["feed_id"] for b in Fake.blocks)
        h = c.get("/health").json()["adafruitIO"]
        assert h["enabled"] and h["user"] == "lop3a" and "key" not in json.dumps(h).lower().replace("feedsready", "")

        room = c.post("/api/rooms", json={"set": SET, "title": "Lớp 3A", "teacher": "Cô Lan"}, headers=T).json()
        j = c.post("/api/join", json={"code": room["code"], "name": "Minh"}).json()
        tok = {"X-Player-Token": j["token"]}
        c.post(f"/api/rooms/{room['id']}/start", headers=T)
        r = c.post(f"/api/play/{room['id']}/finish", headers=tok,
                   json={"score": 7, "answered": 9, "correct": 7, "bossesDefeated": 3, "victory": True})
        assert r.status_code == 200, r.text

        assert wait(lambda: "7" in values("rune-score")), values("rune-score")
        assert wait(lambda: any("Minh nộp bài" in v and "CHIẾN THẮNG" in v and v.startswith("[Phòng ") for v in values("rune-log"))), values("rune-log")
        assert any("Minh vào phòng" in v for v in values("rune-log"))
        assert any("Cô Lan mở phòng" in v for v in values("rune-log"))
        assert any("cô bấm Bắt đầu" in v for v in values("rune-log"))
        assert wait(lambda: values("rune-online") and values("rune-online")[-1] == "1"), values("rune-online")
        assert wait(lambda: values("rune-room-online") and values("rune-room-online")[-1] == "1"), values("rune-room-online")

        # Cô gõ thông báo trên dashboard → game nhận qua dữ liệu phòng
        Fake.data.setdefault("rune-announce", []).append({"value": "Cả lớp nộp bài trước 9 giờ nhé!",
                                                         "created_epoch": time.time()})
        assert wait(lambda: aio.announcement()[0] == "Cả lớp nộp bài trước 9 giờ nhé!")
        s = c.get(f"/api/play/{room['id']}", headers=tok).json()
        assert s["announce"] == "Cả lớp nộp bài trước 9 giờ nhé!" and s["announceMs"] > 0
        t = c.get(f"/api/rooms/{room['id']}", headers=T).json()
        assert t["announce"] == s["announce"]

        # Trang quản trị có dòng Adafruit IO
        a = c.get("/admin", auth=("admin", "pw")).text
        assert "Adafruit IO" in a and "rune-math-mage" in a
        assert Fake.bad_key == 0

        # Chơi thường (không vào phòng): mở game → nhật ký + cộng vào số online; xong trận → điểm lên rune-play
        dev = "may-thu-0001"
        assert c.post("/api/play/ping", json={"deviceId": dev, "name": "An", "mode": "menu", "platform": "Android"}).json()["ok"]
        assert wait(lambda: "[Mở game] An · Android" in values("rune-play-log")), values("rune-play-log")
        assert not any("Mở game" in v for v in values("rune-log"))       # chơi thường có nhật ký riêng
        r = c.post("/api/play/result", json={"deviceId": dev, "name": "An", "setTitle": "Lớp 3 Toán", "victory": True,
                                             "score": 1234, "answered": 10, "correct": 8, "bossesDefeated": 3,
                                             "bossCount": 3, "stars": 7, "seconds": 95, "platform": "Android"}).json()
        assert r["ok"], r
        assert not c.post("/api/play/result", json={"deviceId": dev, "name": "An"}).json()["ok"]   # gửi dồn bị chặn
        assert wait(lambda: "1234" in values("rune-play")), values("rune-play")
        assert wait(lambda: any(v.startswith("[Thắng] An · Android") and "đúng 8/10 câu" in v and "+7 sao" in v
                                for v in values("rune-play-log"))), values("rune-play-log")
        assert wait(lambda: values("rune-solo-online") and values("rune-solo-online")[-1] == "1"), values("rune-solo-online")
        assert wait(lambda: values("rune-summary") and "1 trận · 1 thắng" in values("rune-summary")[-1]
                    and "cao nhất An 1.234 điểm" in values("rune-summary")[-1]
                    and "1 bài nộp" in values("rune-summary")[-1]), values("rune-summary")
        st = c.get("/api/play/stats").json()
        assert st["online"] == 1 and st["matches"] == 1 and st["wins"] == 1, st
        from app import play
        assert aio._stats_fn()["rune-online"] == 1 + play.online_count(exclude_room=True)
        a = c.get("/admin", auth=("admin", "pw")).text
        assert "Chơi thường" in a and "Lớp 3 Toán" in a and "1234" in a

        # Tài khoản hết chỗ, không có feed rune-play → điểm trận thường đi vào rune-score
        aio._state["missingFeeds"] = ["rune-play", "rune-summary"]
        aio.send("rune-play", 4321)
        aio.send("rune-summary", "không gửi")
        assert wait(lambda: "4321" in values("rune-score")), values("rune-score")
        assert "không gửi" not in values("rune-summary")
        aio._state["missingFeeds"] = []

        # Dashboard bản cũ: ô thừa bị xoá, ô thiếu / sai thuộc tính được tạo lại, ô đúng giữ nguyên
        keep_id = next(b["id"] for b in Fake.blocks if b["name"] == "Tổng đang online")
        Fake.blocks[:] = [b for b in Fake.blocks if b["name"] != "Nhật ký chơi thường"]
        Fake.blocks.append({"id": 1, "name": "Học sinh online", "visual_type": "gauge", "properties": {}, "block_feeds": []})
        next(b for b in Fake.blocks if b["name"] == "Địa chỉ máy chủ")["properties"] = {"fontSize": "9"}
        aio._ensure_dashboard()
        names = [b["name"] for b in Fake.blocks]
        assert sorted(names) == sorted(n for n, *_ in aio.BLOCKS), names
        assert next(b["id"] for b in Fake.blocks if b["name"] == "Tổng đang online") == keep_id
        aio._ensure_dashboard()
        assert len(Fake.blocks) == len(aio.BLOCKS)

        aio.WRITES_PER_MIN = _REAL_LIMIT
        time.sleep(61)                               # chờ hết cửa sổ một phút của các lần gửi ở trên
        # Giới hạn: dồn 60 sự kiện → không gửi quá WRITES_PER_MIN trong một phút
        before = sum(len(v) for v in Fake.data.values())
        for i in range(60):
            aio.event(f"thử {i}")
        time.sleep(2)
        sent = sum(len(v) for v in Fake.data.values()) - before
        assert sent <= aio.WRITES_PER_MIN, sent
        assert aio.status()["dropped"] > 0           # hàng đợi đầy → bỏ bớt cái cũ, không treo máy chủ


def test_disabled_without_key():
    aio.stop()
    os.environ.pop("AIO_KEY")
    aio.start(None)
    assert not aio.enabled()
    aio.event("không gửi")                       # không lỗi, không làm gì


if __name__ == "__main__":
    test_adafruit_flow()
    test_disabled_without_key()
    print("OK: phần Adafruit IO qua hết", flush=True)
    os._exit(0)
