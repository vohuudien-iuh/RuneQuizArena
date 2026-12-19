"""Sinh câu Toán theo đúng dạng bài và độ khó từng chủ đề (SGK Toán Kết nối tri thức lớp 1, 2, 4, 5).

Mỗi hàm nhận (rnd, n) và trả về n bộ (đề, đáp án đúng, [3 đáp án sai]). Số được chọn ngẫu nhiên nhưng cố định
(cùng hạt giống → cùng bộ câu mỗi lần dựng), đáp án sai là các lỗi hay gặp (nhầm cộng/trừ, sai một đơn vị, quên nhớ...).
"""
from fractions import Fraction
from math import gcd


# ============================================================ tiện ích
def fmt(n):
    """10 000 · 1 250 000 (tách lớp bằng dấu cách như SGK)."""
    s = str(abs(int(n)))
    if len(s) > 3:
        parts = []
        while s:
            parts.insert(0, s[-3:])
            s = s[:-3]
        s = " ".join(parts)
    return ("-" if n < 0 else "") + s


def dec(x, places=None):
    """Số thập phân kiểu Việt Nam: 2,5 · 0,75 (x là Fraction hoặc số)."""
    x = Fraction(x).limit_denominator(10000)
    if places is None:
        for places in range(0, 5):
            if (x * 10 ** places).denominator == 1:
                break
    v = round(x * 10 ** places)
    whole, frac = divmod(abs(v), 10 ** places)
    s = fmt(whole) + ("," + str(frac).zfill(places) if places else "")
    return ("-" if v < 0 else "") + s


def frac(f):
    f = Fraction(f)
    return str(f.numerator) if f.denominator == 1 else f"{f.numerator}/{f.denominator}"


def near(rnd, ans, spread=3, lo=0, step=1, extra=()):
    """3 số sai gần đáp án (khác nhau, khác đáp án, không âm)."""
    cands = [ans + d * step for d in range(-spread, spread + 1) if d] + list(extra)
    cands = [c for c in dict.fromkeys(cands) if c != ans and c >= lo]
    rnd.shuffle(cands)
    pri = [c for c in extra if c != ans and c >= lo]
    out = list(dict.fromkeys(pri))[:3]
    for c in cands:
        if len(out) == 3:
            break
        if c not in out:
            out.append(c)
    k = spread + 1
    while len(out) < 3:
        c = ans + k * step
        if c not in out and c != ans:
            out.append(c)
        k += 1
    return out


def numq(prompt, ans, wrongs, unit=""):
    u = (" " + unit) if unit else ""
    return (prompt, f"{fmt(ans)}{u}", [f"{fmt(w)}{u}" for w in wrongs])


def pick(rnd, n, makers):
    """Gọi luân phiên các hàm tạo câu, bỏ câu trùng đề."""
    out, seen, tries = [], set(), 0
    while len(out) < n and tries < n * 40:
        tries += 1
        q = makers[len(out) % len(makers) if tries < n * 20 else rnd.randrange(len(makers))](rnd)
        if q is None or q[0] in seen:
            continue
        opts = [q[1]] + list(q[2])
        if len(set(opts)) != 4:
            continue
        seen.add(q[0])
        out.append(q)
    return out


NAMES = ["An", "Bình", "Lan", "Mai", "Nam", "Hoa", "Minh", "Linh", "Tuấn", "Hà", "Khánh", "Vy", "Phúc", "Ngọc"]
ITEMS = [("quả cam", "quả"), ("cái kẹo", "cái"), ("quyển vở", "quyển"), ("bông hoa", "bông"), ("viên bi", "viên"),
         ("cái bút", "cái"), ("con tem", "con"), ("quả bóng", "quả")]


def who(rnd, k=1):
    return rnd.sample(NAMES, k) if k > 1 else rnd.choice(NAMES)


def sign_q(prompt, a, b):
    s = ">" if a > b else "<" if a < b else "="
    return (prompt, s, [x for x in [">", "<", "="] if x != s] + ["+"])


# ============================================================ LỚP 1
def g1_so_den_10(rnd, n):
    def nxt(r):
        a = r.randint(0, 9); return numq(f"Số liền sau của {a} là số nào?", a + 1, near(r, a + 1, 2, extra=[a - 1 if a else 3]))
    def prv(r):
        a = r.randint(1, 10); return numq(f"Số liền trước của {a} là số nào?", a - 1, near(r, a - 1, 2, extra=[a + 1]))
    def big(r):
        xs = r.sample(range(0, 11), 4); return (f"Trong các số {', '.join(map(str, xs))}, số nào lớn nhất?", str(max(xs)), [str(x) for x in xs if x != max(xs)])
    def small(r):
        xs = r.sample(range(0, 11), 4); return (f"Trong các số {', '.join(map(str, xs))}, số nào bé nhất?", str(min(xs)), [str(x) for x in xs if x != min(xs)])
    def split(r):
        a = r.randint(3, 10); b = r.randint(1, a - 1); return numq(f"{a} gồm {b} và mấy?", a - b, near(r, a - b, 2, extra=[a + b if a + b <= 12 else a]))
    def cmp(r):
        a, b = r.randint(0, 10), r.randint(0, 10); return sign_q(f"Chọn dấu thích hợp điền vào chỗ chấm: {a} … {b}", a, b)
    def count(r):
        a = r.randint(3, 9); it, u = r.choice(ITEMS); return numq(f"Trong giỏ có {a} {it}. Lấy thêm 1 {u} nữa thì trong giỏ có mấy {it}?", a + 1, near(r, a + 1, 2, extra=[a]))
    def between(r):
        a = r.randint(0, 8); return numq(f"Số nào nằm giữa {a} và {a + 2}?", a + 1, near(r, a + 1, 2))
    return pick(rnd, n, [nxt, prv, big, small, split, cmp, count, between])


def g1_cong_tru_10(rnd, n):
    def add(r):
        a = r.randint(0, 9); b = r.randint(0, 10 - a); return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, extra=[abs(a - b)]))
    def sub(r):
        a = r.randint(2, 10); b = r.randint(0, a); return numq(f"{a} − {b} = ?", a - b, near(r, a - b, 2, extra=[min(a + b, 12)]))
    def miss(r):
        a = r.randint(0, 9); c = r.randint(a, 10); return numq(f"Số cần điền: {a} + … = {c}", c - a, near(r, c - a, 2, extra=[c + a if c + a < 15 else c]))
    def miss2(r):
        a = r.randint(3, 10); b = r.randint(0, a); return numq(f"Số cần điền: {a} − … = {a - b}", b, near(r, b, 2))
    def story_add(r):
        x = who(r); it, u = r.choice(ITEMS); a = r.randint(1, 6); b = r.randint(1, 10 - a)
        return numq(f"{x} có {a} {it}, được cho thêm {b} {u}. {x} có tất cả mấy {it}?", a + b, near(r, a + b, 2, extra=[abs(a - b)]))
    def story_sub(r):
        x = who(r); it, u = r.choice(ITEMS); a = r.randint(4, 10); b = r.randint(1, a - 1)
        return numq(f"{x} có {a} {it}, cho bạn {b} {u}. {x} còn lại mấy {it}?", a - b, near(r, a - b, 2, extra=[min(a + b, 13)]))
    def chain(r):
        a = r.randint(1, 5); b = r.randint(1, 10 - a); c = r.randint(0, a + b); return numq(f"{a} + {b} − {c} = ?", a + b - c, near(r, a + b - c, 2))
    def cmp(r):
        a = r.randint(0, 5); b = r.randint(0, 5); c = r.randint(0, 10); return sign_q(f"Chọn dấu thích hợp: {a} + {b} … {c}", a + b, c)
    return pick(rnd, n, [add, sub, miss, miss2, story_add, story_sub, chain, cmp])


