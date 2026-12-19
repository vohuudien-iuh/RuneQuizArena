"""Tự gắn MẠCH KIẾN THỨC (conceptId) cho bộ Toán 3 và Tiếng Anh 5 trong ngân hàng câu hỏi.

Hai bộ này đã có sẵn cấp độ (level 1 Nhận biết · 2 Thông hiểu · 3 Vận dụng) theo từng chương. Script đọc đề bài,
nhận dạng DẠNG BÀI bằng từ khoá (chu vi hình chữ nhật, làm tròn số, bảng số liệu, trọng âm...) rồi gắn mã mạch
"<lớp+môn>_cd<chương>_<dạng bài>", ví dụ toan3_cd09_chu_vi_hcn, anh5_cd02_trong_am. Nhờ vậy trong game, boss sau
ưu tiên hỏi câu khó hơn CÙNG mạch với câu boss trước đã hỏi (Nhận biết → Thông hiểu → Vận dụng).

Chạy:
    python3 -I Tools/question_bank/tag_concepts.py           # gắn rồi ghi lại question_bank.json
    python3 -I Tools/question_bank/tag_concepts.py --check   # chỉ in thống kê, không ghi file
build_bank.py cũng gọi hàm tag_bank() trước khi ghi file, nên dựng lại ngân hàng không làm mất mạch.
"""
from __future__ import annotations

import collections
import json
import os
import re
import sys
import unicodedata

HERE = os.path.dirname(os.path.abspath(__file__))
BANK = os.path.join(HERE, "..", "..", "Assets", "Resources", "QuestionBank", "question_bank.json")
TARGETS = {(3, "toan"): "toan3", (5, "tieng_anh"): "anh5"}


def fold(s: str) -> str:
    s = unicodedata.normalize("NFD", s or "").replace("đ", "d").replace("Đ", "D")
    return "".join(ch for ch in s if unicodedata.category(ch) != "Mn").lower()


# (mã dạng bài, biểu thức chính quy trên đề bài đã bỏ dấu) — xét theo thứ tự, gặp cái đầu tiên thì dừng
MATH_RULES = [
    ("chu_vi_hv", r"chu vi.*hinh vuong|hinh vuong.*chu vi"),
    ("chu_vi_hcn", r"chu vi.*chu nhat|chu nhat.*chu vi"),
    ("chu_vi", r"chu vi"),
    ("dien_tich_hv", r"dien tich.*hinh vuong|hinh vuong.*dien tich"),
    ("dien_tich_hcn", r"dien tich.*chu nhat|chu nhat.*dien tich"),
    ("dien_tich", r"dien tich|cm²|cm2|o vuong"),
    ("thong_ke", r"bang so lieu|bang sau ghi|dieu tra|kiem dem|vach|bieu do"),
    ("kha_nang", r"xuc xac|chac chan|co the xay ra|kha nang|khong the|trong hop co|lay ra"),
    ("dong_ho", r"dong ho|gio|phut"),
    ("lich", r"to lich|lich|thang .*ngay|ngay thu|tuan le|thang may|nam nhuan|thoi gian"),
    ("tien", r"\bdong\b|tien|menh gia|gui xe|gia\b"),
    ("nhiet_do", r"nhiet do|°c|do c\b"),
    ("khoi_luong", r"\bkg\b|\bg\b|gam|khoi luong|nang"),
    ("dung_tich", r"\bml\b|\bl\b|lit|dung tich|nuoc"),
    ("do_dai", r"\bmm\b|\bcm\b|\bdm\b|\bm\b|\bkm\b|do dai|dai bao nhieu"),
    ("hinh_tron", r"hinh tron|tam|ban kinh|duong kinh|compa"),
    ("goc", r"goc|e ke"),
    ("trung_diem", r"trung diem|diem o giua"),
    ("hinh_khoi", r"khoi lap phuong|khoi hop|hinh khoi|mat cua|khoi cau|khoi tru|khoi non"),
    ("hinh_phang", r"tam giac|tu giac|hinh vuong|chu nhat|luoi o vuong|giay ke o|doan thang|ve hinh"),
    ("phan_so", r"phan so|\b\d+/\d+\b|mot phan|to mau"),
    ("lam_tron", r"lam tron"),
    ("la_ma", r"la ma"),
    ("so_sanh", r"so sanh|lon nhat|be nhat|lon hon|be hon|sap xep|dien dau|[<>]|thu tu|nhieu hon|it hon"),
    ("day_so", r"lien truoc|lien sau|dem them|day so|so tron"),
    ("cau_tao_so", r"chu so|hang chuc|hang tram|hang nghin|hang don vi|doc la|viet la|so goc|so co (bon|nam) chu so|tong .* viet"),
    ("gap_giam", r"gap .*lan|giam .*lan|gap len|giam di|gap may lan"),
    ("bieu_thuc", r"bieu thuc"),
    ("chia_co_du", r"so du|chia co du|\bdu\b"),
    ("nhan", r"\d\s*[×x]\s*[\d?]|\?\s*[×x]|nhan|moi .* co .*bao nhieu"),
    ("chia", r"\d\s*[:÷]\s*[\d?]|\?\s*[:÷]|chia"),
    ("cong", r"\d\s*\+\s*[\d?]|\?\s*\+|cong|tong|them"),
    ("tru", r"\d\s*[−-]\s*[\d?]|\?\s*[−-]|tru|hieu|con lai|bot"),
    ("tim_thanh_phan", r"so o dau|thich hop thay|so nao thich hop"),
]

