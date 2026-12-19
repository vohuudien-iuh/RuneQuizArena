"""Băng Tâm — cô bé băng tuyết chibi (Tripo) → gắn xương + hoạt ảnh. Dùng chung build_hoalong.py + build_moclinh.py.
  • Lật trái/phải: bông tuyết sang TAY PHẢI; bông tuyết cứng theo tay bằng xương Fire (phồng to khi làm động tác đặc trưng).
  • Dải băng xanh nhạt + bông tuyết / tinh thể bay quanh người → tách thành mảnh Aura_* bay vòng quanh như vệ tinh (Unity AuraOrbit).
  • Hoạt ảnh kiểu tay không cầm gậy (như Hoả Long).
Chạy:  blender -b -P Tools/Blender/build_bangtam.py -- <file Tripo .fbx>
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_moclinh as M   # noqa: E402
H = M.H
J = H.J
H.NAME = "BangTam"
H.MIRROR = True
H.BONES = [
    ("Root", J(0, 0, 0), J(0, 0, 0.075), None),
    ("Body", J(0, -0.05, 0.33), J(0, -0.05, 0.36), "Root"),
    ("Hips", J(0, -0.05, 0.33), J(0, -0.05, 0.40), "Body"),
    ("Abdomen", J(0, -0.05, 0.40), J(0, -0.05, 0.45), "Hips"),
    ("Torso", J(0, -0.05, 0.45), J(0, -0.05, 0.53), "Abdomen"),
    ("Neck", J(0, -0.05, 0.53), J(0, -0.045, 0.58), "Torso"),
    ("Head", J(0, -0.045, 0.58), J(0, -0.02, 0.95), "Neck"),
    # tay phải nâng bông tuyết
    ("Shoulder.R", J(-0.03, -0.05, 0.52), J(-0.10, -0.05, 0.52), "Torso"),
    ("UpperArm.R", J(-0.10, -0.05, 0.52), J(-0.228, -0.12, 0.554), "Shoulder.R"),
    ("LowerArm.R", J(-0.228, -0.12, 0.554), J(-0.30, -0.16, 0.596), "UpperArm.R"),
    ("Fist.R", J(-0.30, -0.16, 0.596), J(-0.32, -0.17, 0.61), "LowerArm.R"),
    ("Fire", J(-0.32, -0.17, 0.58), J(-0.33, -0.17, 0.70), "Fist.R"),
    # tay trái buông chéo
    ("Shoulder.L", J(0.03, -0.05, 0.52), J(0.10, -0.05, 0.52), "Torso"),
    ("UpperArm.L", J(0.10, -0.05, 0.52), J(0.144, -0.07, 0.428), "Shoulder.L"),
    ("LowerArm.L", J(0.144, -0.07, 0.428), J(0.204, -0.09, 0.368), "UpperArm.L"),
    ("Fist.L", J(0.204, -0.09, 0.368), J(0.23, -0.10, 0.345), "LowerArm.L"),
    # chân phải bước trước, chân trái sau (kiễng gót)
    ("UpperLeg.R", J(-0.04, -0.05, 0.33), J(-0.04, -0.12, 0.20), "Body"),
    ("LowerLeg.R", J(-0.04, -0.12, 0.20), J(-0.06, -0.19, 0.08), "UpperLeg.R"),
    ("Foot.R", J(-0.06, -0.19, 0.08), J(-0.06, -0.28, 0.02), "LowerLeg.R"),
    ("UpperLeg.L", J(0.04, -0.03, 0.33), J(0.05, 0.06, 0.20), "Body"),
    ("LowerLeg.L", J(0.05, 0.06, 0.20), J(0.06, 0.15, 0.10), "UpperLeg.L"),
    ("Foot.L", J(0.06, 0.15, 0.10), J(0.06, 0.08, 0.02), "LowerLeg.L"),
]
H.CHAINS = [
    ("Hair_L", "Head", [J(0.18, 0.05, 0.68), J(0.30, 0.08, 0.50), J(0.38, 0.06, 0.32)]),
    ("Hair_R", "Head", [J(-0.18, 0.05, 0.68), J(-0.30, 0.08, 0.50), J(-0.38, 0.06, 0.32)]),
    ("Hair_Back", "Head", [J(0, 0.17, 0.70), J(0, 0.22, 0.50), J(0, 0.24, 0.30)]),
    ("Cape_L", "Hips", [J(0.08, -0.02, 0.42), J(0.20, 0.02, 0.28), J(0.26, 0.04, 0.15)]),
    ("Cape_R", "Hips", [J(-0.08, -0.02, 0.42), J(-0.20, 0.02, 0.28), J(-0.26, 0.04, 0.15)]),
    ("Cape_C", "Hips", [J(0, 0.06, 0.42), J(0, 0.12, 0.28), J(0, 0.16, 0.15)]),
]
H.NEUTRAL = {"UpperLeg.L": (0.12, -0.02, -1), "LowerLeg.L": (0.04, 0.02, -1), "Foot.L": (0.05, -1, -0.45),
             "UpperLeg.R": (-0.12, -0.02, -1), "LowerLeg.R": (-0.04, 0.02, -1), "Foot.R": (-0.05, -1, -0.45)}
H.TOE_TWIST = {"L": 35.0, "R": 20.0}
H.EQUALIZE = True
H.CUT_STRETCH = 3.0
M.PROP_BONE = "Fire"
M.STAFF_R = 0.0
M.ORB_C, M.ORB_R = J(-0.33, -0.17, 0.62), 0.085 * H.K
M.AURA_ACTION = "orbit"   # bông tuyết / dải băng bay vòng quanh người
M.AURA_MODE = "both"
M.AURA_SEED_LOW = 0.06
M.AURA_TEST = lambda r, g, b, lum: b > 0.88 and g > 0.62 and r < 0.62 and b - r > 0.30
M.AURA_TEST_LOW = lambda r, g, b, lum: b > 0.80 and b - r > 0.10      # mảnh băng nhạt sát đất dính vào giày
M.AURA_KEEP = [((-0.33, -0.17, 0.62), 0.13), ((0, -0.02, 0.74), 0.30)]   # bông tuyết trên tay, vương miện băng trên đầu
M.animate = H.animate
if __name__ == "__main__":
    M.main()
