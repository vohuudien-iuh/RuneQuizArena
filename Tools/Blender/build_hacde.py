"""Hắc Diệt Đế Vương — cậu bé hắc ám chibi (Tripo) → gắn xương + hoạt ảnh. Dùng chung build_hoalong.py + build_moclinh.py.
  • Mẫu đã cầm quả cầu tím ở TAY PHẢI → không lật. Quả cầu cứng theo tay bằng xương Fire (phồng to khi làm động tác đặc trưng).
  • Dải sét tím + tinh thể bay → mảnh Aura_* (mảnh lớn sau lưng chỉ đung đưa, mảnh nhỏ bay vòng quanh).
  • Áo choàng lớn: 3 chuỗi Cape_* lắc bằng lò xo.
Chạy:  blender -b -P Tools/Blender/build_hacde.py -- <file Tripo .fbx>
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_moclinh as M   # noqa: E402
H = M.H
J = H.J
H.NAME = "HacDe"
H.MIRROR = False
H.BONES = [
    ("Root", J(0, 0, 0), J(0, 0, 0.075), None),
    ("Body", J(0, -0.04, 0.33), J(0, -0.04, 0.36), "Root"),
    ("Hips", J(0, -0.04, 0.33), J(0, -0.04, 0.39), "Body"),
    ("Abdomen", J(0, -0.04, 0.39), J(0, -0.04, 0.44), "Hips"),
    ("Torso", J(0, -0.04, 0.44), J(0, -0.04, 0.51), "Abdomen"),
    ("Neck", J(0, -0.04, 0.51), J(0, -0.035, 0.56), "Torso"),
    ("Head", J(0, -0.035, 0.56), J(0, -0.01, 0.90), "Neck"),
    # tay phải nâng quả cầu tím
    ("Shoulder.R", J(-0.03, -0.04, 0.50), J(-0.12, -0.04, 0.50), "Torso"),
    ("UpperArm.R", J(-0.12, -0.04, 0.50), J(-0.22, -0.10, 0.45), "Shoulder.R"),
    ("LowerArm.R", J(-0.22, -0.10, 0.45), J(-0.28, -0.18, 0.50), "UpperArm.R"),
    ("Fist.R", J(-0.28, -0.18, 0.50), J(-0.29, -0.19, 0.52), "LowerArm.R"),
    ("Fire", J(-0.30, -0.20, 0.52), J(-0.31, -0.20, 0.62), "Fist.R"),
    # tay trái buông xoè
    ("Shoulder.L", J(0.03, -0.04, 0.50), J(0.12, -0.04, 0.50), "Torso"),
    ("UpperArm.L", J(0.12, -0.04, 0.50), J(0.14, -0.06, 0.43), "Shoulder.L"),
    ("LowerArm.L", J(0.14, -0.06, 0.43), J(0.19, -0.08, 0.36), "UpperArm.L"),
    ("Fist.L", J(0.19, -0.08, 0.36), J(0.21, -0.09, 0.34), "LowerArm.L"),
    # đứng tấn: chân phải trước, chân trái sau
    ("UpperLeg.R", J(-0.05, -0.04, 0.33), J(-0.11, -0.13, 0.20), "Body"),
    ("LowerLeg.R", J(-0.11, -0.13, 0.20), J(-0.14, -0.13, 0.09), "UpperLeg.R"),
    ("Foot.R", J(-0.14, -0.13, 0.09), J(-0.17, -0.22, 0.02), "LowerLeg.R"),
    ("UpperLeg.L", J(0.05, -0.03, 0.33), J(0.10, 0.03, 0.20), "Body"),
    ("LowerLeg.L", J(0.10, 0.03, 0.20), J(0.12, 0.06, 0.09), "UpperLeg.L"),
    ("Foot.L", J(0.12, 0.06, 0.09), J(0.14, -0.03, 0.02), "LowerLeg.L"),
]
H.CHAINS = [
    ("Hair_Back", "Head", [J(0, 0.15, 0.72), J(0, 0.20, 0.64), J(0, 0.22, 0.58)]),
    ("Cape_L", "Torso", [J(0.12, 0.06, 0.48), J(0.28, 0.10, 0.32), J(0.38, 0.08, 0.15)]),
    ("Cape_R", "Torso", [J(-0.12, 0.06, 0.48), J(-0.30, 0.10, 0.32), J(-0.42, 0.08, 0.12)]),
    ("Cape_C", "Torso", [J(0, 0.10, 0.48), J(0, 0.16, 0.30), J(0, 0.20, 0.12)]),
]
H.NEUTRAL = {"UpperLeg.L": (0.16, -0.02, -1), "LowerLeg.L": (0.05, 0.02, -1), "Foot.L": (0.05, -1, -0.45),
             "UpperLeg.R": (-0.16, -0.02, -1), "LowerLeg.R": (-0.05, 0.02, -1), "Foot.R": (-0.05, -1, -0.45)}
H.TOE_TWIST = {"L": 0.0, "R": 0.0}
H.EQUALIZE = True
H.CUT_STRETCH = 3.0
M.PROP_BONE = "Fire"
M.STAFF_R = 0.0
M.ORB_C, M.ORB_R = J(-0.312, -0.204, 0.56), 0.08 * H.K
M.AURA_ACTION = "remove"   # chỉ Băng Tâm giữ hào quang bay; nhân vật này bỏ, thay bằng hiệu ứng hạt trong Unity
M.AURA_MODE = "color"
M.AURA_TEST = lambda r, g, b, lum: b > 0.80 and r > 0.45 and g < 0.52 and b - g > 0.35
M.AURA_KEEP = [((-0.312, -0.204, 0.56), 0.11), ((-0.14, -0.09, 0.74), 0.06)]   # quả cầu trên tay, cài tóc ngôi sao tím
M.animate = H.animate
if __name__ == "__main__":
    M.main()
