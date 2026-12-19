import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from rmm_common import *

clear()
OUT = os.path.join(os.path.dirname(__file__), "out")
# Chân đá + tường + khung gỗ
box("Base", (0, 0, 0.3), (5.2, 4.6, 0.6), "StoneDark", 0.06)
box("Walls", (0, 0, 2.1), (4.6, 4.0, 3.0), "Wall", 0.05)
for x in (-2.25, 2.25):
    for y in (-1.95, 1.95):
        box("Post", (x, y, 2.1), (0.26, 0.26, 3.05), "Timber", 0.04)
for z in (0.72, 2.2, 3.55):
    box("BeamF", (0, -2.02, z), (4.7, 0.16, 0.2), "Timber", 0.03)
    box("BeamB", (0, 2.02, z), (4.7, 0.16, 0.2), "Timber", 0.03)
    box("BeamL", (-2.32, 0, z), (0.16, 4.1, 0.2), "Timber", 0.03)
    box("BeamR", (2.32, 0, z), (0.16, 4.1, 0.2), "Timber", 0.03)
# Mái tím loe cong + mép mái vàng
pyramid("Roof", (0, 0, 3.6), 2.75, 3.4, "RoofPurple", flare=0.16)
box("Eave", (0, 0, 3.64), (4.95, 4.35, 0.14), "Gold", 0.03)
# Cửa sổ mái (dormer) mặt trước
box("Dormer", (0, -1.45, 4.5), (1.3, 1.2, 1.2), "Wall", 0.04)
pyramid("DormerRoof", (0, -1.45, 5.1), 0.9, 1.0, "RoofPurple", flare=0.12)
arch_window("DormerWin", (0, -2.07, 4.1), 0.62, 0.85, 0)
# Cửa sổ vòm sáng + cửa vòm gỗ
for x in (-1.25, 1.25):
    arch_window("Win", (x, -2.06, 1.55), 0.85, 1.35, 0)
arch_window("WinSideL", (-2.36, -0.6, 1.55), 0.85, 1.35, 90)
arch_window("WinSideL2", (-2.36, 1.0, 1.55), 0.85, 1.35, 90)
arch_window("WinSideR", (2.36, 0.2, 1.55), 0.85, 1.35, -90)
arch_shape("DoorFrame", (0, -2.08, 0.6), 1.3, 2.1, 0.2, 0, "Gold")
arch_shape("Door", (0, -2.14, 0.6), 1.1, 1.95, 0.2, 0, "Timber")
box("Step", (0, -2.6, 0.12), (1.6, 0.8, 0.24), "Stone", 0.04)
# Ống khói đá
box("Chimney", (1.3, 0.9, 5.2), (0.7, 0.7, 2.2), "StoneDark", 0.05)
box("ChimneyTop", (1.3, 0.9, 6.35), (0.9, 0.9, 0.18), "Stone", 0.04)
# Đèn treo cạnh cửa
cyl("LampArm", (0.95, -2.2, 2.3), 0.04, 0.5, "Gold", 6, 0.0)
cyl("Lamp", (0.95, -2.3, 1.95), 0.13, 0.35, "GlowWarm", 6, 0.02)

render_preview(os.path.join(OUT, "cottage.png"), target=(0, 0, 2.8), dist=17, height=5.5, yaw=-30)
export_fbx(os.path.join(OUT, "Cottage.fbx"))
