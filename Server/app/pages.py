"""Hai trang web nhỏ: trang mời vào phòng (/j/123456) và trang quản trị (/admin)."""
import json
from datetime import datetime, timedelta, timezone
from html import escape
from urllib.parse import quote

from .rooms import ASSIGNMENT, CLOSED, FINISHED, LIVE, PLAYING, WAITING

PACKAGE = "com.nhom5.runemathmage"
VN = timezone(timedelta(hours=7))

_STYLE = """
:root{--bg:#2a1f63;--panel:#4337a0;--card:#2b2673;--gold:#ffd54d;--ink:#fff;--soft:#d9d6ff;--line:#7c6fe0}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);
font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
a{color:var(--gold)}
.wrap{max-width:1100px;margin:0 auto;padding:24px 16px}
.panel{background:var(--panel);border:3px solid var(--gold);border-radius:28px;padding:24px;box-shadow:0 8px 0 #1a1340}
h1{color:var(--gold);margin:0 0 8px;font-size:30px;text-shadow:0 3px 0 #1a1340}
.muted{color:var(--soft)}
.code{font-size:56px;font-weight:800;letter-spacing:8px;background:var(--card);border:2px solid var(--line);
border-radius:20px;padding:12px 20px;display:inline-block;margin:16px 0}
.btn{display:inline-block;background:var(--gold);color:#3a2370;font-weight:800;font-size:22px;padding:16px 34px;
border-radius:999px;text-decoration:none;box-shadow:0 5px 0 #b98a16;margin:8px 4px}
table{width:100%;border-collapse:collapse;margin:12px 0 4px;font-size:14px}
th,td{padding:7px 8px;border-bottom:1px solid var(--line);text-align:left;vertical-align:top}
th{color:var(--gold)}
.tag{display:inline-block;padding:2px 10px;border-radius:999px;background:var(--card);border:1px solid var(--line)}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin:16px 0}
.stat{background:var(--card);border:2px solid var(--line);border-radius:18px;padding:12px 16px}
.stat b{display:block;font-size:30px;color:var(--gold)}
.scroll{overflow-x:auto}
.nav{display:flex;gap:8px;flex-wrap:wrap;margin:0 0 16px}
.nav a{padding:8px 18px;border-radius:999px;background:var(--card);border:2px solid var(--line);text-decoration:none;font-weight:700}
.nav a.on{background:var(--gold);color:#3a2370;border-color:var(--gold)}
.flash{padding:12px 16px;border-radius:16px;margin:0 0 16px;font-weight:600}
.flash.ok{background:#1f6b45;border:2px solid #4fd18b}.flash.bad{background:#7a1f2b;border:2px solid #ff7a8a}
input,select{font:inherit;padding:8px 12px;border-radius:12px;border:2px solid var(--line);background:#1e1a55;color:var(--ink)}
button,.b{font:inherit;font-weight:700;padding:8px 16px;border-radius:999px;border:0;background:var(--gold);color:#3a2370;
cursor:pointer;text-decoration:none;display:inline-block}
button.ghost,.b.ghost{background:var(--card);color:var(--ink);border:2px solid var(--line)}
button.danger{background:#e2475b;color:#fff}
form.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:8px 0}
.cols{display:grid;grid-template-columns:repeat(auto-fit,minmax(320px,1fr));gap:16px;margin-top:16px}
.box{background:var(--card);border:2px solid var(--line);border-radius:20px;padding:16px}
.box h2{margin:0 0 8px;font-size:19px;color:var(--gold)}
.kv{display:grid;grid-template-columns:170px 1fr;gap:6px 12px}.kv span:nth-child(odd){color:var(--soft)}
.pw{font-size:30px;font-weight:800;letter-spacing:3px;background:#1e1a55;border:2px dashed var(--gold);border-radius:14px;
padding:8px 18px;display:inline-block;margin:6px 0;user-select:all}
h2{color:var(--gold)}
.avatar{width:64px;height:64px;border-radius:50%;background:var(--gold);color:#3a2370;font-size:30px;font-weight:800;
display:flex;align-items:center;justify-content:center;flex:none}
"""


def _page(title: str, body: str) -> str:
    return (f'<!doctype html><html lang="vi"><head><meta charset="utf-8">'
            f'<meta name="viewport" content="width=device-width,initial-scale=1">'
            f'<title>{escape(title)}</title><style>{_STYLE}</style></head><body><div class="wrap">{body}</div></body></html>')


def _when(ms: int) -> str:
    if not ms:
        return "—"
    return datetime.fromtimestamp(ms / 1000, VN).strftime("%H:%M %d/%m/%Y")


when = _when


