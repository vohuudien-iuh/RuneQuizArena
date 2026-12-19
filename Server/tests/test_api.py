"""Thử toàn bộ luồng phòng học. Chạy:  python -m pytest -q   hoặc   python tests/test_api.py"""
import os
import sys
import tempfile

os.environ["DATA_DIR"] = tempfile.mkdtemp(prefix="rune_test_")
os.environ.pop("DATABASE_URL", None)
os.environ["ADMIN_PASSWORD"] = "pw"
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from fastapi.testclient import TestClient  # noqa: E402

from app import rooms as R  # noqa: E402
from app.main import app  # noqa: E402

T1 = {"X-Teacher-Key": "teacher-key-0001-abcdef"}
T2 = {"X-Teacher-Key": "teacher-key-0002-abcdef"}
SET = {"title": "Toán 3", "teacher": "", "questions": [
    {"prompt": f"{i} + 1 = ?", "answer": (i + 1) % 10, "type": 0, "options": [], "image": ""} for i in range(10)]}


def make(c, **kw):
    body = {"set": SET, "title": "Lớp 3A", "teacher": "Cô Lan", "kind": 0, "bossCount": 3, "questionGoal": 9}
    body.update(kw)
    r = c.post("/api/rooms", json=body, headers=T1)
    assert r.status_code == 200, r.text
    return r.json()


def join(c, code, name, token=""):
    return c.post("/api/join", json={"code": code, "name": name, "token": token})


def P(tok):
    return {"X-Player-Token": tok}


def test_live_flow():
    with TestClient(app) as c:
        assert c.get("/health").json()["ok"]
        # bản web: trình duyệt hỏi trước (preflight) rồi mới gửi header khoá
        pre = c.options("/api/rooms", headers={"Origin": "https://html-classic.itch.zone", "Access-Control-Request-Method": "POST",
                                               "Access-Control-Request-Headers": "x-teacher-key,content-type"})
        assert pre.status_code == 200 and pre.headers["access-control-allow-origin"] == "*", pre.headers
        room = make(c)
        code, rid = room["code"], room["id"]
        assert len(code) == 6 and room["state"] == R.WAITING and room["set"]["title"] == "Lớp 3A"
        assert room["qAsked"] == [0] * 10

        # cô khác không thấy / không sửa được phòng này
        assert c.get(f"/api/rooms/{rid}", headers=T2).status_code == 404
        assert c.get("/api/rooms", headers={"X-Teacher-Key": "x"}).status_code == 401

        # mã sai / không có phòng
        assert join(c, "12a", "An").json()["error"] == "BadCode"
        assert join(c, "100001" if code != "100001" else "100002", "An").json()["error"] == "NotFound"

        a = join(c, code, "An").json()
        b = join(c, code, "an").json()          # trùng tên → "an 2"
        assert b["room"]["players"][1]["name"] == "an 2"
        k = join(c, code, "Khoa").json()
        # vào lại cùng máy → giữ nguyên người chơi
        assert join(c, code, "Tên khác", a["token"]).json()["playerId"] == a["playerId"]

        # đổi độ dài, mời Khoa ra
        assert c.post(f"/api/rooms/{rid}/length", json={"bossCount": 4, "questionGoal": 12}, headers=T1).json()["bossCount"] == 4
        c.post(f"/api/rooms/{rid}/kick", json={"playerId": k["playerId"]}, headers=T1)
        r = c.get(f"/api/play/{rid}", headers=P(k["token"]))
        assert r.status_code == 410 and r.json()["error"] == "Kicked"

        # bắt đầu: người mới không vào được nữa
        s = c.post(f"/api/rooms/{rid}/start", headers=T1).json()
        assert s["state"] == R.PLAYING and all(p["status"] == R.P_PLAYING for p in s["players"])
        assert join(c, code, "Muộn").json()["error"] == "AlreadyStarted"

        c.post(f"/api/play/{rid}/progress", json={"score": 120, "answered": 2, "correct": 1, "bossesDefeated": 0}, headers=P(a["token"]))
        st = c.get(f"/api/rooms/{rid}", headers=T1).json()
        assert st["players"][0]["score"] == 120 and st["elapsed"] >= 0
        assert "set" not in st and len(c.get(f"/api/rooms/{rid}?full=true", headers=T1).json()["set"]["questions"]) == 10
        assert "set" in a["room"] and "set" not in c.get(f"/api/play/{rid}", headers=P(a["token"])).json()

        fin = {"score": 900, "answered": 12, "correct": 11, "bossesDefeated": 4, "victory": True,
               "mistakes": ["3 + 1 = ?"], "asked": ["0 + 1 = ?", "3 + 1 = ?", "3 + 1 = ?", "không có"]}
        c.post(f"/api/play/{rid}/finish", json=fin, headers=P(a["token"]))
        c.post(f"/api/play/{rid}/quit", headers=P(b["token"]))
        st = c.get(f"/api/rooms/{rid}", headers=T1).json()
        assert st["state"] == R.FINISHED                       # cả lớp xong → tự chốt ván
        me = st["players"][0]
        assert me["victory"] and me["score"] == 900 and me["mistakes"] == ["3 + 1 = ?"] and me["status"] == R.P_DONE
        assert st["qAsked"][0] == 1 and st["qAsked"][3] == 2 and st["qWrong"][3] == 1

        # có kết quả rồi → không sửa câu hỏi được
        assert c.put(f"/api/rooms/{rid}/questions", json={"set": SET}, headers=T1).json()["error"] == "HasResults"

        # ván mới: điểm về 0, thống kê giữ
        nr = c.post(f"/api/rooms/{rid}/new-round", headers=T1).json()
        assert nr["round"] == 2 and nr["state"] == R.WAITING and nr["players"][0]["score"] == 0 and nr["qAsked"][3] == 2

        # học sinh rời khi đang chờ → mất khỏi danh sách
        assert c.post(f"/api/play/{rid}/leave", headers=P(b["token"])).json() == {"ok": True}
        assert len(c.get(f"/api/rooms/{rid}", headers=T1).json()["players"]) == 1

        # đóng → học sinh thấy state Closed, không vào được; mở lại = ván mới
        assert c.post(f"/api/rooms/{rid}/close", headers=T1).json()["state"] == R.CLOSED
        assert c.get(f"/api/play/{rid}", headers=P(a["token"])).json()["state"] == R.CLOSED
        assert join(c, code, "An").json()["error"] == "Closed"
        ro = c.post(f"/api/rooms/{rid}/reopen", json={"days": 3}, headers=T1).json()
        assert ro["state"] == R.WAITING and ro["players"] == [] and ro["round"] == 3

        # trang mời và quản trị
        assert code[:3] in c.get(f"/j/{code}").text
        assert "Không tìm thấy" in c.get("/j/000001").text
        assert c.get("/admin").status_code == 401
        assert "Lớp 3A" in c.get("/admin", auth=("admin", "pw")).text

        assert c.delete(f"/api/rooms/{rid}", headers=T1).json() == {"ok": True}
        assert c.get("/api/rooms", headers=T1).json()["rooms"] == []


