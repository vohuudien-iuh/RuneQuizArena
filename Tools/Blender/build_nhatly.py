"""Nhật Ly — cô bé ánh sáng chibi (tóc vàng, vầng hào quang, gậy mặt trời) tạo bằng Tripo → gắn xương + hoạt ảnh.
Dùng chung quy trình build_hoalong.py và phần gậy / động tác cầm gậy của build_moclinh.py:
lật trái/phải (gậy sang TAY PHẢI), bone heat + sửa tay, ống chân từng bên, dáng đứng thẳng hai chân tách hai bên,
cắt mặt Tripo dính liền (gối–đùi, gậy–tóc/váy).

Mẫu đứng chân trái (sau khi lật là chân phải), chân kia hất ra sau. Động tác đặc trưng: giơ gậy mặt trời lên trời, bay lên toả sáng.
Chạy:  blender -b -P Tools/Blender/build_nhatly.py -- <file Tripo .fbx>
"""
import os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_moclinh as M          # noqa: E402  (nạp build_hoalong + phần gậy)
import build_characters as bc      # noqa: E402
from build_characters import X, Y, Z   # noqa: E402

H = M.H
J = H.J
H.NAME = "NhatLy"

H.BONES = [
    ("Root", J(0, 0, 0), J(0, 0, 0.075), None),
    ("Body", J(0, -0.04, 0.34), J(0, -0.04, 0.37), "Root"),
    ("Hips", J(0, -0.04, 0.34), J(0, -0.035, 0.40), "Body"),
    ("Abdomen", J(0, -0.035, 0.40), J(0, -0.03, 0.445), "Hips"),
    ("Torso", J(0, -0.03, 0.445), J(0, -0.03, 0.50), "Abdomen"),
    ("Neck", J(0, -0.03, 0.50), J(0, -0.025, 0.55), "Torso"),
    ("Head", J(0, -0.025, 0.55), J(0, 0.0, 0.92), "Neck"),
    # tay phải cầm gậy mặt trời
    ("Shoulder.R", J(-0.03, -0.03, 0.495), J(-0.108, -0.03, 0.495), "Torso"),
    ("UpperArm.R", J(-0.108, -0.03, 0.495), J(-0.156, -0.096, 0.428), "Shoulder.R"),
    ("LowerArm.R", J(-0.156, -0.096, 0.428), J(-0.19, -0.15, 0.51), "UpperArm.R"),
    ("Fist.R", J(-0.19, -0.15, 0.51), J(-0.20, -0.156, 0.535), "LowerArm.R"),
    ("Weapon.R", J(-0.20, -0.158, 0.535), J(-0.265, -0.162, 0.72), "Fist.R"),
    ("StaffTip", J(-0.282, -0.162, 0.764), J(-0.29, -0.162, 0.84), "Weapon.R"),
    # tay trái buông, xoè bàn tay
    ("Shoulder.L", J(0.03, -0.03, 0.495), J(0.108, -0.03, 0.495), "Torso"),
    ("UpperArm.L", J(0.108, -0.03, 0.495), J(0.144, -0.12, 0.428), "Shoulder.L"),
    ("LowerArm.L", J(0.144, -0.12, 0.428), J(0.204, -0.21, 0.392), "UpperArm.L"),
    ("Fist.L", J(0.204, -0.21, 0.392), J(0.23, -0.23, 0.385), "LowerArm.L"),
    # chân phải đứng; chân trái co: gối ra trước, ống chân nằm ngang về sau, bàn chân chúc xuống
    ("UpperLeg.R", J(-0.04, -0.04, 0.33), J(-0.02, -0.07, 0.18), "Body"),
    ("LowerLeg.R", J(-0.02, -0.07, 0.18), J(-0.02, -0.08, 0.07), "UpperLeg.R"),
    ("Foot.R", J(-0.02, -0.08, 0.07), J(-0.02, -0.15, 0.02), "LowerLeg.R"),
    ("UpperLeg.L", J(0.04, -0.03, 0.33), J(0.03, -0.085, 0.215), "Body"),
    ("LowerLeg.L", J(0.03, -0.085, 0.215), J(0.105, 0.045, 0.18), "UpperLeg.L"),
    ("Foot.L", J(0.105, 0.045, 0.18), J(0.13, 0.035, 0.11), "LowerLeg.L"),
]
H.CHAINS = [
    ("Hair_L", "Head", [J(0.16, 0.05, 0.68), J(0.25, 0.08, 0.55), J(0.30, 0.06, 0.42)]),
    ("Hair_R", "Head", [J(-0.16, 0.05, 0.68), J(-0.22, 0.07, 0.56), J(-0.25, 0.06, 0.46)]),
    ("Hair_Back", "Head", [J(0, 0.16, 0.70), J(0, 0.20, 0.56), J(0, 0.20, 0.44)]),
    ("Hair_Ahoge", "Head", [J(0, -0.02, 0.90), J(0, -0.05, 0.95), J(0, -0.08, 0.96)]),
    ("Cape_L", "Hips", [J(0.08, 0.0, 0.40), J(0.18, 0.05, 0.26), J(0.24, 0.08, 0.12)]),
    ("Cape_R", "Hips", [J(-0.08, 0.0, 0.40), J(-0.18, 0.05, 0.26), J(-0.24, 0.08, 0.12)]),
    ("Cape_C", "Hips", [J(0, 0.08, 0.40), J(0, 0.16, 0.26), J(0, 0.22, 0.12)]),
]
H.NEUTRAL = {"UpperLeg.L": (0.12, -0.02, -1), "LowerLeg.L": (0.04, 0.02, -1), "Foot.L": (0.05, -1, -0.45),
             "UpperLeg.R": (-0.10, -0.02, -1), "LowerLeg.R": (-0.04, 0.02, -1), "Foot.R": (-0.05, -1, -0.45)}
