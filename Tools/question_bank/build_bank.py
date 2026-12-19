"""Dựng lại ngân hàng câu hỏi theo chương (chủ đề) sách Kết nối tri thức với cuộc sống, lớp 1–5.

Chạy:  python3 Tools/question_bank/build_bank.py
  → ghi Assets/Resources/QuestionBank/question_bank.json (giữ nguyên bộ Toán 3 và Tiếng Anh 5 nhóm thu thập có sẵn).

Dữ liệu soạn tay: Tools/question_bank/data/*.txt
    # lop=4 mon=khoa_hoc [tuchon]          ← đầu file: lớp, mã môn (tuchon = môn tự chọn)
    ## Chủ đề 1: Chất                       ← chương
    Đề bài | đáp án ĐÚNG | sai | sai | sai   ← một câu (phương án đúng luôn viết đầu, khi dựng sẽ được đảo vị trí)
    @gen ten_ham 15                         ← sinh 15 câu bằng hàm trong math_gen.py (Toán)
Câu nào nhắc tới "hình bên / quan sát hình…" mà không có hình thì bị loại khi kiểm tra.
"""
import hashlib
import json
import os
import random
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
BANK = os.path.join(ROOT, "Assets", "Resources", "QuestionBank", "question_bank.json")
SOURCE = os.path.join(HERE, "original_bank_v1.json")   # bản gốc 19/11 (2335 câu): lấy Toán 3, Tiếng Anh 5 và câu cũ của môn chưa soạn lại
IMAGES = os.path.join(ROOT, "Assets", "Resources", "QuestionBank", "Images")
sys.path.insert(0, HERE)
import math_gen  # noqa: E402

KEEP = {(3, "toan"), (5, "tieng_anh")}          # bộ đã thu thập đủ theo chương, giữ nguyên
NEEDS_PICTURE = re.compile(r"(hình|tranh|ảnh|biểu đồ|sơ đồ|đồng hồ)\s+(bên|dưới đây|sau đây|vẽ bên|trên)|quan sát (hình|tranh)|"
                           r"nhìn (hình|tranh)|như hình|trong hình (bên|vẽ)|look at the picture", re.I)


# Câu có hình bị lỗi (soát bằng mắt 30/11): hình góc không ghi tên đầu các tia nên không trả lời được "cạnh CG, CT…"
BROKEN_IMAGES = {
    "L3-TOAN-CD03-047": "hình thiếu nhãn tia", "L3-TOAN-CD03-048": "hình thiếu nhãn tia",
    "L3-TOAN-CD03-057": "hình thiếu nhãn tia", "L3-TOAN-CD03-065": "hình thiếu nhãn tia",
    "L3-TOAN-CD03-105": "hình thiếu nhãn tia", "L3-TOAN-CD03-114": "hình thiếu nhãn tia",
}


def fix_faint_images():
    """Hình vẽ nét xám quá nhạt (gần như không thấy trên khung câu hỏi) → tô đậm nét. Bản gốc giữ ở images_original/."""
    try:
        from PIL import Image
    except ImportError:
        print("  (chưa có Pillow, bỏ qua bước tô đậm hình)")
        return
    keep = os.path.join(HERE, "images_original")
    for name in sorted(os.listdir(IMAGES)):
        if not name.endswith(".png"):
            continue
        path = os.path.join(IMAGES, name)
        im = Image.open(path).convert("RGBA")
        lum = sorted(0.3 * r + 0.59 * g + 0.11 * b for r, g, b, a in im.getdata() if a > 128)
        if not lum or lum[int(len(lum) * 0.02)] <= 200:
            continue
        # chỉ xử lí hình nét đơn sắc (xám), không đụng ảnh màu như tờ tiền
        sat = [max(px[:3]) - min(px[:3]) for px in im.getdata() if px[3] > 128]
        if sum(1 for v in sat if v > 40) > len(sat) * 0.1:
            continue
        os.makedirs(keep, exist_ok=True)
        if not os.path.exists(os.path.join(keep, name)):
            im.save(os.path.join(keep, name))

        # kéo giãn độ tương phản: nét sáng nhất của hình → đen, nền trắng giữ trắng
        lo = lum[0]
        def stretch(v):
            t = max(0.0, min(1.0, (v - lo) / max(1.0, 255 - lo)))
            return int(255 * t ** 3)
        out = []
        for r, g, b, a in im.getdata():
            v = stretch(0.3 * r + 0.59 * g + 0.11 * b)
            out.append((v, v, v, a))
        im.putdata(out)
        im.save(path)
        print(f"  tô đậm hình {name}")


