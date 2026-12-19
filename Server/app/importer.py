"""Đọc đề trắc nghiệm từ file Word (.docx) hoặc Excel (.xlsx), kiểu Azota / Quizizz: tự tách câu hỏi, phương án, đáp án đúng.

Cách soạn file (giáo viên):
    Câu 1: 5 + 3 = ?
    A. 7        B. 8        C. 9        D. 6        ← phương án cùng dòng hoặc mỗi phương án một dòng
Đáp án đúng nhận theo thứ tự ưu tiên:
    1. dấu * trước chữ cái:            *B. 8
    2. dòng "Đáp án: B" ngay dưới câu
    3. bảng đáp án cuối file:          ĐÁP ÁN  1.B  2.A  3.D ...  (dạng dòng hoặc dạng bảng Câu | 1 | 2 ... / Đáp án | B | A ...)
    4. định dạng: phương án DUY NHẤT được in đậm, gạch chân, tô màu chữ hoặc tô nền (highlight)
Câu tự luận (không có A–D): ghi "Đáp án: 7" (một chữ số 0–9, học sinh vẽ số).
Excel: mỗi dòng một câu, các cột Đề | A | B | C | D | Đáp án (có hoặc không có hàng tiêu đề).
    Tuỳ chọn thêm 2 cột: Mức độ (1/2/3, NB/TH/VD hoặc Nhận biết/Thông hiểu/Vận dụng) | Mạch kiến thức (hoặc Nhóm).
    File Word cũng nhận dòng "Mức độ: Thông hiểu" và "Mạch kiến thức: Chu vi" ngay dưới câu.
Câu có hình, câu thiếu phương án, câu không rõ đáp án → bỏ qua và báo lại để giáo viên sửa.

Kết quả có cùng dạng bộ câu hỏi của game (QuestionSet):
    {"title", "questions": [{"prompt","answer","type","options","image","level","conceptId"}], ...}
    level: 0 chưa phân bậc · 1 Nhận biết · 2 Thông hiểu · 3 Vận dụng; conceptId: "" = chưa gắn mạch.
"""
from __future__ import annotations

import io
import re
import unicodedata
import zipfile
from dataclasses import dataclass, field
from xml.etree import ElementTree as ET

MAX_BYTES = 8 * 1024 * 1024
MAX_QUESTIONS = 40
MAX_PROMPT = 400
MAX_OPTION = 120

W = "{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
M = "{http://schemas.openxmlformats.org/officeDocument/2006/math}"


class ImportError_(Exception):
    """Lỗi đọc file (câu báo tiếng Việt cho giáo viên)."""


# ======================================================================== đoạn văn có đánh dấu từng kí tự
@dataclass
class Para:
    text: str = ""
    mask: list = field(default_factory=list)   # True = kí tự đó được in đậm / gạch chân / tô màu
    image: bool = False

    def add(self, s: str, marked: bool):
        self.text += s
        self.mask.extend([marked] * len(s))


def _on(el, attr="val") -> bool:
    """<w:b/> = bật; <w:b w:val="0|false|none"/> = tắt."""
    if el is None:
        return False
    v = (el.get(W + attr) or "").lower()
    return v not in ("0", "false", "none", "off")


def _dark(hexcol: str) -> bool:
    hexcol = (hexcol or "").strip().lower()
    if hexcol in ("", "auto", "000000", "windowtext"):
        return True
    try:
        r, g, b = int(hexcol[0:2], 16), int(hexcol[2:4], 16), int(hexcol[4:6], 16)
    except ValueError:
        return True
    # đen / xám (đậm hay nhạt) = chữ thường, không phải tô màu đáp án (dòng ghi chú xám như "Chúc bạn làm bài tốt!")
    return max(r, g, b) - min(r, g, b) < 40


def _run_marked(rpr) -> bool:
    if rpr is None:
        return False
    if _on(rpr.find(W + "b")) or _on(rpr.find(W + "bCs")):
        return True
    u = rpr.find(W + "u")
    if u is not None and (u.get(W + "val") or "single").lower() != "none":
        return True
    c = rpr.find(W + "color")
    if c is not None and not _dark(c.get(W + "val")):
        return True
    h = rpr.find(W + "highlight")
    if h is not None and (h.get(W + "val") or "").lower() not in ("", "none"):
        return True
    shd = rpr.find(W + "shd")
    if shd is not None and (shd.get(W + "fill") or "auto").lower() not in ("auto", "ffffff", ""):
        return True
    st = rpr.find(W + "rStyle")
    if st is not None and (st.get(W + "val") or "").lower() in ("strong", "bold"):
        return True
    return False