def stamp(ms: int) -> str:
    return datetime.fromtimestamp(ms / 1000, VN).strftime("%Y%m%d_%H%M")


def _ago(ms: int, now: int) -> str:
    if not ms:
        return "chưa bao giờ"
    d = max(0, now - ms) // 1000
    if d < 60:
        return "vừa xong"
    if d < 3600:
        return f"{d // 60} phút trước"
    if d < 86400:
        return f"{d // 3600} giờ trước"
    return f"{d // 86400} ngày trước"


def nav(active: str) -> str:
    items = [("rooms", "/admin", "Phòng học & chơi thường"), ("accounts", "/admin/accounts", "Tài khoản"),
             ("docs", "/docs", "Tài liệu API")]
    return '<div class="nav">' + "".join(
        f'<a href="{u}" class="{"on" if k == active else ""}">{t}</a>' for k, u, t in items) + "</div>"


def _flash_html(flash) -> str:
    if not flash:
        return ""
    msg, ok = flash
    return f'<div class="flash {"ok" if ok else "bad"}">{escape(msg)}</div>'


def _state(r) -> str:
    if r.state == CLOSED:
        return "Đã đóng"
    if r.kind == ASSIGNMENT:
        return "Đang mở nhận bài"
    return {WAITING: "Đang chờ học sinh", PLAYING: "Đang thi đấu", FINISHED: "Xong ván"}.get(r.state, "?")


def join_page(code: str, r, base: str = "", web: bool = False) -> str:
    if r is None:
        return _page("Không tìm thấy phòng", '<div class="panel"><h1>Không tìm thấy phòng</h1>'
                     f'<p class="muted">Không có phòng nào mang mã <b>{escape(code)}</b>. Hỏi lại cô/thầy mã phòng nhé.</p></div>')
    spaced = r.code[:3] + " " + r.code[3:]
    query = "?server=" + quote(base, safe="") if base else ""
    deep = f"runemathmage://join/{r.code}{query}"
    # Máy chưa cài app → mở bản web của game ngay trên máy chủ, game đọc mã phòng trong địa chỉ:
    # chưa đăng nhập thì hiện màn Đăng nhập (có nút chơi không cần tài khoản), xong vào thẳng phòng.
    play = f"{base}/play/?r=join/{r.code}" + ("&server=" + quote(base, safe="") if base else "") if web and base else ""
    fallback = f";S.browser_fallback_url={quote(play, safe='')}" if play else ""
    intent = f"intent://join/{r.code}{query}#Intent;scheme=runemathmage;package={PACKAGE}{fallback};end"
    closed = r.state == CLOSED
    note = ("Phòng này đã đóng." if closed else
            f"Hạn nộp: {_when(r.closes_at_ms)}" if r.kind == ASSIGNMENT else "Phòng chơi trực tiếp cùng cả lớp.")
    hint = ("Điện thoại Android có cài game thì mở bằng app, máy khác mở game ngay trên trình duyệt." if play else
            "Chưa tự mở? Mở game <b>Rune Quiz Arena</b> → <b>Phòng học</b> → <b>Học sinh</b>, nhập mã ở trên.")
    # Android: intent (có app → mở app, không có → bản web). Máy khác (máy tính, iPhone): không có app → bản web luôn.
    other = json.dumps(play or deep)
    buttons = "" if closed else (
        f'<a class="btn" href="{escape(intent)}" id="open">MỞ GAME</a>'
        f'<p class="muted">{hint}</p>'
        f'<script>if(!/Android/i.test(navigator.userAgent))document.getElementById("open").href={other};</script>')
    return _page(f"Vào phòng {r.title}", f"""
<div class="panel" style="text-align:center">
  <p class="muted" style="margin:0">Rune Quiz Arena · Phòng học</p>
  <h1>{escape(r.title)}</h1>
  <p class="muted">{escape(r.teacher)} · {"Trực tiếp" if r.kind == LIVE else "Giao bài"}</p>
  <div class="code">{spaced}</div>
  <p>{escape(note)}</p>
  {buttons}
</div>""")


