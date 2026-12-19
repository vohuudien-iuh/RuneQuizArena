"""Cầu treo gỗ nối 2 đảo (mẫu xem trước): ván gỗ võng theo dây xích, lệch nhẹ ngẫu nhiên, 3 sắc gỗ,
cột gỗ quấn dây ở 2 đầu, tay vịn dây thừng + dây treo dọc + dây đỡ dưới ván.
Chạy: blender -b -P Tools/Blender/build_bridge.py"""
import bpy, math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.dirname(__file__))
import rmm_common as K

K.PALETTE.update({
    "Wood1": (0.50, 0.27, 0.13), "Wood2": (0.58, 0.33, 0.16), "Wood3": (0.44, 0.23, 0.11),
    "WoodDark": (0.30, 0.17, 0.09), "Rope": (0.66, 0.50, 0.28),
})
OUT = os.path.join(os.path.dirname(__file__), "out")
os.makedirs(OUT, exist_ok=True)
rnd = random.Random(7)

SPAN = 14.0       # khoảng cách 2 cột (m)
WIDTH = 2.0       # bề rộng ván
SAG = 0.6         # độ võng giữa cầu (vừa phải: đầu cầu không bị hổng so với mép đảo)

def sag_z(x):
    t = x / SPAN
    return -SAG * 4.0 * t * (1.0 - t)

def rope(name, pts, r=0.045):
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = r; cu.bevel_resolution = 2
    sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts): sp.points[i].co = (p[0], p[1], p[2], 1)
    ob = bpy.data.objects.new(name, cu); bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.convert(target="MESH"); ob = bpy.context.active_object
    K.assign(ob, "Rope"); return ob

def build(clear=True):
    if clear: K.clear()
    # ván
    n = 30
    for i in range(n):
        x = (i + 0.5) * SPAN / n
        z = sag_z(x)
        slope = math.atan2(sag_z(x + 0.05) - sag_z(x - 0.05), 0.1)
        w = WIDTH * rnd.uniform(0.94, 1.04)
        b = K.box(f"Plank{i}", (x, rnd.uniform(-0.05, 0.05), z), (SPAN / n * 0.82, w, 0.12), rnd.choice(["Wood1", "Wood2", "Wood3"]), bevel=0.02,
                  rot=(0, -slope, math.radians(rnd.uniform(-3, 3))))
    # dầm đỡ dưới 2 mép
    for sy in (-1, 1):
        rope(f"UnderRope{sy}", [(x, sy * (WIDTH * 0.45), sag_z(x) - 0.08) for x in [SPAN * k / 40 for k in range(41)]], 0.05)
    # cột gỗ 2 đầu
    posts = []
    for px in (0.0, SPAN):
        for sy in (-1, 1):
            p = (px, sy * (WIDTH * 0.55), 0.0)
            K.cyl(f"Post{px}{sy}", (p[0], p[1], -0.4), 0.17, 1.75, "WoodDark", verts=8, bevel=0.03, r_top=0.14)
            K.cone(f"PostCap{px}{sy}", (p[0], p[1], 1.35), 0.19, 0.22, "WoodDark", verts=8)
            for k in range(3):
                K.cyl(f"PostWrap{px}{sy}{k}", (p[0], p[1], 0.7 + k * 0.09), 0.15, 0.06, "Rope", verts=10, bevel=0.0)
            posts.append(p)
    # tay vịn dây thừng (võng ít hơn ván) + dây treo dọc
    for sy in (-1, 1):
        y = sy * (WIDTH * 0.55)
        hand = [(x, y, 1.05 + sag_z(x) * 0.75) for x in [SPAN * k / 40 for k in range(41)]]
        rope(f"HandRope{sy}", hand, 0.05)
        for i in range(1, 14):
            x = SPAN * i / 14
            rope(f"Hanger{sy}{i}", [(x, y, 1.05 + sag_z(x) * 0.75), (x, sy * WIDTH * 0.47, sag_z(x) - 0.02)], 0.025)
    return posts

def build_parts(span=10.0):
    """Cầu cho bộ SkyKit: dài span, tâm ở gốc, chạy dọc trục Y của Blender (sang Unity là trục Z), mặt ván đầu cầu ở z = 0."""
    global SPAN
    SPAN = span
    build(clear=False)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.transform.translate(value=(-SPAN / 2, 0, 0))
    bpy.ops.transform.rotate(value=math.pi / 2, orient_axis="Z")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def stubs():
    # 2 mỏm đảo cỏ + đá để xem ngữ cảnh
    for cx in (-3.2, SPAN + 3.2):
        K.cyl("Cliff", (cx, 0, -6.0), 3.6, 6.0, "Rock", verts=9, bevel=0.1, r_top=3.4)
        K.cone("CliffTip", (cx, 0, -9.5), 3.0, 3.6, "Rock", verts=9)
        bpy.context.active_object.rotation_euler = (math.pi, 0, 0)
        K.cyl("Grass", (cx, 0, -0.25), 3.75, 0.3, "Grass", verts=9, bevel=0.08)

if __name__ == "__main__":
    build()
    K.join_all("RopeBridge")
    K.export_fbx(os.path.join(OUT, "RopeBridge.fbx"))
    stubs()
    K.render_preview(os.path.join(OUT, "RopeBridge.png"), target=(SPAN * 0.5, 0, -1.0), dist=24, height=8, yaw=24, size=(1100, 650))
    print("BRIDGE_OK")
