"""Dựng cả bộ model "Vùng đất thần tiên" bằng Blender, mỗi model một file FBX (gốc ở chân, trục Z lên) + ảnh xem trước.
Chạy: blender -b -P build_kit.py [-- tên1 tên2 ...]"""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(__file__))
from rmm_common import *
import bpy, bmesh
from mathutils import Vector, noise

OUT = os.path.join(os.path.dirname(__file__), "out")
random.seed(7)

def apply_all(o):
    select_only(o)
    for m in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)

def puffy(name, centers, material, voxel=0.22, decimate=0.25, smooth_iter=6):
    """Khối bồng như mây (tán cây, bụi): gộp nhiều cầu → remesh → làm mịn → giảm đa giác (vẻ low-poly mềm)."""
    objs = []
    for (c, r) in centers:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=3, radius=r, location=c); objs.append(bpy.context.active_object)
    select_only(objs[0])
    for o in objs[1:]: o.select_set(True)
    bpy.ops.object.join(); o = bpy.context.active_object; o.name = name
    rm = o.modifiers.new("rm", "REMESH"); rm.mode = "VOXEL"; rm.voxel_size = voxel
    sm = o.modifiers.new("sm", "SMOOTH"); sm.iterations = smooth_iter; sm.factor = 0.8
    dc = o.modifiers.new("dc", "DECIMATE"); dc.ratio = decimate
    apply_all(o); assign(o, material)
    bpy.ops.object.shade_flat()
    return o

