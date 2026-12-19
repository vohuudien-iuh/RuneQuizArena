"""Thử phần nhập đề từ Word / Excel. Chạy:  python -m pytest -q tests/test_import.py"""
import io
import os
import sys
import tempfile
import zipfile

os.environ["DATA_DIR"] = tempfile.mkdtemp(prefix="rune_test_")
os.environ.pop("DATABASE_URL", None)
sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from fastapi.testclient import TestClient  # noqa: E402

from app import importer as I  # noqa: E402
from app.main import app  # noqa: E402

T = {"X-Teacher-Key": "teacher-key-0001-abcdef"}


# ------------------------------------------------------------ dựng file .docx nhỏ để thử
def r(text, b=False, u=False, color=None, hl=None):
    props = ("<w:b/>" if b else "") + ('<w:u w:val="single"/>' if u else "") + \
            (f'<w:color w:val="{color}"/>' if color else "") + (f'<w:highlight w:val="{hl}"/>' if hl else "")
    rpr = f"<w:rPr>{props}</w:rPr>" if props else ""
    out = ""
    for k, part in enumerate(text.split("\t")):
        if k:
            out += f"<w:r>{rpr}<w:tab/></w:r>"
        if part:
            out += f'<w:r>{rpr}<w:t xml:space="preserve">{part}</w:t></w:r>'
    return out


def p(*runs, image=False):
    pic = "<w:r><w:drawing/></w:r>" if image else ""
    return "<w:p>" + "".join(runs) + pic + "</w:p>"


def table(rows):
    xml = "<w:tbl>"
    for row in rows:
        xml += "<w:tr>" + "".join(f"<w:tc>{p(*cell) if isinstance(cell, tuple) else p(r(cell))}</w:tc>" for cell in row) + "</w:tr>"
    return xml + "</w:tbl>"


def docx(*parts):
    doc = ('<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
           "<w:body>" + "".join(parts) + "</w:body></w:document>")
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        z.writestr("word/document.xml", doc)
    return buf.getvalue()


def answers(res):
    return [q["answer"] for q in res["set"]["questions"]]


# ------------------------------------------------------------ đọc file
def test_sample_file_reads_all_styles():
    res = I.read_file(I.sample_docx(), "mau.docx")
    assert res["count"] == 6 and res["skipped"] == 0
    assert answers(res) == [1, 2, 2, 2, 2, 6]
    assert res["set"]["questions"][5]["type"] == 0


def test_azota_style_bold_labels_everywhere():
    # "Câu 1:" in đậm, mọi nhãn "A." đều in đậm, chỉ chữ của đáp án đúng in đậm → vẫn nhận đúng
    data = docx(
        p(r("ĐỀ KIỂM TRA KHOA HỌC 4", b=True)),
        p(r("Câu 1: ", b=True), r("Nước sôi ở bao nhiêu độ C?")),
        p(r("A. ", b=True), r("50"), r("\t"), r("B. ", b=True), r("100", b=True), r("\t"), r("C. ", b=True), r("0"),
          r("\t"), r("D. ", b=True), r("37")),
        p(r("Câu 2: ", b=True), r("Thực vật cần gì để quang hợp?")),
        p(r("A. Bóng tối")), p(r("B. Ánh sáng", hl="yellow")), p(r("C. Muối")), p(r("D. Cát")),
        p(r("Câu 3. Bộ phận nào giúp cây hút nước?")),
        p(r("A. Rễ\tB. Lá\tC. Hoa\tD. Quả")),
    )
    res = I.read_file(data, "kh4.docx")
    assert res["set"]["title"] == "ĐỀ KIỂM TRA KHOA HỌC 4"
    assert answers(res) == [1, 1] and res["skipped"] == 1
    assert "Câu 3" in res["warnings"][0]


def test_answer_key_line_and_table_and_numbered():
    data = docx(
        p(r("1. Số liền sau của 99 là?")), p(r("A. 98\tB. 100\tC. 101\tD. 90")),
        p(r("2. Hình tam giác có mấy cạnh?")), p(r("a) 2\tb) 3\tc) 4\td) 5")),
        p(r("3. Một năm có mấy tháng?")), p(r("A. 10\tB. 11\tC. 12\tD. 13")),
        p(r("ĐÁP ÁN", b=True)),
        p(r("1.B 2.B")),
        table([["Câu", "3"], ["Đáp án", "C"]]),
    )
    res = I.read_file(data, "toan.docx")
    assert answers(res) == [1, 1, 2]


def test_options_in_table_cells_and_star():
    data = docx(
        p(r("Câu 1: Màu của lá cây thường là?")),
        table([["A. Đỏ", "B. Tím"], ["*C. Xanh", "D. Đen"]]),
        p(r("Câu 2: Con gì kêu meo meo?")),
        table([["A. Con chó", (r("B. "), r("Con mèo", color="FF0000")), "C. Con gà", "D. Con vịt"]]),
    )
    res = I.read_file(data, "tv.docx")
    assert answers(res) == [2, 1]
    assert res["set"]["questions"][0]["options"] == ["Đỏ", "Tím", "Xanh", "Đen"]