def _docx_para(p) -> Para:
    out = Para()
    for el in p.iter():
        tag = el.tag
        if tag == W + "r":
            marked = _run_marked(el.find(W + "rPr"))
            for ch in el:
                if ch.tag == W + "t":
                    out.add(ch.text or "", marked)
                elif ch.tag == W + "tab":
                    out.add("\t", False)
                elif ch.tag in (W + "br", W + "cr"):
                    out.add("\n", False)
                elif ch.tag in (W + "drawing", W + "pict", W + "object"):
                    out.image = True
        elif tag == M + "t":          # công thức toán (Equation): lấy phần chữ
            out.add(el.text or "", False)
        elif tag in (W + "drawing", W + "pict", W + "object"):
            out.image = True
    return out


def docx_paragraphs(data: bytes) -> list[Para]:
    try:
        z = zipfile.ZipFile(io.BytesIO(data))
        xml = z.read("word/document.xml")
    except (zipfile.BadZipFile, KeyError):
        raise ImportError_("File Word bị lỗi hoặc là định dạng .doc cũ. Mở bằng Word rồi lưu lại thành .docx nhé.")
    root = ET.fromstring(xml)
    body = root.find(W + "body")
    paras: list[Para] = []

    def walk(container):
        for el in container:
            if el.tag == W + "p":
                paras.append(_docx_para(el))
            elif el.tag == W + "tbl":
                for tr in el.iter(W + "tr"):
                    cells = []
                    for tc in tr.findall(W + "tc"):
                        cp = Para()
                        for k, p in enumerate(tc.iter(W + "p")):
                            sub = _docx_para(p)
                            if k:
                                cp.add(" ", False)
                            cp.add(sub.text, False)
                            cp.mask[len(cp.mask) - len(sub.text):] = sub.mask
                            cp.image |= sub.image
                        cells.append(cp)
                    # một hàng bảng = một dòng, các ô cách nhau bằng tab (bảng phương án A | B | C | D vẫn tách được)
                    row = Para()
                    for k, c in enumerate(cells):
                        if k:
                            row.add("\t", False)
                        row.text += c.text
                        row.mask.extend(c.mask)
                        row.image |= c.image
                    paras.append(row)
            elif el.tag == W + "sdt":
                content = el.find(W + "sdtContent")
                if content is not None:
                    walk(content)

    walk(body if body is not None else root)
    return paras


# ======================================================================== Excel (.xlsx)
S = "{http://schemas.openxmlformats.org/spreadsheetml/2006/main}"
_HEAD_PROMPT = re.compile(r"^(đề|de|câu hỏi|cau hoi|nội dung|noi dung|question|đề bài)", re.I)
_HEAD_ANSWER = re.compile(r"^(đáp án|dap an|đa|answer|key|đáp án đúng)", re.I)
_HEAD_OPT = re.compile(r"^(?:phương án|phuong an|pa|đáp án|option)?\s*([A-Da-d])\s*$", re.I)
_HEAD_LEVEL = re.compile(r"^(mức độ|muc do|mức|cấp độ|cap do|level|bậc)", re.I)
_HEAD_CONCEPT = re.compile(r"^(mạch kiến thức|mach kien thuc|mạch|nhóm|nhom|chủ đề con|concept)", re.I)


def _fold(s: str) -> str:
    """Bỏ dấu tiếng Việt, chữ thường (đ → d)."""
    s = unicodedata.normalize("NFD", s or "").replace("đ", "d").replace("Đ", "D")
    return "".join(ch for ch in s if unicodedata.category(ch) != "Mn").lower().strip()


def parse_level(text: str) -> int:
    """Mức độ: 1/2/3, NB/TH/VD hoặc Nhận biết/Thông hiểu/Vận dụng (có hoặc không dấu). Không nhận ra → 0."""
    t = re.sub(r"[^a-z0-9]", "", _fold(text))
    if t in ("1", "nb", "nhanbiet", "biet", "muc1"):
        return 1
    if t in ("2", "th", "thonghieu", "hieu", "muc2"):
        return 2
    if t in ("3", "vd", "vandung", "muc3", "vdc", "vandungcao", "4"):
        return 3
    return 0