def test_assignment_and_limits():
    with TestClient(app) as c:
        room = make(c, kind=1, days=1, attemptLimit=2)
        rid, code = room["id"], room["code"]
        assert room["state"] == R.PLAYING and room["closesAtMs"] - room["nowMs"] == R.DAY_MS

        a = join(c, code, "Vy").json()
        t = P(a["token"])
        assert c.post(f"/api/play/{rid}/attempt", headers=t).json()["players"][0]["attempts"] == 1
        c.post(f"/api/play/{rid}/finish", json={"score": 500, "answered": 9, "correct": 8, "bossesDefeated": 3, "victory": True}, headers=t)
        c.post(f"/api/play/{rid}/attempt", headers=t)
        c.post(f"/api/play/{rid}/finish", json={"score": 200, "answered": 9, "correct": 4, "bossesDefeated": 1}, headers=t)
        me = c.get(f"/api/play/{rid}", headers=t).json()["players"][0]
        assert me["score"] == 500 and me["victory"] and me["attempts"] == 2   # giữ lượt tốt nhất
        assert c.post(f"/api/play/{rid}/attempt", headers=t).json()["error"] == "NoAttempts"
        # vào lại phòng giao bài sau khi đã làm (Done) vẫn được
        assert join(c, code, "Vy").json()["playerId"] == a["playerId"]

        ext = c.post(f"/api/rooms/{rid}/extend", json={"days": 3}, headers=T1).json()
        assert ext["closesAtMs"] - room["closesAtMs"] == 3 * R.DAY_MS

        # giới hạn số phòng đang mở (R.MAX_OPEN_ROOMS = 10; đang có 1 phòng)
        for _ in range(R.MAX_OPEN_ROOMS - 1):
            make(c)
        r = c.post("/api/rooms", json={"set": SET}, headers=T1)
        assert r.status_code == 409 and r.json()["error"] == "TooManyRooms"
        assert c.post("/api/rooms", json={"set": {"questions": []}}, headers=T2).json()["error"] == "BadSet"

        # quá hạn nộp → tự đóng (giả thời gian)
        real = R.now_ms
        try:
            R.now_ms = lambda: real() + 5 * R.DAY_MS
            import app.main as M
            M.R.now_ms = R.now_ms
            assert c.get(f"/api/play/{rid}", headers=t).json()["state"] == R.CLOSED
            # phòng trực tiếp chờ quá 2 giờ cũng tự đóng
            rooms = c.get("/api/rooms", headers=T1).json()["rooms"]
            assert all(x["state"] == R.CLOSED for x in rooms)
        finally:
            R.now_ms = real


if __name__ == "__main__":
    test_live_flow()
    test_assignment_and_limits()
    print("OK: tất cả bài thử đều qua")