def g1_so_den_100(rnd, n):
    def build(r):
        c, d = r.randint(1, 9), r.randint(0, 9); return numq(f"Số gồm {c} chục và {d} đơn vị là số nào?", c * 10 + d, [d * 10 + c if d else c + 1, c + d, c * 10 + (d + 1) % 10])
    def tens(r):
        a = r.randint(11, 99); return (f"Số {a} gồm mấy chục và mấy đơn vị?", f"{a // 10} chục và {a % 10} đơn vị",
                                      [f"{a % 10} chục và {a // 10} đơn vị", f"{a // 10} chục và {(a % 10 + 1) % 10} đơn vị", f"{a // 10 + 1} chục và {a % 10} đơn vị"])
    def nxt(r):
        a = r.randint(10, 98); return numq(f"Số liền sau của {a} là số nào?", a + 1, near(r, a + 1, 2, extra=[a - 1, a + 10]))
    def prv(r):
        a = r.randint(11, 100); return numq(f"Số liền trước của {a} là số nào?", a - 1, near(r, a - 1, 2, extra=[a + 1, a - 10]))
    def cmp(r):
        a, b = r.randint(10, 99), r.randint(10, 99); return sign_q(f"Chọn dấu thích hợp: {a} … {b}", a, b)
    def big(r):
        xs = r.sample(range(10, 100), 4); return (f"Số lớn nhất trong các số {', '.join(map(str, xs))} là:", str(max(xs)), [str(x) for x in xs if x != max(xs)])
    def round10(r):
        a = r.randint(2, 9) * 10; return numq(f"Số tròn chục liền sau {a} là số nào?", a + 10, [a + 1, a - 10, a + 20])
    def read(r):
        words = ["", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"]
        c, d = r.randint(2, 9), r.randint(1, 9)
        unit = "mốt" if d == 1 else "lăm" if d == 5 else "tư" if d == 4 and r.random() < 0.5 else words[d]
        return (f"Số \"{words[c]} mươi {unit}\" viết là:", str(c * 10 + d), [str(d * 10 + c), str(c * 10 + (d % 9) + 1), f"{c}0{d}"])
    def special(r):
        qs = [("Số bé nhất có hai chữ số là số nào?", "10", ["11", "99", "1"]),
              ("Số lớn nhất có hai chữ số là số nào?", "99", ["90", "100", "98"]),
              ("Số tròn chục lớn nhất có hai chữ số là:", "90", ["99", "100", "80"]),
              ("Số liền sau của 99 là số nào?", "100", ["98", "90", "101"]),
              ("Số có hai chữ số giống nhau và bé hơn 30 là:", "22", ["33", "20", "12"])]
        return r.choice(qs)
    return pick(rnd, n, [build, tens, nxt, prv, cmp, big, round10, read, special])


def g1_do_dai(rnd, n):
    objs = [("chiếc bút chì", 8, 18), ("cái thước kẻ", 15, 30), ("quyển vở", 18, 26), ("gang tay của mẹ", 15, 20), ("cục tẩy", 3, 6), ("chiếc lá", 5, 12)]
    def diff(r):
        (a, la, ha), (b, lb, hb) = r.sample(objs, 2); x, y = r.randint(la, ha), r.randint(lb, hb)
        if x == y: y += 1
        lo, hi = (a, b) if x < y else (b, a)
        return numq(f"{a[0].upper() + a[1:]} dài {x} cm, {b} dài {y} cm. {hi[0].upper() + hi[1:]} dài hơn {lo} bao nhiêu xăng-ti-mét?", abs(x - y), near(r, abs(x - y), 2, 1, extra=[x + y]), "cm")
    def add(r):
        a, b = r.randint(10, 60), r.randint(1, 9); return numq(f"{a} cm + {b} cm = ?", a + b, near(r, a + b, 3, extra=[a + b * 10 if a + b * 10 < 100 else a]), "cm")
    def sub(r):
        a = r.randint(20, 99); b = r.randint(1, a % 10 if a % 10 else 1); return numq(f"{a} cm − {b} cm = ?", a - b, near(r, a - b, 3), "cm")
    def longer(r):
        (a, la, ha), (b, lb, hb) = r.sample(objs, 2); x, y = r.randint(la, ha), r.randint(lb, hb)
        if x == y: x += 2
        cap = lambda t: t[0].upper() + t[1:]
        return (f"{cap(a)} dài {x} cm, {b} dài {y} cm. Vật nào dài hơn?", cap(a if x > y else b), [cap(b if x > y else a), "Hai vật dài bằng nhau", "Không so sánh được"])
    def walk(r):
        a, b = r.randint(10, 40), r.randint(10, 50); return numq(f"Con kiến bò được {a} cm, rồi bò tiếp {b} cm. Con kiến bò được tất cả bao nhiêu xăng-ti-mét?", a + b, near(r, a + b, 3, extra=[abs(a - b)]), "cm")
    def text(r):
        return r.choice([("Xăng-ti-mét viết tắt là gì?", "cm", ["mc", "m", "km"]),
                         ("Để đo độ dài cái bút chì, em dùng dụng cụ nào?", "Thước có vạch chia xăng-ti-mét", ["Cân", "Đồng hồ", "Ca đong nước"]),
                         ("Khi đo độ dài bằng thước, em đặt vạch số mấy trùng với một đầu của vật?", "Vạch 0", ["Vạch 1", "Vạch 5", "Vạch 10"]),
                         ("Đơn vị đo độ dài em đã học ở lớp 1 là:", "Xăng-ti-mét", ["Ki-lô-gam", "Lít", "Giờ"])])
    return pick(rnd, n, [diff, add, sub, longer, walk, text])


def g1_cong_tru_100(rnd, n):
    def add2(r):
        a, b = r.randint(1, 8) * 10 + r.randint(0, 5), r.randint(1, 4) * 10 + r.randint(0, 4)
        if (a % 10) + (b % 10) > 9 or a + b > 99: return None
        return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, extra=[a + b + 10, a + b - 10]))
    def add1(r):
        a = r.randint(10, 94); b = r.randint(1, 9 - a % 10) if a % 10 < 9 else None
        if b is None: return None
        return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, extra=[a + b * 10 if a + b * 10 < 100 else a]))
    def sub2(r):
        a = r.randint(30, 99); b = r.randint(1, a // 10 - 1) * 10 + r.randint(0, a % 10)
        return numq(f"{a} − {b} = ?", a - b, near(r, a - b, 2, extra=[a - b + 10, a - b - 10]))
    def tens(r):
        a, b = r.randint(1, 8) * 10, r.randint(1, 5) * 10
        if a + b > 90: return None
        op = r.choice(["+", "−"])
        if op == "−" and b > a: a, b = b, a
        v = a + b if op == "+" else a - b
        return numq(f"{a} {op} {b} = ?", v, near(r, v, 2, 0, 10))
    def story(r):
        x, y = who(r, 2); a = r.randint(2, 6) * 10 + r.randint(0, 4); b = r.randint(1, 3) * 10 + r.randint(0, 5)
        if a % 10 + b % 10 > 9: return None
        return numq(f"Lớp 1A gấp được {a} ngôi sao, lớp 1B gấp được {b} ngôi sao. Cả hai lớp gấp được bao nhiêu ngôi sao?", a + b, near(r, a + b, 2, extra=[a - b]))
    def story_sub(r):
        a = r.randint(4, 9) * 10 + r.randint(5, 9); b = r.randint(1, 3) * 10 + r.randint(0, 5)
        return numq(f"Cửa hàng có {a} quả bóng, đã bán {b} quả. Cửa hàng còn lại bao nhiêu quả bóng?", a - b, near(r, a - b, 2, extra=[a + b if a + b < 200 else a]))
    def miss(r):
        a = r.randint(2, 6) * 10 + r.randint(0, 4); c = a + r.randint(1, 3) * 10 + r.randint(0, 5)
        if c % 10 < a % 10 or c > 99: return None
        return numq(f"Số cần điền: {a} + … = {c}", c - a, near(r, c - a, 2, extra=[c + a if c + a < 100 else c]))
    return pick(rnd, n, [add2, add1, sub2, tens, story, story_sub, miss])


def g1_thoi_gian(rnd, n):
    days = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"]
    def clock(r):
        h = r.randint(1, 12); return (f"Kim ngắn chỉ số {h}, kim dài chỉ số 12. Đồng hồ chỉ mấy giờ?", f"{h} giờ",
                                      [f"12 giờ" if h != 12 else "6 giờ", f"{h % 12 + 1} giờ", f"{(h - 2) % 12 + 1} giờ"])
    def tomorrow(r):
        i = r.randrange(7); return (f"Hôm nay là {days[i]}. Ngày mai là thứ mấy?", days[(i + 1) % 7].capitalize(),
                                    [days[(i - 1) % 7].capitalize(), days[(i + 2) % 7].capitalize(), days[i].capitalize()])
    def yesterday(r):
        i = r.randrange(7); return (f"Hôm nay là {days[i]}. Hôm qua là thứ mấy?", days[(i - 1) % 7].capitalize(),
                                    [days[(i + 1) % 7].capitalize(), days[(i - 2) % 7].capitalize(), days[i].capitalize()])
    def text(r):
        return r.choice([("Một tuần lễ có mấy ngày?", "7 ngày", ["5 ngày", "6 ngày", "10 ngày"]),
                         ("Đồng hồ chỉ giờ đúng thì kim dài chỉ vào số mấy?", "Số 12", ["Số 6", "Số 3", "Số 1"]),
                         ("Trong một tuần, ngày nào em thường được nghỉ học?", "Chủ nhật", ["Thứ Hai", "Thứ Tư", "Thứ Năm"]),
                         ("Trên mặt đồng hồ có các số từ mấy đến mấy?", "Từ 1 đến 12", ["Từ 0 đến 10", "Từ 1 đến 10", "Từ 1 đến 24"]),
                         ("Kim nào trên đồng hồ chỉ giờ?", "Kim ngắn", ["Kim dài", "Cả hai kim", "Không có kim nào"]),
                         ("Em thức dậy đi học vào khoảng mấy giờ sáng là hợp lí?", "6 giờ", ["12 giờ", "10 giờ", "3 giờ"])])
    def after(r):
        h = r.randint(1, 9); k = r.randint(1, 3)
        return (f"Bây giờ là {h} giờ. Sau {k} giờ nữa là mấy giờ?", f"{h + k} giờ", [f"{h} giờ", f"{max(1, h - k)} giờ" if h - k != h + k else "12 giờ", f"{h + k + 1} giờ"])
    return pick(rnd, n, [clock, tomorrow, yesterday, text, after, clock, text])


# ============================================================ LỚP 2
def g2_on_tap(rnd, n):
    def terms(r):
        a, b = r.randint(10, 60), r.randint(5, 39); return numq(f"Hai số hạng là {a} và {b}. Tổng là bao nhiêu?", a + b, near(r, a + b, 2, extra=[a - b if a > b else b - a, a + b + 10]))
    def diff(r):
        a = r.randint(40, 99); b = r.randint(10, a - 5); return numq(f"Số bị trừ là {a}, số trừ là {b}. Hiệu là bao nhiêu?", a - b, near(r, a - b, 2, extra=[a + b if a + b < 200 else a]))
    def more(r):
        x, y = who(r, 2); a = r.randint(15, 50); k = r.randint(3, 15)
        return numq(f"{x} có {a} viên bi, {y} có nhiều hơn {x} {k} viên bi. {y} có bao nhiêu viên bi?", a + k, near(r, a + k, 2, extra=[a - k]))
    def less(r):
        x, y = who(r, 2); a = r.randint(20, 60); k = r.randint(3, 15)
        return numq(f"{x} có {a} cái kẹo, {y} có ít hơn {x} {k} cái kẹo. {y} có bao nhiêu cái kẹo?", a - k, near(r, a - k, 2, extra=[a + k]))
    def ray(r):
        s = r.randint(1, 8) * 10; return numq(f"Trên tia số, các số {s}, {s + 10}, {s + 20}, … Số tiếp theo là số nào?", s + 30, [s + 21, s + 40, s + 25])
    def name(r):
        return r.choice([("Trong phép cộng 35 + 12 = 47, số 47 được gọi là gì?", "Tổng", ["Số hạng", "Hiệu", "Số trừ"]),
                         ("Trong phép trừ 58 − 23 = 35, số 58 được gọi là gì?", "Số bị trừ", ["Số trừ", "Hiệu", "Tổng"]),
                         ("Trong phép trừ 76 − 41 = 35, số 35 được gọi là gì?", "Hiệu", ["Tổng", "Số trừ", "Số hạng"]),
                         ("Trong phép cộng 20 + 15 = 35, số 15 được gọi là gì?", "Số hạng", ["Tổng", "Hiệu", "Số bị trừ"])])
    def est(r):
        a = r.randint(11, 99)
        if a % 10 in (0, 5): return None
        v = (a + 5) // 10 * 10
        return numq(f"Số tròn chục gần {a} nhất là số nào?", v, [v - 10 if v - 10 != a // 10 * 10 or a % 10 > 5 else v + 10, a, v + 20])
    return pick(rnd, n, [terms, diff, more, less, ray, name, est])


def g2_cong_tru_20(rnd, n):
    def add(r):
        a = r.randint(2, 9); b = r.randint(10 - a, 9); return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, extra=[a + b - 10]))
    def sub(r):
        a = r.randint(11, 18); b = r.randint(a - 9, 9); return numq(f"{a} − {b} = ?", a - b, near(r, a - b, 2, extra=[a - b + 2]))
    def miss(r):
        a = r.randint(3, 9); c = r.randint(11, a + 9); return numq(f"Số cần điền: {a} + … = {c}", c - a, near(r, c - a, 2))
    def story(r):
        x = who(r); a, b = r.randint(5, 9), r.randint(4, 9)
        if a + b < 11: return None
        return numq(f"Trong vườn có {a} cây cam và {b} cây bưởi. Trong vườn có tất cả bao nhiêu cây?", a + b, near(r, a + b, 2, extra=[a - b if a > b else b - a]))
    def story_sub(r):
        a = r.randint(11, 18); b = r.randint(a - 9, 9)
        return numq(f"Trên cành có {a} con chim, {b} con bay đi. Trên cành còn lại bao nhiêu con chim?", a - b, near(r, a - b, 2, extra=[a + b]))
    def cmp(r):
        a, b = r.randint(2, 9), r.randint(3, 9); c = r.randint(9, 17); return sign_q(f"Chọn dấu thích hợp: {a} + {b} … {c}", a + b, c)
    def split10(r):
        a = r.randint(6, 9); b = r.randint(11 - a, 9); return (f"Tính {a} + {b} bằng cách làm tròn 10: {a} + {10 - a} + … = ?", f"{a} + {10 - a} + {b - (10 - a)} = {a + b}",
                                                               [f"{a} + {10 - a} + {b} = {a + b + 10 - a}", f"{a} + {10 - a} + {b - (10 - a) + 1} = {a + b + 1}", f"{a} + {10 - a} + {b - (10 - a)} = {a + b - 1}"])
    return pick(rnd, n, [add, sub, miss, story, story_sub, cmp, split10])


def g2_khoi_luong(rnd, n):
    def add(r):
        a, b = r.randint(5, 40), r.randint(3, 30); return numq(f"{a} kg + {b} kg = ?", a + b, near(r, a + b, 2, extra=[abs(a - b)]), "kg")
    def sub(r):
        a = r.randint(20, 80); b = r.randint(5, a - 5); return numq(f"{a} l − {b} l = ?", a - b, near(r, a - b, 2, extra=[a + b if a + b < 150 else a]), "l")
    def heavy(r):
        a, b = r.randint(15, 40), r.randint(15, 40)
        if a == b: return None
        x, y = who(r, 2); return numq(f"{x} cân nặng {a} kg, {y} cân nặng {b} kg. {x if a > b else y} nặng hơn {y if a > b else x} bao nhiêu ki-lô-gam?", abs(a - b), near(r, abs(a - b), 2, 1, extra=[a + b]), "kg")
    def bucket(r):
        a, k = r.randint(2, 5), r.randint(2, 5); return numq(f"Mỗi can chứa {a} l nước. {k} can như thế chứa bao nhiêu lít nước?", a * k, near(r, a * k, 2, 1, extra=[a + k]), "l")
    def text(r):
        return r.choice([("Ki-lô-gam viết tắt là gì?", "kg", ["g", "l", "km"]), ("Lít viết tắt là gì?", "l", ["lt", "kg", "m"]),
                         ("Để biết quả dưa nặng bao nhiêu, em dùng gì?", "Cái cân", ["Cái ca", "Thước kẻ", "Đồng hồ"]),
                         ("Để đong nước mắm, mẹ dùng đơn vị đo nào?", "Lít", ["Ki-lô-gam", "Xăng-ti-mét", "Giờ"]),
                         ("Vật nào thường nặng khoảng 1 kg?", "Một túi đường to", ["Một chiếc lá", "Một cái xe máy", "Một viên bi"]),
                         ("Cái xô nào sau đây đựng được nhiều nước nhất?", "Xô 10 l", ["Xô 5 l", "Xô 8 l", "Xô 3 l"])])
    def balance(r):
        a, b = r.randint(2, 6), r.randint(1, 5); return numq(f"Đĩa cân bên trái có quả bí, đĩa bên phải có quả cân {a} kg và quả cân {b} kg, cân thăng bằng. Quả bí nặng bao nhiêu ki-lô-gam?", a + b, near(r, a + b, 2, 1, extra=[abs(a - b)]), "kg")
    return pick(rnd, n, [add, sub, heavy, bucket, text, balance])


def g2_cong_tru_100(rnd, n):
    def add(r):
        a, b = r.randint(15, 69), r.randint(6, 29)
        if (a % 10) + (b % 10) < 10 or a + b > 99: return None
        return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, extra=[a + b - 10]))
    def sub(r):
        a = r.randint(30, 95); b = r.randint(6, a - 10)
        if a % 10 >= b % 10: return None
        return numq(f"{a} − {b} = ?", a - b, near(r, a - b, 2, extra=[a - b + 10]))
    def story(r):
        a, b = r.randint(25, 58), r.randint(17, 39)
        if a + b > 99 or a % 10 + b % 10 < 10: return None
        return numq(f"Thư viện có {a} truyện tranh và {b} truyện cổ tích. Thư viện có tất cả bao nhiêu quyển truyện?", a + b, near(r, a + b, 2, extra=[a + b - 10]))
    def story_sub(r):
        a = r.randint(50, 95); b = r.randint(18, 45)
        if a % 10 >= b % 10: return None
        return numq(f"Một sợi dây dài {a} cm, cắt đi {b} cm. Sợi dây còn lại dài bao nhiêu xăng-ti-mét?", a - b, near(r, a - b, 2, extra=[a - b + 10]), "cm")
    def miss(r):
        a = r.randint(20, 60); c = r.randint(a + 11, 99)
        return numq(f"Số cần điền: … − {a} = {c - a}", c, near(r, c, 2, extra=[c - 2 * a if c > 2 * a else c + 10]))
    def chain(r):
        a, b, c = r.randint(20, 40), r.randint(15, 30), r.randint(10, 25)
        if a + b - c < 0: return None
        return numq(f"{a} + {b} − {c} = ?", a + b - c, near(r, a + b - c, 2, extra=[a - b + c if a - b + c > 0 else a]))
    return pick(rnd, n, [add, sub, story, story_sub, miss, chain])