def concept_id(text: str) -> str:
    """Tên mạch kiến thức → mã gọn ("Chu vi HCN" → "chu_vi_hcn")."""
    return re.sub(r"[^a-z0-9]+", "_", _fold(text)).strip("_")[:40]


def _col_index(ref: str) -> int:
    n = 0
    for ch in ref:
        if ch.isalpha():
            n = n * 26 + (ord(ch.upper()) - 64)
        else:
            break
    return n - 1


def xlsx_rows(data: bytes) -> list[list[str]]:
    """Các dòng của trang tính đầu tiên (giá trị dạng chữ)."""
    try:
        z = zipfile.ZipFile(io.BytesIO(data))
        names = z.namelist()
    except zipfile.BadZipFile:
        raise ImportError_("File Excel bị lỗi hoặc là định dạng .xls cũ. Mở bằng Excel rồi lưu lại thành .xlsx nhé.")
    shared = []
    if "xl/sharedStrings.xml" in names:
        for si in ET.fromstring(z.read("xl/sharedStrings.xml")).iter(S + "si"):
            shared.append("".join(t.text or "" for t in si.iter(S + "t")))
    sheets = sorted(n for n in names if re.match(r"xl/worksheets/sheet\d+\.xml$", n))
    if not sheets:
        raise ImportError_("Không thấy trang tính nào trong file Excel.")
    first = "xl/worksheets/sheet1.xml" if "xl/worksheets/sheet1.xml" in sheets else sheets[0]
    rows = []
    for row in ET.fromstring(z.read(first)).iter(S + "row"):
        cells = {}
        for c in row.findall(S + "c"):
            kind = c.get("t", "")
            if kind == "inlineStr":
                val = "".join(t.text or "" for t in c.iter(S + "t"))
            else:
                v = c.find(S + "v")
                val = v.text if v is not None and v.text is not None else ""
                if kind == "s" and val.isdigit() and int(val) < len(shared):
                    val = shared[int(val)]
                elif kind in ("", "n") and re.fullmatch(r"-?\d+\.0+", val):
                    val = val.split(".")[0]
            cells[_col_index(c.get("r", "A1"))] = val.strip()
        if cells and any(cells.values()):
            rows.append([cells.get(i, "") for i in range(max(cells) + 1)])
    return rows


def xlsx_paragraphs(data: bytes) -> list[Para]:
    """Mỗi dòng Excel một câu: Đề | A | B | C | D | Đáp án (hàng tiêu đề tuỳ chọn, cột STT ở đầu tuỳ chọn).
    Đổi thành các dòng "Câu n: … / A. … / Đáp án: X" để dùng chung bộ tách câu với file Word."""
    rows = xlsx_rows(data)
    if not rows:
        raise ImportError_("File Excel trống.")
    prompt_col, opt_cols, ans_col, level_col, concept_col = None, {}, None, None, None
    head = [h.strip() for h in rows[0]]
    for i, h in enumerate(head):
        if level_col is None and _HEAD_LEVEL.match(h):
            level_col = i
        elif concept_col is None and _HEAD_CONCEPT.match(h):
            concept_col = i
        elif prompt_col is None and _HEAD_PROMPT.match(h):
            prompt_col = i
        elif ans_col is None and _HEAD_ANSWER.match(h) and not _HEAD_OPT.match(h):
            ans_col = i
        else:
            m = _HEAD_OPT.match(h)
            if m:
                opt_cols[m.group(1).upper()] = i
    body = rows[1:] if prompt_col is not None else rows
    if prompt_col is None:   # không có tiêu đề: [STT] Đề A B C D Đáp án
        first_nums = all(r and re.fullmatch(r"\d{1,3}", r[0] or "") for r in body[:10] if r)
        start = 1 if first_nums else 0
        prompt_col = start
        opt_cols = {L: start + 1 + k for k, L in enumerate("ABCD")}
        ans_col = start + 5
        level_col, concept_col = start + 6, start + 7   # 2 cột tuỳ chọn sau Đáp án (không có thì bỏ qua)
    paras = []
    for n, r in enumerate(body, 1):
        get = lambda i: (r[i] if i is not None and i < len(r) else "").strip()
        prompt = get(prompt_col)
        if not prompt:
            continue
        lines = [f"Câu {n}: {prompt}"]
        for L in "ABCD":
            t = get(opt_cols.get(L))
            if t:
                star = t.startswith("*")
                lines.append(("*" if star else "") + f"{L}. {t.lstrip('*').strip()}")
        ans = get(ans_col)
        if ans:
            lines.append(f"Đáp án: {ans}")
        lv = parse_level(get(level_col))
        if lv:
            lines.append(f"Mức độ: {lv}")
        concept = get(concept_col)
        if concept:
            lines.append(f"Mạch kiến thức: {concept}")
        for line in lines:
            p = Para()
            p.add(line, False)
            paras.append(p)
    return paras