ENGLISH_RULES = [
    ("trong_am", r"trong am"),
    ("ngu_dieu", r"ngu dieu"),
    ("phat_am", r"phat am|gach chan|am (cuoi|dau)|doc khac"),
    ("doc_hieu", r"doan van|theo doan|bai doc|doc doan"),
    ("hoi_dap", r"cau hoi phu hop|cau tra loi|tra loi phu hop|hoi va dap|cau dap phu hop"),
    ("dich_y", r"dung voi y|tieng anh dung"),
    ("viet_cau", r"viet (sai|dung)|sap xep|cau nao (dung|sai)|thu tu dung"),
    ("dien_tu", r"cho trong|____|_{2,}|dien"),
    ("tu_vung", r"nghia|tu nao|khac nhom|cung nhom|tieng anh la|dich"),
]


def classify(q: dict, rules) -> str:
    text = fold(q.get("prompt", ""))
    for key, pat in rules:
        if re.search(pat, text):
            return key
    return "khac"


def chapter_no(q: dict) -> str:
    m = re.search(r"(\d+)", q.get("chapter") or q.get("topic") or "")
    return f"cd{int(m.group(1)):02d}" if m else "cd00"


def tag_bank(bank: dict) -> dict:
    """Gắn conceptId cho các câu thuộc TARGETS (ghi đè), trả về thống kê."""
    stats = collections.Counter()
    for q in bank["questions"]:
        prefix = TARGETS.get((q.get("grade"), q.get("subject")))
        if not prefix:
            continue
        rules = MATH_RULES if prefix.startswith("toan") else ENGLISH_RULES
        q["conceptId"] = f"{prefix}_{chapter_no(q)}_{classify(q, rules)}"
        stats[prefix] += 1
    return stats


def report(bank: dict) -> None:
    for (grade, subject), prefix in TARGETS.items():
        qs = [q for q in bank["questions"] if q.get("grade") == grade and q.get("subject") == subject]
        levels = collections.defaultdict(set)
        count = collections.Counter()
        for q in qs:
            levels[q["conceptId"]].add(q.get("level"))
            count[q["conceptId"]] += 1
        linked = [c for c, lv in levels.items() if len(lv & {1, 2, 3}) >= 2]
        full = [c for c, lv in levels.items() if {1, 2, 3} <= lv]
        in_linked = sum(count[c] for c in linked)
        other = sum(n for c, n in count.items() if c.endswith("_khac"))
        print(f"{prefix}: {len(qs)} câu · {len(levels)} mạch · {len(linked)} mạch liên kết (≥ 2 bậc), {len(full)} mạch đủ 3 bậc · "
              f"{in_linked * 100 // max(1, len(qs))}% câu thuộc mạch liên kết · {other} câu chưa rõ dạng (_khac)")


def main() -> None:
    bank = json.load(open(BANK, encoding="utf-8"))
    tag_bank(bank)
    report(bank)
    if "--check" in sys.argv:
        return
    json.dump(bank, open(BANK, "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
    print("Đã ghi", os.path.relpath(BANK))


if __name__ == "__main__":
    main()
