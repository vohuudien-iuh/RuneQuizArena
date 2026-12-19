using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.Data
{
    /// <summary>Một nhân vật chọn được ở sảnh (model Tripo đã gắn xương, cùng tên xương với nhau).</summary>
    public class CharacterDef
    {
        public string id, name, role, description;
        public string modelPath, bodyTexture, weaponTexture;
        public string weaponKeyword;              // phần tên renderer của vũ khí; null nếu không cầm vũ khí
        public string idle, run, channel, cast;   // tên clip hoạt ảnh (mỗi model có bộ clip hơi khác nhau)
        public string special;                    // động tác đặc trưng khi đứng ở sảnh (null = dùng clip ra chiêu)
        public string Special => string.IsNullOrEmpty(special) ? cast : special;
        public Color accent;
        public int starsRequired;                 // số sao tích luỹ cần để mở khoá (0 = có sẵn)
        public bool Unlocked => Progress.TotalStars >= starsRequired;
    }

    /// <summary>Danh sách nhân vật + lựa chọn hiện tại (lưu giữa các lần chơi).</summary>
    public static class CharacterCatalog
    {
        const string PrefKey = "rmm_character";
        const string Tex = "Models/Textures/";

        public static readonly List<CharacterDef> All = new List<CharacterDef>
        {
            // ---- 5 nhân vật làm từ model Tripo (gắn xương + hoạt ảnh: Tools/Blender/build_hoalong.py, build_moclinh.py,
            //      build_nhatly.py, build_bangtam.py, build_hacde.py). Nhân vật cũ (Blender dựng tay, Quaternius) đã bỏ khỏi game. ----
            new CharacterDef { id = "hoalong", starsRequired = 0, name = "Hoả Long", role = "Hậu duệ rồng lửa",
                description = "Cậu bé sừng rồng khoác áo choàng lửa, tay phải luôn nâng ngọn lửa rồng rực cháy.",
                modelPath = "Chars/HoaLong", weaponKeyword = null,
                idle = "Idle", run = "Run", channel = "Channel", cast = "Cast", special = "Special", accent = new Color(1f, 0.35f, 0.1f) },
            new CharacterDef { id = "moclinh", starsRequired = 10, name = "Mộc Linh", role = "Tiên nữ rừng xanh",
                description = "Cô tiên tóc lá tinh nghịch, cây gậy gỗ quấn dây leo ôm quả cầu lá toả ánh xanh dịu.",
                modelPath = "Chars/MocLinh", weaponKeyword = null,
                idle = "Idle", run = "Run", channel = "Channel", cast = "Cast", special = "Special", accent = new Color(0.45f, 0.9f, 0.4f) },
            new CharacterDef { id = "nhatly", starsRequired = 20, name = "Nhật Ly", role = "Sứ giả ánh dương",
                description = "Cô bé tóc nắng với vầng hào quang, cây gậy mặt trời gắn viên pha lê sáng lấp lánh.",
                modelPath = "Chars/NhatLy", weaponKeyword = null,
                idle = "Idle", run = "Run", channel = "Channel", cast = "Cast", special = "Special", accent = new Color(1f, 0.82f, 0.35f) },
            new CharacterDef { id = "bangtam", starsRequired = 30, name = "Băng Tâm", role = "Công chúa băng tuyết",
                description = "Cô bé tóc bạc đội vương miện băng, tay nâng bông tuyết, dải băng xanh bay vòng quanh người.",
                modelPath = "Chars/BangTam", weaponKeyword = null,
                idle = "Idle", run = "Run", channel = "Channel", cast = "Cast", special = "Special", accent = new Color(0.45f, 0.75f, 1f) },
            new CharacterDef { id = "hacde", starsRequired = 40, name = "Hắc Diệt", role = "Chúa tể bóng tối",
                description = "Cậu bé tóc bạc khoác áo choàng đế vương, tay nâng quả cầu hắc ám, tia sét tím vây quanh.",
                modelPath = "Chars/HacDe", weaponKeyword = null,
                idle = "Idle", run = "Run", channel = "Channel", cast = "Cast", special = "Special", accent = new Color(0.7f, 0.4f, 1f) },
        };

        static CharacterDef _current;

        public static CharacterDef Current
        {
            get
            {
                if (_current == null)
                {
                    string id = PlayerPrefs.GetString(PrefKey, All[0].id);
                    _current = All.Find(c => c.id == id && c.Unlocked) ?? All[0];
                }
                return _current;
            }
        }

        public static void Select(CharacterDef def)
        {
            _current = def;
            PlayerPrefs.SetString(PrefKey, def.id);
            PlayerPrefs.Save();
        }
    }
}