# ======================================================================== tách câu hỏi
_Q = re.compile(r"^\s*(?:câu|cau|bài|bai|question|q)\s*(\d{1,3})\s*[:.)\-–]?\s*", re.I)
_QNUM = re.compile(r"^\s*(\d{1,3})\s*[.)]\s+(?=\S)")
_ANS = re.compile(r"^\s*(?:đáp\s*án|dap\s*an|đáp\s*số|đa|answer|key)\s*(?:đúng)?\s*[:.\-–]?\s*(?:là\s*)?([A-Da-d]|\d+)\s*[.)]?\s*$", re.I)
_KEY_HEAD = re.compile(r"^\s*(?:bảng\s*)?(?:đáp\s*án|dap\s*an|answer\s*key|key)\s*[:.]?\s*$", re.I)
_KEY_NUMS = re.compile(r"^\s*(?:câu|cau)\s*[:.]?((?:[\s\t|]+\d{1,3})+)\s*$", re.I)
_KEY_LETTERS = re.compile(r"^\s*(?:đáp\s*án|dap\s*an|đa)\s*[:.]?((?:[\s\t|]+[A-Da-d])+)\s*$", re.I)
_LEVEL_LINE = re.compile(r"^\s*(?:mức\s*độ|muc\s*do|cấp\s*độ|cap\s*do|level)\s*[:.\-–]\s*(.+?)\s*$", re.I)
_CONCEPT_LINE = re.compile(r"^\s*(?:mạch\s*kiến\s*thức|mach\s*kien\s*thuc|nhóm|nhom|concept)\s*[:.\-–]\s*(.+?)\s*$", re.I)
_KEY_PAIR = re.compile(r"(?:câu\s*)?(\d{1,3})\s*[.:\-–)]?\s*([A-Da-d])(?![\wÀ-ỹ])", re.I)


def _option_starts(text: str, first_letter: str):
    """Vị trí các nhãn phương án theo đúng thứ tự (A → B → C → D) trong một dòng. Trả về [(letter, start, label_end, star)]."""
    found = []
    letter = first_letter
    pos = 0
    while letter <= "D":
        pat = re.compile(r"(?:(?<=^)|(?<=[\s\t]))(\*?)\s*(" + letter + r"|" + letter.lower() + r")\s*[.)]\s*", re.M)
        m = pat.search(text, pos)
        if not m:
            break
        if m.group(2).islower() and text[m.end(2):m.end(2) + 1] != ")":   # "a." dễ trùng chữ thường → chỉ nhận "a)"
            pos = m.end()
            continue
        found.append((letter, m.start(), m.end(), bool(m.group(1))))
        pos = m.end()
        letter = chr(ord(letter) + 1)
    return found


@dataclass
class _Opt:
    text: str = ""
    mask: list = field(default_factory=list)
    star: bool = False
    label_mask: list = field(default_factory=list)


@dataclass
class _Question:
    number: int
    prompt: str = ""
    opts: list = field(default_factory=list)
    answer: str = ""
    image: bool = False
    level: int = 0
    concept: str = ""


def _clean(s: str) -> str:
    s = s.replace("\t", " ").replace(" ", " ")
    s = re.sub(r"[ ]{2,}", " ", s)
    s = "\n".join(line.strip() for line in s.split("\n"))
    return s.strip()


def _ratio(mask) -> float:
    n = sum(1 for m in mask if m is not None)
    return sum(1 for m in mask if m) / n if n else 0.0