def admin_page(rooms, now: int, db_name: str, aio: dict | None = None, public_url: str = "", tunnel_ok=None,
               solo_online=None, solo_recent=None, solo_totals=None) -> str:
    players = sum(len(r.players) for r in rooms)
    open_n = sum(1 for r in rooms if r.state != CLOSED)
    rows = []
    for r in rooms:
        ps = sorted(r.players, key=lambda p: (-p.score, p.seconds))
        board = ", ".join(f"{escape(p.name)} ({p.score})" for p in ps[:8]) or '<span class="muted">chưa có</span>'
        if len(ps) > 8:
            board += f" … +{len(ps) - 8}"
        rows.append(
            f"<tr><td><b>{r.code}</b></td><td>{escape(r.title)}<br><span class='muted'>{escape(r.teacher)}</span></td>"
            f"<td>{'Trực tiếp' if r.kind == LIVE else 'Giao bài'}</td><td><span class='tag'>{_state(r)}</span></td>"
            f"<td>{r.question_count}</td><td>{len(r.players)}</td><td>{board}</td>"
            f"<td>{_when(r.created_ms)}</td><td>{_when(r.closes_at_ms) if r.kind == ASSIGNMENT else '—'}</td></tr>")
    aio = aio or {}
    if aio.get("enabled"):
        dash = f"https://io.adafruit.com/{quote(aio['user'])}/dashboards/rune-math-mage"
        aio_html = (f'<p>Adafruit IO: <span class="tag">đang nối</span> tài khoản <b>{escape(aio["user"])}</b> · '
                    f'đã gửi {aio.get("sent", 0)} lần · <a href="{escape(dash)}" target="_blank">Mở dashboard</a>'
                    + (f'<br><span class="muted">Lỗi gần nhất: {escape(aio["lastError"])}</span>' if aio.get("lastError") else "")
                    + '</p>')
    else:
        aio_html = '<p class="muted">Adafruit IO: chưa bật (đặt biến AIO_USERNAME và AIO_KEY).</p>'
    if public_url:
        aio_html += (f'<p>Địa chỉ công khai (Cloudflare Tunnel): <a href="{escape(public_url)}/docs" target="_blank">'
                     f'<b>{escape(public_url)}</b></a></p>')
        if tunnel_ok is False:
            aio_html += ('<div class="panel" style="background:#7a1f2b;margin:8px 0">Địa chỉ này đang <b>không vào được</b> từ Internet '
                         '(tunnel tạm của Cloudflare đã hết hạn). Trên máy tính chạy: <code>docker compose restart tunnel</code></div>')
    table = "".join(rows) or '<tr><td colspan="9" class="muted">Chưa có phòng nào.</td></tr>'
    return _page("Quản trị phòng học", f"""
{nav("rooms")}
<div class="panel">
  <h1>Quản trị phòng học</h1>
  <p class="muted">Dữ liệu đọc trực tiếp từ cơ sở dữ liệu {escape(db_name)} trên máy chủ · {_when(now)} (giờ Việt Nam) ·
  <a href="/docs">Tài liệu API</a></p>
  {aio_html}
  <div class="grid">
    <div class="stat"><b>{len(rooms)}</b>phòng</div>
    <div class="stat"><b>{open_n}</b>đang mở</div>
    <div class="stat"><b>{players}</b>lượt học sinh</div>
  </div>
  <div class="scroll"><table>
    <tr><th>Mã</th><th>Phòng</th><th>Kiểu</th><th>Trạng thái</th><th>Số câu</th><th>Học sinh</th>
    <th>Bảng điểm</th><th>Tạo lúc</th><th>Hạn nộp</th></tr>
    {table}
  </table></div>
</div>
{_solo_html(now, solo_online or [], solo_recent or [], solo_totals or {})}""")


_MODE_VI = {"menu": "Ở sảnh", "battle": "Đang đánh trận", "room": "Trong phòng học"}


