"""Bộ model "Đảo bay" (map thứ 3): đảo nổi nhiều cỡ, cầu treo gỗ, phế tích đá phủ rêu, đèn lồng gỗ.
Xuất FBX vào Assets/Art/SkyKit/Resources/SkyKit/ (vật liệu tên M_<Tên>, Unity gán vật liệu URP cùng tên).
Chạy: blender -b -P Tools/Blender/build_skykit.py [-- Tên1 Tên2 ...]"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector
sys.path.insert(0, os.path.dirname(__file__))
import rmm_common as K
import build_island as I
import build_bridge as B

K.PALETTE.update({
    "RuinStone": (0.56, 0.58, 0.64), "RuinStoneDark": (0.40, 0.42, 0.50), "Moss": (0.33, 0.55, 0.2),
    "LanternGlow": (1.0, 0.78, 0.38),
})
K.EMISSIVE["LanternGlow"] = 2.2
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DEST = os.path.join(ROOT, "Assets", "Art", "SkyKit", "Resources", "SkyKit")
PREV = os.path.join(os.path.dirname(__file__), "out", "skykit")
os.makedirs(DEST, exist_ok=True); os.makedirs(PREV, exist_ok=True)
rnd = random.Random(5)


def stone(name, loc, size, mat="RuinStone", tilt=4.0):
    o = K.box(name, loc, (size[0] * rnd.uniform(0.92, 1.0), size[1] * rnd.uniform(0.92, 1.0), size[2] * rnd.uniform(0.9, 1.0)), mat, bevel=0.06,
              rot=(math.radians(rnd.uniform(-tilt, tilt)), math.radians(rnd.uniform(-tilt, tilt)), math.radians(rnd.uniform(-tilt * 1.5, tilt * 1.5))))
    return o


def moss(loc, size):
    o = K.box("Moss", loc, size, "Moss", bevel=0.05)
    return o


def vine(start, length, sway=0.12):
    pts = [Vector(start) + Vector((sway * math.sin(t * 4), sway * math.cos(t * 3), -length * t)) for t in [i / 8 for i in range(9)]]
    cu = bpy.data.curves.new("vine", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.035; cu.bevel_resolution = 1
    sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
    for i, q in enumerate(pts): sp.points[i].co = (q.x, q.y, q.z, 1)
    vo = bpy.data.objects.new("Vine", cu); bpy.context.collection.objects.link(vo)
    bpy.context.view_layer.objects.active = vo; bpy.ops.object.select_all(action="DESELECT"); vo.select_set(True)
    bpy.ops.object.convert(target="MESH"); K.assign(bpy.context.active_object, "Moss")
    for j in range(4):
        q = pts[rnd.randint(1, 8)]
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.12, location=q)
        K.assign(bpy.context.active_object, "Moss")


def pillar(h=4.0, broken=False, x=0.0, y=0.0):
    K.box("PillarBase", (x, y, 0.25), (1.2, 1.2, 0.5), "RuinStoneDark", bevel=0.06)
    z = 0.5; seg = 0
    top = h * (rnd.uniform(0.45, 0.7) if broken else 1.0)
    while z < top - 0.05:
        hh = min(0.8, top - z)
        o = K.cyl("Drum", (x + rnd.uniform(-0.04, 0.04), y + rnd.uniform(-0.04, 0.04), z), 0.42, hh - 0.04, "RuinStone", verts=10, bevel=0.04)
        o.rotation_euler = (math.radians(rnd.uniform(-2, 2)), math.radians(rnd.uniform(-2, 2)), rnd.uniform(0, 6))
        z += hh; seg += 1
    if not broken:
        K.box("Capital", (x, y, z + 0.18), (1.1, 1.1, 0.36), "RuinStoneDark", bevel=0.06)
        moss((x + 0.15, y, z + 0.4), (0.8, 0.9, 0.12))
        vine((x + 0.45, y + 0.3, z + 0.3), rnd.uniform(1.5, 2.6))
    else:
        moss((x, y, z + 0.05), (0.7, 0.7, 0.1))
        for k in range(2):
            stone("Rubble", (x + rnd.uniform(-1.2, 1.2), y + rnd.uniform(-1.2, 1.2), 0.2), (0.5, 0.4, 0.35))


def arch(w=3.4, h=4.4):
    for sx in (-1, 1):
        z = 0.0
        while z < h - 0.1:
            stone("ArchBlock", (sx * w / 2, 0, z + 0.3), (0.95, 0.9, 0.6))
            z += 0.6
    # vòm bán nguyệt bằng các viên đá xếp nan quạt
    n = 9; r = w / 2
    for i in range(n):
        a = math.pi * (i + 0.5) / n
        p = (math.cos(a) * r, 0, h + math.sin(a) * r * 0.85)
        o = K.box("Voussoir", p, (0.9, 0.9, 0.55), "RuinStone", bevel=0.05, rot=(0, -(a - math.pi / 2), 0))
    moss((0, 0, h + r * 0.85 + 0.35), (1.6, 1.0, 0.14))
    for k in range(3): vine((rnd.uniform(-r, r), 0.5, h + 0.5), rnd.uniform(1.2, 2.8))


def wall(L=5.0, h=3.0):
    rows = int(h / 0.55)
    for r in range(rows):
        off = 0.0 if r % 2 == 0 else 0.45
        x = -L / 2 + off
        rowL = L * (1.0 - 0.18 * max(0, r - rows + 3))  # mép trên sứt mẻ
        while x < -L / 2 + rowL - 0.3:
            if rnd.random() > 0.06 or r < 2:
                stone("WallBlock", (x + 0.45, 0, r * 0.55 + 0.28), (0.88, 0.7, 0.52))
            x += 0.9
    moss((0, 0, rows * 0.55 + 0.05), (L * 0.6, 0.8, 0.1))
    for k in range(3): vine((rnd.uniform(-L / 2, L / 2), 0.4, rows * 0.55), rnd.uniform(1.0, 2.2))


def ruin_tower():
    # tháp phế tích tròn, đỉnh vỡ, có ô cửa sáng
    n = 14; R = 2.0
    for ring in range(9):
        z = ring * 0.6 + 0.3
        for i in range(n):
            if ring > 5 and rnd.random() < 0.45 * (ring - 5): continue
            if ring in (3, 4) and i in (0, 1): continue  # ô cửa
            a = (i + (0.5 if ring % 2 else 0)) * math.tau / n
            stone("TowerBlock", (math.cos(a) * R, math.sin(a) * R, z), (0.95, 0.6, 0.56), tilt=2.0).rotation_euler.z = a + math.pi / 2
    K.box("Window", (R * 0.95, R * 0.15, 2.4), (0.15, 0.9, 1.1), "LanternGlow", bevel=0.0)
    moss((0, 0, 5.5), (3.2, 3.2, 0.12))
    for k in range(4): vine((math.cos(k * 1.6) * R * 1.05, math.sin(k * 1.6) * R * 1.05, 5.0), rnd.uniform(2, 4))


def lantern_post():
    K.cyl("Post", (0, 0, 0), 0.11, 2.6, "WoodDark", verts=8, bevel=0.02, r_top=0.09)
    K.box("Arm", (0.35, 0, 2.45), (0.8, 0.1, 0.1), "WoodDark", bevel=0.02)
    K.cyl("LanternTop", (0.7, 0, 2.05), 0.2, 0.12, "WoodDark", verts=6, bevel=0.0)
    K.cyl("Lantern", (0.7, 0, 1.7), 0.17, 0.36, "LanternGlow", verts=6, bevel=0.0)
    K.cyl("LanternBottom", (0.7, 0, 1.62), 0.2, 0.08, "WoodDark", verts=6, bevel=0.0)
    K.cyl("Rope", (0.7, 0, 2.17), 0.015, 0.28, "Rope", verts=4, bevel=0.0)


def export(name):
    obj = K.join_all(name)
    K.export_fbx(os.path.join(DEST, name + ".fbx"))
    return obj


MODELS = {}
def model(f): MODELS[f.__name__] = f; return f

ISLANDS = [("IslandS", 3.2, 6.0, 31), ("IslandM", 5.0, 8.5, 3), ("IslandL", 7.0, 11.0, 11), ("IslandXL", 9.5, 13.0, 17), ("IslandLong", 7.5, 10.0, 23), ("IslandTiny", 2.0, 4.0, 41)]

for nm, R, depth, seed in ISLANDS:
    def _mk(nm=nm, R=R, depth=depth, seed=seed):
        I.island(nm, (0, 0, 0), R=R, depth=depth, seed=seed, aspect=0.6 if nm == "IslandLong" else 0.85)
    _mk.__name__ = nm
    model(_mk)

@model
def RopeBridge():
    B.build_parts()

@model
def RuinArch(): arch()
@model
def RuinPillar(): pillar()
@model
def RuinPillarBroken(): pillar(broken=True)
@model
def RuinWall(): wall()
@model
def RuinTower(): ruin_tower()
@model
def LanternPost(): lantern_post()


if __name__ == "__main__":
    want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(MODELS)
    for nm in want:
        K.clear()
        MODELS[nm]()
        export(nm)
        K.render_preview(os.path.join(PREV, nm + ".png"), target=(0, 0, 1.5), dist=16 if "Island" in nm else 11, height=6, yaw=30, size=(480, 400))
        print("BUILT", nm)