def parse(paras: list[Para], filename: str = "") -> dict:
    questions: list[_Question] = []
    key: dict[int, str] = {}
    title = ""
    cur: _Question | None = None
    in_key = False
    key_nums: list[int] = []
    opt_para = None        # đoạn văn chứa phương án vừa thêm (để biết dòng sau có phải viết tiếp phương án đó không)

    for para in paras:
        for line_text, line_mask in _split_lines(para):
            text = line_text
            if not text.strip():
                continue
            # bảng đáp án dạng hàng: "Câu | 1 | 2 | 3" rồi "Đáp án | B | A | C"
            km = _KEY_NUMS.match(text)
            if km:
                key_nums = [int(n) for n in re.findall(r"\d+", km.group(1))]
                continue
            kl = _KEY_LETTERS.match(text)
            if kl and key_nums:
                for n, letter in zip(key_nums, re.findall(r"[A-Da-d]", kl.group(1))):
                    key[n] = letter.upper()
                key_nums = []
                continue
            # bảng đáp án cuối file
            if _KEY_HEAD.match(text):
                in_key = True
                continue
            pairs = _KEY_PAIR.findall(text)
            leftover = _KEY_PAIR.sub("", text)
            leftover = re.sub(r"(?i)câu|đáp\s*án|[\s|,;:.\-–]", "", leftover)
            if len(pairs) >= 2 and not leftover:
                for n, letter in pairs:
                    key[int(n)] = letter.upper()
                in_key = True
                continue
            if in_key and pairs and not leftover:
                for n, letter in pairs:
                    key[int(n)] = letter.upper()
                continue

            m = _ANS.match(text)
            if m and cur is not None:
                cur.answer = m.group(1).upper()
                continue
            # dòng tuỳ chọn ngay dưới câu: "Mức độ: Thông hiểu" · "Mạch kiến thức: Chu vi"
            m = _LEVEL_LINE.match(text)
            if m and cur is not None and parse_level(m.group(1)):
                cur.level = parse_level(m.group(1))
                continue
            m = _CONCEPT_LINE.match(text)
            if m and cur is not None and concept_id(m.group(1)):
                cur.concept = concept_id(m.group(1))
                continue

            qm = _Q.match(text) or (_QNUM.match(text) if not (cur and cur.opts and len(cur.opts) < 4) else None)
            if qm:
                in_key = False
                cur = _Question(number=int(qm.group(1)))
                questions.append(cur)
                rest_start = qm.end()
                text, line_mask = text[rest_start:], line_mask[rest_start:]
                cur.image |= para.image
                starts = _option_starts(text, "A")
                if starts and starts[0][1] > 0:
                    cur.prompt = text[:starts[0][1]]
                    _add_opts(cur, text, line_mask, starts)
                    opt_para = para
                else:
                    cur.prompt = text
                continue

            if cur is None:
                if not title:
                    title = _clean(text)[:60]
                continue
            cur.image |= para.image
            next_letter = chr(ord("A") + len(cur.opts)) if len(cur.opts) < 4 else None
            starts = _option_starts(text, next_letter) if next_letter else []
            if starts and starts[0][1] == 0 or (starts and text[:starts[0][1]].strip() in ("", "*")):
                _add_opts(cur, text, line_mask, starts)
                opt_para = para
            elif cur.opts and len(cur.opts) >= 4 and para is not opt_para:
                # Đã đủ A–D mà gặp đoạn văn mới không phải câu hỏi (vd. "Chúc bạn làm bài tốt!" cuối file): bỏ qua,
                # không nối vào phương án D
                continue
            elif cur.opts:
                o = cur.opts[-1]
                o.text += " " + text
                o.mask += [None] + list(line_mask)
            else:
                cur.prompt += "\n" + text

    # ---- thành câu hỏi của game
    result, warnings = [], []
    skipped = 0
    seen = set()
    for q in questions:
        label = f"Câu {q.number}"
        prompt = _clean(q.prompt)[:MAX_PROMPT]
        problem = None
        item = None
        if not prompt:
            problem = "không có đề bài"
        elif q.image:
            problem = "có hình minh hoạ (game chưa hiện được hình từ file)"
        elif q.opts:
            opts = [_clean(o.text)[:MAX_OPTION] for o in q.opts]
            if len(opts) != 4:
                problem = f"cần đủ 4 phương án A–D (đang có {len(opts)})"
            elif any(not o for o in opts):
                problem = "có phương án trống"
            else:
                correct, how = _pick_answer(q, key)
                if correct is None:
                    problem = how
                else:
                    item = {"prompt": prompt, "answer": correct, "type": 1, "options": opts, "image": "",
                            "level": q.level, "conceptId": q.concept}
        else:
            ans = q.answer or key.get(q.number, "")
            if ans.isdigit() and len(ans) == 1:
                item = {"prompt": prompt, "answer": int(ans), "type": 0, "options": [], "image": "",
                        "level": q.level, "conceptId": q.concept}
            elif ans.isdigit():
                problem = "đáp án tự luận phải là một chữ số 0–9"
            else:
                problem = "không thấy phương án A–D hay dòng \"Đáp án: …\""
        if item is not None:
            sig = (item["prompt"], tuple(item["options"]))
            if sig in seen:
                problem, item = "trùng với một câu phía trên", None
            else:
                seen.add(sig)
        if item is None:
            skipped += 1
            warnings.append(f"{label}: {problem}, đã bỏ qua.")
            continue
        if len(result) >= MAX_QUESTIONS:
            skipped += 1
            continue
        result.append(item)
    if len(result) == MAX_QUESTIONS and len(questions) > MAX_QUESTIONS:
        warnings.append(f"Mỗi phòng tối đa {MAX_QUESTIONS} câu, các câu sau đã bỏ bớt.")
    if not questions:
        warnings.append("Không tìm thấy câu hỏi nào. Mỗi câu cần bắt đầu bằng \"Câu 1:\", \"Câu 2:\"... hoặc \"1.\", \"2.\"...")

    stem = re.sub(r"\.(docx|xlsx)$", "", filename or "", flags=re.I).replace("_", " ").strip()
    return {
        "set": {"title": (title or stem or "Bộ câu hỏi nhập từ file")[:60], "teacher": "", "questions": result,
                "shuffleQuestions": True, "shuffleOptions": True},
        "count": len(result), "skipped": skipped, "found": len(questions), "warnings": warnings,
    }


