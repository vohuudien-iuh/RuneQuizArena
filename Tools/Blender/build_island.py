"""Đảo nổi kiểu stylized (theo ảnh mẫu): mặt cỏ dày mép rủ giọt xuống, thân vách đá xanh xám nhiều mảng phẳng góc cạnh
(lưới chia nhỏ + đẩy theo nhiễu Voronoi + gộp mặt phẳng), thu dần thành mũi nhọn, dây leo thòng xuống, đá nhỏ trên mặt cỏ.
Vật liệu chia theo hướng mặt: mặt hướng lên = đá sáng, mặt bên = đá, phần dưới sâu = đá tối (Unity đổi theo tên M_…).
Chạy: blender -b -P Tools/Blender/build_island.py"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, noise
sys.path.insert(0, os.path.dirname(__file__))
import rmm_common as K

K.PALETTE.update({
    "IslandGrass": (0.30, 0.60, 0.16), "IslandGrassDark": (0.18, 0.42, 0.14),
    "RockLight": (0.40, 0.43, 0.54), "RockMid": (0.25, 0.28, 0.40), "RockDeep": (0.15, 0.17, 0.27),
    "Vine": (0.2, 0.42, 0.18),
})
OUT = os.path.join(os.path.dirname(__file__), "out")


def outline(R, n, seed, aspect=1.0):
    pts = []
    for i in range(n):
        a = i / n * math.tau
        k = 1.0 + 0.16 * noise.noise(Vector((math.cos(a) * 1.3 + seed, math.sin(a) * 1.3, seed * 0.7)))
        k += 0.06 * math.sin(a * 5 + seed)
        pts.append(Vector((math.cos(a) * R * k, math.sin(a) * R * k * aspect, 0)))
    return pts


def island(name, loc, R=5.0, depth=9.0, seed=1, aspect=0.85, rocks=False):
    rnd = random.Random(seed)
    n = 44
    top = outline(R, n, seed, aspect)
    bm = bmesh.new()
    # ---- mặt cỏ + mép rủ ----
    c = bm.verts.new((0, 0, 0.05))
    vt = [bm.verts.new((p.x, p.y, 0.0)) for p in top]
    for i in range(n): bm.faces.new((c, vt[i], vt[(i + 1) % n]))
    lip = []
    for i, p in enumerate(top):
        drop = 0.5 + (0.9 * rnd.random() if i % 3 == 0 else 0.25 * rnd.random())  # giọt cỏ rủ dài ngắn xen kẽ
        lip.append(bm.verts.new((p.x * 1.06, p.y * 1.06, -drop)))
    for i in range(n): bm.faces.new((vt[i], lip[i], lip[(i + 1) % n], vt[(i + 1) % n]))
    grass_faces = set(bm.faces)
    # ---- thân đá ----
    prev = [bm.verts.new((p.x * 0.98, p.y * 0.98, -0.3)) for p in top]
    for i in range(n): bm.faces.new((lip[i], prev[i], prev[(i + 1) % n], lip[(i + 1) % n]))
    rings = [(-0.12, 1.0), (-0.28, 0.96), (-0.45, 0.86), (-0.6, 0.7), (-0.75, 0.5), (-0.88, 0.3)]
    for zf, sf in rings:
        ring = []
        for i, p in enumerate(top):
            j = 1.0 + rnd.uniform(-0.07, 0.07)
            ring.append(bm.verts.new((p.x * sf * j + rnd.uniform(-0.25, 0.25), p.y * sf * j + rnd.uniform(-0.25, 0.25), zf * depth + rnd.uniform(-0.25, 0.25))))
        for i in range(n): bm.faces.new((prev[i], ring[i], ring[(i + 1) % n], prev[(i + 1) % n]))
        prev = ring
    tip = bm.verts.new((rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), -depth * 1.05))
    for i in range(n): bm.faces.new((prev[i], tip, prev[(i + 1) % n]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me)
    for f in me.polygons: f.material_index = 0
    grass_idx = {f.index for f in bm.faces if f in grass_faces}
    bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    ob.location = loc
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    # đánh dấu mặt cỏ bằng nhóm đỉnh để đẩy nhiễu chỉ phần đá
    vg = ob.vertex_groups.new(name="rock")
    rock_verts = set()
    for f in me.polygons:
        if f.index not in grass_idx: rock_verts.update(f.vertices)
    grass_verts = set()
    for f in me.polygons:
        if f.index in grass_idx: grass_verts.update(f.vertices)
    vg.add([v for v in rock_verts if v not in grass_verts], 1.0, "REPLACE")
    # ---- đá góc cạnh: chia nhỏ → đẩy theo Voronoi → gộp mặt gần phẳng ----
    sub = ob.modifiers.new("sub", "SUBSURF"); sub.levels = 2; sub.subdivision_type = "CATMULL_CLARK"
    tex = bpy.data.textures.new(name + "_vor", "VORONOI"); tex.noise_scale = 2.8; tex.distance_metric = "DISTANCE"
    disp = ob.modifiers.new("disp", "DISPLACE"); disp.texture = tex; disp.strength = 1.5; disp.mid_level = 0.5; disp.vertex_group = "rock"
    dec = ob.modifiers.new("dec", "DECIMATE"); dec.decimate_type = "DISSOLVE"; dec.angle_limit = math.radians(13)
    for m in list(ob.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
    # ---- vật liệu theo hướng mặt ----
    for mname in ("IslandGrass", "RockLight", "RockMid", "RockDeep"): ob.data.materials.append(K.mat(mname))
    me = ob.data
    for f in me.polygons:
        z = f.center.z
        if z > -0.05 and f.normal.z > 0.5: f.material_index = 0
        elif z > -1.1 and f.normal.z > -0.2 and z > -0.9: f.material_index = 0 if z > -0.45 else 1
        elif f.normal.z > 0.35: f.material_index = 1
        elif z < -depth * 0.55: f.material_index = 3
        else: f.material_index = 2
    bpy.ops.object.shade_flat()
    # ---- dây leo thòng xuống từ mép ----
    for k in range(7):
        a = rnd.uniform(0, math.tau)
        p = Vector((math.cos(a) * R * 0.98, math.sin(a) * R * 0.98 * aspect, -0.4))
        L = rnd.uniform(1.5, 3.5)
        pts = [Vector(loc) + p + Vector((math.cos(a) * 0.15 * math.sin(t * 3), math.sin(a) * 0.15 * math.sin(t * 3), -L * t)) for t in [i / 8 for i in range(9)]]
        cu = bpy.data.curves.new("vine", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.05; cu.bevel_resolution = 1
        sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
        for i, q in enumerate(pts): sp.points[i].co = (q.x, q.y, q.z, 1)
        vo = bpy.data.objects.new("Vine", cu); bpy.context.collection.objects.link(vo)
        bpy.context.view_layer.objects.active = vo; bpy.ops.object.select_all(action="DESELECT"); vo.select_set(True)
        bpy.ops.object.convert(target="MESH"); K.assign(bpy.context.active_object, "Vine")
        for j in range(3):  # lá nhỏ dọc dây
            q = pts[rnd.randint(2, 8)]
            bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.16, location=q)
            K.assign(bpy.context.active_object, "IslandGrassDark")
    # ---- đá nhỏ trên mặt cỏ: chỉ cho ảnh xem trước (rocks=True); model xuất vào game KHÔNG có, tránh nằm chắn lối đi ----
    for k in range(3 if rocks else 0):
        a = rnd.uniform(0, math.tau); r = rnd.uniform(0.3, 0.8) * R
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rnd.uniform(0.3, 0.6),
                                              location=(loc[0] + math.cos(a) * r, loc[1] + math.sin(a) * r * aspect, loc[2] + 0.1))
        s = bpy.context.active_object; s.scale = (1.2, 1.0, 0.7); K.assign(s, "RockLight")
    return ob


if __name__ == "__main__":
    import build_bridge as B
    B.build()
    island("IslandA", (-4.2, 0, 0), R=5.0, depth=9.0, seed=3)
    island("IslandB", (B.SPAN + 4.6, 0.8, 0), R=5.8, depth=10.5, seed=11)
    island("IslandSmall", (B.SPAN * 0.5 + 2, 12, 5), R=2.6, depth=5.5, seed=21)
    K.render_preview(os.path.join(OUT, "IslandBridge.png"), target=(B.SPAN * 0.5, 2, -2.5), dist=27, height=9, yaw=22, size=(1200, 720))
    print("ISLAND_OK")