def _solo_html(now: int, online: list, recent: list, totals: dict) -> str:
    """Khung "Chơi thường": ai đang mở game, các trận thường gần đây (máy chủ giữ trong bộ nhớ)."""
    on_rows = "".join(
        f"<tr><td>{escape(d.get('name', ''))}</td><td>{_MODE_VI.get(d.get('mode'), '')}</td>"
        f"<td>{escape(d.get('platform', ''))}</td><td>{_when(d.get('since', now))}</td></tr>" for d in online
    ) or '<tr><td colspan="4" class="muted">Chưa có ai đang mở game.</td></tr>'
    rec_rows = "".join(
        f"<tr><td>{_when(r['ms'])}</td><td>{escape(r['name'])}</td><td>{escape(r['set']) or '—'}</td>"
        f"<td><span class='tag'>{'Thắng' if r['victory'] else 'Thua'}</span></td><td>{r['bosses']}/{r['bossCount']}</td>"
        f"<td>{r['correct']}/{r['answered']}</td><td><b>{r['score']}</b></td><td>{r['stars']}</td>"
        f"<td>{r['seconds'] // 60}:{r['seconds'] % 60:02d}</td><td>{escape(r['platform'])}</td></tr>" for r in recent
    ) or '<tr><td colspan="10" class="muted">Chưa có trận nào từ lúc máy chủ bật.</td></tr>'
    matches, wins = totals.get("matches", 0), totals.get("wins", 0)
    return f"""
<div class="panel">
  <h1>Chơi thường (không vào phòng)</h1>
  <p class="muted">Game gửi lên khi đang mở và mỗi khi chơi xong một trận. Máy chủ giữ trong bộ nhớ, khởi động lại thì xoá.</p>
  <div class="grid">
    <div class="stat"><b>{len(online)}</b>đang mở game</div>
    <div class="stat"><b>{matches}</b>trận đã chơi</div>
    <div class="stat"><b>{wins}</b>trận thắng</div>
  </div>
  <h2>Đang mở game</h2>
  <div class="scroll"><table>
    <tr><th>Tên</th><th>Đang ở</th><th>Nền tảng</th><th>Mở từ</th></tr>
    {on_rows}
  </table></div>
  <h2>Trận gần đây</h2>
  <div class="scroll"><table>
    <tr><th>Lúc</th><th>Tên</th><th>Bộ câu hỏi</th><th>Kết quả</th><th>Boss</th><th>Đúng</th><th>Điểm</th><th>Sao</th><th>Thời gian</th><th>Nền tảng</th></tr>
    {rec_rows}
  </table></div>
</div>"""