def _split_lines(para: Para):
    start = 0
    for i, ch in enumerate(para.text + "\n"):
        if ch == "\n":
            yield para.text[start:i], para.mask[start:i]
            start = i + 1


def _add_opts(q: _Question, text: str, mask: list, starts):
    for k, (letter, s, label_end, star) in enumerate(starts):
        end = starts[k + 1][1] if k + 1 < len(starts) else len(text)
        if len(q.opts) >= 4:
            q.opts[-1].text += " " + text[s:end]
            continue
        label = [m for m, ch in zip(mask[s:label_end], text[s:label_end]) if ch.strip() and ch != "*"]
        q.opts.append(_Opt(text=text[label_end:end], mask=list(mask[label_end:end]), star=star, label_mask=label))


def _pick_answer(q: _Question, key: dict) -> tuple[int | None, str]:
    stars = [i for i, o in enumerate(q.opts) if o.star]
    if len(stars) == 1:
        return stars[0], "*"
    if q.answer and q.answer in "ABCD" and len(q.answer) == 1:
        return "ABCD".index(q.answer), "dòng đáp án"
    if q.number in key:
        return "ABCD".index(key[q.number]), "bảng đáp án"
    # định dạng: xét phần chữ của phương án; nếu không phân biệt được thì xét cả nhãn "A."
    for use_label in (False, True):
        scores = []
        for o in q.opts:
            mask = [m for m, ch in zip(o.mask, o.text) if ch.strip() and m is not None]
            if use_label:
                mask = list(o.label_mask) + mask
            scores.append(_ratio(mask))
        marked = [i for i, r in enumerate(scores) if r >= 0.6]
        if len(marked) == 1:
            return marked[0], "định dạng"
        if 1 < len(marked) < 4:
            return None, "có nhiều hơn một phương án được đánh dấu"
    return None, "chưa đánh dấu đáp án đúng (in đậm / gạch chân / tô màu / dấu * / dòng \"Đáp án: B\")"


def read_file(data: bytes, filename: str) -> dict:
    if not data:
        raise ImportError_("File rỗng.")
    if len(data) > MAX_BYTES:
        raise ImportError_("File quá lớn (tối đa 8 MB).")
    name = (filename or "").lower()
    if data[:2] == b"PK":
        try:
            names = zipfile.ZipFile(io.BytesIO(data)).namelist()
        except zipfile.BadZipFile:
            names = []
        if "xl/workbook.xml" in names or name.endswith(".xlsx"):
            paras = xlsx_paragraphs(data)
        else:
            paras = docx_paragraphs(data)
    elif data[:8] == b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1" or name.endswith((".doc", ".xls")):
        raise ImportError_("Đây là file Word/Excel đời cũ (.doc/.xls). Mở lên rồi chọn Lưu thành .docx hoặc .xlsx rồi tải lại nhé.")
    elif data[:4] == b"%PDF" or name.endswith(".pdf"):
        raise ImportError_("Game chỉ nhận file Word (.docx) và Excel (.xlsx). Hãy lưu đề thành Word rồi tải lên.")
    else:
        raise ImportError_("Chỉ nhận file Word (.docx) hoặc Excel (.xlsx).")
    return parse(paras, filename)