def g2_hinh_phang(rnd, n):
    def zigzag(r):
        k = r.randint(2, 4); segs = [r.randint(2, 9) for _ in range(k)]
        return numq(f"Đường gấp khúc gồm {k} đoạn thẳng dài lần lượt {', '.join(f'{s} cm' for s in segs)}. Độ dài đường gấp khúc là bao nhiêu?",
                    sum(segs), near(r, sum(segs), 3, extra=[sum(segs[:-1])]), "cm")
    def same(r):
        k, s = r.randint(3, 5), r.randint(2, 6); return numq(f"Đường gấp khúc gồm {k} đoạn thẳng, mỗi đoạn dài {s} cm. Độ dài đường gấp khúc là:", k * s, near(r, k * s, 2, 1, extra=[k + s]), "cm")
    def text(r):
        return r.choice([("Hình tứ giác có mấy cạnh?", "4 cạnh", ["3 cạnh", "5 cạnh", "6 cạnh"]),
                         ("Ba điểm thẳng hàng là ba điểm như thế nào?", "Cùng nằm trên một đường thẳng", ["Tạo thành hình tam giác", "Cách đều nhau", "Nằm trên hình tròn"]),
                         ("Đoạn thẳng AB có mấy điểm đầu mút?", "2 điểm", ["1 điểm", "3 điểm", "Không có điểm nào"]),
                         ("Hình nào sau đây là hình tứ giác?", "Hình chữ nhật", ["Hình tam giác", "Hình tròn", "Đoạn thẳng"]),
                         ("Đường gấp khúc ABCD gồm mấy đoạn thẳng?", "3 đoạn thẳng", ["4 đoạn thẳng", "2 đoạn thẳng", "1 đoạn thẳng"]),
                         ("Đường gấp khúc MNPQK gồm mấy đoạn thẳng?", "4 đoạn thẳng", ["5 đoạn thẳng", "3 đoạn thẳng", "2 đoạn thẳng"]),
                         ("Hình vuông có mấy góc?", "4 góc", ["3 góc", "5 góc", "2 góc"]),
                         ("Muốn tính độ dài đường gấp khúc, ta làm thế nào?", "Cộng độ dài các đoạn thẳng", ["Lấy đoạn dài nhất", "Đếm số đoạn thẳng", "Nhân hai đoạn thẳng"]),
                         ("Hình tam giác có mấy đỉnh?", "3 đỉnh", ["4 đỉnh", "2 đỉnh", "5 đỉnh"]),
                         ("Qua hai điểm vẽ được mấy đường thẳng?", "Một đường thẳng", ["Hai đường thẳng", "Ba đường thẳng", "Không vẽ được"])])
    return pick(rnd, n, [zigzag, text, same, text])


def g2_thoi_gian(rnd, n):
    def pm(r):
        h = r.randint(13, 23); return (f"{h} giờ còn gọi là mấy giờ?", f"{h - 12} giờ {'chiều' if h < 18 else 'tối'}",
                                       [f"{h - 10} giờ {'chiều' if h < 18 else 'tối'}", f"{h - 12} giờ sáng", f"{h - 11} giờ {'chiều' if h < 18 else 'tối'}"])
    def half(r):
        h = r.randint(1, 11); return (f"Kim giờ chỉ giữa số {h} và số {h + 1}, kim phút chỉ số 6. Đồng hồ chỉ mấy giờ?", f"{h} giờ 30 phút",
                                      [f"{h + 1} giờ 30 phút", f"6 giờ {h * 5} phút", f"{h} giờ 6 phút"])
    def quarter(r):
        h = r.randint(1, 11); m = r.choice([15, 45]); k = m // 5
        return (f"Kim giờ chỉ quá số {h}, kim phút chỉ số {k}. Đồng hồ chỉ mấy giờ?", f"{h} giờ {m} phút", [f"{h} giờ {k} phút", f"{k} giờ {h * 5} phút", f"{h + 1} giờ {m} phút"])
    def date(r):
        d = r.randint(1, 20); days = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu"]; t = r.choice(days)
        return numq(f"{t.capitalize()} tuần này là ngày {d}. {t.capitalize()} tuần sau là ngày bao nhiêu?", d + 7, [d + 1, d + 6, d + 8])
    def text(r):
        return r.choice([("Một ngày có bao nhiêu giờ?", "24 giờ", ["12 giờ", "60 giờ", "10 giờ"]), ("Một giờ có bao nhiêu phút?", "60 phút", ["100 phút", "30 phút", "24 phút"]),
                         ("Tháng 12 có bao nhiêu ngày?", "31 ngày", ["30 ngày", "28 ngày", "29 ngày"]), ("Tháng 4 có bao nhiêu ngày?", "30 ngày", ["31 ngày", "28 ngày", "29 ngày"]),
                         ("Một ngày bắt đầu từ mấy giờ đêm hôm trước?", "12 giờ đêm", ["6 giờ sáng", "7 giờ tối", "1 giờ sáng"]),
                         ("Em ăn trưa lúc khoảng mấy giờ?", "11 giờ trưa", ["8 giờ tối", "3 giờ sáng", "6 giờ sáng"])])
    def after(r):
        h = r.randint(7, 15); k = r.randint(1, 3); return (f"Buổi học bắt đầu lúc {h} giờ, kéo dài {k} giờ. Buổi học kết thúc lúc mấy giờ?", f"{h + k} giờ", [f"{h + k + 1} giờ", f"{h - k} giờ", f"{h} giờ {k * 10} phút"])
    return pick(rnd, n, [pm, half, quarter, date, text, after])


def g2_nhan_chia(rnd, n):
    def mul(r):
        a = r.choice([2, 5]); b = r.randint(1, 10); return numq(f"{a} × {b} = ?", a * b, near(r, a * b, 2, extra=[a + b, a * (b + 1)]))
    def div(r):
        a = r.choice([2, 5]); b = r.randint(1, 10); return numq(f"{a * b} : {a} = ?", b, near(r, b, 2, 1, extra=[a * b - a]))
    def plates(r):
        a = r.choice([2, 5]); k = r.randint(2, 9); it, u = r.choice(ITEMS)
        return numq(f"Mỗi đĩa có {a} {it}. {k} đĩa như thế có bao nhiêu {it}?", a * k, near(r, a * k, 2, 1, extra=[a + k]))
    def share(r):
        a = r.choice([2, 5]); k = r.randint(2, 9); return numq(f"Có {a * k} cái bánh chia đều cho {a} bạn. Mỗi bạn được mấy cái bánh?", k, near(r, k, 2, 1, extra=[a * k - a]))
    def groups(r):
        a = r.choice([2, 5]); k = r.randint(2, 9); return numq(f"Có {a * k} học sinh xếp thành các hàng, mỗi hàng {a} bạn. Xếp được mấy hàng?", k, near(r, k, 2, 1, extra=[a * k + a]))
    def name(r):
        a, b = r.choice([2, 5]), r.randint(2, 9)
        return r.choice([(f"Trong phép nhân {a} × {b} = {a * b}, số {a * b} gọi là gì?", "Tích", ["Thừa số", "Thương", "Số bị chia"]),
                         (f"Trong phép chia {a * b} : {a} = {b}, số {a * b} gọi là gì?", "Số bị chia", ["Số chia", "Thương", "Tích"]),
                         (f"Trong phép chia {a * b} : {a} = {b}, số {b} gọi là gì?", "Thương", ["Số chia", "Tích", "Số bị chia"]),
                         (f"Phép cộng {' + '.join([str(a)] * b)} viết thành phép nhân là:", f"{a} × {b}", [f"{b} × {b}", f"{a} + {b}", f"{a} × {a}"])])
    return pick(rnd, n, [mul, div, plates, share, groups, name])


def g2_hinh_khoi(rnd, n):
    qs = [("Quả bóng có dạng khối gì?", "Khối cầu", ["Khối trụ", "Khối lập phương", "Khối hộp chữ nhật"]),
          ("Lon nước ngọt có dạng khối gì?", "Khối trụ", ["Khối cầu", "Khối lập phương", "Khối hộp chữ nhật"]),
          ("Hộp sữa giấy thường có dạng khối gì?", "Khối hộp chữ nhật", ["Khối cầu", "Khối trụ", "Khối tam giác"]),
          ("Con xúc xắc có dạng khối gì?", "Khối lập phương", ["Khối cầu", "Khối trụ", "Khối hộp chữ nhật"]),
          ("Khối nào lăn được về mọi phía?", "Khối cầu", ["Khối lập phương", "Khối hộp chữ nhật", "Khối trụ"]),
          ("Khối trụ có mấy mặt đáy hình tròn?", "2 mặt", ["1 mặt", "3 mặt", "4 mặt"]),
          ("Khối lập phương có bao nhiêu mặt?", "6 mặt", ["4 mặt", "8 mặt", "12 mặt"]),
          ("Các mặt của khối lập phương là hình gì?", "Hình vuông", ["Hình tròn", "Hình tam giác", "Hình chữ nhật dài"]),
          ("Quả địa cầu có dạng gần giống khối gì?", "Khối cầu", ["Khối trụ", "Khối hộp chữ nhật", "Khối lập phương"]),
          ("Cây bút chì chưa gọt có dạng gần giống khối gì?", "Khối trụ", ["Khối cầu", "Khối lập phương", "Khối tam giác"]),
          ("Viên gạch xây nhà có dạng khối gì?", "Khối hộp chữ nhật", ["Khối cầu", "Khối trụ", "Khối lập phương"]),
          ("Khối nào KHÔNG lăn được?", "Khối lập phương", ["Khối cầu", "Khối trụ", "Quả bóng"]),
          ("Khúc gỗ tròn dùng làm ghế ngồi có dạng khối gì?", "Khối trụ", ["Khối cầu", "Khối hộp chữ nhật", "Khối lập phương"]),
          ("Hộp bánh hình vuông các cạnh bằng nhau có dạng khối gì?", "Khối lập phương", ["Khối trụ", "Khối cầu", "Hình vuông"]),
          ("Viên bi có dạng khối gì?", "Khối cầu", ["Khối trụ", "Khối lập phương", "Khối hộp chữ nhật"])]
    return qs[:n]


def g2_so_1000(rnd, n):
    def build(r):
        a, b, c = r.randint(1, 9), r.randint(0, 9), r.randint(0, 9)
        return numq(f"Số gồm {a} trăm, {b} chục và {c} đơn vị là:", a * 100 + b * 10 + c, [a * 100 + c * 10 + b if b != c else a * 100 + b * 10 + c + 1, a + b + c, a * 10 + b * 100 + c if a != b else 999 - a])
    def value(r):
        x = r.randint(101, 999); d = str(x); i = r.randrange(3); names = ["trăm", "chục", "đơn vị"]
        return (f"Trong số {x}, chữ số {d[i]} thuộc hàng nào?", f"Hàng {names[i]}", [f"Hàng {names[j]}" for j in range(3) if j != i] + ["Hàng nghìn"]) if d.count(d[i]) == 1 else None
    def cmp(r):
        a, b = r.randint(100, 999), r.randint(100, 999); return sign_q(f"Chọn dấu thích hợp: {a} … {b}", a, b)
    def nxt(r):
        a = r.randint(100, 998); return numq(f"Số liền sau của {a} là:", a + 1, near(r, a + 1, 2, extra=[a - 1, a + 10]))
    def big(r):
        xs = r.sample(range(100, 1000), 4); return (f"Số bé nhất trong các số {', '.join(map(str, xs))} là:", str(min(xs)), [str(x) for x in xs if x != min(xs)])
    def read(r):
        units = ["", "một", "hai", "ba", "bốn", "năm", "sáu", "bảy", "tám", "chín"]
        a, b = r.randint(1, 9), r.randint(1, 9); x = a * 100 + b
        return (f"Số \"{units[a]} trăm linh {units[b]}\" viết là:", str(x), [str(a * 100 + b * 10), str(a * 10 + b), f"{a}{b}0"])
    def hundreds(r):
        a = r.randint(1, 8); return numq(f"Số tròn trăm liền sau {a * 100} là:", (a + 1) * 100, [a * 100 + 1, a * 100 + 10, (a + 2) * 100])
    def special(r):
        return r.choice([("Số lớn nhất có ba chữ số là:", "999", ["990", "1000", "900"]), ("Số bé nhất có ba chữ số là:", "100", ["101", "111", "99"]),
                         ("10 trăm bằng bao nhiêu?", "1 000", ["100", "10 000", "110"]), ("Số liền sau của 999 là:", "1 000", ["998", "990", "1 001"])])
    return pick(rnd, n, [build, value, cmp, nxt, big, read, hundreds, special])