def import_page(token: str, ok: bool) -> str:
    """Trang tải file đề Word/Excel (mở từ nút "Nhập từ file" trong game). Gửi file thẳng bằng fetch, không cần form multipart."""
    if not ok:
        body = ('<div class="panel"><h1>Mã nhập file đã hết hạn</h1>'
                '<p class="muted">Quay lại game, bấm <b>Tải file lên</b> để lấy trang mới nhé.</p></div>')
        return _page("Nhập đề từ file", body)
    t = escape(token)
    body = f"""
<div class="panel">
  <h1>Nhập đề từ file Word / Excel</h1>
  <p class="muted">Chọn file đề trắc nghiệm. Máy chủ tự tách câu hỏi, phương án và đáp án đúng, rồi gửi vào game.</p>
  <label id="drop" class="drop">
    <input id="file" type="file" accept=".docx,.xlsx,application/vnd.openxmlformats-officedocument.wordprocessingml.document,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" hidden>
    <span class="big">📄 Bấm để chọn file</span><br><span class="muted">hoặc kéo thả file Word .docx / Excel .xlsx vào đây (tối đa 8 MB)</span>
  </label>
  <div id="msg"></div>
  <div id="out"></div>
</div>
<div class="panel" style="margin-top:18px">
  <h2 style="color:var(--gold);margin:0 0 6px">Cách soạn file Word</h2>
  <div class="paper">
    <b>Câu 1:</b> 6 × 7 = ?<br>A. 36 &nbsp;&nbsp; <b>B. 42</b> &nbsp;&nbsp; C. 48 &nbsp;&nbsp; D. 49<br><br>
    <b>Câu 2:</b> Một tuần lễ có mấy ngày?<br>A. 5<br>B. 6<br>C. 7<br>D. 8<br>Đáp án: C<br><br>
    <b>Câu 3:</b> 24 : 4 = ?<br>Đáp án: 6 <i>(câu tự luận: một chữ số 0–9)</i>
  </div>
  <ul class="muted">
    <li>Mỗi câu bắt đầu bằng <b>Câu 1:</b>, <b>Câu 2:</b>… (hoặc <b>1.</b>, <b>2.</b>…), có đủ 4 phương án <b>A. B. C. D.</b></li>
    <li>Đáp án đúng: <b>in đậm</b>, <u>gạch chân</u>, <span style="color:#ff8a8a">tô màu</span>, thêm dấu <b>*</b> trước chữ cái,
        ghi dòng <b>Đáp án: B</b>, hoặc bảng đáp án cuối file (<b>1.B 2.A 3.D…</b>).</li>
    <li><b>Excel:</b> mỗi dòng một câu, các cột <b>Đề bài | A | B | C | D | Đáp án</b> (câu tự luận để trống A–D, đáp án là một chữ số 0–9).</li>
    <li><b>Tuỳ chọn:</b> thêm cột <b>Mức độ</b> (Nhận biết / Thông hiểu / Vận dụng, hoặc 1 / 2 / 3) và <b>Mạch kiến thức</b> để game chia câu dễ → khó theo từng boss.</li>
    <li>Câu có hình minh hoạ sẽ được bỏ qua (game chưa hiện hình từ file). Câu thiếu phương án hoặc chưa đánh dấu đáp án cũng được bỏ qua.</li>
  </ul>
  <a class="btn small" href="/nhap/mau.docx">Tải file Word mẫu</a> <a class="btn small" href="/nhap/mau.xlsx">Tải file Excel mẫu</a> <a class="btn small" href="/nhap/mau_phan_bac.xlsx">Excel mẫu có phân bậc</a>
</div>
<style>
.drop{{display:block;text-align:center;border:3px dashed var(--line);border-radius:22px;padding:34px 16px;margin:18px 0;
background:var(--card);cursor:pointer}}.drop.hot{{border-color:var(--gold)}}
.big{{font-size:24px;font-weight:800;color:var(--gold)}}
.paper{{background:#fff7e3;color:#3a2a70;border-radius:16px;padding:14px 18px;line-height:1.55;margin:10px 0}}
.btn.small{{font-size:17px;padding:10px 22px}}
.ok{{background:#1f6b45;border-radius:14px;padding:12px 16px;margin:10px 0}}
.bad{{background:#7a1f2b;border-radius:14px;padding:12px 16px;margin:10px 0}}
.q{{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:10px 14px;margin:8px 0}}
.q .r{{color:#7dffa8;font-weight:800}}
</style>
<script>
const token = {json.dumps(token)};
const input = document.getElementById('file'), drop = document.getElementById('drop');
const msg = document.getElementById('msg'), out = document.getElementById('out');
const esc = s => String(s).replace(/[&<>"]/g, c => ({{'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}}[c]));
input.onchange = () => input.files[0] && send(input.files[0]);
drop.ondragover = e => {{ e.preventDefault(); drop.classList.add('hot'); }};
drop.ondragleave = () => drop.classList.remove('hot');
drop.ondrop = e => {{ e.preventDefault(); drop.classList.remove('hot'); if (e.dataTransfer.files[0]) send(e.dataTransfer.files[0]); }};
async function send(f) {{
  out.innerHTML = ''; msg.innerHTML = '<div class="q">Đang đọc <b>' + esc(f.name) + '</b>…</div>';
  try {{
    const r = await fetch('/api/import/' + encodeURIComponent(token) + '/file?name=' + encodeURIComponent(f.name),
                          {{ method: 'POST', headers: {{ 'Content-Type': 'application/octet-stream' }}, body: f }});
    const d = await r.json();
    if (!r.ok) {{ msg.innerHTML = '<div class="bad">' + esc(d.detail || 'Không đọc được file.') + '</div>'; return; }}
    let h = d.count
      ? '<div class="ok">✔ Đã lấy được <b>' + d.count + '</b> câu' +
        '. <b>Quay lại game</b>: câu hỏi đã tự hiện ra để thầy cô xem lại.</div>'
      : '<div class="bad">Không lấy được câu hỏi nào. Xem hướng dẫn bên dưới rồi thử lại.</div>';
    if (!d.count && d.warnings && d.warnings.length) h += '<div class="q">' + d.warnings.map(esc).join('<br>') + '</div>';
    (d.set.questions || []).forEach((q, i) => {{
      h += '<div class="q"><b>Câu ' + (i + 1) + ':</b> ' + esc(q.prompt).replace(/\\n/g, '<br>') + '<br>';
      if (q.type === 1) h += q.options.map((o, k) => (k === q.answer ? '<span class="r">' : '<span>') + 'ABCD'[k] + '. ' + esc(o) + '</span>').join(' &nbsp; ');
      else h += 'Đáp án: <span class="r">' + q.answer + '</span>';
      h += '</div>';
    }});
    msg.innerHTML = ''; out.innerHTML = h;
  }} catch (e) {{ msg.innerHTML = '<div class="bad">Mất kết nối tới máy chủ. Thử lại nhé.</div>'; }}
}}
</script>"""
    return _page("Nhập đề từ file", body)


# ================================================================ quản trị tài khoản
def _csrf_field(token: str) -> str:
    return f'<input type="hidden" name="csrf" value="{escape(token)}">'