# ======================================================================== file Word mẫu (tạo bằng thư viện chuẩn)
def sample_docx() -> bytes:
    def run(text, bold=False, underline=False, color=None):
        props = ""
        if bold:
            props += "<w:b/>"
        if underline:
            props += '<w:u w:val="single"/>'
        if color:
            props += f'<w:color w:val="{color}"/>'
        rpr = f"<w:rPr>{props}</w:rPr>" if props else ""
        parts = text.split("\t")
        xml = ""
        for k, part in enumerate(parts):
            if k:
                xml += f"<w:r>{rpr}<w:tab/></w:r>"
            if part:
                esc = part.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
                xml += f'<w:r>{rpr}<w:t xml:space="preserve">{esc}</w:t></w:r>'
        return xml

    def p(*runs):
        return "<w:p>" + "".join(runs) + "</w:p>"

    body = [
        p(run("ĐỀ MẪU: ÔN TẬP TOÁN LỚP 3", bold=True)),
        p(run("Mỗi câu bắt đầu bằng \"Câu 1:\". Đáp án đúng: in đậm, gạch chân, tô màu, dấu * hoặc dòng \"Đáp án: B\".", color="666666")),
        p(run("Câu 1: ", bold=True), run("6 × 7 = ?")),
        p(run("A. 36\t"), run("B. 42", bold=True), run("\tC. 48\tD. 49")),
        p(run("Câu 2: ", bold=True), run("Hình vuông có mấy góc vuông?")),
        p(run("A. 2")), p(run("B. 3")), p(run("C. 4", underline=True)), p(run("D. 5")),
        p(run("Câu 3: ", bold=True), run("Số liền sau của 9 999 là số nào?")),
        p(run("A. 9 998\tB. 10 001\t"), run("C. 10 000", color="FF0000"), run("\tD. 1 000")),
        p(run("Câu 4: ", bold=True), run("1 kg = ? g")),
        p(run("A. 10\tB. 100\t*C. 1 000\tD. 10 000")),
        p(run("Câu 5: ", bold=True), run("Một tuần lễ có mấy ngày?")),
        p(run("A. 5\tB. 6\tC. 7\tD. 8")),
        p(run("Đáp án: C")),
        p(run("Câu 6: ", bold=True), run("24 : 4 = ? (câu tự luận, học sinh vẽ một chữ số)")),
        p(run("Đáp án: 6")),
    ]
    doc = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
           '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>'
           + "".join(body) + "</w:body></w:document>")
    types = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
             '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
             '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
             '<Default Extension="xml" ContentType="application/xml"/>'
             '<Override PartName="/word/document.xml" '
             'ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>')
    rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" '
            'Target="word/document.xml"/></Relationships>')
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", types)
        z.writestr("_rels/.rels", rels)
        z.writestr("word/document.xml", doc)
    return buf.getvalue()