def baluster(name, loc, h=0.8, r=0.1, material="Stone"):
    """Con tiện lan can: thân phình giữa (xoay từ biên dạng)."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=r, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    o = bpy.context.active_object; o.name = name
    bpy.ops.object.mode_set(mode="EDIT"); bm = bmesh.from_edit_mesh(o.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 0.01], cuts=5)
    for v in bm.verts:
        t = (v.co.z + h / 2) / h
        k = 0.75 + 0.6 * math.sin(t * math.pi) ** 2 - 0.25 * math.exp(-((t - 0.82) / 0.06) ** 2)
        v.co.x *= k; v.co.y *= k
    bmesh.update_edit_mesh(o.data); bpy.ops.object.mode_set(mode="OBJECT")
    assign(o, material); bpy.ops.object.shade_smooth(); return o

def balustrade_run(x0, x1, y, z, h=1.0, material="Stone", posts=True):
    """Lan can thẳng từ x0 tới x1 (trục X) ở độ cao z: bệ, con tiện, tay vịn, trụ đầu."""
    L = x1 - x0
    box("BalBase", ((x0 + x1) / 2, y, z + 0.1), (L, 0.36, 0.2), material, 0.03)
    n = max(2, int(L / 0.42))
    for i in range(n):
        baluster("Bal", (x0 + (i + 0.5) * L / n, y, z + 0.2), h - 0.35, 0.09, material)
    box("BalRail", ((x0 + x1) / 2, y, z + h - 0.08), (L + 0.1, 0.34, 0.16), material, 0.04)
    if posts:
        for x in (x0, x1):
            box("BalPost", (x, y, z + h * 0.6), (0.42, 0.42, h * 1.2), "StoneDark", 0.05)
            box("BalCap", (x, y, z + h * 1.22), (0.52, 0.52, 0.1), "Stone", 0.03)
            pyramid("BalGem", (x, y, z + h * 1.27), 0.13, 0.25, "Gold", 0.0)

def flag(name, loc, w=0.9, h=1.7, color="Banner"):
    """Cờ huy hiệu: vải cong nhẹ, đuôi nhọn, viền vàng, hình ngôi sao vàng giữa."""
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=6, y_subdivisions=10, size=1, location=(0, 0, 0))
    o = bpy.context.active_object; o.name = name
    for v in o.data.vertices:
        x, yv = v.co.x, v.co.y                       # -0.5..0.5
        zc = (yv + 0.5) * h                          # 0..h
        tail = max(0.0, 0.25 - (yv + 0.5)) * 2.4     # nhọn ở đáy
        xx = x * w * (1 - min(1, tail * 1.6) * (1 - abs(x) * 0) )
        zz = zc - tail * (1 - abs(x) * 2) * 0.45
        v.co = Vector((xx, 0.06 * math.sin((yv + 0.5) * math.pi * 1.5) + 0.04 * math.sin(x * 6), zz))
    s = o.modifiers.new("s", "SOLIDIFY"); s.thickness = 0.05
    apply_all(o); assign(o, color); bpy.ops.object.shade_smooth()
    o.location = loc
    box("FlagRod", (loc[0], loc[1], loc[2] + h + 0.05), (w + 0.3, 0.08, 0.08), "Gold", 0.02)
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.22, depth=0.04, location=(loc[0], loc[1] - 0.05, loc[2] + h * 0.6), rotation=(math.radians(90), 0, 0))
    e = bpy.context.active_object; assign(e, "Gold")
    pyramid("FlagStar", (loc[0], loc[1] - 0.08, loc[2] + h * 0.6 - 0.2), 0.12, 0.4, "Gold", 0.0)
    return o

# ============================== Model ==============================
def m_cottage():
    exec(open(os.path.join(os.path.dirname(__file__), "build_cottage.py")).read().split("render_preview")[0].split("clear()")[1])
    pyramid("Finial", (0, 0, 7.0), 0.12, 0.6, "Gold", 0.0)

def m_lamp():
    box("LampBase", (0, 0, 0.2), (0.7, 0.7, 0.4), "StoneDark", 0.05)
    box("LampPed", (0, 0, 0.75), (0.5, 0.5, 0.7), "Stone", 0.05)
    box("LampCap", (0, 0, 1.15), (0.62, 0.62, 0.1), "Gold", 0.03)
    cyl("LampPost", (0, 0, 1.2), 0.08, 1.5, "Timber", 8, 0.01)
    cyl("LanternBase", (0, 0, 2.7), 0.24, 0.08, "Gold", 8, 0.01)
    cyl("Lantern", (0, 0, 2.78), 0.19, 0.48, "GlowWarm", 8, 0.02)
    for a in range(4):
        r = math.radians(a * 90 + 45)
        box("Cage", (math.cos(r) * 0.2, math.sin(r) * 0.2, 3.02), (0.04, 0.04, 0.5), "Gold", 0.0)
    cone("LanternTop", (0, 0, 3.26), 0.3, 0.32, "Gold", 8)

def m_banner():
    cyl("Pole", (0, 0, 0), 0.07, 3.6, "StoneDark", 8, 0.01)
    pyramid("PoleTip", (0, 0, 3.6), 0.1, 0.35, "Gold", 0.0)
    flag("Flag", (0, -0.1, 1.55), 0.9, 1.75)

def m_crystal_pedestal():
    box("PedBase", (0, 0, 0.18), (1.3, 1.3, 0.36), "StoneDark", 0.06)
    box("Ped", (0, 0, 0.85), (0.95, 0.95, 1.0), "Stone", 0.06)
    box("PedTrim", (0, 0, 1.38), (1.15, 1.15, 0.12), "Gold", 0.03)
    box("PedTop", (0, 0, 1.5), (1.05, 1.05, 0.14), "Stone", 0.04)
    box("PedEmblem", (0, -0.49, 0.85), (0.5, 0.04, 0.5), "Banner", 0.02)
    pyramid("PedEmblemGem", (0, -0.52, 0.72), 0.12, 0.3, "Gold", 0.0)
    crystal_cluster((0, 0, 1.57), 1.0, "GlowPurple")

def crystal_cluster(loc, s, mat_name):
    for (dx, dy, sc, tilt) in ((0, 0, 1.0, 0), (0.28, 0.12, 0.6, -22), (-0.25, -0.1, 0.55, 20), (0.05, 0.3, 0.45, 15)):
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.2 * s * sc, depth=0.9 * s * sc, location=(0, 0, 0))
        o = bpy.context.active_object
        bpy.ops.object.mode_set(mode="EDIT"); bm = bmesh.from_edit_mesh(o.data)
        top = [v for v in bm.verts if v.co.z > 0]; bot = [v for v in bm.verts if v.co.z < 0]
        bmesh.ops.pointmerge(bm, verts=[f for f in bm.verts if False] or top[:1], merge_co=top[0].co) if False else None
        for v in top: v.co.z += 0.0
        bmesh.update_edit_mesh(o.data); bpy.ops.object.mode_set(mode="OBJECT")
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.2 * s * sc, radius2=0, depth=0.35 * s * sc, location=(0, 0, 0.45 * s * sc + 0.175 * s * sc))
        tip = bpy.context.active_object
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.2 * s * sc, radius2=0, depth=0.2 * s * sc, location=(0, 0, -0.45 * s * sc - 0.1 * s * sc), rotation=(math.pi, 0, 0))
        tip2 = bpy.context.active_object
        select_only(o); tip.select_set(True); tip2.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join()
        o = bpy.context.active_object
        o.location = (loc[0] + dx * s, loc[1] + dy * s, loc[2] + 0.5 * s * sc)
        o.rotation_euler = (math.radians(tilt), math.radians(tilt * 0.5), random.uniform(0, 1))
        assign(o, mat_name); bpy.ops.object.shade_flat()

def m_book_pedestal():
    m_crystal_pedestal_base()
    # sách mở: hai trang cong + bìa tím
    for side in (-1, 1):
        bpy.ops.mesh.primitive_grid_add(x_subdivisions=8, y_subdivisions=2, size=1, location=(0, 0, 0))
        p = bpy.context.active_object
        for v in p.data.vertices:
            x = (v.co.x + 0.5) * 0.55
            v.co = Vector((side * x, v.co.y * 0.8, 0.12 * math.sin(x / 0.55 * math.pi * 0.5) + 0.05))
        s = p.modifiers.new("s", "SOLIDIFY"); s.thickness = 0.06; apply_all(p)
        assign(p, "Wall"); bpy.ops.object.shade_smooth()
        p.location = (0, 0, 1.6); p.rotation_euler = (math.radians(-12), 0, 0)
    box("BookCover", (0, 0.02, 1.6), (1.25, 0.9, 0.06), "RoofPurple", 0.02)
    box("BookSpine", (0, 0.02, 1.58), (0.12, 0.92, 0.1), "Gold", 0.01)

def m_crystal_pedestal_base():
    box("PedBase", (0, 0, 0.18), (1.3, 1.3, 0.36), "StoneDark", 0.06)
    box("Ped", (0, 0, 0.85), (0.95, 0.95, 1.0), "Stone", 0.06)
    box("PedTrim", (0, 0, 1.38), (1.15, 1.15, 0.12), "Gold", 0.03)
    box("PedTop", (0, 0, 1.5), (1.05, 1.05, 0.14), "Stone", 0.04)
    box("PedEmblem", (0, -0.49, 0.85), (0.5, 0.04, 0.5), "Banner", 0.02)

def m_balustrade():
    balustrade_run(-1.0, 1.0, 0, 0, 1.0)

def m_tree_round():
    cyl("Trunk", (0, 0, 0), 0.32, 2.4, "Trunk", 8, 0.04, r_top=0.2)
    for a in (0, 130, 250):
        r = math.radians(a)
        cyl("Branch", (math.cos(r) * 0.25, math.sin(r) * 0.25, 1.8), 0.1, 0.9, "Trunk", 6, 0.0, r_top=0.05, rot=(math.cos(r) * 0.6, math.sin(r) * 0.6, 0))
    puffy("Canopy", [((0, 0, 3.4), 1.5), ((1.0, 0.3, 3.0), 1.1), ((-0.9, -0.4, 3.1), 1.1), ((0.2, -0.9, 3.0), 1.0), ((-0.3, 0.8, 3.7), 1.0), ((0.4, 0.2, 4.3), 0.9)], "Leaf")

def m_tree_tall():
    cyl("Trunk", (0, 0, 0), 0.28, 3.0, "Trunk", 8, 0.04, r_top=0.16)
    puffy("Canopy", [((0, 0, 3.0), 1.2), ((0, 0, 4.1), 1.0), ((0, 0, 5.0), 0.75), ((0.5, 0.2, 3.4), 0.8), ((-0.5, -0.3, 3.6), 0.8)], "LeafLight")

def m_tree_magic():
    cyl("Trunk", (0, 0, 0), 0.3, 2.2, "Trunk", 8, 0.04, r_top=0.18)
    puffy("Canopy", [((0, 0, 3.2), 1.4), ((0.9, 0.2, 2.9), 1.0), ((-0.8, -0.3, 3.0), 1.0), ((0.1, 0.7, 3.8), 0.9)], "LeafMagic")
    crystal_cluster((0, 0, 4.4), 0.5, "GlowCyan")

def m_bush():
    puffy("Bush", [((0, 0, 0.5), 0.75), ((0.6, 0.2, 0.4), 0.55), ((-0.55, -0.2, 0.42), 0.55)], "Leaf", voxel=0.12, decimate=0.3)
    for i in range(18):
        a = random.uniform(0, 6.28); r = random.uniform(0.2, 0.85)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.1, location=(math.cos(a) * r, math.sin(a) * r * 0.7, 0.75 + random.uniform(-0.1, 0.25)))
        f = bpy.context.active_object; assign(f, random.choice(["GlowPurple", "Wall", "Gold"])); bpy.ops.object.shade_flat()

def m_observatory():
    cyl("ObsBase", (0, 0, 0), 3.8, 0.8, "StoneDark", 16, 0.06)
    cyl("ObsTower", (0, 0, 0.8), 3.1, 5.6, "Stone", 16, 0.05)
    for z in (2.2, 4.4):
        cyl("ObsBand", (0, 0, z), 3.18, 0.18, "StoneDark", 16, 0.02)
    for a in range(6):
        r = math.radians(a * 60)
        arch_window("ObsWin", (math.sin(r) * 3.12, -math.cos(r) * 3.12, 3.2), 0.9, 1.6, a * 60 + 0)
    cyl("ObsBalcony", (0, 0, 6.4), 3.8, 0.35, "Stone", 16, 0.05)
    for a in range(16):
        r = math.radians(a * 22.5)
        baluster("ObsBal", (math.cos(r) * 3.6, math.sin(r) * 3.6, 6.75), 0.7, 0.08)
    bpy.ops.mesh.primitive_torus_add(major_radius=3.6, minor_radius=0.1, major_segments=32, minor_segments=6, location=(0, 0, 7.5))
    assign(bpy.context.active_object, "Stone")
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, radius=2.7, location=(0, 0, 6.75))
    d = bpy.context.active_object
    bpy.ops.object.mode_set(mode="EDIT"); bm = bmesh.from_edit_mesh(d.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.01], context="VERTS")
    bmesh.update_edit_mesh(d.data); bpy.ops.object.mode_set(mode="OBJECT")
    assign(d, "RoofBlue"); bpy.ops.object.shade_flat()
    for a in range(8):
        r = math.radians(a * 45)
        bpy.ops.mesh.primitive_torus_add(major_radius=2.72, minor_radius=0.05, major_segments=24, minor_segments=4, location=(0, 0, 6.75), rotation=(math.radians(90), 0, r))
        assign(bpy.context.active_object, "Gold")
    cyl("DomeTop", (0, 0, 9.4), 0.35, 0.4, "Gold", 8, 0.02)
    # vòng thiên cầu
    for (rx, rz, rad) in ((70, 0, 2.0), (0, 60, 1.7), (20, -40, 1.45)):
        bpy.ops.mesh.primitive_torus_add(major_radius=rad, minor_radius=0.08, major_segments=36, minor_segments=6, location=(0, 0, 12.0), rotation=(math.radians(rx), 0, math.radians(rz)))
        assign(bpy.context.active_object, "Gold")
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.6, location=(0, 0, 12.0)); assign(bpy.context.active_object, "RoofBlue")
    cyl("ArmPost", (0, 0, 9.7), 0.08, 1.8, "Gold", 6, 0.0)
    flag("ObsFlag1", (2.0, -2.6, 3.0), 0.8, 1.6); flag("ObsFlag2", (-2.0, -2.6, 3.0), 0.8, 1.6)

def tower(name, loc, r, h, roof="RoofPurple", roof_h=None, windows=True):
    x, y, z = loc
    cyl(name + "Base", (x, y, z), r * 1.15, 0.6, "StoneDark", 12, 0.05)
    cyl(name, (x, y, z + 0.6), r, h, "Wall", 12, 0.04)
    cyl(name + "Trim", (x, y, z + 0.6 + h), r * 1.22, 0.3, "Gold", 12, 0.02)
    cone(name + "Roof", (x, y, z + 0.9 + h), r * 1.35, roof_h or r * 3.4, roof, 12, flare=0.18)
    cyl(name + "Tip", (x, y, z + 0.9 + h + (roof_h or r * 3.4)), 0.07, 0.9, "Gold", 6, 0.0)
    if windows:
        for k in range(3):
            a = math.radians(k * 120 + 20)
            arch_window(name + "Win", (x + math.sin(a) * r * 1.0, y - math.cos(a) * r * 1.0, z + 0.6 + h * 0.62), 0.55, 1.0, k * 120 + 20)

def m_castle():
    # tường thành phía trước + cổng phép lớn
    box("WallL", (-9, 0, 3.5), (12, 1.6, 7), "Wall", 0.08); box("WallR", (9, 0, 3.5), (12, 1.6, 7), "Wall", 0.08)
    for x in range(-14, 15, 2):
        if abs(x) < 3: continue
        box("Merlon", (x, 0, 7.4), (1.1, 1.8, 0.8), "Wall", 0.05)
    box("GateBlock", (0, 0.4, 5.5), (7, 2.4, 11), "Wall", 0.08)
    arch_shape("GateFrame", (0, -0.85, 0.0), 5.0, 8.0, 0.3, 0, "Gold")
    arch_shape("Portal", (0, -0.95, 0.15), 4.4, 7.6, 0.3, 0, "GlowPurple")
    pyramid("GateRoof", (0, 0.4, 11), 4.2, 4.2, "RoofPurple", 0.15)
    # sảnh chính mái dốc + cửa sổ
    box("Hall", (0, 9, 7), (18, 12, 14), "Wall", 0.1)
    pyramid("HallRoof", (0, 9, 14), 9.8, 7, "RoofBlue", 0.12)
    for x in (-6, -3, 3, 6):
        arch_window("HallWin", (x, 2.95, 8.5), 1.2, 2.6, 0)
    # tháp
    for (x, y, r, h) in ((-15, 0, 2.6, 12), (15, 0, 2.6, 12), (-10, 6, 2.4, 17), (10, 6, 2.4, 17), (-16, 14, 2.6, 15), (16, 14, 2.6, 15),
                         (-6, 16, 2.4, 22), (6, 16, 2.4, 22)):
        tower("Tower", (x, y, 0), r, h, random.choice(["RoofPurple", "RoofPurple", "RoofBlue"]))
    tower("Keep", (0, 15, 0), 4.0, 30, "RoofPurple", roof_h=12)
    crystal_cluster((0, 15, 44.5), 1.6, "GlowPurple")
    for (rx, rz, rad) in ((10, 0, 9.0), (-14, 30, 7.0)):
        bpy.ops.mesh.primitive_torus_add(major_radius=rad, minor_radius=0.18, major_segments=48, minor_segments=6, location=(0, 15, 38), rotation=(math.radians(rx), 0, math.radians(rz)))
        assign(bpy.context.active_object, "GlowPurple" if rad > 8 else "GlowCyan")
    for x in (-4.5, 4.5): flag("CastleFlag", (x, -1.0, 4.0), 1.2, 2.6)

def m_portal_fountain():
    cyl("Basin", (0, 0, 0), 3.0, 0.7, "Stone", 20, 0.06)
    cyl("BasinRim", (0, 0, 0.7), 3.15, 0.15, "StoneDark", 20, 0.03)
    cyl("Water", (0, 0, 0.62), 2.75, 0.1, "Water", 20, 0.0)
    box("PortalBase", (0, 0, 1.0), (2.2, 1.2, 0.8), "Stone", 0.06)
    for x in (-1.0, 1.0):
        box("PortalPillar", (x, 0, 2.6), (0.5, 0.6, 2.6), "Stone", 0.06)
        pyramid("PillarTop", (x, 0, 3.9), 0.36, 0.7, "RoofBlue", 0.0)
    arch_shape("PortalArch", (0, 0, 1.4), 2.4, 3.6, 0.5, 0, "Stone")
    arch_shape("PortalGlow", (0, -0.1, 1.5), 1.6, 3.1, 0.4, 0, "GlowCyan")
    pyramid("PortalCrown", (0, 0, 5.0), 0.5, 1.2, "RoofBlue", 0.1)
    crystal_cluster((0, 0, 6.1), 0.5, "GlowCyan")

def m_island():
    """Đảo vách đá: thân đá xếp lớp (vân ngang), đáy nhọn, mặt cỏ có mép rủ; đường kính 2 (scale trong Unity)."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=1.0, depth=1.0, location=(0, 0, -0.5))
    o = bpy.context.active_object; o.name = "IslandRock"
    bpy.ops.object.mode_set(mode="EDIT"); bm = bmesh.from_edit_mesh(o.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 0.01], cuts=7)
    for v in bm.verts:
        t = -v.co.z  # 0 ở mặt trên, 1 ở đáy
        ang = math.atan2(v.co.y, v.co.x)
        strata = 0.06 * math.floor(t * 8) % 0.12
        taper = (1 - t) ** 1.6 * 0.95 + 0.05
        n = noise.noise(Vector((math.cos(ang) * 2, math.sin(ang) * 2, t * 3))) * 0.12
        k = taper * (1 + n + strata * 0.5)
        v.co.x *= k; v.co.y *= k
        v.co.z = -t * 1.0
    bottom = [v for v in bm.verts if v.co.z < -0.99]
    for v in bottom: v.co.x *= 0.1; v.co.y *= 0.1; v.co.z -= 0.15
    bmesh.update_edit_mesh(o.data); bpy.ops.object.mode_set(mode="OBJECT")
    assign(o, "Rock"); bpy.ops.object.shade_flat()
    bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=1.16, depth=0.08, location=(0, 0, -0.02))
    g = bpy.context.active_object; g.name = "IslandGrass"
    bpy.ops.object.mode_set(mode="EDIT"); bm = bmesh.from_edit_mesh(g.data)
    for v in bm.verts:
        if v.co.z < 0: v.co.x *= 1.02; v.co.y *= 1.02; v.co.z -= 0.04 + 0.05 * (1 + math.sin(math.atan2(v.co.y, v.co.x) * 7))
    bmesh.update_edit_mesh(g.data); bpy.ops.object.mode_set(mode="OBJECT")
    assign(g, "Grass"); bpy.ops.object.shade_flat()