def opt_id(qid, k):
    return "opt-" + hashlib.md5(f"{qid}-{k}".encode()).hexdigest()[:12]


def make(qid, grade, subject, chapter, prompt, correct, wrongs, optional, level=2, explanation=""):
    texts = [correct] + list(wrongs)
    rnd = random.Random(qid)
    order = list(range(4))
    rnd.shuffle(order)
    options = [{"id": opt_id(qid, i), "label": "ABCD"[n], "text": texts[i]} for n, i in enumerate(order)]
    return {
        "id": qid, "grade": grade, "subject": subject, "topic": chapter, "chapter": chapter, "level": level,
        "type": "single_choice", "prompt": prompt, "options": options, "correctOptionId": opt_id(qid, 0),
        "explanation": explanation, "isOptionalSubject": optional,
        "curriculum": {"framework": "GDPT_2018", "reference": f"Lớp {grade}; {chapter}; SGK Kết nối tri thức với cuộc sống"},
        "provenance": {"kind": "original_authored", "reviewStatus": "internally_checked_not_teacher_validated"},
    }


def check(q):
    texts = [o["text"] for o in q["options"]]
    problems = []
    if len(texts) != 4:
        problems.append("không đủ 4 phương án")
    if len(set(t.strip() for t in texts)) != 4:
        problems.append("phương án trùng nhau")
    if any(not t.strip() for t in texts):
        problems.append("phương án trống")
    if not q["prompt"].strip():
        problems.append("đề trống")
    if not q.get("image") and NEEDS_PICTURE.search(q["prompt"]):
        problems.append("nhắc tới hình nhưng không có hình")
    if q.get("image") and not os.path.exists(os.path.join(IMAGES, q["image"] + ".png")):
        problems.append("thiếu file hình")
    if q.get("image") in BROKEN_IMAGES:
        problems.append(BROKEN_IMAGES[q["image"]])
    return problems


def read_data():
    out = []
    files = sorted(f for f in os.listdir(os.path.join(HERE, "data")) if f.endswith(".txt"))
    for name in files:
        grade = subject = None
        optional = False
        chapter = None
        counters = {}
        for ln, raw in enumerate(open(os.path.join(HERE, "data", name), encoding="utf-8"), 1):
            line = raw.strip()
            if not line or line.startswith("//"):
                continue
            if line.startswith("# "):
                m = re.search(r"lop=(\d)\s+mon=(\w+)", line)
                grade, subject = int(m.group(1)), m.group(2)
                optional = "tuchon" in line
                continue
            if line.startswith("## "):
                chapter = line[3:].strip()
                continue
            if chapter is None:
                raise SystemExit(f"{name}:{ln}: câu hỏi nằm ngoài chương")
            key = (grade, subject, chapter)
            if line.startswith("@gen"):
                _, fn, count = line.split()
                items = getattr(math_gen, fn)(random.Random(f"{grade}-{fn}"), int(count))
            else:
                parts = [p.strip() for p in line.split("|")]
                if len(parts) != 5:
                    raise SystemExit(f"{name}:{ln}: cần đúng 1 đề + 4 phương án, đang có {len(parts)} phần: {line}")
                items = [(parts[0], parts[1], parts[2:5])]
            for prompt, correct, wrongs in items:
                counters[key] = counters.get(key, 0) + 1
                ch_no = re.match(r"Chủ đề (\w+)", chapter)
                tag = ch_no.group(1) if ch_no else hashlib.md5(chapter.encode()).hexdigest()[:4]
                qid = f"KN-L{grade}-{subject.upper()}-C{tag}-{counters[key]:03d}"
                out.append(make(qid, grade, subject, chapter, prompt, str(correct), [str(w) for w in wrongs], optional))
    return out


