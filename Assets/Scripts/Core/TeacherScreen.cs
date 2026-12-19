using System.Collections.Generic;
using RuneMathMage.Data;
using RuneMathMage.Room;
using RuneMathMage.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RuneMathMage.Core
{
    public enum EditorMode { NewRoom, EditRoom }

    /// <summary>
    /// SOẠN CÂU HỎI CỦA PHÒNG (bước 2 khi tạo phòng, hoặc sửa câu hỏi của phòng chưa có ai làm).
    /// Mỗi câu chọn Trắc nghiệm (4 phương án A–D, bấm chữ cái để chọn đáp án đúng, học sinh vẽ chữ)
    /// hoặc Tự luận (đáp án một chữ số 0–9, học sinh vẽ số). Số câu tuỳ ý từ 5 đến 40.
    /// </summary>
    public class RoomEditorScreen : ScreenBase
    {
        class Draft
        {
            public string prompt = "";
            public bool choice = true;
            public string answer = "";
            public string[] opts = { "", "", "", "" };
            public int correct = -1;
            public string image = "";   // hình minh hoạ của câu lấy từ ngân hàng (giữ nguyên khi chỉnh chữ)
            public int level;            // cấp độ nhận thức (giữ nguyên khi chỉnh chữ, như image)
            public string conceptId = "";   // mạch kiến thức
            public bool bad;   // có lỗi ở lần kiểm tra gần nhất → viền đỏ
        }

        const float RowW = 1700f, LineH = 104f, OptH = 80f;
        static readonly Color LetterCol = new Color(0.38f, 0.31f, 0.83f);

        readonly EditorMode _mode;
        readonly RoomInfo _room;
        readonly List<Draft> _rows = new List<Draft>();
        readonly Text _status, _count;
        readonly RectTransform _content;
        readonly ScrollRect _scroll;
        readonly KidToggle _shufQ, _shufO;
        readonly string _title;
        bool _shuffleQuestions = true, _shuffleOptions = true;
        bool _dirty;

        public RoomEditorScreen(GameApp app, QuestionSet editing, EditorMode mode, RoomInfo room) : base(app, "RoomEditorScreen")
        {
            _mode = mode;
            _room = room;
            var set = editing ?? NewSet();
            _title = set.title;
            RoomUI.Backdrop(Root);
            var p = RoomUI.Page(Root,
                mode == EditorMode.NewRoom ? "TẠO PHÒNG · CÂU HỎI" : "SỬA CÂU HỎI · " + room.title,
                mode == EditorMode.NewRoom
                    ? "Bước 2/3 · Trắc nghiệm: nhập 4 phương án rồi bấm chữ cái của đáp án đúng. Tự luận: đáp án là một chữ số 0–9."
                    : "Trắc nghiệm: nhập 4 phương án rồi bấm chữ cái của đáp án đúng. Tự luận: đáp án là một chữ số 0–9.",
                Back, out _, out var sub);
            sub.fontSize = 22;

            // Thanh trên: số câu (trái) · hai công tắc tráo (phải)
            _count = RoomUI.Txt(p, "", 28, RoomUI.GoldText, TextAnchor.MiddleLeft, 50, -158, 700, 64, true);
            _shufQ = Switch(p, 1010, "Tráo thứ tự câu", () => { _shuffleQuestions = !_shuffleQuestions; _dirty = true; RefreshShuffle(); });
            _shufO = Switch(p, 1400, "Tráo đáp án A–D", () => { _shuffleOptions = !_shuffleOptions; _dirty = true; RefreshShuffle(); });

            _content = RoomUI.Scroll(p, 46, -236, 1752, 626, 12f);
            _scroll = _content.parent.GetComponent<ScrollRect>();

            _status = RoomUI.Txt(p, "", 22, Color.white, TextAnchor.MiddleLeft, 50, -880, 1370, 84);
            _status.verticalOverflow = VerticalWrapMode.Truncate;
            RoomUI.Primary(p, mode == EditorMode.NewRoom ? "Tiếp tục ›" : "Lưu câu hỏi", Submit, 1450, -880, 342, 84, 32);

            Load(set);
            _dirty = editing != null && mode == EditorMode.NewRoom && editing.questions.Count > 0 && !string.IsNullOrEmpty(editing.questions[0].prompt);
            RoomUI.MockBadge(Root, App.Rooms);
        }

        /// <summary>Công tắc gạt + nhãn. Trả về công tắc.</summary>
        KidToggle Switch(Transform p, float x, string label, UnityEngine.Events.UnityAction onClick)
        {
            var t = KidToggle.Create(p, () => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); onClick(); });
            UIKit.Place(t.Rect, new Vector2(0f, 1f), new Vector2(x, -162), new Vector2(104, 56), new Vector2(0f, 1f));
            RoomUI.Txt(p, label, 25, Color.white, TextAnchor.MiddleLeft, x + 118, -158, 270, 64, true);
            return t;
        }

        /// <summary>Ô nhập chữ to, tự xuống dòng trong khung (không tràn ra ngoài, không thu nhỏ chữ).</summary>
        public static InputField Field(Transform parent, string placeholder, int font, float x, float y, float w, float h, int limit, bool multiLine)
        {
            var f = UIKit.Input(parent, placeholder, font, InputField.ContentType.Standard, limit);
            UIKit.Place((RectTransform)f.transform, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));
            f.gameObject.AddComponent<RectMask2D>();   // chữ không lọt ra ngoài khung
            RoomUI.StyleInput(f);
            if (multiLine)
            {
                f.lineType = InputField.LineType.MultiLineSubmit;   // Enter = xong, chữ dài tự xuống dòng
                foreach (var t in new[] { f.textComponent, (Text)f.placeholder })
                {
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                    t.verticalOverflow = VerticalWrapMode.Truncate;
                    t.alignment = TextAnchor.MiddleLeft;
                    t.lineSpacing = 0.95f;
                }
            }
            return f;
        }

        static QuestionSet NewSet()
        {
            var set = new QuestionSet { title = "", teacher = "" };
            for (int i = 0; i < QuestionSet.RequiredCount; i++) set.questions.Add(Question.Choice("", -1, "", "", "", ""));
            return set;
        }

        void RefreshShuffle()
        {
            _shufQ.Set(_shuffleQuestions, "", "");
            _shufO.Set(_shuffleOptions, "", "");
        }

        void Load(QuestionSet set)
        {
            _shuffleQuestions = set.shuffleQuestions;
            _shuffleOptions = set.shuffleOptions;
            Canvas.ForceUpdateCanvases();
            RefreshShuffle();
            _rows.Clear();
            foreach (var q in set.questions)
            {
                var d = new Draft { prompt = q.prompt ?? "", choice = q.IsChoice, image = q.image ?? "", level = q.level, conceptId = q.conceptId ?? "" };
                if (q.IsChoice)
                {
                    d.correct = q.answer;
                    for (int k = 0; k < 4; k++) d.opts[k] = q.options != null && k < q.options.Length ? q.options[k] : "";
                }
                else d.answer = q.answer >= 0 ? q.answer.ToString() : "";
                _rows.Add(d);
            }
            _status.text = "";
            Rebuild(false);
            _scroll.verticalNormalizedPosition = 1f;   // mở ra luôn ở câu 1
        }

        // ---------------- Danh sách câu ----------------
        void Rebuild(bool keepScroll = true)
        {
            float pos = _scroll != null ? _scroll.verticalNormalizedPosition : 1f;
            for (int i = _content.childCount - 1; i >= 0; i--) Object.Destroy(_content.GetChild(i).gameObject);
            for (int i = 0; i < _rows.Count; i++) BuildRow(i, _rows[i]);
            AddRowButton();
            int choice = 0; foreach (var r in _rows) if (r.choice) choice++;
            _count.text = $"{_rows.Count} câu  <size=22><color=#C7CCE6>· {choice} trắc nghiệm · {_rows.Count - choice} tự luận · từ {QuestionSet.MinCount} đến {QuestionSet.MaxCount} câu</color></size>";
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            if (keepScroll && _scroll != null) _scroll.verticalNormalizedPosition = pos;
        }

        void AddRowButton()
        {
            bool full = _rows.Count >= QuestionSet.MaxCount;
            var row = KidUI.Block(_content, "AddRow", new Color(0.13f, 0.1f, 0.38f, 0.5f), 18f);
            UIKit.Layout(row, prefH: 88);
            UIKit.Frame(row.transform, new Color(1f, 0.84f, 0.4f, full ? 0.15f : 0.45f), 2f);
            var t = UIKit.Label(row.transform, full ? $"Đã đủ {QuestionSet.MaxCount} câu" : "+  Thêm câu", 30, full ? RoomUI.Soft : RoomUI.GoldText, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(t.rectTransform);
            if (full) return;
            row.raycastTarget = true;
            var b = row.gameObject.AddComponent<Button>();
            var cols = b.colors; cols.highlightedColor = new Color(1.6f, 1.6f, 1.6f); b.colors = cols;
            b.onClick.AddListener(() => { Audio.Sfx.Play("whoosh_in", 0.25f, 1.6f); AddRow(); });
        }

        void BuildRow(int i, Draft d)
        {
            var row = KidUI.Block(_content, "Q" + (i + 1), RoomUI.CardCol, 18f);
            KidUI.Stroke(row.transform, RoomUI.Lav, 2f);
            UIKit.Layout(row, prefH: d.choice ? LineH + OptH * 2 + 36 : LineH);
            if (d.bad) UIKit.Frame(row.transform, new Color(1f, 0.4f, 0.4f), 3f);

            var num = UIKit.Image(row.transform, "Num", d.bad ? KidUI.Red : KidUI.Yellow, UIKit.Circle);
            UIKit.Place(num.rectTransform, new Vector2(0f, 1f), new Vector2(16, -20), new Vector2(64, 64), new Vector2(0f, 1f));
            num.raycastTarget = false;
            UIKit.Stretch(KidUI.Title(num.transform, (i + 1).ToString(), 30).rectTransform);
            if (!string.IsNullOrEmpty(d.image))
            {
                // câu lấy từ ngân hàng có hình minh hoạ: học sinh sẽ thấy hình bên cạnh đề (sửa chữ vẫn giữ hình)
                var tag = KidUI.Block(row.transform, "PicTag", KidUI.Teal, 10f);
                UIKit.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(8, -82), new Vector2(80, 22), new Vector2(0f, 1f));
                tag.raycastTarget = false;
                var tt = UIKit.Label(tag.transform, "có hình", 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(tt.rectTransform);
            }
            if (d.level > 0)
            {
                // cấp độ nhận thức của câu (Nhận biết / Thông hiểu / Vận dụng)
                var lt = KidUI.Block(row.transform, "LevelTag", RuneMathMage.Battle.GameConfig.LevelColor(d.level), 10f);
                UIKit.Place(lt.rectTransform, new Vector2(0f, 1f), new Vector2(4, string.IsNullOrEmpty(d.image) ? -82 : -108), new Vector2(88, 22), new Vector2(0f, 1f));
                lt.raycastTarget = false;
                var ltt = UIKit.Label(lt.transform, Question.LevelName(d.level), 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(ltt.rectTransform);
                ltt.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.35f);
            }

            // Đề bài
            var prompt = Field(row.transform, d.choice ? "Nhập đề bài, VD: Thủ đô của Việt Nam là?" : "Nhập đề bài, VD: 4 + 3 = ?", 28, 96, -10, d.choice ? 1150 : 912, 84, 160, true);
            prompt.text = d.prompt;
            prompt.onValueChanged.AddListener(v => { d.prompt = v; _dirty = true; });

            if (!d.choice)
            {
                RoomUI.Txt(row.transform, "Đáp án", 25, RoomUI.Soft, TextAnchor.MiddleRight, 1018, -10, 116, 84, true);
                var ans = UIKit.Input(row.transform, "0–9", 40, InputField.ContentType.IntegerNumber, 1);
                UIKit.Place((RectTransform)ans.transform, new Vector2(0f, 1f), new Vector2(1146, -10), new Vector2(92, 84), new Vector2(0f, 1f));
                ans.textComponent.alignment = TextAnchor.MiddleCenter;
                ((Text)ans.placeholder).alignment = TextAnchor.MiddleCenter;
                ((Text)ans.placeholder).fontSize = 24;
                ans.text = d.answer;
                ans.onValueChanged.AddListener(v => { d.answer = v; _dirty = true; });
            }
            else
            {
                // 4 phương án 2 × 2: chữ cái (bấm để chọn đáp án đúng) + ô nhập
                for (int k = 0; k < 4; k++)
                {
                    int kk = k;
                    float x = 96 + (k % 2) * 790, y = -LineH - (k / 2) * OptH;
                    bool ok = d.correct == k;
                    var letter = RoomUI.Btn(row.transform, ((char)('A' + k)).ToString(), ok ? KidUI.Green : LetterCol, () => { d.correct = kk; _dirty = true; Rebuild(); }, x, y - 4, 68, 68, 32);
                    letter.SetSelected(ok);
                    var opt = Field(row.transform, "Phương án " + (char)('A' + k), 26, x + 82, y - 4, 680, 68, 80, true);
                    opt.text = d.opts[k];
                    opt.onValueChanged.AddListener(v => { d.opts[kk] = v; _dirty = true; });
                }
                RoomUI.Txt(row.transform, d.correct < 0 ? "Bấm chữ cái của đáp án đúng" : $"Đáp án đúng: {(char)('A' + d.correct)}",
                    20, d.correct < 0 ? new Color(1f, 0.75f, 0.45f) : RoomUI.GoodCol, TextAnchor.MiddleLeft, 96, -LineH - OptH * 2 + 4, 600, 28, true);
            }

            // Loại câu (thanh chọn) + xoá câu: bên phải dòng
            RoomUI.Segmented(row.transform, new[] { "Trắc nghiệm", "Tự luận" }, d.choice ? 0 : 1, idx => SetType(d, idx == 0), 1262, -16, 350, 72, 23);
            var del = RoomUI.Btn(row.transform, "×", RoomUI.SecondaryCol, () => DeleteRow(d), RowW - 66, -20, 60, 60, 34);
            if (_rows.Count <= QuestionSet.MinCount) { del.Interactable = false; }
        }

        void SetType(Draft d, bool choice)
        {
            if (d.choice == choice) return;
            d.choice = choice;
            _dirty = true;
            Rebuild();
        }

        void AddRow()
        {
            if (_rows.Count >= QuestionSet.MaxCount) return;
            var last = _rows.Count > 0 ? _rows[_rows.Count - 1] : null;
            _rows.Add(new Draft { choice = last == null || last.choice });   // cùng loại với câu trước (mặc định trắc nghiệm)
            _dirty = true;
            Rebuild(false);
            _scroll.verticalNormalizedPosition = 0f;   // cuộn xuống câu mới
        }

        void DeleteRow(Draft d)
        {
            if (_rows.Count <= QuestionSet.MinCount) { RoomUI.Toast(Root, $"Cần ít nhất {QuestionSet.MinCount} câu."); return; }
            int n = _rows.IndexOf(d) + 1;
            void Remove() { _rows.Remove(d); _dirty = true; Rebuild(); }
            bool hasContent = !string.IsNullOrWhiteSpace(d.prompt) || !string.IsNullOrWhiteSpace(d.answer);
            if (hasContent) RoomUI.Confirm(Root, $"Xoá câu {n}?", "Xoá câu", KidUI.Red, Remove);
            else Remove();
        }

        // ---------------- Đọc / kiểm tra ----------------
        QuestionSet Read(List<string> errors)
        {
            var set = new QuestionSet
            {
                title = string.IsNullOrWhiteSpace(_title) ? "Bộ câu hỏi mới" : _title,
                teacher = "", shuffleQuestions = _shuffleQuestions, shuffleOptions = _shuffleOptions,
            };
            for (int i = 0; i < _rows.Count; i++)
            {
                var d = _rows[i];
                d.bad = false;
                string err = null;
                string prompt = (d.prompt ?? "").Trim();
                if (prompt.Length == 0) err = "chưa có đề bài";
                if (d.choice)
                {
                    var opts = new string[4];
                    for (int k = 0; k < 4; k++) opts[k] = (d.opts[k] ?? "").Trim();
                    if (err == null) for (int k = 0; k < 4; k++) if (opts[k].Length == 0) { err = $"phương án {(char)('A' + k)} đang trống"; break; }
                    if (err == null && d.correct < 0) err = "chưa chọn đáp án đúng";
                    var qc = Question.Choice(prompt, Mathf.Max(0, d.correct), opts);
                    qc.image = d.image ?? "";
                    qc.level = d.level; qc.conceptId = d.conceptId ?? "";
                    set.questions.Add(qc);
                }
                else
                {
                    bool okNum = int.TryParse((d.answer ?? "").Trim(), out int a) && a >= 0 && a <= 9;
                    if (err == null && !okNum) err = "đáp án phải là một chữ số 0–9";
                    set.questions.Add(new Question(prompt, okNum ? a : -1) { image = d.image ?? "", level = d.level, conceptId = d.conceptId ?? "" });
                }
                if (err != null) { d.bad = true; errors.Add($"Câu {i + 1}: {err}."); }
            }
            if (_rows.Count < QuestionSet.MinCount || _rows.Count > QuestionSet.MaxCount)
                errors.Add($"Cần từ {QuestionSet.MinCount} đến {QuestionSet.MaxCount} câu.");
            return set;
        }

        void Submit()
        {
            var errors = new List<string>();
            var set = Read(errors);
            Rebuild();
            if (errors.Count > 0)
            {
                string more = errors.Count > 2 ? $"  (và {errors.Count - 2} lỗi khác ở các câu viền đỏ)" : "";
                _status.text = UIKit.Colorize("Còn thiếu:  " + string.Join("   ", errors.GetRange(0, Mathf.Min(2, errors.Count))) + more, Palette.Danger);
                int first = _rows.FindIndex(r => r.bad);
                if (first >= 0 && _rows.Count > 1) _scroll.verticalNormalizedPosition = 1f - (float)first / _rows.Count;
                return;
            }
            if (_mode == EditorMode.NewRoom) { App.ShowRoomSetup(set); return; }
            if (!App.Rooms.UpdateQuestions(_room, set))
            {
                RoomUI.Confirm(Root, "Vừa có học sinh làm bài nên không lưu được câu hỏi.\nTạo phòng mới với câu hỏi này?", "Tạo phòng mới", RoomUI.PrimaryCol, () => App.ShowRoomSetup(set), "Để sau");
                return;
            }
            App.ShowRoomDetail(_room, RoomTab.Questions, $"Đã lưu {set.questions.Count} câu hỏi.");
        }

        void Back()
        {
            void Go()
            {
                if (_mode == EditorMode.NewRoom) App.ShowMyRooms();
                else App.ShowRoomDetail(_room, RoomTab.Questions);
            }
            if (!_dirty) { Go(); return; }
            RoomUI.Confirm(Root, _mode == EditorMode.NewRoom ? "Bỏ phòng đang tạo?\nCâu hỏi vừa soạn sẽ mất." : "Có thay đổi chưa lưu.\nQuay lại sẽ mất các thay đổi này.",
                _mode == EditorMode.NewRoom ? "Bỏ phòng" : "Bỏ thay đổi", KidUI.Red, Go, "Ở lại soạn tiếp");
        }

        public override void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame || Root.Find("ConfirmOverlay") != null) return;
            var sel = UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject : null;
            if (sel != null && sel.GetComponent<InputField>() != null) return;
            Back();
        }
    }
}