# ======================================================================== file Excel mẫu
# Mẫu có phân bậc: 3 mạch kiến thức, mỗi mạch đi Nhận biết → Thông hiểu → Vận dụng (dùng cho trận chia bậc theo boss)
TIERED_SAMPLE_ROWS = [
    ["STT", "Đề bài", "A", "B", "C", "D", "Đáp án", "Mức độ", "Mạch kiến thức"],
    ["1", "Muốn tính chu vi hình chữ nhật ta làm thế nào?", "Lấy dài nhân rộng", "Lấy (dài + rộng) nhân 2", "Lấy dài cộng rộng", "Lấy dài nhân 4", "B", "Nhận biết", "Chu vi hình chữ nhật"],
    ["2", "Hình chữ nhật dài 8 cm, rộng 5 cm. Chu vi là bao nhiêu?", "13 cm", "40 cm", "26 cm", "21 cm", "C", "Thông hiểu", "Chu vi hình chữ nhật"],
    ["3", "Mảnh vườn hình chữ nhật dài 12 m, rộng 7 m. Rào quanh vườn, chừa lối vào 2 m. Cần bao nhiêu mét rào?", "36 m", "38 m", "40 m", "84 m", "A", "Vận dụng", "Chu vi hình chữ nhật"],
    ["4", "6 × 7 = ?", "36", "42", "48", "49", "B", "NB", "Bảng nhân"],
    ["5", "Mỗi hộp có 7 bút. 6 hộp như thế có bao nhiêu bút?", "13 bút", "48 bút", "42 bút", "36 bút", "C", "TH", "Bảng nhân"],
    ["6", "Lớp có 6 bàn, mỗi bàn 7 bạn; thêm 5 bạn mới vào lớp. Lớp có tất cả bao nhiêu bạn?", "47 bạn", "42 bạn", "37 bạn", "18 bạn", "A", "VD", "Bảng nhân"],
    ["7", "1 kg = ? g", "10 g", "100 g", "1 000 g", "10 000 g", "C", "1", "Đơn vị đo khối lượng"],
    ["8", "2 kg 300 g = ? g", "2 300 g", "2 030 g", "230 g", "5 000 g", "A", "2", "Đơn vị đo khối lượng"],
    ["9", "Mẹ mua 1 kg đường, đã dùng 350 g. Còn lại bao nhiêu gam đường?", "750 g", "550 g", "350 g", "650 g", "D", "3", "Đơn vị đo khối lượng"],
    ["10", "Hình vuông có mấy góc vuông? (câu chưa phân bậc: để trống 2 cột cuối)", "2", "3", "4", "5", "C", "", ""],
]


def sample_tiered_xlsx() -> bytes:
    return sample_xlsx(TIERED_SAMPLE_ROWS)


def sample_xlsx(rows: list | None = None) -> bytes:
    rows = rows or [
        ["STT", "Đề bài", "A", "B", "C", "D", "Đáp án"],
        ["1", "6 × 7 = ?", "36", "42", "48", "49", "B"],
        ["2", "Hình vuông có mấy góc vuông?", "2", "3", "4", "5", "C"],
        ["3", "Số liền sau của 9 999 là số nào?", "9 998", "10 001", "10 000", "1 000", "C"],
        ["4", "1 kg = ? g", "10", "100", "1 000", "10 000", "C"],
        ["5", "Một tuần lễ có mấy ngày?", "5", "6", "7", "8", "C"],
        ["6", "24 : 4 = ? (tự luận: để trống A–D, đáp án là một chữ số)", "", "", "", "", "6"],
    ]

    def cell(ref, text):
        esc = text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
        return f'<c r="{ref}" t="inlineStr"><is><t xml:space="preserve">{esc}</t></is></c>'

    sheet_rows = ""
    for i, r in enumerate(rows, 1):
        sheet_rows += f'<row r="{i}">' + "".join(cell(f"{chr(65 + k)}{i}", v) for k, v in enumerate(r) if v) + "</row>"
    sheet = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
             '<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">'
             '<cols><col min="1" max="1" width="6" customWidth="1"/><col min="2" max="2" width="48" customWidth="1"/>'
             '<col min="3" max="6" width="12" customWidth="1"/><col min="7" max="7" width="10" customWidth="1"/>'
             '<col min="8" max="8" width="12" customWidth="1"/><col min="9" max="9" width="24" customWidth="1"/></cols>'
             f'<sheetData>{sheet_rows}</sheetData></worksheet>')
    workbook = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
                '<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" '
                'xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">'
                '<sheets><sheet name="Câu hỏi" sheetId="1" r:id="rId1"/></sheets></workbook>')
    wb_rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
               '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
               '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" '
               'Target="worksheets/sheet1.xml"/></Relationships>')
    rels = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
            '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
            '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" '
            'Target="xl/workbook.xml"/></Relationships>')
    types = ('<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
             '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
             '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
             '<Default Extension="xml" ContentType="application/xml"/>'
             '<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>'
             '<Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>'
             '</Types>')
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("[Content_Types].xml", types)
        z.writestr("_rels/.rels", rels)
        z.writestr("xl/workbook.xml", workbook)
        z.writestr("xl/_rels/workbook.xml.rels", wb_rels)
        z.writestr("xl/worksheets/sheet1.xml", sheet)
    return buf.getvalue()