def g2_do_dai_tien(rnd, n):
    def dm(r):
        a = r.randint(1, 9); return numq(f"{a} dm = … cm", a * 10, [a, a * 100, a + 10], "")
    def m(r):
        a = r.randint(1, 9); return numq(f"{a} m = … dm", a * 10, [a * 100, a, a + 10], "")
    def mcm(r):
        a = r.randint(1, 5); return numq(f"{a} m = … cm", a * 100, [a * 10, a * 1000, a], "")
    def km(r):
        return r.choice([("1 km = … m", "1 000", ["100", "10", "10 000"]), ("Ki-lô-mét viết tắt là:", "km", ["kg", "m", "mk"]),
                         ("Đơn vị nào dùng để đo quãng đường từ Hà Nội đến Hải Phòng?", "Ki-lô-mét", ["Xăng-ti-mét", "Đề-xi-mét", "Ki-lô-gam"]),
                         ("Chiếc bàn học cao khoảng bao nhiêu?", "7 dm", ["7 cm", "7 km", "7 m"])])
    def money(r):
        a, b = r.choice([(100, 200), (200, 500), (500, 500), (200, 200), (500, 1000 - 500)]); return numq(f"Một tờ {a} đồng và một tờ {b} đồng là bao nhiêu tiền?", a + b, [abs(a - b) or 100, a + b + 100, a * 2 if a != b else a + b - 100], "đồng")
    def change(r):
        p = r.choice([200, 300, 400, 600, 700, 800]); return numq(f"Mua một cái bút giá {p} đồng, đưa cô bán hàng tờ 1 000 đồng. Cô trả lại bao nhiêu tiền?", 1000 - p, [p, 1000 - p + 100, 1000 - p - 100 if p < 900 else 50], "đồng")
    def dist(r):
        a, b = r.randint(10, 40), r.randint(10, 40); return numq(f"Quãng đường từ nhà Lan đến chợ dài {a} km, từ chợ đến bến xe dài {b} km. Quãng đường từ nhà Lan qua chợ đến bến xe dài bao nhiêu ki-lô-mét?", a + b, near(r, a + b, 2, extra=[abs(a - b)]), "km")
    return pick(rnd, n, [dm, m, mcm, km, money, change, dist])


def g2_cong_tru_1000(rnd, n):
    def add(r):
        a, b = r.randint(100, 600), r.randint(100, 350); return numq(f"{a} + {b} = ?", a + b, near(r, a + b, 2, 1, extra=[a + b - 10, a + b + 100]))
    def sub(r):
        a = r.randint(300, 999); b = r.randint(100, a - 50); return numq(f"{a} − {b} = ?", a - b, near(r, a - b, 2, 1, extra=[a - b + 10, a - b - 100]))
    def hundreds(r):
        a, b = r.randint(1, 6) * 100, r.randint(1, 3) * 100; return numq(f"{a} + {b} = ?", a + b, [a + b + 100, abs(a - b), a + b - 100 if a + b > 100 else 50])
    def story(r):
        a, b = r.randint(200, 500), r.randint(100, 400); return numq(f"Trường Hoà Bình có {a} học sinh nam và {b} học sinh nữ. Trường có tất cả bao nhiêu học sinh?", a + b, near(r, a + b, 2, 1, extra=[abs(a - b), a + b + 10]))
    def story_sub(r):
        a = r.randint(400, 900); b = r.randint(120, a - 100); return numq(f"Một cửa hàng có {a} kg gạo, đã bán {b} kg. Cửa hàng còn lại bao nhiêu ki-lô-gam gạo?", a - b, near(r, a - b, 2, 1, extra=[a - b + 10]), "kg")
    def more(r):
        a, k = r.randint(150, 500), r.randint(30, 200); return numq(f"Đàn gà có {a} con, đàn vịt nhiều hơn đàn gà {k} con. Đàn vịt có bao nhiêu con?", a + k, near(r, a + k, 2, 1, extra=[a - k]))
    return pick(rnd, n, [add, sub, hundreds, story, story_sub, more])


def g2_thong_ke(rnd, n):
    def tally(r):
        a, b, c = r.randint(4, 15), r.randint(4, 15), r.randint(4, 15)
        fr = ["Cam", "Táo", "Chuối"]; v = [a, b, c]; i = v.index(max(v))
        if v.count(max(v)) > 1: return None
        return (f"Kiểm đếm số bạn thích từng loại quả: Cam {a} bạn, Táo {b} bạn, Chuối {c} bạn. Loại quả nào được nhiều bạn thích nhất?", fr[i], [x for x in fr if x != fr[i]] + ["Ba loại bằng nhau"])
    def total(r):
        a, b, c = r.randint(3, 12), r.randint(3, 12), r.randint(3, 12)
        return numq(f"Tổ Một có {a} bạn, tổ Hai có {b} bạn, tổ Ba có {c} bạn tham gia trồng cây. Có tất cả bao nhiêu bạn tham gia?", a + b + c, near(r, a + b + c, 3, extra=[a + b]))
    def pic(r):
        k, s = r.choice([2, 5]), r.randint(3, 7)
        return numq(f"Biểu đồ tranh: mỗi hình bông hoa biểu thị {k} bông hoa thật. Lớp 2A có {s} hình bông hoa. Lớp 2A có bao nhiêu bông hoa?", k * s, near(r, k * s, 2, 1, extra=[s, k + s]))
    def chance(r):
        return r.choice([("Hộp chỉ có bi đỏ. Lấy ra một viên bi thì viên bi đó … là bi đỏ.", "chắc chắn", ["có thể", "không thể", "không biết"]),
                         ("Hộp chỉ có bi xanh. Lấy ra một viên bi … là bi vàng.", "không thể", ["chắc chắn", "có thể", "luôn luôn"]),
                         ("Túi có kẹo cam và kẹo dâu. Lấy ra một cái kẹo … là kẹo dâu.", "có thể", ["chắc chắn", "không thể", "luôn luôn"]),
                         ("Ngày mai mặt trời … mọc ở hướng đông.", "chắc chắn", ["có thể", "không thể", "thỉnh thoảng"]),
                         ("Một con mèo … biết bay như chim.", "không thể", ["chắc chắn", "có thể", "luôn luôn"]),
                         ("Tung một đồng xu, đồng xu … ra mặt sấp.", "có thể", ["chắc chắn", "không thể", "luôn luôn"]),
                         ("Thứ Hai tuần sau … sẽ đến.", "chắc chắn", ["có thể", "không thể", "không biết"])])
    def diff(r):
        a, b = r.randint(8, 20), r.randint(2, 7); return numq(f"Kiểm đếm: có {a} bạn thích bóng đá và {b} bạn thích cầu lông. Số bạn thích bóng đá nhiều hơn số bạn thích cầu lông là bao nhiêu?", a - b, near(r, a - b, 2, 1, extra=[a + b]))
    return pick(rnd, n, [tally, total, pic, chance, diff, chance])


