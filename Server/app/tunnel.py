"""Biết địa chỉ công khai của máy chủ khi chạy sau Cloudflare Tunnel (container "tunnel" trong docker-compose).

cloudflared tạo địa chỉ ngẫu nhiên https://….trycloudflare.com mỗi lần chạy và báo địa chỉ đó ở
http://tunnel:2000/quicktunnel. Máy chủ hỏi định kỳ; khi đổi thì đăng lên feed Adafruit IO "rune-server-url"
(feed công khai) để game tự tìm được máy chủ, khỏi phải gõ địa chỉ.
Không chạy tunnel (không có TUNNEL_METRICS) mà có địa chỉ cố định (PUBLIC_URL, hoặc RENDER_EXTERNAL_URL do Render
tự đặt) thì đăng địa chỉ đó một lần lúc khởi động. Không có gì cả thì bỏ qua.
"""
import json
import logging
import os
import threading
import time
import urllib.request

from . import aio

log = logging.getLogger("tunnel")
_state = {"url": "", "lastError": "", "reachable": None, "fails": 0}
CHECK_EVERY = 60          # giây: tự gọi /health qua địa chỉ công khai
FAILS_TO_WARN = 3         # tunnel tạm của Cloudflare có thể hết hạn ("Tunnel not found") mà container vẫn chạy
_stop = threading.Event()
_thread: threading.Thread | None = None


def public_url() -> str:
    return _state["url"]


def status() -> dict:
    return dict(_state, enabled=bool(os.environ.get("TUNNEL_METRICS")))


def _ask(metrics: str) -> str:
    with urllib.request.urlopen(metrics.rstrip("/") + "/quicktunnel", timeout=4) as r:
        host = (json.loads(r.read() or b"{}").get("hostname") or "").strip()
    return f"https://{host}" if host else ""


def _check_public() -> None:
    """Gọi thử chính mình qua Internet. Hỏng nhiều lần liền → báo lên Adafruit IO để biết mà khởi động lại tunnel."""
    url = _state["url"]
    if not url:
        return
    try:
        with urllib.request.urlopen(url + "/health", timeout=10) as r:
            ok = r.status == 200
    except Exception:
        ok = False
    if ok:
        if _state["reachable"] is False:
            aio.event("[Máy chủ] Đã truy cập lại được qua Internet")
        _state.update(reachable=True, fails=0)
        return
    _state["fails"] += 1
    if _state["fails"] == FAILS_TO_WARN:
        _state["reachable"] = False
        log.warning("Không truy cập được %s qua Internet: chạy  docker compose restart tunnel", url)
        aio.event("[Máy chủ] CẢNH BÁO: địa chỉ máy chủ không vào được. Trên máy tính chạy: docker compose restart tunnel")


def _worker(metrics: str) -> None:
    next_check = 0.0
    while not _stop.is_set():
        try:
            url = _ask(metrics)
            _state["lastError"] = ""
            if url and url != _state["url"]:
                _state.update(url=url, reachable=None, fails=0)
                log.warning("Địa chỉ công khai của máy chủ: %s", url)
                aio.send(aio.URL_FEED, url)
                aio.event(f"[Máy chủ] Đã mở ở {url}")
        except Exception as e:      # tunnel chưa lên xong → hỏi lại sau
            _state["lastError"] = f"{type(e).__name__}: {e}"
        if _state["url"] and time.monotonic() >= next_check:
            next_check = time.monotonic() + CHECK_EVERY
            _check_public()
        _stop.wait(5 if not _state["url"] else 30)


def fixed_url() -> str:
    return (os.environ.get("PUBLIC_URL") or os.environ.get("RENDER_EXTERNAL_URL") or "").strip().rstrip("/")


def start() -> None:
    global _thread
    metrics = os.environ.get("TUNNEL_METRICS", "").strip()
    if not metrics:
        url = fixed_url()
        if url.startswith("https://") and url != _state["url"]:
            _state.update(url=url, reachable=True)
            log.warning("Địa chỉ công khai cố định của máy chủ: %s", url)
            aio.send(aio.URL_FEED, url)
            aio.event(f"[Máy chủ] Đã mở ở {url}")
        return
    if _thread is not None:
        return
    _stop.clear()
    _thread = threading.Thread(target=_worker, args=(metrics,), name="tunnel", daemon=True)
    _thread.start()


def stop() -> None:
    global _thread
    _stop.set()
    if _thread is not None:
        _thread.join(timeout=3)
    _thread = None