def test_bad_questions_are_reported():
    data = docx(
        p(r("Câu 1: Quan sát hình và cho biết có mấy hình vuông?"), image=True), p(r("A. 1\tB. 2\t"), r("C. 3", b=True), r("\tD. 4")),
        p(r("Câu 2: Chọn hai đáp án?")), p(r("A. x", b=True), r("\t"), r("B. y", b=True), r("\tC. z\tD. t")),
        p(r("Câu 3: Thiếu phương án")), p(r("A. một\tB. hai")),
        p(r("Câu 4: 25 + 25 = ?")), p(r("Đáp án: 50")),
        p(r("Câu 5: 3 + 4 = ?")), p(r("Đáp án: 7")),
        p(r("Câu 6: Prompt nhiều dòng")), p(r("dòng hai của đề")), p(r("A. a1\t"), r("B. b1", u=True), r("\tC. c1\tD. d1")),
    )
    res = I.read_file(data, "x.docx")
    assert res["found"] == 6 and res["count"] == 2 and res["skipped"] == 4
    assert res["set"]["questions"][0] == {"prompt": "3 + 4 = ?", "answer": 7, "type": 0, "options": [], "image": "",
                                            "level": 0, "conceptId": ""}
    assert res["set"]["questions"][1]["prompt"] == "Prompt nhiều dòng\ndòng hai của đề"
    text = " ".join(res["warnings"])
    assert "hình" in text and "nhiều hơn một" in text and "4 phương án" in text and "0–9" in text