# ============================================================ LỚP 4
def g4_on_tap(rnd, n):
    def add(r):
        a, b = r.randint(10000, 60000), r.randint(5000, 39000); return numq(f"{fmt(a)} + {fmt(b)} = ?", a + b, near(r, a + b, 2, 10, extra=[a + b - 1000, a + b + 100]))
    def sub(r):
        a = r.randint(40000, 99999); b = r.randint(10000, a - 1000); return numq(f"{fmt(a)} − {fmt(b)} = ?", a - b, near(r, a - b, 2, 10, extra=[a - b + 1000]))
    def expr(r):
        a, b, c = r.randint(10, 60), r.randint(2, 9), r.randint(2, 9)
        return numq(f"Giá trị của biểu thức a + b × c với a = {a}, b = {b}, c = {c} là:", a + b * c, [(a + b) * c, a * b + c, a + b + c])
    def expr2(r):
        m = r.randint(2, 9); return numq(f"Với m = {m}, giá trị của biểu thức 125 × m là:", 125 * m, [125 + m, 125 * (m + 1), 125 * m - 25])
    def three(r):
        a, b = r.randint(120, 300), r.randint(20, 80); return numq(f"Một kho có {a} bao gạo. Ngày đầu xuất {b} bao, ngày sau xuất gấp đôi ngày đầu. Kho còn lại bao nhiêu bao gạo?", a - 3 * b, [a - 2 * b, a - b, a - 4 * b]) if a > 4 * b else None
    def rnd_(r):
        x = r.randint(10000, 99999); return numq(f"Làm tròn số {fmt(x)} đến hàng nghìn ta được:", round(x / 1000) * 1000 if x % 1000 != 500 else x + 500, [x // 1000 * 1000 + 1000 if x % 1000 < 500 else x // 1000 * 1000, x // 100 * 100, round(x / 10000) * 10000])
    def odd(r):
        xs = r.sample(range(100, 999), 3); ev = [x for x in xs if x % 2 == 0]; od = [x for x in xs if x % 2]
        if not od or len(ev) < 1: return None
        o = od[0]; e = [x + 1 if x % 2 else x for x in xs if x != o][:2]
        return (f"Số nào sau đây là số lẻ?", str(o), [str(e[0]), str(e[1] if len(e) > 1 else e[0] + 2), str(o + 1)])
    return pick(rnd, n, [add, sub, expr, expr2, three, rnd_, odd])


def g4_goc(rnd, n):
    qs = [("Góc nhọn là góc như thế nào?", "Bé hơn góc vuông", ["Bằng góc vuông", "Lớn hơn góc vuông", "Bằng hai góc vuông"]),
          ("Góc tù là góc như thế nào?", "Lớn hơn góc vuông và bé hơn góc bẹt", ["Bé hơn góc vuông", "Bằng góc vuông", "Bằng góc bẹt"]),
          ("Góc vuông có số đo bằng bao nhiêu?", "90°", ["60°", "180°", "45°"]), ("Góc bẹt có số đo bằng bao nhiêu?", "180°", ["90°", "360°", "100°"]),
          ("Góc 45° là góc gì?", "Góc nhọn", ["Góc vuông", "Góc tù", "Góc bẹt"]), ("Góc 120° là góc gì?", "Góc tù", ["Góc nhọn", "Góc vuông", "Góc bẹt"]),
          ("Góc 90° là góc gì?", "Góc vuông", ["Góc nhọn", "Góc tù", "Góc bẹt"]), ("Dụng cụ dùng để đo góc là:", "Thước đo góc", ["Ê-ke", "Com-pa", "Thước dây"]),
          ("Góc bẹt bằng mấy góc vuông?", "2 góc vuông", ["1 góc vuông", "3 góc vuông", "4 góc vuông"]),
          ("Lúc 3 giờ đúng, kim giờ và kim phút tạo thành góc gì?", "Góc vuông", ["Góc nhọn", "Góc tù", "Góc bẹt"]),
          ("Lúc 6 giờ đúng, kim giờ và kim phút tạo thành góc gì?", "Góc bẹt", ["Góc vuông", "Góc nhọn", "Góc tù"]),
          ("Lúc 1 giờ đúng, kim giờ và kim phút tạo thành góc gì?", "Góc nhọn", ["Góc tù", "Góc bẹt", "Góc vuông"]),
          ("Lúc 5 giờ đúng, kim giờ và kim phút tạo thành góc gì?", "Góc tù", ["Góc nhọn", "Góc vuông", "Góc bẹt"]),
          ("Đơn vị đo góc là:", "Độ", ["Xăng-ti-mét", "Mét vuông", "Giây"]),
          ("Góc nào lớn nhất trong các góc sau?", "Góc bẹt", ["Góc tù", "Góc vuông", "Góc nhọn"]),
          ("Hình chữ nhật có mấy góc vuông?", "4 góc vuông", ["2 góc vuông", "3 góc vuông", "1 góc vuông"]),
          ("Một góc có số đo 179° là góc gì?", "Góc tù", ["Góc bẹt", "Góc vuông", "Góc nhọn"])]
    rnd.shuffle(qs)
    return qs[:n]


def g4_so_nhieu_chu_so(rnd, n):
    names = ["trăm triệu", "chục triệu", "triệu", "trăm nghìn", "chục nghìn", "nghìn", "trăm", "chục", "đơn vị"]
    def value(r):
        x = r.randint(10 ** 6, 10 ** 9 - 1); s = str(x); i = r.randrange(len(s)); dg = s[i]
        if s.count(dg) != 1 or dg == "0": return None
        v = int(dg) * 10 ** (len(s) - 1 - i)
        return (f"Giá trị của chữ số {dg} trong số {fmt(x)} là:", fmt(v), [fmt(v * 10), fmt(v // 10) if v >= 10 else fmt(v * 100), dg])
    def place(r):
        x = r.randint(10 ** 7, 10 ** 9 - 1); s = str(x).rjust(9, "0"); i = r.randrange(9 - len(str(x)), 9); dg = s[i]
        if s.count(dg) != 1: return None
        return (f"Trong số {fmt(x)}, chữ số {dg} thuộc hàng nào?", f"Hàng {names[i]}", [f"Hàng {names[j]}" for j in r.sample([k for k in range(9) if k != i], 3)])
    def rnd_(r):
        x = r.randint(1_000_000, 9_999_999); unit = r.choice([100_000, 10_000])
        v = (x + unit // 2) // unit * unit; nm = "trăm nghìn" if unit == 100_000 else "chục nghìn"
        return (f"Làm tròn số {fmt(x)} đến hàng {nm} ta được:", fmt(v), [fmt(v - unit if v - unit > 0 else v + 2 * unit), fmt(v + unit), fmt(x // 1000 * 1000)]) if fmt(x // 1000 * 1000) != fmt(v) else None
    def cmp(r):
        a = r.randint(10 ** 6, 10 ** 8); b = a + r.choice([-1, 1]) * r.randint(1, 900) * r.choice([1, 1000]); return sign_q(f"Chọn dấu thích hợp: {fmt(a)} … {fmt(b)}", a, b)
    def nxt(r):
        a = r.randint(10 ** 5, 10 ** 7); a = a // 1000 * 1000 - 1; return numq(f"Số liền sau của {fmt(a)} là:", a + 1, [a - 1, a + 10, a + 1000])
    def read(r):
        return r.choice([("Số \"ba triệu không trăm linh năm nghìn\" viết là:", "3 005 000", ["3 050 000", "3 500 000", "305 000"]),
                         ("Số 1 000 000 đọc là:", "Một triệu", ["Mười vạn", "Một trăm nghìn", "Mười triệu"]),
                         ("Lớp triệu gồm các hàng nào?", "Triệu, chục triệu, trăm triệu", ["Nghìn, chục nghìn, trăm nghìn", "Đơn vị, chục, trăm", "Triệu, nghìn, trăm"]),
                         ("Số bé nhất có bảy chữ số là:", "1 000 000", ["999 999", "1 000 001", "10 000 000"]),
                         ("Số 45 300 000 có mấy chữ số 0?", "5", ["4", "6", "3"]),
                         ("Số tự nhiên liền trước số 0 là:", "Không có số nào", ["1", "0", "−1"])])
    def big(r):
        xs = r.sample(range(10 ** 6, 10 ** 7), 4); return (f"Số lớn nhất trong các số sau là:", fmt(max(xs)), [fmt(x) for x in xs if x != max(xs)])
    return pick(rnd, n, [value, place, rnd_, cmp, nxt, read, big])


def g4_don_vi_do(rnd, n):
    def yen(r):
        a = r.randint(2, 9); return r.choice([numq(f"{a} yến = … kg", a * 10, [a * 100, a, a * 1000]), numq(f"{a} tạ = … kg", a * 100, [a * 10, a * 1000, a]),
                                             numq(f"{a} tấn = … kg", a * 1000, [a * 100, a * 10, a * 10000]), numq(f"{a} tấn = … tạ", a * 10, [a * 100, a, a * 1000])])
    def area(r):
        a = r.randint(2, 9); return r.choice([numq(f"{a} m² = … dm²", a * 100, [a * 10, a * 1000, a]), numq(f"{a} dm² = … cm²", a * 100, [a * 10, a * 1000, a]),
                                             numq(f"{a} cm² = … mm²", a * 100, [a * 10, a * 1000, a])])
    def time_(r):
        a = r.randint(2, 6); return r.choice([numq(f"{a} phút = … giây", a * 60, [a * 100, a * 10, a * 24]), numq(f"{a} thế kỉ = … năm", a * 100, [a * 10, a * 1000, a * 12]),
                                             numq(f"{a} phút 15 giây = … giây", a * 60 + 15, [a * 100 + 15, a * 60, a + 15])])
    def century(r):
        y, c = r.choice([(1945, "XX"), (2026, "XXI"), (1010, "XI"), (1789, "XVIII"), (938, "X"), (1428, "XV")])
        romans = ["X", "XI", "XV", "XVIII", "XX", "XXI", "XIX", "XIV", "XVII", "IX"]
        return (f"Năm {y} thuộc thế kỉ nào?", f"Thế kỉ {c}", [f"Thế kỉ {x}" for x in r.sample([x for x in romans if x != c], 3)])
    def mixed(r):
        a, b = r.randint(2, 8), r.randint(1, 9); return numq(f"{a} tạ {b} kg = … kg", a * 100 + b, [a * 10 + b, a * 100 + b * 10, a * 1000 + b])
    def story(r):
        a, b = r.randint(2, 6), r.randint(2, 9); return numq(f"Một xe chở {a} tấn gạo, xe thứ hai chở {b} tạ gạo. Cả hai xe chở bao nhiêu tạ gạo?", a * 10 + b, [a + b, a * 100 + b, a * 10 * b])
    return pick(rnd, n, [yen, area, time_, century, mixed, story])


def g4_cong_tru(rnd, n):
    def add(r):
        a, b = r.randint(100000, 600000), r.randint(50000, 390000); return numq(f"{fmt(a)} + {fmt(b)} = ?", a + b, near(r, a + b, 2, 10, extra=[a + b - 10000, a + b + 100]))
    def sub(r):
        a = r.randint(300000, 999999); b = r.randint(100000, a - 1000); return numq(f"{fmt(a)} − {fmt(b)} = ?", a - b, near(r, a - b, 2, 10, extra=[a - b + 10000]))
    def sumdiff(r):
        s, d = r.randint(40, 200) * 2, r.randint(5, 30) * 2
        if d >= s: return None
        big, small = (s + d) // 2, (s - d) // 2
        return (f"Tổng của hai số là {s}, hiệu của chúng là {d}. Hai số đó là:", f"{big} và {small}", [f"{s} và {d}", f"{big + 2} và {small - 2}", f"{s - d} và {d}"])
    def sumdiff2(r):
        s, d = r.randint(20, 60), r.randint(2, 10)
        if (s + d) % 2: s += 1
        x, y = who(r, 2); big, small = (s + d) // 2, (s - d) // 2
        return numq(f"{x} và {y} có tất cả {s} quyển truyện. {x} có nhiều hơn {y} {d} quyển. {x} có bao nhiêu quyển?", big, [small, s - d, big + d])
    def prop(r):
        a, b, c = r.randint(100, 900), r.randint(100, 900), r.randint(1, 9) * 100
        return numq(f"Tính bằng cách thuận tiện: {a} + {c} + {1000 - c} = ?", a + 1000, [a + c, a + 1000 - c, a + 100])
    def miss(r):
        a, c = r.randint(1000, 9000), r.randint(10000, 50000); return numq(f"Tìm x: x + {fmt(a)} = {fmt(c)}", c - a, [c + a, c - a + 10, c - a - 100])
    return pick(rnd, n, [add, sub, sumdiff, sumdiff2, prop, miss])


def g4_vuong_goc(rnd, n):
    qs = [("Hai đường thẳng vuông góc với nhau tạo thành mấy góc vuông?", "4 góc vuông", ["2 góc vuông", "1 góc vuông", "3 góc vuông"]),
          ("Hai đường thẳng song song thì như thế nào?", "Không bao giờ cắt nhau", ["Cắt nhau tạo góc vuông", "Cắt nhau tại một điểm", "Trùng nhau"]),
          ("Dụng cụ thường dùng để vẽ hai đường thẳng vuông góc là:", "Ê-ke", ["Com-pa", "Thước đo góc", "Thước dây"]),
          ("Hình chữ nhật ABCD có cạnh AB song song với cạnh nào?", "Cạnh DC", ["Cạnh AD", "Cạnh BC", "Cạnh AC"]),
          ("Hình chữ nhật ABCD có cạnh AB vuông góc với cạnh nào?", "Cạnh AD và cạnh BC", ["Cạnh DC", "Cạnh AC", "Không cạnh nào"]),
          ("Hình bình hành có đặc điểm gì?", "Hai cặp cạnh đối diện song song và bằng nhau", ["Bốn góc vuông", "Bốn cạnh khác nhau", "Chỉ có một cặp cạnh song song"]),
          ("Hình thoi có đặc điểm gì?", "Bốn cạnh bằng nhau, hai cặp cạnh đối diện song song", ["Bốn góc vuông, các cạnh khác nhau", "Ba cạnh bằng nhau", "Không có cạnh nào song song"]),
          ("Hình nào vừa là hình chữ nhật vừa là hình thoi?", "Hình vuông", ["Hình bình hành", "Hình tam giác", "Hình thang"]),
          ("Hai cạnh đối diện của hình chữ nhật thì như thế nào với nhau?", "Song song và bằng nhau", ["Vuông góc", "Cắt nhau", "Dài gấp đôi nhau"]),
          ("Hai cạnh kề nhau của hình vuông thì như thế nào với nhau?", "Vuông góc", ["Song song", "Trùng nhau", "Không gặp nhau"]),
          ("Đường ray xe lửa giống hình ảnh của hai đường thẳng như thế nào?", "Song song", ["Vuông góc", "Cắt nhau", "Gấp khúc"]),
          ("Trong thực tế, mép bảng và mép tường ở góc lớp thường tạo hình ảnh hai đường thẳng như thế nào?", "Vuông góc", ["Song song", "Trùng nhau", "Không liên quan"]),
          ("Hình bình hành có mấy cặp cạnh song song?", "2 cặp", ["1 cặp", "3 cặp", "4 cặp"]),
          ("Một hình bình hành có hai cạnh dài 8 cm và 5 cm. Chu vi hình bình hành là:", "26 cm", ["13 cm", "40 cm", "21 cm"]),
          ("Một hình thoi có cạnh 6 cm. Chu vi hình thoi là:", "24 cm", ["12 cm", "36 cm", "18 cm"])]
    return qs[:n]


def g4_nhan_chia(rnd, n):
    def mul(r):
        a, b = r.randint(120, 999), r.randint(11, 59); return numq(f"{a} × {b} = ?", a * b, [a * b + a, a * (b % 10) + a * (b // 10), a * b - 10])
    def div(r):
        b = r.randint(12, 48); q = r.randint(11, 99); return numq(f"{b * q} : {b} = ?", q, near(r, q, 2, 1, extra=[q * 10]))
    def ten(r):
        a = r.randint(12, 999); k = r.choice([10, 100, 1000]); return numq(f"{a} × {k} = ?", a * k, [a * k * 10, a + k, a * k // 10 if a * k // 10 != a else a * k + 1])
    def avg(r):
        k = r.randint(3, 4); xs = [r.randint(20, 60) for _ in range(k)]; s = sum(xs)
        if s % k: xs[-1] += k - s % k; s = sum(xs)
        return numq(f"Trung bình cộng của các số {', '.join(map(str, xs))} là:", s // k, [s, s // k + 1, s // (k - 1) if s % (k - 1) == 0 else s // k - 2])
    def story(r):
        a, b = r.randint(12, 45), r.randint(15, 35); return numq(f"Mỗi hộp có {a} cái bút chì. {b} hộp như thế có bao nhiêu cái bút chì?", a * b, [a + b, a * b + a, a * b - b])
    def story_div(r):
        b = r.randint(12, 36); q = r.randint(15, 60); return numq(f"Có {b * q} quyển sách xếp đều vào {b} ngăn. Mỗi ngăn có bao nhiêu quyển?", q, near(r, q, 3, 1))
    def prop(r):
        a, b = r.randint(12, 99), r.choice([(25, 4), (5, 2), (125, 8), (50, 2)])
        return numq(f"Tính bằng cách thuận tiện: {b[0]} × {a} × {b[1]} = ?", a * b[0] * b[1], [a * (b[0] + b[1]), a * b[0], a + b[0] * b[1]])
    return pick(rnd, n, [mul, div, ten, avg, story, story_div, prop])


def g4_thong_ke(rnd, n):
    def maxv(r):
        xs = r.sample(range(10, 60), 5); return numq(f"Dãy số liệu số cây mỗi lớp trồng được: {', '.join(map(str, xs))}. Lớp trồng nhiều nhất được bao nhiêu cây?", max(xs), [x for x in xs if x != max(xs)][:3])
    def diff(r):
        xs = r.sample(range(10, 60), 4); return numq(f"Dãy số liệu: {', '.join(map(str, xs))}. Số lớn nhất hơn số bé nhất bao nhiêu?", max(xs) - min(xs), near(r, max(xs) - min(xs), 3, 1, extra=[max(xs) + min(xs)]))
    def count(r):
        xs = [r.randint(1, 50) for _ in range(r.randint(5, 8))]; return numq(f"Dãy số liệu {', '.join(map(str, xs))} có bao nhiêu số liệu?", len(xs), near(r, len(xs), 2, 1))
    def dice(r):
        t, k = r.randint(20, 50), r.randint(3, 12); return (f"Gieo một con xúc xắc {t} lần, mặt 6 chấm xuất hiện {k} lần. Câu nào đúng?", f"Mặt 6 chấm xuất hiện {k} lần trong {t} lần gieo",
                                                            [f"Mặt 6 chấm xuất hiện {t} lần", f"Mặt 6 chấm xuất hiện {t - k} lần trong {t} lần gieo", "Mặt 6 chấm không xuất hiện lần nào"])
    def coin(r):
        t = r.randint(10, 30); s = r.randint(3, t - 3); return numq(f"Tung đồng xu {t} lần, có {s} lần xuất hiện mặt sấp. Có bao nhiêu lần xuất hiện mặt ngửa?", t - s, near(r, t - s, 2, 1, extra=[s]))
    def col(r):
        a, b, c = r.randint(20, 50), r.randint(20, 50), r.randint(20, 50); return numq(f"Biểu đồ cột cho biết số sách quyên góp: lớp 4A {a} quyển, lớp 4B {b} quyển, lớp 4C {c} quyển. Ba lớp quyên góp tất cả bao nhiêu quyển?", a + b + c, near(r, a + b + c, 3, 1, extra=[a + b]))
    def text(r):
        return r.choice([("Biểu đồ cột dùng để làm gì?", "Biểu diễn và so sánh các số liệu", ["Vẽ tranh trang trí", "Đo độ dài", "Tính diện tích"]),
                         ("Trong biểu đồ cột, cột càng cao thì số liệu như thế nào?", "Càng lớn", ["Càng bé", "Không thay đổi", "Bằng 0"])])
    return pick(rnd, n, [maxv, diff, count, dice, coin, col, text])


def _fr(r, lo=2, hi=12):
    d = r.randint(lo, hi); num = r.randint(1, d - 1); return Fraction(num, d), num, d


def g4_phan_so(rnd, n):
    def simp(r):
        k = r.randint(2, 6); a, b = r.randint(1, 8), r.randint(2, 9)
        if a >= b or gcd(a, b) != 1: return None
        return (f"Rút gọn phân số {a * k}/{b * k} ta được phân số tối giản:", f"{a}/{b}", [f"{a * k // 2}/{b * k // 2}" if k % 2 == 0 and k > 2 else f"{a + 1}/{b}", f"{b}/{a}", f"{a}/{b + 1}"])
    def equal(r):
        a, b = r.randint(1, 5), r.randint(2, 9)
        if a >= b: return None
        k = r.randint(2, 5); return (f"Phân số nào bằng phân số {a}/{b}?", f"{a * k}/{b * k}", [f"{a + k}/{b + k}", f"{a * k}/{b + k}", f"{a + 1}/{b * k}"])
    def cmp(r):
        d = r.randint(5, 12); a, b = r.sample(range(1, d), 2); return sign_q(f"Chọn dấu thích hợp: {a}/{d} … {b}/{d}", a, b)
    def cmp1(r):
        a, b = r.randint(1, 9), r.randint(1, 9)
        if a == b: return None
        return (f"Phân số {a}/{b} so với 1 thì như thế nào?", "Bé hơn 1" if a < b else "Lớn hơn 1", ["Lớn hơn 1" if a < b else "Bé hơn 1", "Bằng 1", "Không so sánh được"])
    def common(r):
        b, c = r.choice([(2, 3), (3, 4), (2, 5), (4, 5), (3, 5)]); return (f"Quy đồng mẫu số hai phân số 1/{b} và 1/{c} ta được:", f"{c}/{b * c} và {b}/{b * c}",
                                                                          [f"{b}/{b * c} và {c}/{b * c}", f"1/{b * c} và 1/{b * c}", f"{c}/{b + c} và {b}/{b + c}"])
    def read(r):
        f, a, b = _fr(r); words = {2: "phần hai", 3: "phần ba", 4: "phần tư", 5: "phần năm", 6: "phần sáu", 7: "phần bảy", 8: "phần tám", 9: "phần chín", 10: "phần mười", 11: "phần mười một", 12: "phần mười hai"}
        nums = ["", "Một", "Hai", "Ba", "Bốn", "Năm", "Sáu", "Bảy", "Tám", "Chín", "Mười", "Mười một"]
        return (f"Phân số \"{nums[a]} {words[b]}\" viết là:", f"{a}/{b}", [f"{b}/{a}", f"{a}/{b + 1}", f"{a + 1}/{b}"])
    def part(r):
        d = r.randint(4, 10); k = r.randint(1, d - 1); return (f"Chia một cái bánh thành {d} phần bằng nhau, Lan ăn {k} phần. Lan đã ăn bao nhiêu phần cái bánh?", f"{k}/{d}", [f"{d}/{k}", f"{d - k}/{d}" if d - k != k else f"{k}/{d + 1}", f"{k}/{d - k}" if d - k != d else f"1/{d}"])
    return pick(rnd, n, [simp, equal, cmp, cmp1, common, read, part])


def g4_cong_tru_ps(rnd, n):
    def same_add(r):
        d = r.randint(5, 15); a = r.randint(1, d - 2); b = r.randint(1, d - a - 1); s = Fraction(a + b, d)
        return (f"{a}/{d} + {b}/{d} = ?", frac(s), [f"{a + b}/{d + d}", frac(Fraction(a + b + 1, d)), frac(Fraction(abs(a - b) or 1, d))]) if frac(s) != f"{a + b}/{d + d}" else None
    def same_sub(r):
        d = r.randint(5, 15); a = r.randint(3, d - 1); b = r.randint(1, a - 1); s = Fraction(a - b, d)
        return (f"{a}/{d} − {b}/{d} = ?", frac(s), [frac(Fraction(a + b, d)), frac(Fraction(a - b + 1, d)), f"{a - b}/{d * 2}"])
    def diff_add(r):
        b, c = r.choice([(2, 4), (3, 6), (2, 6), (4, 8), (3, 9), (5, 10)]); a1 = 1; a2 = r.randint(1, c - 1); s = Fraction(a1, b) + Fraction(a2, c)
        return (f"1/{b} + {a2}/{c} = ?", frac(s), [f"{1 + a2}/{b + c}", frac(s + Fraction(1, c)), frac(Fraction(1 + a2, c))]) if frac(s) != frac(Fraction(1 + a2, c)) else None
    def whole(r):
        k = r.randint(1, 3); a, d = r.randint(1, 4), r.randint(5, 9); s = k + Fraction(a, d)
        return (f"{k} + {a}/{d} = ?", frac(s), [f"{k + a}/{d}", f"{k * a}/{d}", frac(s + 1)])
    def story(r):
        d = r.choice([5, 7, 8, 9]); a = r.randint(1, d - 3); b = r.randint(1, d - a - 1)
        return (f"Ngày thứ nhất bạn Minh đọc được {a}/{d} quyển sách, ngày thứ hai đọc được {b}/{d} quyển sách. Cả hai ngày Minh đọc được bao nhiêu phần quyển sách?",
                frac(Fraction(a + b, d)), [f"{a + b}/{2 * d}", frac(Fraction(abs(a - b) or 1, d)) if abs(a - b) else frac(Fraction(a + b + 1, d)), frac(Fraction(a * b, d)) if a * b < d and a * b != a + b else frac(Fraction(a + b + 2, d))])
    def rest(r):
        d = r.choice([4, 5, 6, 8]); a = r.randint(1, d - 1)
        return (f"Một bể nước đã có nước {a}/{d} bể. Còn bao nhiêu phần bể chưa có nước?", frac(Fraction(d - a, d)), [frac(Fraction(a, d)) if a != d - a else f"{a}/{d + 1}", f"1/{d}" if d - a != 1 else f"2/{d}", f"{d}/{d - a}"])
    return pick(rnd, n, [same_add, same_sub, diff_add, whole, story, rest])


def g4_nhan_chia_ps(rnd, n):
    def mul(r):
        a, b, c, d = r.randint(1, 5), r.randint(2, 7), r.randint(1, 5), r.randint(2, 7)
        if a >= b or c >= d: return None
        s = Fraction(a * c, b * d); return (f"{a}/{b} × {c}/{d} = ?", frac(s), [f"{a + c}/{b + d}", frac(Fraction(a * d, b * c)), f"{a * c}/{b + d}"]) if len({frac(s), f"{a + c}/{b + d}", frac(Fraction(a * d, b * c)), f"{a * c}/{b + d}"}) == 4 else None
    def div(r):
        a, b, c, d = r.randint(1, 5), r.randint(2, 7), r.randint(1, 5), r.randint(2, 7)
        if a >= b or c >= d: return None
        s = Fraction(a * d, b * c); opts = {frac(s), frac(Fraction(a * c, b * d)), f"{a}/{b * c}", frac(Fraction(b * c, a * d))}
        return (f"{a}/{b} : {c}/{d} = ?", frac(s), [frac(Fraction(a * c, b * d)), f"{a}/{b * c}", frac(Fraction(b * c, a * d))]) if len(opts) == 4 else None
    def of(r):
        d = r.choice([2, 3, 4, 5, 6, 8]); a = r.randint(1, d - 1); k = r.randint(2, 9) * d
        return numq(f"{a}/{d} của {k} là bao nhiêu?", k * a // d, [k // d, k * d // a if k * d % a == 0 else k - a, k - k * a // d if k - k * a // d != k * a // d else k])
    def story(r):
        d = r.choice([3, 4, 5]); a = r.randint(1, d - 1); k = r.randint(4, 12) * d
        return numq(f"Lớp 4A có {k} học sinh, trong đó {a}/{d} số học sinh thích môn Toán. Lớp 4A có bao nhiêu học sinh thích môn Toán?", k * a // d, [k // d if a != 1 else k // d + 2, k - k * a // d if k - k * a // d != k * a // d else k - 1, k * a])
    def area(r):
        a, b, c, d = r.randint(1, 4), r.randint(2, 6), r.randint(1, 4), r.randint(2, 6)
        if a >= b or c >= d: return None
        s = Fraction(a * c, b * d); return (f"Hình chữ nhật có chiều dài {a}/{b} m, chiều rộng {c}/{d} m. Diện tích hình chữ nhật là:", f"{frac(s)} m²",
                                            [f"{frac(Fraction(a, b) + Fraction(c, d))} m²", f"{frac(2 * (Fraction(a, b) + Fraction(c, d)))} m²", f"{a * c}/{b + d} m²"]) if len({frac(s), frac(Fraction(a, b) + Fraction(c, d)), frac(2 * (Fraction(a, b) + Fraction(c, d))), f"{a * c}/{b + d}"}) == 4 else None
    def wh(r):
        k = r.randint(2, 6); a, b = r.randint(1, 5), r.randint(2, 9)
        if a >= b: return None
        s = Fraction(a * k, b); return (f"{a}/{b} × {k} = ?", frac(s), [f"{a * k}/{b * k}", frac(Fraction(a, b * k)), f"{a + k}/{b}"]) if len({frac(s), f"{a * k}/{b * k}", frac(Fraction(a, b * k)), f"{a + k}/{b}"}) == 4 else None
    return pick(rnd, n, [mul, div, of, story, area, wh])


# ============================================================ LỚP 5
def g5_on_tap(rnd, n):
    def mixed(r):
        k, a, b = r.randint(1, 5), r.randint(1, 4), r.randint(5, 9); return (f"Hỗn số {k} {a}/{b} viết thành phân số là:", f"{k * b + a}/{b}", [f"{k + a}/{b}", f"{k * a + b}/{b}", f"{k * b}/{a}"])
    def decfr(r):
        a = r.randint(1, 99); d = r.choice([10, 100]) if a < 10 else 100
        return (f"Phân số nào là phân số thập phân?", f"{a}/{d}", [f"{a}/{d - 1}", f"{a}/{d // 2 + 3}", f"{a}/3"]) if a % 3 != 0 or True else None
    def todec(r):
        b, k = r.choice([(2, 5), (4, 25), (5, 2), (20, 5), (25, 4), (50, 2)]); a = r.randint(1, b - 1)
        return (f"Viết phân số {a}/{b} thành phân số thập phân:", f"{a * k}/{b * k}", [f"{a + k}/{b * k}", f"{a * k}/{b + k}", f"{a}/{b * 10}"])
    def ratio_sum(r):
        a, b = r.randint(1, 4), r.randint(2, 5)
        if a == b: return None
        u = r.randint(5, 20); s = (a + b) * u; x, y = who(r, 2)
        return numq(f"Tổng hai số là {s}. Số bé bằng {min(a, b)}/{max(a, b)} số lớn. Số lớn là:", max(a, b) * u, [min(a, b) * u, s // max(a, b) if s % max(a, b) == 0 else u, s - u])
    def cmp(r):
        a, b, c, d = r.randint(1, 8), r.randint(2, 9), r.randint(1, 8), r.randint(2, 9)
        if a >= b or c >= d or Fraction(a, b) == Fraction(c, d): return None
        return sign_q(f"Chọn dấu thích hợp: {a}/{b} … {c}/{d}", Fraction(a, b), Fraction(c, d))
    def add(r):
        a, b, c, d = r.randint(1, 4), r.choice([3, 4, 5, 6]), r.randint(1, 4), r.choice([2, 3, 4, 8])
        if a >= b or c >= d or b == d: return None
        s = Fraction(a, b) + Fraction(c, d); return (f"{a}/{b} + {c}/{d} = ?", frac(s), [f"{a + c}/{b + d}", frac(s + Fraction(1, b * d)), frac(abs(Fraction(a, b) - Fraction(c, d)))])
    return pick(rnd, n, [mixed, decfr, todec, ratio_sum, cmp, add])


def g5_so_thap_phan(rnd, n):
    def value(r):
        x = Fraction(r.randint(1001, 99999), 1000); s = dec(x, 3); i = r.randrange(len(s) - 3, len(s)); d = s[i]
        if s.count(d) != 1 or d == "0": return None
        place = ["phần mười", "phần trăm", "phần nghìn"][i - (len(s) - 3)]
        return (f"Trong số {s}, chữ số {d} thuộc hàng nào?", f"Hàng {place}", [f"Hàng {p}" for p in ["phần mười", "phần trăm", "phần nghìn", "chục"] if p != place][:3])
    def cmp(r):
        a = Fraction(r.randint(100, 999), 100); b = a + Fraction(r.choice([-1, 1]) * r.randint(1, 30), 100)
        return sign_q(f"Chọn dấu thích hợp: {dec(a, 2)} … {dec(b)}", a, b)
    def rnd_(r):
        x = Fraction(r.randint(1001, 9999), 100) + Fraction(r.choice([1, 2, 3, 4, 6, 7, 8, 9]), 1000)
        v = Fraction(round(x * 10), 10)
        return (f"Làm tròn số {dec(x, 3)} đến hàng phần mười ta được:", dec(v, 1), [dec(v + Fraction(1, 10), 1), dec(Fraction(int(x * 100), 100), 2), dec(Fraction(round(x)), 0)])
    def unit(r):
        a, b = r.randint(1, 9), r.randint(1, 9)
        return r.choice([(f"{a} m {b} cm = … m", dec(a + Fraction(b, 100), 2), [dec(a + Fraction(b, 10), 1), f"{a}{b}", dec(a + Fraction(b, 1000), 3)]),
                         (f"{a} kg {b * 10 + 5} g = … kg", dec(a + Fraction(b * 10 + 5, 1000), 3), [dec(a + Fraction(b * 10 + 5, 100), 2), f"{a},{b}5", dec(a + Fraction(b, 10) + Fraction(5, 100), 2)]),
                         (f"{a} m {b} dm = … m", dec(a + Fraction(b, 10), 1), [dec(a + Fraction(b, 100), 2), f"{a}{b}", dec(a + Fraction(b, 1000), 3)])])
    def read(r):
        return r.choice([("Số thập phân gồm 5 đơn vị, 3 phần mười, 7 phần trăm viết là:", "5,37", ["5,307", "53,7", "5,73"]),
                         ("Phân số 7/10 viết dưới dạng số thập phân là:", "0,7", ["7,10", "0,07", "7,0"]),
                         ("Phân số 25/100 viết dưới dạng số thập phân là:", "0,25", ["2,5", "0,025", "25,0"]),
                         ("Số 0,5 bằng phân số nào?", "1/2", ["1/5", "5/100", "2/5"]),
                         ("Số 2,050 viết gọn lại là:", "2,05", ["2,5", "20,5", "2,005"]),
                         ("Số \"mười hai phẩy không năm\" viết là:", "12,05", ["12,5", "12,005", "120,5"])])
    def big(r):
        xs = list(dict.fromkeys(Fraction(r.randint(100, 999), 100) for _ in range(6)))[:4]
        if len(xs) < 4: return None
        return ("Số lớn nhất trong các số sau là:", dec(max(xs)), [dec(x) for x in xs if x != max(xs)])
    return pick(rnd, n, [value, cmp, rnd_, unit, read, big])


def g5_dien_tich(rnd, n):
    def ha(r):
        a = r.randint(2, 9); return r.choice([numq(f"{a} ha = … m²", a * 10000, [a * 1000, a * 100, a * 100000]), numq(f"{a} km² = … ha", a * 100, [a * 10, a * 1000, a * 10000]),
                                             numq(f"{a} m² = … cm²", a * 10000, [a * 100, a * 1000, a * 100000]), numq(f"{a * 100} ha = … km²", a, [a * 10, a * 100, a * 1000])])
    def text(r):
        return r.choice([("Héc-ta viết tắt là:", "ha", ["hm", "hc", "ht"]), ("1 km² bằng bao nhiêu ha?", "100 ha", ["10 ha", "1 000 ha", "10 000 ha"]),
                         ("Đơn vị nào thích hợp để đo diện tích một khu rừng lớn?", "Ki-lô-mét vuông", ["Xăng-ti-mét vuông", "Mi-li-mét vuông", "Đề-xi-mét vuông"]),
                         ("Đơn vị nào thích hợp để đo diện tích một con tem?", "Xăng-ti-mét vuông", ["Héc-ta", "Ki-lô-mét vuông", "Mét vuông"]),
                         ("Hai đơn vị đo diện tích liền nhau hơn kém nhau bao nhiêu lần?", "100 lần", ["10 lần", "1 000 lần", "2 lần"])])
    def field(r):
        a, b = r.randint(100, 400), r.randint(50, 250); s = a * b
        return (f"Một khu đất hình chữ nhật dài {a} m, rộng {b} m. Diện tích khu đất là bao nhiêu héc-ta?", f"{dec(Fraction(s, 10000))} ha",
                [f"{dec(Fraction(s, 1000))} ha", f"{dec(Fraction(s, 100))} ha", f"{fmt(s)} ha"])
    def mixed(r):
        a, b = r.randint(2, 8), r.randint(1, 99); return numq(f"{a} m² {b} dm² = … dm²", a * 100 + b, [a * 10 + b, a * 1000 + b, a + b])
    return pick(rnd, n, [ha, text, field, mixed])


def g5_phep_tinh_stp(rnd, n):
    def add(r):
        a, b = Fraction(r.randint(100, 9999), 100), Fraction(r.randint(10, 999), 100); return (f"{dec(a, 2)} + {dec(b, 2)} = ?", dec(a + b), [dec(a + b + Fraction(1, 10)), dec(a + b - Fraction(1, 100)), dec(a + b * 10)])
    def sub(r):
        a = Fraction(r.randint(1000, 9999), 100); b = Fraction(r.randint(100, int(a * 100) - 50), 100); return (f"{dec(a, 2)} − {dec(b, 2)} = ?", dec(a - b), [dec(a - b + Fraction(1, 10)), dec(a - b - Fraction(1, 100)), dec(a + b)])
    def mul(r):
        a = Fraction(r.randint(11, 99), 10); k = r.randint(2, 9); return (f"{dec(a, 1)} × {k} = ?", dec(a * k), [dec(a * k * 10), dec(a * k / 10), dec(a + k)])
    def mul10(r):
        a = Fraction(r.randint(1001, 99999), 1000); k = r.choice([10, 100]); return (f"{dec(a, 3)} × {k} = ?", dec(a * k), [dec(a * k * 10), dec(a / k), dec(a * k / 100 * 10 if k == 100 else a * 1000)]) if len({dec(a * k), dec(a * k * 10), dec(a / k), dec(a * 1000 if k == 10 else a * 10)}) == 4 else None
    def div(r):
        q = Fraction(r.randint(11, 99), 10); k = r.randint(2, 9); return (f"{dec(q * k)} : {k} = ?", dec(q), [dec(q * 10), dec(q / 10), dec(q + Fraction(1, 10))])
    def mul01(r):
        a = Fraction(r.randint(101, 9999), 10); return (f"{dec(a)} × 0,1 = ?", dec(a / 10), [dec(a * 10), dec(a / 100), dec(a + Fraction(1, 10))])
    def story(r):
        p = Fraction(r.randint(15, 60), 10); k = r.randint(2, 6)
        return (f"Mỗi chai dầu ăn chứa {dec(p)} l. {k} chai như thế chứa bao nhiêu lít dầu?", f"{dec(p * k)} l", [f"{dec(p * k * 10)} l", f"{dec(p + k)} l", f"{dec(p * k - 1)} l"])
    return pick(rnd, n, [add, sub, mul, mul10, div, mul01, story])


def g5_hinh_phang(rnd, n):
    def tri(r):
        a, h = r.randint(4, 20), r.randint(3, 15)
        if a * h % 2: h += 1
        return numq(f"Hình tam giác có độ dài đáy {a} cm, chiều cao {h} cm. Diện tích hình tam giác là:", a * h // 2, [a * h, a + h, (a + h) * 2], "cm²")
    def trap(r):
        a, b, h = r.randint(8, 20), r.randint(3, 7), r.randint(2, 10)
        if (a + b) * h % 2: h += 1
        return numq(f"Hình thang có hai đáy dài {a} cm và {b} cm, chiều cao {h} cm. Diện tích hình thang là:", (a + b) * h // 2, [(a + b) * h, a * b * h // 2 if a * b * h % 2 == 0 else a * b, (a + b + h)], "cm²")
    def circ(r):
        rr = r.randint(2, 9); c = Fraction(314, 100) * 2 * rr
        return (f"Hình tròn có bán kính {rr} cm. Chu vi hình tròn là (lấy π = 3,14):", f"{dec(c)} cm", [f"{dec(Fraction(314, 100) * rr)} cm", f"{dec(Fraction(314, 100) * rr * rr)} cm", f"{dec(c + 1)} cm"])
    def area_c(r):
        rr = r.randint(2, 9); s = Fraction(314, 100) * rr * rr
        return (f"Hình tròn có bán kính {rr} cm. Diện tích hình tròn là (lấy π = 3,14):", f"{dec(s)} cm²", [f"{dec(Fraction(314, 100) * 2 * rr)} cm²", f"{dec(Fraction(314, 100) * rr)} cm²", f"{dec(s * 2)} cm²"])
    def diam(r):
        d = r.randint(2, 12) * 2; return numq(f"Hình tròn có đường kính {d} cm. Bán kính hình tròn là:", d // 2, [d * 2, d, d + 2], "cm")
    def text(r):
        return r.choice([("Hình thang có mấy cặp cạnh đối diện song song?", "1 cặp", ["2 cặp", "Không có cặp nào", "3 cặp"]),
                         ("Muốn tính diện tích hình tam giác, ta làm thế nào?", "Lấy độ dài đáy nhân chiều cao rồi chia cho 2", ["Lấy đáy nhân chiều cao", "Cộng ba cạnh", "Lấy đáy cộng chiều cao rồi nhân 2"]),
                         ("Hình thang vuông có mấy góc vuông?", "2 góc vuông", ["1 góc vuông", "4 góc vuông", "3 góc vuông"]),
                         ("Đường kính của hình tròn dài gấp mấy lần bán kính?", "2 lần", ["3 lần", "4 lần", "Bằng nhau"]),
                         ("Dụng cụ dùng để vẽ hình tròn là:", "Com-pa", ["Ê-ke", "Thước đo góc", "Thước dây"])])
    return pick(rnd, n, [tri, trap, circ, area_c, diam, text])


def g5_ti_so(rnd, n):
    def ratio(r):
        a, b = r.randint(2, 9), r.randint(2, 9)
        if a == b: return None
        return (f"Lớp có {a} bạn nam và {b} bạn nữ. Tỉ số của số bạn nam và số bạn nữ là:", f"{a}/{b}", [f"{b}/{a}", f"{a}/{a + b}", f"{b}/{a + b}"])
    def pct(r):
        p, t = r.choice([10, 20, 25, 40, 50, 75]), r.randint(2, 20) * 20; return numq(f"{p}% của {t} là bao nhiêu?", t * p // 100, [t * p // 10 if t * p // 10 != t * p // 100 else t - 1, t - t * p // 100 if t - t * p // 100 != t * p // 100 else t, p])
    def pct2(r):
        a, t = r.randint(2, 14), 20; return (f"Lớp có {t} học sinh, trong đó có {a} học sinh giỏi. Số học sinh giỏi chiếm bao nhiêu phần trăm?", f"{a * 5}%", [f"{a}%", f"{a * 10}%", f"{100 - a * 5}%"]) if a * 5 != 50 else None
    def sumr(r):
        a, b = r.randint(1, 4), r.randint(2, 6)
        if a >= b or gcd(a, b) != 1: return None
        u = r.randint(4, 25); return numq(f"Tổng của hai số là {(a + b) * u}, tỉ số của hai số là {a}/{b}. Số bé là:", a * u, [b * u, (a + b) * u // b if (a + b) * u % b == 0 else u, u])
    def diffr(r):
        a, b = r.randint(1, 4), r.randint(2, 7)
        if a >= b or gcd(a, b) != 1: return None
        u = r.randint(4, 25); return numq(f"Hiệu của hai số là {(b - a) * u}, tỉ số của hai số là {a}/{b}. Số lớn là:", b * u, [a * u, (b - a) * u * b, u * (a + b)])
    def scale(r):
        k = r.choice([1000, 10000, 100000]); cm = r.randint(2, 9); real = cm * k
        unit = (f"{fmt(real // 100)} m" if real < 100000 else f"{fmt(real // 100000)} km")
        return (f"Bản đồ tỉ lệ 1 : {fmt(k)}. Độ dài {cm} cm trên bản đồ ứng với độ dài thật là:", unit,
                [f"{fmt(real // 10)} m" if real < 100000 else f"{fmt(real // 10000)} km", f"{fmt(real)} m" if real < 100000 else f"{fmt(real // 1000)} km", f"{cm} m"])
    def disc(r):
        p, d = r.randint(10, 50) * 10000, r.choice([10, 20, 25]); return numq(f"Một cái áo giá {fmt(p)} đồng, được giảm giá {d}%. Giá cái áo sau khi giảm là bao nhiêu?", p - p * d // 100, [p * d // 100, p + p * d // 100, p - d * 1000], "đồng")
    return pick(rnd, n, [ratio, pct, pct2, sumr, diffr, scale, disc])


def g5_the_tich(rnd, n):
    def conv(r):
        a = r.randint(2, 9); return r.choice([numq(f"{a} dm³ = … cm³", a * 1000, [a * 100, a * 10, a * 10000]), numq(f"{a} m³ = … dm³", a * 1000, [a * 100, a * 10, a * 10000]),
                                             numq(f"{fmt(a * 1000)} cm³ = … dm³", a, [a * 10, a * 100, a * 1000]), (f"{a} dm³ = … l", f"{a} l", [f"{a * 10} l", f"{a * 1000} l", f"{a * 100} l"])])
    def dec_(r):
        a = r.randint(1, 9); b = r.randint(100, 900); return (f"{a} dm³ {b} cm³ = … dm³", dec(a + Fraction(b, 1000)), [dec(a + Fraction(b, 100)), f"{a}{b}", dec(a + Fraction(b, 10000))])
    def text(r):
        return r.choice([("Xăng-ti-mét khối viết tắt là:", "cm³", ["cm²", "cm", "cm3l"]), ("1 dm³ bằng bao nhiêu lít?", "1 l", ["10 l", "100 l", "1 000 l"]),
                         ("Hai đơn vị đo thể tích liền nhau hơn kém nhau bao nhiêu lần?", "1 000 lần", ["100 lần", "10 lần", "10 000 lần"]),
                         ("Đơn vị nào thích hợp để đo thể tích một bể bơi?", "Mét khối", ["Xăng-ti-mét khối", "Mét vuông", "Ki-lô-gam"]),
                         ("Thể tích của một hình là gì?", "Phần không gian mà hình đó chiếm", ["Tổng độ dài các cạnh", "Diện tích một mặt", "Độ cao của hình"]),
                         ("Hình lập phương cạnh 1 cm có thể tích là:", "1 cm³", ["1 cm²", "6 cm³", "4 cm³"])])
    def cubes(r):
        a, b, c = r.randint(2, 5), r.randint(2, 5), r.randint(2, 4)
        return numq(f"Một khối được xếp từ các hình lập phương nhỏ cạnh 1 cm thành {c} lớp, mỗi lớp {a} hàng, mỗi hàng {b} hình. Thể tích khối đó là:", a * b * c, [a * b, a + b + c, a * b * c + a * b], "cm³")
    return pick(rnd, n, [conv, dec_, text, cubes])


def g5_hinh_khoi(rnd, n):
    def vbox(r):
        a, b, c = r.randint(3, 12), r.randint(2, 8), r.randint(2, 9); return numq(f"Hình hộp chữ nhật dài {a} cm, rộng {b} cm, cao {c} cm. Thể tích là:", a * b * c, [a * b + c, (a + b) * 2 * c, a * b * c * 2], "cm³")
    def vcube(r):
        a = r.randint(2, 10); return numq(f"Hình lập phương cạnh {a} cm có thể tích là:", a ** 3, [a * a, a * a * 6, a * 4], "cm³")
    def sxq(r):
        a, b, c = r.randint(3, 12), r.randint(2, 8), r.randint(2, 9); return numq(f"Hình hộp chữ nhật dài {a} cm, rộng {b} cm, cao {c} cm. Diện tích xung quanh là:", (a + b) * 2 * c, [(a + b) * c, a * b * c, (a + b) * 2 * c + 2 * a * b], "cm²")
    def stp(r):
        a = r.randint(2, 10); return numq(f"Hình lập phương cạnh {a} cm có diện tích toàn phần là:", 6 * a * a, [4 * a * a, a ** 3, 6 * a], "cm²")
    def sxqc(r):
        a = r.randint(2, 10); return numq(f"Hình lập phương cạnh {a} dm có diện tích xung quanh là:", 4 * a * a, [6 * a * a, a ** 3, 4 * a], "dm²")
    def tank(r):
        a, b, c = r.randint(2, 6), r.randint(2, 5), r.randint(1, 4); return numq(f"Một bể nước hình hộp chữ nhật dài {a} dm, rộng {b} dm, cao {c} dm. Bể chứa được nhiều nhất bao nhiêu lít nước?", a * b * c, [a * b * c * 10, a * b * c * 1000, (a + b) * 2 * c], "l")
    def text(r):
        return r.choice([("Hình lập phương có mấy mặt bằng nhau?", "6 mặt", ["4 mặt", "8 mặt", "12 mặt"]), ("Hình hộp chữ nhật có bao nhiêu cạnh?", "12 cạnh", ["6 cạnh", "8 cạnh", "10 cạnh"]),
                         ("Hình hộp chữ nhật có bao nhiêu đỉnh?", "8 đỉnh", ["6 đỉnh", "12 đỉnh", "4 đỉnh"]),
                         ("Muốn tính thể tích hình hộp chữ nhật, ta làm thế nào?", "Lấy chiều dài nhân chiều rộng rồi nhân chiều cao", ["Cộng chiều dài, chiều rộng, chiều cao", "Lấy chu vi đáy nhân chiều cao", "Lấy chiều dài nhân chiều rộng"])])
    return pick(rnd, n, [vbox, vcube, sxq, stp, sxqc, tank, text])


def g5_chuyen_dong(rnd, n):
    def v(r):
        t = r.randint(2, 5); v_ = r.randint(4, 12) * 5; return numq(f"Một ô tô đi được {v_ * t} km trong {t} giờ. Vận tốc của ô tô là:", v_, [v_ * t * t if v_ * t * t < 1000 else v_ + 5, v_ * t, v_ - 5], "km/giờ")
    def s(r):
        t = r.randint(2, 5); v_ = r.randint(3, 15) * 4; return numq(f"Một xe máy đi với vận tốc {v_} km/giờ trong {t} giờ. Quãng đường xe máy đi được là:", v_ * t, [v_ + t, v_ * t + v_, v_ * (t - 1)], "km")
    def t(r):
        t_ = r.randint(2, 6); v_ = r.randint(3, 12) * 5; return (f"Một người đi xe đạp quãng đường {v_ * t_} km với vận tốc {v_} km/giờ. Thời gian đi là:", f"{t_} giờ", [f"{t_ + 1} giờ", f"{v_ * t_ * v_} giờ" if v_ * t_ * v_ < 100 else f"{t_ * 2} giờ", f"{t_ - 1} giờ"])
    def conv(r):
        return r.choice([("1,5 giờ = … phút", "90 phút", ["150 phút", "105 phút", "75 phút"]), ("2 giờ 15 phút = … phút", "135 phút", ["215 phút", "120 phút", "150 phút"]),
                         ("0,25 giờ = … phút", "15 phút", ["25 phút", "2,5 phút", "40 phút"]), ("3 năm = … tháng", "36 tháng", ["30 tháng", "300 tháng", "48 tháng"]),
                         ("1 thế kỉ = … năm", "100 năm", ["10 năm", "1 000 năm", "50 năm"]), ("180 giây = … phút", "3 phút", ["18 phút", "1,8 phút", "30 phút"])])
    def add(r):
        h1, m1, h2, m2 = r.randint(1, 4), r.randint(20, 50), r.randint(1, 3), r.randint(15, 45); tot = (h1 + h2) * 60 + m1 + m2
        return (f"{h1} giờ {m1} phút + {h2} giờ {m2} phút = ?", f"{tot // 60} giờ {tot % 60} phút", [f"{h1 + h2} giờ {m1 + m2} phút" if m1 + m2 >= 60 else f"{tot // 60 + 1} giờ {tot % 60} phút", f"{tot // 60} giờ {(tot % 60 + 10) % 60} phút", f"{tot // 60 - 1} giờ {tot % 60} phút"])
    def leave(r):
        h, m, dur = r.randint(6, 9), r.choice([0, 15, 30]), r.choice([45, 90, 105, 150]); end = h * 60 + m + dur
        return (f"Một ô tô khởi hành lúc {h} giờ {m:02d} phút, đi hết {dur // 60} giờ {dur % 60} phút. Ô tô đến nơi lúc:" if dur >= 60 else f"Một ô tô khởi hành lúc {h} giờ {m:02d} phút, đi hết {dur} phút. Ô tô đến nơi lúc:",
                f"{end // 60} giờ {end % 60:02d} phút", [f"{(end + 30) // 60} giờ {(end + 30) % 60:02d} phút", f"{(end - 15) // 60} giờ {(end - 15) % 60:02d} phút", f"{(end + 60) // 60} giờ {end % 60:02d} phút"])
    def meet(r):
        v1, v2, t_ = r.randint(30, 50), r.randint(30, 50), r.randint(2, 3)
        return (f"Hai xe xuất phát cùng lúc từ hai đầu quãng đường dài {(v1 + v2) * t_} km, đi ngược chiều nhau với vận tốc {v1} km/giờ và {v2} km/giờ. Sau mấy giờ hai xe gặp nhau?",
                f"{t_} giờ", [f"{t_ + 1} giờ", f"{t_ * 2} giờ", f"{t_ - 1} giờ"])
    return pick(rnd, n, [v, s, t, conv, add, leave, meet])


def g5_thong_ke(rnd, n):
    def pie(r):
        tot = r.randint(2, 8) * 20; p = r.choice([25, 50, 10, 20, 30, 40]); return numq(f"Biểu đồ hình quạt tròn cho biết {p}% học sinh của trường thích bơi. Trường có {tot} học sinh. Số học sinh thích bơi là:", tot * p // 100, [p, tot - tot * p // 100 if tot - tot * p // 100 != tot * p // 100 else tot, tot * p // 10 if tot * p // 10 != tot * p // 100 else tot + 1])
    def rest(r):
        a, b = r.randint(10, 40), r.randint(10, 40); return (f"Biểu đồ hình quạt tròn: {a}% thích bóng đá, {b}% thích cầu lông, còn lại thích bơi. Số phần trăm học sinh thích bơi là:", f"{100 - a - b}%", [f"{a + b}%", f"{abs(a - b)}%" if abs(a - b) != 100 - a - b else f"{a}%", f"{100 - a}%"])
    def ratio(r):
        t = r.randint(10, 40); k = r.randint(2, t - 2); g = gcd(k, t)
        return (f"Tung đồng xu {t} lần, mặt sấp xuất hiện {k} lần. Tỉ số của số lần xuất hiện mặt sấp và tổng số lần tung là:", f"{k // g}/{t // g}" if g > 1 else f"{k}/{t}", [f"{t}/{k}", f"{t - k}/{t}" if t - k != k else f"{k}/{t + 1}", f"{k}/{t - k}" if t - k != t else f"1/{t}"])
    def avg(r):
        xs = [r.randint(5, 10) for _ in range(5)]; s = sum(xs)
        if s % 5: xs[-1] += 5 - s % 5; s = sum(xs)
        if xs[-1] > 10: return None
        return numq(f"Điểm 5 bài kiểm tra của Mai là {', '.join(map(str, xs))}. Điểm trung bình là:", s // 5, [s, s // 5 + 1, s // 5 - 1])
    def text(r):
        return r.choice([("Biểu đồ hình quạt tròn thường biểu diễn số liệu dưới dạng gì?", "Tỉ số phần trăm", ["Độ dài", "Thể tích", "Thời gian"]),
                         ("Cả hình tròn trong biểu đồ hình quạt ứng với bao nhiêu phần trăm?", "100%", ["50%", "360%", "10%"]),
                         ("Nửa hình tròn trong biểu đồ hình quạt ứng với bao nhiêu phần trăm?", "50%", ["25%", "100%", "180%"])])
    return pick(rnd, n, [pie, rest, ratio, avg, text])