H.TOE_TWIST = {"L": 9.0, "R": 34.0}
H.EQUALIZE = True
H.CUT_STRETCH = 3.0
M.AURA_ACTION = "remove"   # chỉ Băng Tâm giữ hào quang bay; nhân vật này bỏ, thay bằng hiệu ứng hạt trong Unity
M.AURA_MODE = "islands"    # dải hào quang của Nhật Ly là các mảnh lưới rời màu kem

M.STAFF_A, M.STAFF_B, M.STAFF_R = J(-0.058, -0.17, 0.02), J(-0.29, -0.162, 0.87), 0.035 * H.K
M.ORB_C, M.ORB_R = J(-0.282, -0.162, 0.764), 0.11 * H.K


_moc_animate = M.animate


def animate(arm):
    _moc_animate(arm)    # Idle, Run, Channel, Cast, RecieveHit, Death, Spell2, Special (xoay) của Mộc Linh
    import bpy
    bpy.data.actions.remove(bpy.data.actions["Special"])
    A = bc._action
    # động tác đặc trưng: hạ người gom sáng, rồi vươn lên giơ gậy mặt trời thẳng lên trời, bay lơ lửng toả sáng, đáp xuống
    gather = {"Body": {"loc": (0, 0, -0.05)}, "Torso": [(X, 12)], "Head": [(X, 10)], "UpperArm.R": [(Y, -5), (Z, -20)],
              "UpperArm.L": [(X, -20), (Y, -10)], "LowerArm.L": [(X, -40)], "UpperLeg.R": [(X, -20)], "LowerLeg.R": [(X, 40)],
              "UpperLeg.L": [(X, -20)], "LowerLeg.L": [(X, 40)]}
    rise = {"Body": {"loc": (0, 0, 0.14)}, "Torso": [(X, -10)], "Head": [(X, -14)], "Neck": [(X, -4)],
            "UpperArm.R": [(Y, 34), (Z, -32)], "LowerArm.R": [(Y, 14)],
            "UpperArm.L": [(Y, -70)], "LowerArm.L": [(Y, -15)], "Fist.L": [(X, 12)],
            "UpperLeg.R": [(X, -6)], "LowerLeg.R": [(X, 20)], "UpperLeg.L": [(X, 12)], "LowerLeg.L": [(X, 35)]}
    hover = {**rise, "Body": {"loc": (0, 0, 0.17)}, "Head": [(X, -10)], "UpperArm.L": [(Y, -62)]}
    A(arm, "Special", [(1, {}), (9, gather), (14, gather), (20, rise), (30, hover), (40, rise), (50, {**gather, "Body": {"loc": (0, 0, -0.03)}}),
                       (60, {})])
    arm.animation_data.action = None
    bc._pose(arm, {})


M.animate = animate


if __name__ == "__main__":
    M.main()