def test_rejects_wrong_files():
    for data, name in [(b"", "a.docx"), (b"hello", "a.txt"), (b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1rest", "old.doc"), (b"PKbroken", "a.docx")]:
        try:
            I.read_file(data, name)
            raise AssertionError(name)
        except I.ImportError_ as e:
            assert str(e)


def xlsx(rows, shared=False):
    """Dựng file Excel: shared=True dùng sharedStrings và ô số như Excel thật lưu."""
    S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main"
    strings, body = [], ""
    for i, r in enumerate(rows, 1):
        body += f'<row r="{i}">'
        for k, v in enumerate(r):
            ref = f"{chr(65 + k)}{i}"
            if v == "":
                continue
            if shared and v.replace(".", "").isdigit():
                body += f'<c r="{ref}"><v>{v}</v></c>'
            elif shared:
                strings.append(v)
                body += f'<c r="{ref}" t="s"><v>{len(strings) - 1}</v></c>'
            else:
                body += f'<c r="{ref}" t="inlineStr"><is><t>{v}</t></is></c>'
        body += "</row>"
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        z.writestr("xl/workbook.xml", f'<workbook xmlns="{S}"/>')
        z.writestr("xl/worksheets/sheet1.xml", f'<worksheet xmlns="{S}"><sheetData>{body}</sheetData></worksheet>')
        if shared:
            z.writestr("xl/sharedStrings.xml", f'<sst xmlns="{S}">' + "".join(f"<si><r><t>{t}</t></r></si>" for t in strings) + "</sst>")
    return buf.getvalue()


def test_excel_sample_and_layouts():
    res = I.read_file(I.sample_xlsx(), "mau.xlsx")
    assert res["count"] == 6 and answers(res) == [1, 2, 2, 2, 2, 6]
    # không có hàng tiêu đề, không có cột STT, kiểu lưu của Excel thật (sharedStrings, ô số 7.0)
    data = xlsx([["Thủ đô của Việt Nam?", "Huế", "Hà Nội", "Đà Nẵng", "Cần Thơ", "B"],
                 ["3 + 4 = ?", "", "", "", "", "7.0"],
                 ["Màu của lá cây?", "Đỏ", "*Xanh", "Tím", "Đen", ""],
                 ["Thiếu đáp án", "a", "b", "c", "d", ""]], shared=True)
    res = I.read_file(data, "de.xlsx")
    assert answers(res) == [1, 7, 1] and res["skipped"] == 1
    assert res["set"]["questions"][2]["options"] == ["Đỏ", "Xanh", "Tím", "Đen"]
    # tiêu đề đảo cột: Đáp án đứng trước, có cột Ghi chú thừa
    data = xlsx([["Đáp án", "Câu hỏi", "Phương án A", "Phương án B", "Phương án C", "Phương án D", "Ghi chú"],
                 ["d", "1 tuần có mấy ngày?", "5", "6", "8", "7", "x"]])
    res = I.read_file(data, "de2.xlsx")
    assert answers(res) == [3] and res["set"]["questions"][0]["prompt"] == "1 tuần có mấy ngày?"


def test_excel_old_6_columns_have_no_level():
    res = I.read_file(I.sample_xlsx(), "mau.xlsx")
    for q in res["set"]["questions"]:
        assert q["level"] == 0 and q["conceptId"] == ""


def test_excel_level_and_concept_columns():
    res = I.read_file(I.sample_tiered_xlsx(), "mau_phan_bac.xlsx")
    qs = res["set"]["questions"]
    assert res["count"] == 10 and res["skipped"] == 0
    assert [q["level"] for q in qs] == [1, 2, 3, 1, 2, 3, 1, 2, 3, 0]
    assert [q["conceptId"] for q in qs[:9:3]] == ["chu_vi_hinh_chu_nhat", "bang_nhan", "don_vi_do_khoi_luong"]
    assert qs[9]["conceptId"] == "" and answers(res)[:3] == [1, 2, 0]
    # cột tuỳ chọn đặt tên khác ("Nhóm", "Cấp độ"), đứng trước Đề bài, viết không dấu
    data = xlsx([["Cấp độ", "Nhóm", "Câu hỏi", "A", "B", "C", "D", "Đáp án"],
                 ["van dung", "Phân số", "1/2 của 8 là?", "2", "4", "6", "8", "B"],
                 ["xyz", "", "2 + 2 = ?", "3", "4", "5", "6", "B"]])
    qs = I.read_file(data, "x.xlsx")["set"]["questions"]
    assert [(q["level"], q["conceptId"]) for q in qs] == [(3, "phan_so"), (0, "")]
    # không có hàng tiêu đề: cột 7, 8 sau Đáp án là Mức độ, Mạch kiến thức
    data = xlsx([["5 × 2 = ?", "7", "10", "12", "3", "B", "TH", "Bảng nhân"]])
    q = I.read_file(data, "y.xlsx")["set"]["questions"][0]
    assert (q["level"], q["conceptId"]) == (2, "bang_nhan")


def test_word_level_and_concept_lines():
    body = [p(r("Câu 1: 3 × 4 = ?")), p(r("A. 7\tB. 12\tC. 1\tD. 34")), p(r("Đáp án: B")),
            p(r("Mức độ: Thông hiểu")), p(r("Mạch kiến thức: Bảng nhân")),
            p(r("Câu 2: 5 + 5 = ?")), p(r("A. 10\tB. 11\tC. 9\tD. 0")), p(r("Đáp án: A"))]
    qs = I.read_file(docx(*body), "w.docx")["set"]["questions"]
    assert [(q["level"], q["conceptId"]) for q in qs] == [(2, "bang_nhan"), (0, "")]


def test_parse_level_words():
    for t, lv in [("1", 1), ("NB", 1), ("Nhận biết", 1), ("thong hieu", 2), ("TH", 2), ("Vận dụng", 3), ("VD", 3), ("", 0), ("khó", 0)]:
        assert I.parse_level(t) == lv, t


def test_pdf_and_old_files_rejected():
    for data, name in [(b"%PDF-1.7 ...", "de.pdf"), (b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1rest", "cu.xls")]:
        try:
            I.read_file(data, name)
            raise AssertionError(name)
        except I.ImportError_ as e:
            assert "docx" in str(e) or "xlsx" in str(e)


# ------------------------------------------------------------ luồng qua máy chủ
def test_import_flow_over_api():
    with TestClient(app) as c:
        assert c.post("/api/import/start").status_code == 401
        st = c.post("/api/import/start", headers=T).json()
        tok = st["token"]
        assert c.get(st["page"]).status_code == 200 and "Nhập đề" in c.get(st["page"]).text
        assert c.get("/api/import/" + tok).json()["status"] == "waiting"
        bad = c.post(f"/api/import/{tok}/file?name=a.txt", content=b"nope")
        assert bad.status_code == 422 and c.get("/api/import/" + tok).json()["status"] == "error"
        ok = c.post(f"/api/import/{tok}/file?name=mau.docx", content=I.sample_docx())
        assert ok.status_code == 200 and ok.json()["count"] == 6
        state = c.get("/api/import/" + tok).json()
        assert state["status"] == "done" and len(state["set"]["questions"]) == 6
        # bộ câu nhập được dùng tạo phòng luôn
        room = c.post("/api/rooms", json={"set": state["set"], "title": "Từ file", "kind": 0, "bossCount": 3, "questionGoal": 9}, headers=T)
        assert room.status_code == 200, room.text
        assert c.get("/api/import/khong-co").status_code == 404
        assert "hết hạn" in c.get("/nhap/khong-co").text
        sample = c.get("/nhap/mau.docx")
        assert sample.status_code == 200 and sample.content[:2] == b"PK"
        assert c.get("/nhap/mau.xlsx").content[:2] == b"PK"
        tok2 = c.post("/api/import/start", headers=T).json()["token"]
        assert c.post(f"/api/import/{tok2}/file?name=mau.xlsx", content=I.sample_xlsx()).json()["count"] == 6
        tiered = c.get("/nhap/mau_phan_bac.xlsx")
        assert tiered.status_code == 200 and tiered.content[:2] == b"PK"
        direct = c.post("/api/import/parse?name=mau.docx", content=I.sample_docx(), headers=T)
        assert direct.json()["count"] == 6


if __name__ == "__main__":
    for name, fn in list(globals().items()):
        if name.startswith("test_"):
            fn()
            print("OK", name)