def main():
    fix_faint_images()
    bank = json.load(open(SOURCE, encoding="utf-8"))
    kept = [q for q in bank["questions"] if (q["grade"], q["subject"]) in KEEP]
    new = read_data()
    covered = {(q["grade"], q["subject"]) for q in new}
    # câu khởi đầu cũ (mỗi chủ điểm 1 câu) của các môn đã soạn lại theo chương thì bỏ; môn chưa soạn lại thì giữ
    others = [q for q in bank["questions"] if (q["grade"], q["subject"]) not in KEEP and (q["grade"], q["subject"]) not in covered]
    all_q = kept + new + others
    # bộ thu thập cũ có chỗ lặp chữ: "tổ Tổ 1", "Hàng Hàng 3" → "Tổ 1", "Hàng 3"
    dup = re.compile(r"\b(tổ|hàng|Tổ|Hàng) (Tổ|Hàng) (\d)")
    for q in kept:
        q["prompt"] = dup.sub(r"\2 \3", q["prompt"])
        for o in q["options"]:
            o["text"] = dup.sub(r"\2 \3", o["text"])

    good, bad = [], []
    seen = set()
    for q in all_q:
        problems = check(q)
        sig = (q["grade"], q["subject"], q["prompt"].strip().lower(), tuple(sorted(o["text"] for o in q["options"])))
        if sig in seen:
            problems.append("trùng câu")
        seen.add(sig)
        (bad if problems else good).append((q, problems))
    for q, problems in bad:
        print(f"  bỏ {q['id']}: {', '.join(problems)} | {q['prompt'][:70]}")

    order = {s: i for i, s in enumerate(["toan", "tieng_viet", "tnxh", "khoa_hoc", "lich_su_dia_li", "tieng_anh", "tin_hoc",
                                          "cong_nghe", "dao_duc", "am_nhac", "mi_thuat"])}

    def chap_no(q):
        m = re.match(r"Chủ đề (\d+)", q.get("chapter") or "")
        if m:
            return int(m.group(1)), ""
        m = re.match(r"Chủ đề ([A-F])", q.get("chapter") or "")
        return (ord(m.group(1)) - 64, "") if m else (-1, q.get("chapter") or "")

    final = [q for q, _ in good]
    final.sort(key=lambda q: (q["grade"], order.get(q["subject"], 99), chap_no(q)))
    bank["questions"] = final
    bank["title"] = "Ngân hàng câu hỏi tiểu học lớp 1–5 theo chủ đề sách Kết nối tri thức với cuộc sống"
    bank["id"] = "vn-primary-kntt-v2"
    bank["asOf"] = "2026-11-30"
    import tag_concepts   # gắn mạch kiến thức (conceptId) cho Toán 3, Tiếng Anh 5 — dựng lại không làm mất mạch
    tag_concepts.tag_bank(bank)
    json.dump(bank, open(BANK, "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))

    # báo cáo số câu mỗi chương
    stats = {}
    for q in final:
        stats.setdefault((q["grade"], q["subject"]), {}).setdefault(q.get("chapter") or q["topic"], 0)
        stats[(q["grade"], q["subject"])][q.get("chapter") or q["topic"]] += 1
    thin = 0
    for (g, s), chs in sorted(stats.items(), key=lambda kv: (kv[0][0], order.get(kv[0][1], 99))):
        lo = min(chs.values())
        thin += sum(1 for v in chs.values() if v < 10)
        print(f"Lớp {g} {s:15s} {len(chs):2d} chương, {sum(chs.values()):4d} câu (ít nhất {lo})")
    print(f"Tổng {len(final)} câu, bỏ {len(bad)} câu lỗi, {thin} chương dưới 10 câu.")


if __name__ == "__main__":
    main()