def accounts_page(accs, everyone, now: int, query: str, sort: str, rooms_by_owner: dict, admin_log: list,
                  csrf: str, flash, db_kind: str = "sqlite") -> str:
    from .accounts import SESSION_IDLE_MS, SORTS, character_name
    day = 86_400_000
    vn_midnight = (now + 7 * 3600_000) // day * day - 7 * 3600_000
    total = len(everyone)
    new_today = sum(1 for a in everyone if a.created_ms >= vn_midnight)
    active7 = sum(1 for a in everyone if a.last_login_ms and now - a.last_login_ms <= 7 * day)
    online = sum(1 for a in everyone if any(now - s.last_ms <= 10 * 60_000 for s in a.sessions))
    signed = sum(1 for a in everyone if any(now - s.last_ms <= SESSION_IDLE_MS for s in a.sessions))
    stars = sum(a.stars for a in everyone)
    owners = sum(1 for a in everyone if rooms_by_owner.get(a.owner_key))
    rows = []
    for i, a in enumerate(accs, 1):
        live = [s for s in a.sessions if now - s.last_ms <= SESSION_IDLE_MS]
        recent = any(now - s.last_ms <= 10 * 60_000 for s in live)
        dot = '<span class="tag" style="background:#1f6b45">đang dùng</span>' if recent else ""
        rows.append(
            f"<tr><td>{i}</td><td><a href='/admin/accounts/{escape(a.id)}'><b>{escape(a.username)}</b></a> {dot}</td>"
            f"<td>{escape(a.display_name)}</td><td style='white-space:nowrap'>⭐ {a.stars}</td><td>{escape(character_name(a.character))}</td>"
            f"<td>{rooms_by_owner.get(a.owner_key, 0)}</td><td>{len(live)}</td>"
            f"<td>{_when(a.created_ms)}</td><td>{_when(a.last_login_ms)}<br><span class='muted'>{_ago(a.last_login_ms, now)}</span></td>"
            f"<td><a class='b ghost' href='/admin/accounts/{escape(a.id)}'>Xem</a></td></tr>")
    empty = ("Không tìm thấy tài khoản nào khớp." if query else
             "Chưa có tài khoản nào. Đăng ký trong game (Sảnh → ô hồ sơ → Đăng ký) hoặc tạo thử ở khung bên dưới.")
    table = "".join(rows) or f'<tr><td colspan="10" class="muted">{empty}</td></tr>'
    sort_opts = "".join(f'<option value="{k}"{" selected" if k == sort else ""}>{escape(v[0])}</option>' for k, v in SORTS.items())
    log_html = "".join(f"<tr><td>{_when(ms)}</td><td>{escape(t)}</td></tr>" for ms, t in admin_log) \
        or '<tr><td colspan="2" class="muted">Chưa có thao tác nào từ lúc máy chủ bật.</td></tr>'
    backup = ('<a class="b ghost" href="/admin/export/database">Tải bản sao lưu database (.db)</a>'
              if db_kind == "sqlite" else
              '<a class="b ghost" href="/admin/export/database">Tải bản sao lưu database (.sql)</a>')
    db_note = ("SQLite (một file .db trong volume rune-data)" if db_kind == "sqlite" else
               "PostgreSQL 16 trong container <b>rune-db</b>. Xem bảng bằng DBeaver: localhost:5432, database <b>rune</b>, user <b>rune</b>")
    return _page("Quản trị tài khoản", f"""
{nav("accounts")}
{_flash_html(flash)}
<div class="panel">
  <h1>Tài khoản người chơi</h1>
  <p class="muted">Cơ sở dữ liệu: {db_note}.</p>
  <p class="muted">Lưu trong bảng <b>accounts</b> của database máy chủ. Mật khẩu chỉ lưu dạng băm scrypt (muối + mã băm),
  không ai xem được mật khẩu gốc. Mỗi lần đăng nhập trên một máy là một dòng trong bảng <b>account_sessions</b>. · {_when(now)}</p>
  <div class="grid">
    <div class="stat"><b>{total}</b>tài khoản</div>
    <div class="stat"><b>{new_today}</b>tạo hôm nay</div>
    <div class="stat"><b>{active7}</b>đăng nhập 7 ngày qua</div>
    <div class="stat"><b>{online}</b>đang dùng (10 phút)</div>
    <div class="stat"><b>{signed}</b>còn đăng nhập trên máy</div>
    <div class="stat"><b>{owners}</b>đã tạo phòng</div>
    <div class="stat"><b>⭐ {stars}</b>tổng sao</div>
  </div>
  <form class="row" method="get" action="/admin/accounts">
    <input name="q" value="{escape(query)}" placeholder="Tìm tên đăng nhập hoặc tên hiển thị" style="flex:1;min-width:220px">
    <select name="sort">{sort_opts}</select>
    <button>Lọc</button>
    {'<a class="b ghost" href="/admin/accounts">Bỏ lọc</a>' if query else ''}
  </form>
  <p class="muted">Đang hiện {len(accs)}/{total} tài khoản.</p>
  <div class="scroll"><table>
    <tr><th>#</th><th>Tên đăng nhập</th><th>Tên hiển thị</th><th>Sao</th><th>Nhân vật</th><th>Phòng đã tạo</th>
    <th>Máy đăng nhập</th><th>Ngày tạo</th><th>Đăng nhập gần nhất</th><th></th></tr>
    {table}
  </table></div>
</div>
<div class="cols">
  <div class="box">
    <h2>Tạo tài khoản hộ</h2>
    <p class="muted">Cho học sinh chưa tự đăng ký được. Để trống mật khẩu thì máy chủ tạo mật khẩu tạm, hiện một lần.</p>
    <form method="post" action="/admin/accounts/create">
      {_csrf_field(csrf)}
      <div class="row" style="display:flex;gap:8px;flex-wrap:wrap">
        <input name="username" placeholder="Tên đăng nhập (vd. minhanh)" required>
        <input name="displayName" placeholder="Tên hiển thị (vd. Minh Anh)">
        <input name="password" placeholder="Mật khẩu (để trống = tự tạo)">
        <button>Tạo tài khoản</button>
      </div>
    </form>
  </div>
  <div class="box">
    <h2>Xuất dữ liệu</h2>
    <p class="muted">CSV mở bằng Excel được (không có mật khẩu hay khoá). Bản sao lưu là toàn bộ database
    (.db cho SQLite, .sql gồm CREATE TABLE + INSERT cho PostgreSQL) — có mã băm mật khẩu và khoá chủ phòng, đừng gửi cho người ngoài.</p>
    <p><a class="b" href="/admin/export/accounts.csv">Tải danh sách tài khoản (Excel/CSV)</a></p>
    <p>{backup}</p>
  </div>
</div>
<div class="panel" style="margin-top:16px">
  <h1 style="font-size:22px">Nhật ký quản trị</h1>
  <p class="muted">Các thao tác trên trang này (cũng gửi lên dashboard Adafruit với nhãn [Quản trị]).</p>
  <div class="scroll"><table><tr><th>Lúc</th><th>Việc</th></tr>{log_html}</table></div>
</div>""")