def m_windmill():
    m_cottage()
    for a in range(4):
        r = math.radians(a * 90 + 20)
        box("Blade", (math.cos(r) * 1.7, -2.6, 5.4 + math.sin(r) * 1.7), (0.5, 0.06, 3.2), "Timber", 0.02, rot=(0, -r + math.pi / 2, 0))
    cyl("Hub", (0, -2.5, 5.4), 0.25, 0.3, "Gold", 8, 0.02, rot=(math.radians(90), 0, 0))

MODELS = {
    "Cottage": (m_cottage, (0, 0, 2.8), 17, 5.5),
    "Observatory": (m_observatory, (0, 0, 6), 26, 9),
    "Castle": (m_castle, (0, 8, 14), 70, 22),
    "Lamp": (m_lamp, (0, 0, 1.7), 6, 2),
    "Banner": (m_banner, (0, 0, 2), 6.5, 2),
    "CrystalPedestal": (m_crystal_pedestal, (0, 0, 1.3), 6, 2.5),
    "BookPedestal": (m_book_pedestal, (0, 0, 1.2), 5.5, 2.8),
    "Balustrade": (m_balustrade, (0, 0, 0.6), 4.5, 1.6),
    "TreeRound": (m_tree_round, (0, 0, 3), 12, 3),
    "TreeTall": (m_tree_tall, (0, 0, 3.5), 12, 3),
    "TreeMagic": (m_tree_magic, (0, 0, 3), 12, 3),
    "Bush": (m_bush, (0, 0, 0.5), 4.5, 1.8),
    "PortalFountain": (m_portal_fountain, (0, 0, 3), 15, 5),
    "Island": (m_island, (0, 0, -0.4), 5, 1.2),
    "Windmill": (m_windmill, (0, 0, 3.5), 20, 6),
}

names = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(MODELS)
for n in names:
    fn, tgt, dist, hgt = MODELS[n]
    clear(); random.seed(hash(n) % 1000)
    fn()
    render_preview(os.path.join(OUT, n + ".png"), target=tgt, dist=dist, height=hgt, yaw=-30, size=(600, 500))
    export_fbx(os.path.join(OUT, n + ".fbx"))
    print("[KIT] built", n)