def account_detail_page(acc, rooms, sessions, now: int, csrf: str, flash, new_password: str, log_lines: list) -> str:
    from .accounts import CHARACTERS, character_name
    from .rooms import LIVE as _LIVE
    initial = escape((acc.display_name or acc.username)[:1].upper())
    pw_html = ""
    if new_password:
        pw_html = f"""<div class="flash ok">Mật khẩu của <b>{escape(acc.username)}</b> (chỉ hiện lần này, chép lại để đưa cho người chơi):
<br><span class="pw">{escape(new_password)}</span><br>Người chơi đăng nhập trong game rồi tự đổi mật khẩu sau.</div>"""
    room_rows = "".join(
        f"<tr><td><b>{r.code[:3]} {r.code[3:]}</b></td><td>{escape(r.title)}</td><td>{'Trực tiếp' if r.kind == _LIVE else 'Giao bài'}</td>"
        f"<td><span class='tag'>{_state(r)}</span></td><td>{r.question_count}</td><td>{len(r.players)}</td><td>{_when(r.created_ms)}</td></tr>"
        for r in rooms) or '<tr><td colspan="7" class="muted">Chưa tạo phòng nào.</td></tr>'
    sess_rows = "".join(
        f"<tr><td><code>{s.token[:8]}…</code></td><td>{_when(s.created_ms)}</td><td>{_when(s.last_ms)}<br>"
        f"<span class='muted'>{_ago(s.last_ms, now)}</span></td><td><form method='post' action='/admin/accounts/{escape(acc.id)}/logout'>"
        f"{_csrf_field(csrf)}<input type='hidden' name='session' value='{s.token[:8]}'>"
        f"<button class='ghost'>Đăng xuất máy này</button></form></td></tr>"
        for s in sessions) or '<tr><td colspan="4" class="muted">Không còn máy nào đăng nhập.</td></tr>'
    char_opts = '<option value="">— chưa chọn —</option>' + "".join(
        f'<option value="{k}"{" selected" if k == acc.character else ""}>{escape(v)}</option>' for k, v in CHARACTERS.items())
    log_html = "".join(f"<tr><td>{_when(ms)}</td><td>{escape(t)}</td></tr>" for ms, t in log_lines) \
        or '<tr><td colspan="2" class="muted">Chưa có thao tác quản trị nào với tài khoản này.</td></tr>'
    aid = escape(acc.id)
    total_players = sum(len(r.players) for r in rooms)
    return _page(f"Tài khoản {acc.username}", f"""
{nav("accounts")}
<p><a href="/admin/accounts">← Danh sách tài khoản</a></p>
{_flash_html(flash)}
{pw_html}
<div class="panel">
  <div style="display:flex;gap:16px;align-items:center">
    <div class="avatar">{initial}</div>
    <div><h1 style="margin:0">{escape(acc.display_name)}</h1>
    <span class="muted">@{escape(acc.username)} · mã tài khoản {aid}</span></div>
  </div>
  <div class="grid">
    <div class="stat"><b>⭐ {acc.stars}</b>sao</div>
    <div class="stat"><b>{escape(character_name(acc.character))}</b>nhân vật đang dùng</div>
    <div class="stat"><b>{len(rooms)}</b>phòng đã tạo ({total_players} lượt vào)</div>
    <div class="stat"><b>{len(sessions)}</b>máy đang đăng nhập</div>
  </div>
  <div class="kv">
    <span>Tên đăng nhập</span><span><b>{escape(acc.username)}</b></span>
    <span>Tên hiển thị</span><span>{escape(acc.display_name)}</span>
    <span>Ngày tạo</span><span>{_when(acc.created_ms)} ({_ago(acc.created_ms, now)})</span>
    <span>Đăng nhập gần nhất</span><span>{_when(acc.last_login_ms)} ({_ago(acc.last_login_ms, now)})</span>
    <span>Mật khẩu</span><span class="muted">scrypt · muối {escape(acc.pw_salt[:6])}… · mã băm {escape(acc.pw_hash[:10])}… (không giải ngược được)</span>
    <span>Khoá chủ phòng</span><span class="muted">{escape(acc.owner_key[:6])}…{escape(acc.owner_key[-4:])} (ẩn bớt; game dùng để nhận ra phòng của tài khoản ở mọi máy)</span>
  </div>
</div>
<div class="cols">
  <div class="box">
    <h2>Sửa hồ sơ</h2>
    <form method="post" action="/admin/accounts/{aid}/update">
      {_csrf_field(csrf)}
      <div class="kv" style="grid-template-columns:120px 1fr;align-items:center">
        <span>Tên hiển thị</span><input name="displayName" value="{escape(acc.display_name)}" maxlength="40">
        <span>Số sao</span><input name="stars" type="number" min="0" value="{acc.stars}">
        <span>Nhân vật</span><select name="character">{char_opts}</select>
      </div>
      <p><button>Lưu thay đổi</button></p>
    </form>
  </div>
  <div class="box">
    <h2>Mật khẩu</h2>
    <p class="muted">Người chơi quên mật khẩu: đặt mật khẩu mới (để trống = tạo mật khẩu tạm). Mọi máy đang đăng nhập sẽ bị đăng xuất.</p>
    <form class="row" method="post" action="/admin/accounts/{aid}/password">
      {_csrf_field(csrf)}
      <input name="password" placeholder="Mật khẩu mới (6–72 ký tự)">
      <button>Đặt lại mật khẩu</button>
    </form>
  </div>
</div>
<div class="panel" style="margin-top:16px">
  <h1 style="font-size:22px">Máy đang đăng nhập</h1>
  <p class="muted">Mỗi dòng là một lần đăng nhập (bảng account_sessions). Không dùng 60 ngày thì tự hết hạn.</p>
  <div class="scroll"><table><tr><th>Mã phiên</th><th>Đăng nhập lúc</th><th>Dùng gần nhất</th><th></th></tr>{sess_rows}</table></div>
  <form method="post" action="/admin/accounts/{aid}/logout">{_csrf_field(csrf)}<button class="ghost">Đăng xuất khỏi mọi máy</button></form>
</div>
<div class="panel" style="margin-top:16px">
  <h1 style="font-size:22px">Phòng đã tạo</h1>
  <div class="scroll"><table><tr><th>Mã</th><th>Phòng</th><th>Kiểu</th><th>Trạng thái</th><th>Số câu</th><th>Học sinh</th><th>Tạo lúc</th></tr>{room_rows}</table></div>
</div>
<div class="cols">
  <div class="box">
    <h2>Lịch sử quản trị</h2>
    <div class="scroll"><table><tr><th>Lúc</th><th>Việc</th></tr>{log_html}</table></div>
  </div>
  <div class="box" style="border-color:#e2475b">
    <h2 style="color:#ff8a9a">Xoá tài khoản</h2>
    <p class="muted">Xoá hẳn tài khoản và mọi phiên đăng nhập, không khôi phục được. Các phòng đã tạo vẫn giữ lại.
    Gõ <b>{escape(acc.username)}</b> để xác nhận.</p>
    <form class="row" method="post" action="/admin/accounts/{aid}/delete">
      {_csrf_field(csrf)}
      <input name="confirm" placeholder="{escape(acc.username)}" autocomplete="off">
      <button class="danger">Xoá tài khoản</button>
    </form>
  </div>
</div>""")
