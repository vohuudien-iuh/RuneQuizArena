"""3 nhân vật chibi (theo ảnh mẫu): Tiên Rừng (tóc xanh lá, gậy gỗ quả cầu lá), Quỷ Lửa (sừng đỏ, áo choàng, cầu lửa),
Thiên Thần (tóc vàng, vòng sáng, gậy mặt trời pha lê).

Dựng hoàn toàn bằng code: đầu to (~2.5 đầu), tóc từng lọn (đường cong thuôn), mắt anime nhiều lớp dán lên mặt (shrinkwrap),
áo/váy/áo choàng có nếp gấp, giày, tay, gậy. Khung xương đặt tên giống model Quaternius (Hips, Torso, Head, UpperArm.R, Fist.R,
Weapon.R…), mỗi phần gắn cứng vào 1 xương (kiểu đồ chơi khớp) nên cử động không méo.

Phần dành cho hiệu ứng là object riêng tên FX_… (phát sáng): FX_Orb, FX_Swirl, FX_Fireball, FX_CapeFlame, FX_Halo, FX_Crystal…
Gậy là object riêng <Tên>_Staff (gắn xương Weapon.R). Phần còn lại gộp thành 1 lưới <Tên>_Body nhiều vật liệu.

Chạy:  blender -b -P Tools/Blender/build_characters.py -- [forest|demon|angel|all]
Ra:    Tools/Blender/out/chars/<Tên>.fbx, <Tên>.blend (mở sửa tiếp), <Tên>_sheet.png (trước / 3/4 / bên / sau)
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, Euler

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "chars")
COL = None          # collection của nhân vật đang dựng
BONE = "Hips"       # xương gắn cho phần đang tạo
PFX = "Char"        # tiền tố vật liệu
MATS = {}
CHAINS = {}       # nhóm động (tóc/áo choàng) → thông tin chuỗi xương

# ============================================================ tiện ích chung

def reset(name):
    global COL, MATS
    bpy.ops.wm.read_factory_settings(use_empty=True)
    COL = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(COL)
    MATS = {}
CHAINS = {}       # nhóm động (tóc/áo choàng) → thông tin chuỗi xương


def mat(key, color, emit=0.0, metal=0.0, rough=0.55, alpha=1.0):
    name = f"M_{PFX}_{key}"
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*color, 1)
        b.inputs["Emission Strength"].default_value = emit
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
        try: m.surface_render_method = "BLENDED"
        except Exception: m.blend_method = "BLEND"
    m.diffuse_color = (*color, alpha)
    m.use_backface_culling = False
    return m


def M(key):
    return MATS[key]


def rot_to(d, up=Vector((0, 0, 1))):
    """Ma trận xoay đưa trục `up` về hướng d."""
    return up.rotation_difference(Vector(d).normalized()).to_matrix().to_4x4()


def eul(deg):
    return Euler([math.radians(a) for a in deg], "XYZ").to_matrix().to_4x4()


def TRS(loc=(0, 0, 0), rot=None, scale=(1, 1, 1)):
    R = rot if isinstance(rot, Matrix) else eul(rot or (0, 0, 0))
    return Matrix.Translation(Vector(loc)) @ R @ Matrix.Diagonal((*scale, 1))


def tag(ob, bone=None):
    ob["bone"] = bone or BONE
    return ob


def mk(name, bm, m, smooth=True, bone=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); COL.objects.link(ob)
    if m: me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    return tag(ob, bone)


def bake(ob, name=None, m=None, smooth=None, bone=None):
    """Áp mọi modifier / chuyển đường cong thành lưới; trả object lưới mới (ma trận đơn vị)."""
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    me.transform(ob.matrix_world)
    name = name or ob.name
    b = ob.get("bone", bone or BONE)
    old_mats = list(ob.data.materials) if ob.type == "MESH" else []
    bpy.data.objects.remove(ob, do_unlink=True)
    me.name = name
    nob = bpy.data.objects.new(name, me); COL.objects.link(nob)
    if m is not None:
        me.materials.clear(); me.materials.append(m)
    elif old_mats and len(me.materials) == 0:
        for om in old_mats: me.materials.append(om)
    if smooth is not None:
        for p in me.polygons: p.use_smooth = smooth
    return tag(nob, bone or b)


def fix_normals(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data); bm.free()
    return ob


def subdiv(ob, levels=1):
    s = ob.modifiers.new("sub", "SUBSURF"); s.levels = levels; s.render_levels = levels
    return bake(ob)


def solidify(ob, t, offset=0.0):
    s = ob.modifiers.new("sol", "SOLIDIFY"); s.thickness = t; s.offset = offset; s.use_even_offset = True
    return fix_normals(bake(ob))


# ---------------------------------------------------------------- khối cơ bản

def sphere(name, loc, scale, m, rot=None, seg=None, rings=None, smooth=True, bone=None):
    big = max(scale) > 0.07
    seg = seg or (24 if big else 14); rings = rings or (14 if big else 9)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    bmesh.ops.transform(bm, matrix=TRS(loc, rot, scale), verts=bm.verts)
    return mk(name, bm, m, smooth, bone)


def ico(name, loc, scale, m, rot=None, sub=2, smooth=True, bone=None):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    bmesh.ops.transform(bm, matrix=TRS(loc, rot, scale), verts=bm.verts)
    return mk(name, bm, m, smooth, bone)


def cone(name, a, b, r1, r2, m, seg=16, scale_xy=(1, 1), smooth=True, bone=None, spin=0.0):
    """Nón cụt từ điểm a (bán kính r1) tới b (r2)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=d.length)
    Mx = Matrix.Translation((a + b) / 2) @ rot_to(d) @ Matrix.Rotation(math.radians(spin), 4, "Z") @ Matrix.Diagonal((scale_xy[0], scale_xy[1], 1, 1))
    bmesh.ops.transform(bm, matrix=Mx, verts=bm.verts)
    return mk(name, bm, m, smooth, bone)


def taper(t, r0, r1=0.0, power=1.0):
    return r0 + (r1 - r0) * (t ** power)


def tube(name, pts, radii, m, closed=False, res=6, bev=3, caps=True, bone=None, smooth=True):
    """Ống cong Bezier đi qua pts. radii: số, [r0, r1] (thuôn), list cùng độ dài, hoặc hàm f(t)."""
    pts = [Vector(p) for p in pts]
    n = len(pts)
    if callable(radii): rr = [radii(i / max(1, n - 1)) for i in range(n)]
    elif isinstance(radii, (int, float)): rr = [radii] * n
    elif len(radii) == 2 and n != 2: rr = [taper(i / (n - 1), radii[0], radii[1]) for i in range(n)]
    else: rr = list(radii)
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.resolution_u = res
    cu.bevel_depth = 1.0; cu.bevel_resolution = bev; cu.use_fill_caps = caps
    sp = cu.splines.new("BEZIER"); sp.bezier_points.add(n - 1)
    for bp, p, r in zip(sp.bezier_points, pts, rr):
        bp.co = p; bp.handle_left_type = "AUTO"; bp.handle_right_type = "AUTO"; bp.radius = max(r, 0.0)
    sp.use_cyclic_u = closed
    ob = bpy.data.objects.new(name, cu); COL.objects.link(ob)
    tag(ob, bone)
    return bake(ob, name, m, smooth=smooth, bone=bone)


def ring(name, center, R, r, m, rot=None, seg=24, bone=None, scale=(1, 1, 1)):
    """Vòng xuyến (torus) nằm trong mặt XY trước khi xoay."""
    pts = [Vector((math.cos(i / seg * math.tau) * R * scale[0], math.sin(i / seg * math.tau) * R * scale[1], 0)) for i in range(seg)]
    R4 = rot if isinstance(rot, Matrix) else eul(rot or (0, 0, 0))
    pts = [Vector(center) + (R4 @ p.to_4d()).to_3d() for p in pts]
    return tube(name, pts, r, m, closed=True, res=1, bev=1, caps=False, bone=bone)


def lathe(name, profile, m, seg=32, center=(0, 0), ry=1.0, bone=None, smooth=True):
    """Khối tròn xoay: profile = [(bán kính, z), …] từ trên xuống."""
    bm = bmesh.new()
    rows = []
    for r, z in profile:
        row = []
        for j in range(seg):
            a = j / seg * math.tau
            row.append(bm.verts.new((center[0] + r * math.sin(a), center[1] - r * math.cos(a) * ry, z)))
        rows.append(row)
    for i in range(len(rows) - 1):
        for j in range(seg):
            bm.faces.new((rows[i][j], rows[i][(j + 1) % seg], rows[i + 1][(j + 1) % seg], rows[i + 1][j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mk(name, bm, m, smooth, bone)


def cloth(name, z0, z1, r0, r1, m, arc=(0, 360), seg=40, rows=8, folds=9, amp=0.06, ry=0.85, center=(0, 0),
          jag=0.0, jag_every=0, seed=1, power=1.0, thick=0.012, ruffle=0.0, bone=None, lift_front=0.0, band=False, dyn=None):
    """Váy / áo choàng / vạt áo: mặt tròn xoay có nếp gấp (sin) mạnh dần về gấu.
    arc: góc phủ (0 = phía trước -Y, 90 = bên trái nhân vật +X). jag: gấu rách/nhọn. ruffle: diềm nhún tần số cao ở gấu."""
    rnd = random.Random(seed)
    full = abs(arc[1] - arc[0]) >= 359.9
    cols = seg if full else seg + 1
    drops = []
    for j in range(cols):
        d = 0.0
        if jag > 0:
            if jag_every and j % jag_every == 0: d = jag * (0.6 + 0.4 * rnd.random())
            elif not jag_every: d = jag * rnd.random() ** 2
        drops.append(d)
    bm = bmesh.new(); grid = []
    for i in range(rows):
        t = i / (rows - 1)
        row = []
        for j in range(cols):
            u = j / seg
            az = math.radians(arc[0] + (arc[1] - arc[0]) * u)
            r = r0 + (r1 - r0) * t ** power
            f = 1 + amp * math.sin(folds * az + seed) * t + ruffle * math.sin(folds * 2 * az) * t ** 4
            z = z0 + (z1 - z0 - drops[j]) * t if not band else z0 - drops[j] + (z1 - z0) * t
            z += lift_front * max(0.0, math.cos(az)) ** 2 * t   # vạt trước ngắn hơn
            row.append(bm.verts.new((center[0] + r * f * math.sin(az), center[1] - r * f * math.cos(az) * ry, z)))
        grid.append(row)
    for i in range(rows - 1):
        for j in range(cols - (0 if full else 1)):
            j2 = (j + 1) % cols
            bm.faces.new((grid[i][j], grid[i][j2], grid[i + 1][j2], grid[i + 1][j]))
    ob = mk(name, bm, m, True, bone)
    ob = subdiv(ob, 1)
    ob = solidify(ob, thick)
    if dyn: ob["dyn"] = dyn
    return ob


def star_poly(n, r_out, r_in, rot=0.0):
    return [(math.cos(rot + i * math.pi / n) * (r_out if i % 2 == 0 else r_in),
             math.sin(rot + i * math.pi / n) * (r_out if i % 2 == 0 else r_in)) for i in range(2 * n)]


def plate(name, poly2d, m, M4, depth=0.02, bone=None, smooth=False):
    """Tấm phẳng có độ dày từ đa giác 2D (trong mặt XY), rồi biến đổi bởi M4."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y, 0)) for x, y in poly2d]
    c = bm.verts.new((sum(p[0] for p in poly2d) / len(poly2d), sum(p[1] for p in poly2d) / len(poly2d), 0))
    for i in range(len(vs)): bm.faces.new((c, vs[i], vs[(i + 1) % len(vs)]))
    ext = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    bmesh.ops.translate(bm, vec=(0, 0, depth), verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.translate(bm, vec=(0, 0, -depth / 2), verts=bm.verts)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=M4, verts=bm.verts)
    return mk(name, bm, m, smooth, bone)


def spiky_star(name, center, normal, r_out, r_in, n, m, depth=0.03, spin=0.0, bone=None):
    """Ngôi sao nổi (2 mặt chóp) — dùng cho sao trên vòng sáng, gậy."""
    bm = bmesh.new()
    poly = star_poly(n, r_out, r_in, spin)
    ring_v = [bm.verts.new((x, y, 0)) for x, y in poly]
    top = bm.verts.new((0, 0, depth)); bot = bm.verts.new((0, 0, -depth))
    k = len(ring_v)
    for i in range(k):
        bm.faces.new((top, ring_v[i], ring_v[(i + 1) % k]))
        bm.faces.new((bot, ring_v[(i + 1) % k], ring_v[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(center)) @ rot_to(normal), verts=bm.verts)
    return mk(name, bm, m, False, bone)


# ============================================================ đầu & mặt

H = Vector((0, 0, 1.37))   # tâm đầu
HR = 0.40                  # bán kính đầu
HS = (1.0, 0.94, 0.93)     # tỉ lệ đầu (rộng, sâu, cao)


def hp(az, el, k=1.0, c=None):
    """Điểm trên mặt cầu đầu: az (0 = trước mặt, +90 = bên trái nhân vật), el (độ cao), k = hệ số bán kính."""
    c = c or H
    a, e = math.radians(az), math.radians(el)
    return Vector((c.x + HR * HS[0] * k * math.cos(e) * math.sin(a),
                   c.y - HR * HS[1] * k * math.cos(e) * math.cos(a),
                   c.z + HR * HS[2] * k * math.sin(e)))


def face_y(x, z):
    nx, nz = (x - H.x) / (HR * HS[0]), (z - H.z) / (HR * HS[2])
    return H.y - HR * HS[1] * math.sqrt(max(0.0, 1 - nx * nx - nz * nz))


def build_head(skin):
    global BONE
    BONE = "Head"
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=24, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        # má phúng phính phía dưới-trước, cằm hơi nhọn nhẹ
        if z < 0:
            v.co.x *= 1.0 + 0.06 * (-z) * (1 - abs(z))
            v.co.y *= 1.0 - 0.05 * (-z)
            if y < 0: v.co.y -= 0.04 * (-z) * (-y)
        v.co = Vector((v.co.x * HR * HS[0], v.co.y * HR * HS[1], v.co.z * HR * HS[2])) + H
    head = mk("Head", bm, skin)
    return head


def decal(name, poly, cx, cz, m, target, layer, scale=1.0):
    """Hình 2D (u ngang, v dọc) dán lên mặt: tạo các vòng đồng tâm rồi shrinkwrap vào đầu với độ nổi theo lớp."""
    poly = [(cx + u * scale, cz + v * scale) for u, v in poly]
    n = len(poly)
    gx = sum(p[0] for p in poly) / n; gz = sum(p[1] for p in poly) / n
    y = face_y(gx, gz) - 0.03
    bm = bmesh.new()
    ks = [0.0, 0.45, 0.8, 1.0]
    rings = []
    for k in ks[1:]:
        rings.append([bm.verts.new((gx + (x - gx) * k, y, gz + (z - gz) * k)) for x, z in poly])
    c = bm.verts.new((gx, y, gz))
    for i in range(n): bm.faces.new((c, rings[0][(i + 1) % n], rings[0][i]))
    for r in range(len(rings) - 1):
        for i in range(n):
            bm.faces.new((rings[r][i], rings[r][(i + 1) % n], rings[r + 1][(i + 1) % n], rings[r + 1][i]))
    ob = mk(name, bm, m, True, "Head")
    sw = ob.modifiers.new("sw", "SHRINKWRAP"); sw.target = target
    sw.wrap_method = "NEAREST_SURFACEPOINT"; sw.wrap_mode = "OUTSIDE_SURFACE"; sw.offset = 0.0012 + 0.0011 * layer
    ob = bake(ob)
    for p in ob.data.polygons: p.use_smooth = True
    return ob


def ellipse(a, b, n=28, a0=0, a1=360, dz=0.0):
    return [(math.cos(math.radians(a0 + (a1 - a0) * i / n)) * a, dz + math.sin(math.radians(a0 + (a1 - a0) * i / n)) * b)
            for i in range(n if (a1 - a0) >= 360 else n + 1)]


def arc_band(a, b, th, a0, a1, n=20, dz=0.0, taper_ends=True):
    """Dải cong (lông mi, mắt nhắm ^, miệng)."""
    outer, inner = [], []
    for i in range(n + 1):
        t = i / n
        ang = math.radians(a0 + (a1 - a0) * t)
        w = th * (math.sin(t * math.pi) ** 0.5 if taper_ends else 1.0) + th * 0.12
        outer.append((math.cos(ang) * a, dz + math.sin(ang) * b))
        inner.append((math.cos(ang) * (a - w), dz + math.sin(ang) * (b - w)))
    return outer + inner[::-1]


EYE_KEYS = ("Blink_L", "Blink_R", "Happy_L", "Happy_R")
FACE_KEYS = EYE_KEYS + ("Mouth_Close",)


def add_face_keys(ob, fn):
    """Tạo đủ blendshape mặt cho object; fn(tên_key, x, y, z) trả (x, y, z) mới hoặc None (giữ nguyên)."""
    ob.shape_key_add(name="Basis", from_mix=False)
    for kn in FACE_KEYS:
        kb = ob.shape_key_add(name=kn, from_mix=False)
        for i, v in enumerate(ob.data.vertices):
            r = fn(kn, *v.co)
            if r is not None: kb.data[i].co = r
    return ob


def onto_face(x, y, z, z_new):
    """Dời đỉnh decal theo chiều dọc mà vẫn bám mặt (giữ độ nổi cũ)."""
    return Vector((x, face_y(x, z_new) - (face_y(x, z) - y), z_new))


def eye_key_fn(side, xc, zc, s, kind, lash_mean=0.0):
    W = 0.062 * s
    def fn(kn, x, y, z):
        if kn == "Mouth_Close" or kn.endswith("_L") != (side > 0): return None
        dx = max(-1.0, min(1.0, (x - xc) / W))
        if kn.startswith("Happy"): line = zc - 0.032 * s + 0.05 * s * math.sqrt(max(0.0, 1 - dx * dx))   # cung ^ (nhắm cười)
        else: line = zc - 0.03 * s - 0.014 * s * (1 - dx * dx)                                             # mi khép (cong ∪)
        if kind == "lash": z2 = line + (z - zc) * 0.33 - lash_mean
        elif kind == "low": z2 = line
        else: z2 = line + (z - zc) * 0.05
        return onto_face(x, y, z, z2)
    return fn


def eye_open(side, x, z, head, iris, iris_light, lash, s=1.0, look=0.0):
    """Mắt anime mở: tròng trắng, mống mắt 2 tông, con ngươi, 2 đốm sáng, mi trên dày có đuôi, mi dưới.
    Mỗi lớp có blendshape Blink_L/R (chớp) và Happy_L/R (nhắm cười ^) — mọi lớp cùng xẹp về đường mi."""
    nm = "Eye" + ("L" if side > 0 else "R")
    parts = [
        (nm + "_White", ellipse(0.058, 0.074), 0, 0, M("White"), 0, "fill"),
        (nm + "_Iris", ellipse(0.047, 0.067, dz=-0.004), look, 0, iris, 1, "fill"),
        (nm + "_IrisLow", ellipse(0.036, 0.028, dz=-0.034), look, 0, iris_light, 2, "fill"),
        (nm + "_IrisRing", arc_band(0.047, 0.067, 0.008, 0, 360, n=32, dz=-0.004, taper_ends=False), look, 0, M("Pupil"), 2, "fill"),
        (nm + "_Pupil", ellipse(0.021, 0.032, dz=0.004), look, 0, M("Pupil"), 3, "fill"),
        (nm + "_Hi1", ellipse(0.018, 0.021), look - 0.017 * side, 0.026, M("White"), 4, "fill"),
        (nm + "_Hi2", ellipse(0.008, 0.009), look + 0.016 * side, -0.03, M("White"), 4, "fill"),
        (nm + "_Hi3", ellipse(0.005, 0.005), look + 0.004 * side, 0.044, M("White"), 4, "fill"),
        (nm + "_Lash", arc_band(0.066, 0.082, 0.021, 200 if side < 0 else -20, -20 if side < 0 else 200, n=28), 0, -0.004, lash, 5, "lash"),
        (nm + "_LashWing", [(0.058 * side, 0.03), (0.088 * side, 0.05), (0.072 * side, 0.01)], 0, 0, lash, 5, "lash"),
        (nm + "_LashLow", arc_band(0.05, 0.07, 0.007, 238, 302, n=12), 0, 0, lash, 5, "low"),
    ]
    for name, poly, du, dv, m, layer, kind in parts:
        ob = decal(name, poly, x + du * s, z + dv * s, m, head, layer, s)
        mean = 0.0
        if kind == "lash":
            vs = ob.data.vertices
            mean = sum((v.co.z - z) for v in vs) / len(vs) * 0.33
        add_face_keys(ob, eye_key_fn(side, x, z, s, kind, mean))


def eye_closed(side, x, z, head, lash, s=1.0):
    """Mắt nhắm cười (^) cố định (không dùng nữa — giờ là blendshape Happy_L/R của mắt mở)."""
    nm = "Eye" + ("L" if side > 0 else "R")
    decal(nm + "_Closed", arc_band(0.056, 0.045, 0.017, 8, 172, n=24, dz=-0.02), x, z, lash, head, 5, s)


def mouth_open(z, head, s=1.0):
    """Miệng cười há + lưỡi + răng; blendshape Mouth_Close khép thành nét cười."""
    pts = [(-0.042, 0.004), (-0.02, 0.0), (0.0, -0.002), (0.02, 0.0), (0.042, 0.004)]
    pts += [(math.cos(math.radians(a)) * 0.042, -0.002 + math.sin(math.radians(a)) * 0.048) for a in range(-10, -171, -16)]
    def fn_for(kind):
        def fn(kn, x, y, zz):
            if kn != "Mouth_Close": return None
            dx = max(-1.0, min(1.0, x / (0.045 * s)))
            line = z - 0.004 - 0.014 * s * (1 - dx * dx)
            z2 = line + (zz - (z - 0.02 * s)) * (0.12 if kind == "mouth" else 0.0)
            return onto_face(x, y, zz, z2)
        return fn
    add_face_keys(decal("Mouth", pts, 0, z, M("Mouth"), head, 1, s), fn_for("mouth"))
    add_face_keys(decal("Tongue", ellipse(0.026, 0.017, dz=-0.03), 0, z, M("Tongue"), head, 2, s), fn_for("in"))
    add_face_keys(decal("Teeth", [(-0.03, 0.0), (0.03, 0.0), (0.026, -0.008), (-0.026, -0.008)], 0, z, M("White"), head, 2, s), fn_for("in"))


def brows(head, m, z=None, x=0.15, angry=False):
    z = H.z + 0.045 if z is None else z
    for side in (-1, 1):
        a0, a1 = (205, 335) if not angry else (215, 330)
        poly = arc_band(0.055, 0.016, 0.011, a1 if side > 0 else a0, a0 if side > 0 else a1, n=12)
        if angry: poly = [(u, v - 0.02 * (u * side) / 0.055) for u, v in poly]   # nhíu vào trong
        decal(f"Brow{side}", poly, x * side, z, m, head, 6)


def nose(head, m):
    decal("Nose", ellipse(0.007, 0.005), 0, H.z - 0.14, m, head, 0)
    decal("NoseHi", ellipse(0.003, 0.003), 0.004, H.z - 0.135, M("White"), head, 1)


def mouth_small(z, head):
    decal("Mouth", arc_band(0.022, 0.01, 0.006, 200, 340, n=10, dz=0.006, taper_ends=True), 0, z, M("Lash"), head, 1)


def blush(head, z=None, x=0.2):
    z = H.z - 0.135 if z is None else z
    for side in (-1, 1):
        decal("Blush" + ("L" if side > 0 else "R"), ellipse(0.042, 0.02), x * side, z, M("Blush"), head, 0)
        for k in range(3):   # 3 vạch hồng chéo kiểu anime
            u = (k - 1) * 0.018
            decal(f"BlushLine{side}{k}", [(u - 0.004, 0.012), (u + 0.002, 0.012), (u - 0.008, -0.012), (u - 0.014, -0.012)],
                  x * side, z, M("BlushLine"), head, 1)


def elf_ears(skin, inner):
    for side in (-1, 1):
        base = hp(92 * side, -6, 0.9)
        tip = base + Vector((0.20 * side, 0.08, 0.13))
        e = cone("Ear" + ("L" if side > 0 else "R"), base, tip, 0.055, 0.0, skin, seg=16, scale_xy=(1.0, 0.42), bone="Head")
        e2 = cone("EarIn" + ("L" if side > 0 else "R"), base + Vector((0.01 * side, -0.012, 0)), base + (tip - base) * 0.8 + Vector((0, -0.012, 0)),
                  0.033, 0.0, inner, seg=12, scale_xy=(1.0, 0.3), bone="Head")


def human_ears(skin):
    for side in (-1, 1):
        sphere("Ear" + ("L" if side > 0 else "R"), hp(93 * side, -8, 0.97), (0.035, 0.022, 0.05), skin, bone="Head")


# ---------------------------------------------------------------- tóc

def hair_cap(m, front_cut=0.35, bottom=-0.5, k=1.07, spread=1.0):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=48, v_segments=28, radius=1.0)
    kill = [v for v in bm.verts if (v.co.y < -0.25 and v.co.z < front_cut) or v.co.z < bottom
            or (abs(v.co.x) > 0.8 and v.co.z < 0.05 and v.co.y < 0.2)]
    bmesh.ops.delete(bm, geom=kill, context="VERTS")
    for v in bm.verts:
        v.co = Vector((v.co.x * HR * HS[0] * k * spread, v.co.y * HR * HS[1] * k + 0.01, v.co.z * HR * HS[2] * k + 0.015)) + H
    ob = mk("HairCap", bm, m, True, "Head")
    return solidify(ob, 0.02)


def catmull(pts, per=6):
    pts = [Vector(p) for p in pts]
    P = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out


def lock(name, pts, r0, m, power=1.3, res=6, bone="Head", width=1.55, flat=0.38, ridge=0.6, prof=12):
    """Lọn tóc kiểu anime: dải DẸT (rộng theo mặt đầu, mỏng theo pháp tuyến), sống lưng nổi ở giữa, thuôn nhọn ở đuôi.
    Pháp tuyến lấy từ tâm đầu (trên đầu) hoặc từ trục thân (phần tóc rủ xuống) để lọn luôn ôm sát."""
    path = catmull(pts, res)
    n = len(path)
    bm = bmesh.new(); rings = []
    prevN = None
    for i, p in enumerate(path):
        t = i / (n - 1)
        T = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        c = Vector((0, 0.0, min(p.z, H.z)))
        Nv = p - c; Nv -= T * Nv.dot(T)
        if Nv.length < 1e-5: Nv = prevN or Vector((0, -1, 0))
        Nv.normalize()
        if prevN is not None: Nv = (prevN * 0.5 + Nv * 0.5).normalized()
        prevN = Nv
        S = T.cross(Nv).normalized()
        r = r0 * min(1.0, 0.5 + t * 3.5) * (1 - t ** power) + 0.0008
        w, th = r * width, r * flat
        ring = []
        for j in range(prof):
            ang = j / prof * math.tau
            u, v = math.cos(ang), math.sin(ang)
            bump = ridge * th * (1 - u * u) if v > 0 else 0.0
            ring.append(bm.verts.new(p + S * (u * w) + Nv * (v * th + bump)))
        rings.append(ring)
    for i in range(n - 1):
        for j in range(prof):
            bm.faces.new((rings[i][j], rings[i][(j + 1) % prof], rings[i + 1][(j + 1) % prof], rings[i + 1][j]))
    c0 = bm.verts.new(path[0]); c1 = bm.verts.new(path[-1])
    for j in range(prof):
        bm.faces.new((c0, rings[0][(j + 1) % prof], rings[0][j]))
        bm.faces.new((c1, rings[-1][j], rings[-1][(j + 1) % prof]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mk(name, bm, m, True, bone)


def bangs(m, m2, az_list, r0=0.055, tip_el=-2, seed=1, curl=0.0, k_out=1.12):
    rnd = random.Random(seed)
    for i, az in enumerate(az_list):
        j = rnd.uniform(-4, 4)
        tel = tip_el + rnd.uniform(-6, 6) - abs(az) * 0.15
        p0 = hp(az * 0.5, 62, 1.0)
        p1 = hp(az * 0.85 + j, 38, k_out)
        p2 = hp(az + j, 14, k_out - 0.02)
        p3 = hp(az * 1.05 + j + curl, tel, 1.04)
        lock(f"Bang{i}", [p0, p1, p2, p3], r0 * rnd.uniform(0.85, 1.15), m if i % 3 else m2)


def back_hair(m, m2, az0, az1, n, length_z, r0=0.075, spread=0.42, wave=0.03, seed=2, curl=False, bone="Head", flare=1.0):
    rnd = random.Random(seed)
    for i in range(n):
        az = az0 + (az1 - az0) * (i + 0.5) / n + rnd.uniform(-4, 4)
        a = math.radians(az)
        dirv = Vector((math.sin(a), -math.cos(a), 0))
        p0 = hp(az, 68, 0.98)
        kj = rnd.uniform(0.0, 0.035) + (0.0 if spread > 0.38 else -0.03)   # mỗi lọn cách mặt đầu một chút khác nhau: hết chồng khít (chớp vằn)
        p1 = hp(az, 22, 1.12 + kj)
        p2 = hp(az, -30, 1.14 + kj)
        zend = length_z + rnd.uniform(-0.06, 0.06)
        pts = [p0, p1, p2]
        steps = 4
        for s in range(1, steps + 1):
            t = s / steps
            z = p2.z + (zend - p2.z) * t
            d = (spread + kj * 0.4) * (1 + 0.25 * t * flare) + wave * math.sin(t * 5 + i)
            q = Vector((0, 0, z)) + dirv * d
            q += Vector((math.cos(a), math.sin(a), 0)) * wave * math.sin(t * 7 + i * 1.7)
            pts.append(q)
        if curl:   # đuôi tóc xoăn: vòng xoắn nhỏ
            end = pts[-1]
            side = Vector((math.cos(a), math.sin(a), 0)) * (1 if i % 2 else -1)
            pts[-1] = end + Vector((0, 0, 0.04))
            pts += [end + side * 0.05 + dirv * 0.02, end + side * 0.03 + dirv * 0.05 + Vector((0, 0, 0.04)), end + dirv * 0.02 + Vector((0, 0, 0.03))]
        lock(f"Back{i}_{seed}", pts, r0 * rnd.uniform(0.85, 1.2), m if i % 3 else m2, power=1.6, bone=bone)["dyn"] = "back"


def side_locks(m, m2, z_end, r0=0.06, out=0.3, front=0.12, seed=3, curl=False, count=2):
    rnd = random.Random(seed)
    for side in (-1, 1):
        for k in range(count):
            az = (62 + k * 16) * side
            p0 = hp(az * 0.7, 55, 1.0)
            p1 = hp(az, 18, 1.13)
            p2 = hp(az * 1.05, -25, 1.12)
            x = (out + 0.03 * k) * side
            pts = [p0, p1, p2,
                   Vector((x, -front + 0.04 * k, H.z - 0.40)),
                   Vector((x * 1.05 + 0.02 * side * math.sin(k + 1), -front + 0.05 * k, (H.z - 0.4 + z_end) / 2)),
                   Vector((x * 0.95, -front + 0.06 * k, z_end + rnd.uniform(-0.03, 0.03)))]
            if curl:
                e = pts[-1]
                pts += [e + Vector((0.04 * side, -0.02, -0.03)), e + Vector((0.06 * side, 0.01, 0.01))]
            lock(f"Side{side}_{k}", pts, r0, m if k == 0 else m2, power=1.5)["dyn"] = "sideL" if side > 0 else "sideR"


def ahoge(m, h=1.0):
    pts = [hp(0, 84, 1.03), Vector((0.0, -0.03, H.z + 0.45 * h)), Vector((0.02, -0.16, H.z + 0.53 * h)),
           Vector((0.05, -0.25, H.z + 0.47 * h)), Vector((0.04, -0.26, H.z + 0.42 * h))]
    lock("Ahoge", pts, 0.026, m, power=1.2)["dyn"] = "ahoge"


# ============================================================ thân

def armature(chains=()):
    data = bpy.data.armatures.new("CharacterArmature")
    arm = bpy.data.objects.new("CharacterArmature", data); COL.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    B = [("Root", (0, 0, 0), (0, 0, 0.15), None),
         ("Body", (0, 0, 0.50), (0, 0, 0.56), "Root"),
         ("Hips", (0, 0, 0.50), (0, 0, 0.64), "Body"),
         ("Abdomen", (0, 0, 0.64), (0, 0, 0.76), "Hips"),
         ("Torso", (0, 0, 0.76), (0, 0, 0.95), "Abdomen"),
         ("Neck", (0, 0, 0.95), (0, 0, 1.05), "Torso"),
         ("Head", (0, 0, 1.05), (0, 0, 1.85), "Neck")]
    for s, n in ((1, "L"), (-1, "R")):
        B += [(f"Shoulder.{n}", (0.04 * s, 0, 0.92), (0.125 * s, 0, 0.92), "Torso"),
              (f"UpperArm.{n}", (0.125 * s, 0, 0.92), (0.215 * s, 0, 0.78), f"Shoulder.{n}"),
              (f"LowerArm.{n}", (0.215 * s, 0, 0.78), (0.285 * s, -0.012, 0.655), f"UpperArm.{n}"),
              (f"Fist.{n}", (0.285 * s, -0.012, 0.655), (0.305 * s, -0.012, 0.575), f"LowerArm.{n}"),
              (f"UpperLeg.{n}", (0.085 * s, 0, 0.50), (0.09 * s, 0, 0.28), "Body"),
              (f"LowerLeg.{n}", (0.09 * s, 0, 0.28), (0.09 * s, 0, 0.08), f"UpperLeg.{n}"),
              (f"Foot.{n}", (0.09 * s, 0, 0.08), (0.09 * s, -0.11, 0.03), f"LowerLeg.{n}")]
    B.append(("Weapon.R", (-0.30, -0.03, 0.60), (-0.30, -0.03, 0.80), "Fist.R"))
    for ch in chains:
        for ci, az in enumerate(ch["azs"]):
            a = math.radians(az)
            prev = ch["parent"]
            for j in range(ch["nb"]):
                def pt(f):
                    z = ch["z0"] + (ch["z1"] - ch["z0"]) * f
                    r = ch["r0"] + (ch["r1"] - ch["r0"]) * f
                    return (math.sin(a) * r, -math.cos(a) * r * ch.get("ry", 1.0), z)
                nm = f'{ch["name"]}_{ci}_{j}' if len(ch["azs"]) > 1 else f'{ch["name"]}_{j}'
                B.append((nm, pt(j / ch["nb"]), pt((j + 1) / ch["nb"]), prev))
                prev = nm
    for n, h, t, p in B:
        eb = data.edit_bones.new(n); eb.head = h; eb.tail = t
        if p: eb.parent = data.edit_bones[p]
    CHAINS.clear()
    for ch in chains: CHAINS[ch["group"]] = ch
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def body_base(c):
    """Cổ, thân, tay, chân, bàn tay. c: dict vật liệu (skin, top, sleeve, cuff, glove, legs)."""
    global BONE
    BONE = "Neck"
    cone("Neck", (0, 0.005, 0.90), (0, 0.005, 1.06), 0.056, 0.052, c["skin"], seg=20)
    BONE = "Torso"
    # thân trên: ngực + vai tròn
    t = sphere("Chest", (0, 0.0, 0.815), (0.135, 0.098, 0.165), c["top"], seg=32, rings=18)
    BONE = "Abdomen"
    sphere("Waist", (0, 0.0, 0.70), (0.118, 0.088, 0.08), c["top"], seg=28, rings=14)
    BONE = "Hips"
    sphere("Pelvis", (0, 0.004, 0.585), (0.122, 0.092, 0.085), c.get("legs", c["top"]), seg=28, rings=14)
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"Shoulder.{n}"
        sphere(f"Shoulder{n}", (0.118 * s, 0, 0.912), (0.046, 0.044, 0.044), c["sleeve"])
        BONE = f"UpperArm.{n}"
        tube(f"UpperArm{n}", [(0.12 * s, 0, 0.915), (0.17 * s, 0, 0.85), (0.215 * s, 0, 0.78)], [0.040, 0.036, 0.033], c["sleeve"], bone=BONE)
        BONE = f"LowerArm.{n}"
        sphere(f"Elbow{n}", (0.215 * s, 0, 0.78), (0.033, 0.033, 0.033), c["arm"])
        tube(f"LowerArm{n}", [(0.215 * s, 0, 0.78), (0.25 * s, -0.006, 0.72), (0.284 * s, -0.012, 0.66)], [0.032, 0.029, 0.026], c["arm"], bone=BONE)
        BONE = f"Fist.{n}"
        g = c.get("glove_" + n, c["hand"])
        hc = Vector((0.296 * s, -0.012, 0.618))
        sphere(f"Palm{n}", hc, (0.026, 0.021, 0.03), g, rot=(0, -10 * s, 0))
        for k in range(4):   # 4 ngón co nhẹ (thả lỏng), ngón giữa dài nhất
            L = (0.9, 1.0, 0.95, 0.8)[k]
            b0 = hc + Vector((0.006 * s, -0.016 + 0.011 * k, -0.022))
            tube(f"Finger{n}{k}", [b0, b0 + Vector((0.006 * s, -0.003, -0.018 * L)), b0 + Vector((0.0, -0.011, -0.03 * L)), b0 + Vector((-0.006 * s, -0.016, -0.034 * L))],
                 [0.0085, 0.008, 0.0072, 0.006], g, res=3, bev=2, bone=BONE)
        tube(f"Thumb{n}", [hc + Vector((-0.012 * s, -0.016, -0.004)), hc + Vector((-0.016 * s, -0.03, -0.014)), hc + Vector((-0.012 * s, -0.036, -0.028))],
             [0.0095, 0.0085, 0.007], g, res=3, bev=2, bone=BONE)
        BONE = f"UpperLeg.{n}"
        tube(f"Thigh{n}", [(0.075 * s, 0.002, 0.56), (0.085 * s, 0, 0.42), (0.09 * s, 0, 0.29)], [0.058, 0.052, 0.045], c["legs"], bone=BONE)
        BONE = f"LowerLeg.{n}"
        sphere(f"Knee{n}", (0.09 * s, -0.004, 0.285), (0.044, 0.044, 0.044), c["legs"])
        tube(f"Shin{n}", [(0.09 * s, 0, 0.28), (0.09 * s, 0.004, 0.18), (0.09 * s, 0, 0.09)], [0.043, 0.038, 0.034], c["legs"], bone=BONE)


def boots(c, top_z=0.30, cuff=True, straps=0, heel=True, gold_trim=None, cuff_m=None):
    global BONE
    for s, n in ((1, "L"), (-1, "R")):
        x = 0.09 * s
        BONE = f"LowerLeg.{n}"
        lathe(f"BootShaft{n}", [(0.046, top_z), (0.05, top_z - 0.06), (0.046, 0.16), (0.044, 0.10), (0.047, 0.06)], c, seg=28, center=(x, 0.0))
        lathe(f"BootShaftIn{n}", [(0.040, top_z + 0.005), (0.040, 0.07)], c, seg=20, center=(x, 0.0))
        if cuff:
            lathe(f"BootCuff{n}", [(0.07, top_z + 0.035), (0.068, top_z + 0.01), (0.056, top_z - 0.03), (0.05, top_z - 0.04)], cuff_m or c, seg=28, center=(x, 0.0), ry=0.95)
        for k in range(straps):
            ring(f"BootStrap{n}{k}", (x, 0, 0.12 + k * 0.06), 0.049, 0.007, gold_trim or c, bone=BONE)
        if gold_trim and not straps:
            ring(f"BootTrim{n}", (x, 0, top_z - 0.02), 0.053, 0.006, gold_trim, bone=BONE)
        BONE = f"Foot.{n}"
        sphere(f"Foot{n}", (x, -0.035, 0.045), (0.05, 0.085, 0.046), c, seg=24, rings=12)
        sphere(f"Toe{n}", (x, -0.095, 0.035), (0.042, 0.035, 0.032), c, seg=20, rings=10)
        sphere(f"Sole{n}", (x, -0.03, 0.012), (0.053, 0.095, 0.014), M("Sole"), seg=24, rings=8)
        if heel:
            cone(f"Heel{n}", (x, 0.035, 0.0), (x, 0.035, 0.04), 0.024, 0.03, M("Sole"), seg=12)


def flower(name, c, normal, size, petal, middle, n=5, spin=0.0, bone="Head"):
    R = Matrix.Translation(Vector(c)) @ rot_to(normal)
    for i in range(n):
        a = spin + i / n * math.tau
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=1.0)
        for v in bm.verts:   # cánh hoa: tròn ở đầu, thon ở gốc, hơi cong lòng chén
            t = (v.co.x + 1) / 2
            v.co.y *= 0.35 + 0.65 * math.sin(t * math.pi * 0.9 + 0.2)
            v.co.z += 0.5 * (v.co.x * v.co.x)
        Mx = R @ Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((size * 0.55, 0, 0)) @ Matrix.Diagonal((size * 0.55, size * 0.34, size * 0.08, 1))
        bmesh.ops.transform(bm, matrix=Mx, verts=bm.verts)
        mk(f"{name}_Petal{i}", bm, petal, True, bone)
    sphere(f"{name}_Mid", Vector(c) + Vector(normal).normalized() * size * 0.1, (size * 0.24, size * 0.24, size * 0.24), middle, bone=bone)
    for i in range(6):   # nhị hoa
        a = i / 6 * math.tau
        p = Vector(c) + (R.to_3x3() @ Vector((math.cos(a) * size * 0.18, math.sin(a) * size * 0.18, size * 0.22)))
        sphere(f"{name}_St{i}", p, (size * 0.05,) * 3, middle, bone=bone)


def leaf(name, c, direction, length, width, m, normal=(0, -1, 0), bone="Head", curl=0.25):
    """Lá nhọn hai đầu, có gân giữa hơi cong."""
    d = Vector(direction).normalized(); nrm = Vector(normal).normalized()
    side = d.cross(nrm).normalized(); nrm = side.cross(d).normalized()
    bm = bmesh.new()
    N, W = 8, 3
    grid = []
    for i in range(N + 1):
        t = i / N
        w = width * math.sin(t * math.pi) ** 0.8 * (1 - 0.3 * t)
        row = []
        for j in range(-W, W + 1):
            u = j / W
            p = Vector(c) + d * (length * t) + side * (w * u) + nrm * (curl * width * (1 - u * u) * 0.6 + curl * length * 0.2 * t * t)
            row.append(bm.verts.new(p))
        grid.append(row)
    for i in range(N):
        for j in range(2 * W):
            bm.faces.new((grid[i][j], grid[i][j + 1], grid[i + 1][j + 1], grid[i + 1][j]))
    ob = mk(name, bm, m, True, bone)
    return solidify(ob, 0.004)


def swirl(name, m, turns=1.6, z0=0.15, z1=1.35, r0=0.45, r1=0.32, phase=0.0, rr=0.022, bone="Root", wob=0.05, ry=0.8):
    pts = []
    N = 22
    for i in range(N + 1):
        t = i / N
        a = phase + t * turns * math.tau
        r = r0 + (r1 - r0) * t + wob * math.sin(t * 9 + phase)
        pts.append(Vector((math.sin(a) * r, -math.cos(a) * r * ry, z0 + (z1 - z0) * t + 0.05 * math.sin(t * 13 + phase))))
    return tube(name, pts, lambda t: rr * math.sin(math.pi * t) ** 0.7 + 0.001, m, res=4, bev=2, bone=bone)


def flame_tongue(name, base, up, length, r0, m, bend=Vector((0, 0, 0)), bone="Root", seed=0):
    rnd = random.Random(seed)
    up = Vector(up).normalized()
    pts = [Vector(base)]
    for k in range(1, 5):
        t = k / 4
        wig = Vector((math.sin(t * 6 + seed) * 0.15, math.cos(t * 5 + seed) * 0.15, 0)) * length * t
        pts.append(Vector(base) + up * length * t + bend * (t * t) + wig)
    return tube(name, pts, lambda t: r0 * (1 - t) ** 1.2 * (1 + 0.3 * math.sin(t * 3)) + 0.0005, m, res=5, bev=2, bone=bone)


# ============================================================ khâu cuối: gắn xương, gộp, xuất, xem trước

def chain_weights(o, ch, base_bone):
    """Trọng số mượt cho phần động: theo độ cao chia dần cho các xương trong chuỗi (trên gốc chuỗi = xương gốc),
    theo góc phương vị trộn 2 chuỗi gần nhất → lọn tóc / áo choàng uốn cong mềm khi xương lắc."""
    azs = ch["azs"]; nb = ch["nb"]
    def name(ci, j): return f'{ch["name"]}_{ci}_{j}' if len(azs) > 1 else f'{ch["name"]}_{j}'
    groups = {}
    def g(n):
        if n not in groups: groups[n] = o.vertex_groups.new(name=n)
        return groups[n]
    root = ch["parent"]
    for v in o.data.vertices:
        x, y, z = v.co
        f = (ch["z0"] - z) / (ch["z0"] - ch["z1"]) * nb
        az = math.degrees(math.atan2(x, -y / ch.get("ry", 1.0))) % 360
        # 2 chuỗi gần nhất theo góc
        if len(azs) == 1: pairs = [(0, 1.0)]
        else:
            d = sorted(((abs((az - a + 180) % 360 - 180), ci) for ci, a in enumerate(azs)))[:2]
            (d0, c0), (d1, c1) = d
            w0 = d1 / (d0 + d1) if d0 + d1 > 1e-6 else 1.0
            pairs = [(c0, w0), (c1, 1 - w0)]
        wroot = max(0.0, min(1.0, 0.5 - f)) * 2 if f < 0.5 else 0.0
        ws = {}
        if wroot > 0: ws[root] = wroot
        for j in range(nb):
            wj = max(0.0, 1 - abs(f - (j + 0.5)))
            if j == nb - 1 and f > nb - 0.5: wj = 1.0
            if wj <= 0: continue
            for ci, wc in pairs:
                if wc > 0: ws[name(ci, j)] = ws.get(name(ci, j), 0) + wj * wc
        tot = sum(ws.values())
        if tot <= 1e-6: ws = {root: 1.0}; tot = 1.0
        for n, w in ws.items(): g(n).add([v.index], w / tot, "REPLACE")


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    keyed = [o for o in objs if o.data.shape_keys]
    bpy.context.view_layer.objects.active = keyed[0] if keyed else objs[0]   # giữ blendshape khi gộp
    if len(objs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name; o.data.name = name
    return o


def finalize(char_name, arm):
    """Gắn cứng mỗi object vào xương của nó (nhóm đỉnh trọng số 1); gộp thân thành <Tên>_Body, gậy thành <Tên>_Staff;
    các object FX_ giữ riêng để gắn hiệu ứng."""
    meshes = [o for o in COL.objects if o.type == "MESH"]
    for o in meshes:
        b = o.get("bone", "Hips")
        if o.get("dyn") in CHAINS: chain_weights(o, CHAINS[o["dyn"]], b); continue
        vg = o.vertex_groups.new(name=b)
        vg.add(list(range(len(o.data.vertices))), 1.0, "REPLACE")
    if os.environ.get("RMM_STATS"):
        import re, collections
        agg = collections.Counter()
        for o in meshes: agg[re.sub(r"[0-9LR._-]+$", "", o.name.split("_")[0])] += sum(len(p.vertices) - 2 for p in o.data.polygons)
        print("STATS", agg.most_common(15))
    fx = [o for o in meshes if o.name.startswith("FX_")]
    staff = [o for o in meshes if o.name.startswith("Staff_")]
    body = [o for o in meshes if o not in fx and o not in staff]
    result = [join(body, f"{char_name}_Body")]
    if staff: result.append(join(staff, f"{char_name}_Staff"))
    result += fx
    for o in result:
        if "bone" in o: del o["bone"]
        mod = o.modifiers.new("Armature", "ARMATURE"); mod.object = arm
        o.parent = arm
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in result)
    print(f"[{char_name}] objects={len(result)} tris={tris} mats={len(result[0].data.materials)}")
    return result

# ============================================================ hoạt ảnh (khung xương chính; xương tóc/áo choàng để Unity lắc bằng lò xo)

MAIN_BONES = ["Root", "Body", "Hips", "Abdomen", "Torso", "Neck", "Head"] + [f"{b}.{s}" for s in "LR" for b in
              ("Shoulder", "UpperArm", "LowerArm", "Fist", "UpperLeg", "LowerLeg", "Foot")]
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)   # trục armature: nhân vật nhìn về -Y; quay +X = ngả về trước (xương hướng lên)


def _pose(arm, spec):
    """spec: {bone: [(trục, độ), …] hoặc {"rot": […], "loc": (x, y, z)}} — trục/độ dời tính trong không gian armature."""
    from mathutils import Quaternion
    for pb in arm.pose.bones:
        if pb.name not in MAIN_BONES: continue
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0)
        sp = spec.get(pb.name)
        if not sp: continue
        if isinstance(sp, list): sp = {"rot": sp}
        R3 = pb.bone.matrix_local.to_3x3().inverted()
        q = Quaternion()
        for ax, deg in sp.get("rot", []):
            q = Quaternion((R3 @ Vector(ax)).normalized(), math.radians(deg)) @ q
        pb.rotation_quaternion = q
        if "loc" in sp: pb.location = R3 @ Vector(sp["loc"])


def _key(arm, frame, spec):
    _pose(arm, spec)
    for pb in arm.pose.bones:
        if pb.name in MAIN_BONES:
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            pb.keyframe_insert("location", frame=frame)


def _action(arm, name, keys):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    if arm.animation_data is None: arm.animation_data_create()
    arm.animation_data.action = act
    for f, spec in keys: _key(arm, f, spec)
    return act


def mirror(spec):
    out = {}
    for b, v in spec.items():
        nb = b.replace(".L", ".#").replace(".R", ".L").replace(".#", ".R")
        if isinstance(v, list): v = {"rot": v}
        rot = [(ax, -d if ax in (Y, Z) else d) for ax, d in v.get("rot", [])]
        nv = {"rot": rot}
        if "loc" in v: nv["loc"] = (-v["loc"][0], v["loc"][1], v["loc"][2])
        out[nb] = nv
    return out


def animate(arm, staff=True):
    """Idle / Run / Channel / Cast / RecieveHit / Death (tên khớp ClipPlayer trong game)."""
    arms_relax = {"UpperArm.L": [(Y, -6)], "UpperArm.R": [(Y, 6)]}
    hold = {"LowerArm.R": [(X, -25)]} if staff else {}
    def idle(k):
        return {**arms_relax, **hold, "Body": {"loc": (0, 0, -0.012 * k)}, "Torso": [(X, 1.5 - 3 * k)], "Abdomen": [(X, 1 - 2 * k)],
                "Head": [(X, -1 + 3 * k), (Z, 3 * k)], "UpperArm.L": [(Y, -6 - 3 * k), (X, -3 * k)], "LowerArm.L": [(X, -8 - 4 * k)],
                "UpperLeg.L": [(X, 2 * k)], "UpperLeg.R": [(X, 2 * k)], "LowerLeg.L": [(X, -2 * k)], "LowerLeg.R": [(X, -2 * k)]}
    _action(arm, "Idle", [(1, idle(0)), (31, idle(1)), (61, idle(0))])
    stride = {**hold, "Torso": [(X, 10)], "Head": [(X, -7)], "Body": {"loc": (0, 0, 0)},
              "UpperLeg.L": [(X, -38)], "LowerLeg.L": [(X, 15)], "Foot.L": [(X, 10)],
              "UpperLeg.R": [(X, 32)], "LowerLeg.R": [(X, 50)], "Foot.R": [(X, -15)],
              "UpperArm.L": [(X, 35), (Y, -8)], "LowerArm.L": [(X, -25)],
              "UpperArm.R": [(X, -30 if not staff else -12), (Y, 8)]}
    up = {"Body": {"loc": (0, 0, 0.045)}, "Torso": [(X, 8)], "Head": [(X, -6)], **hold,
          "UpperLeg.L": [(X, -5)], "UpperLeg.R": [(X, 5)], "LowerLeg.L": [(X, 35)], "LowerLeg.R": [(X, 20)]}
    _action(arm, "Run", [(1, stride), (5, up), (10, mirror(stride) if not staff else {**mirror(stride), "UpperArm.R": [(X, 12), (Y, 8)], **hold}),
                         (14, up), (19, stride)])
    def chan(k):
        return {"Body": {"loc": (0, 0, 0.02 + 0.025 * k)}, "Torso": [(X, -4)], "Head": [(X, -6)],
                "UpperArm.R": [(X, -78), (Y, 10)], "LowerArm.R": [(X, -18)], "UpperArm.L": [(X, -45), (Y, -25 - 6 * k)], "LowerArm.L": [(X, -20)],
                "UpperLeg.L": [(X, -6 - 4 * k)], "LowerLeg.L": [(X, 14 + 6 * k)], "UpperLeg.R": [(X, 4)], "LowerLeg.R": [(X, 8)]}
    _action(arm, "Channel", [(1, chan(0)), (19, chan(1)), (37, chan(0))])
    _action(arm, "Cast", [(1, {**hold, "Torso": [(X, 2)]}),
                          (6, {"Torso": [(X, -6), (Z, 14)], "UpperArm.R": [(X, 40), (Y, 10)], "LowerArm.R": [(X, -40)], "UpperArm.L": [(X, -20), (Y, -15)], "Head": [(X, -4)]}),
                          (11, {"Torso": [(X, 12), (Z, -12)], "UpperArm.R": [(X, -98), (Y, 5)], "LowerArm.R": [(X, -4)], "UpperArm.L": [(X, 25), (Y, -20)],
                                "UpperLeg.R": [(X, 12)], "UpperLeg.L": [(X, -14)], "LowerLeg.L": [(X, 10)], "Body": {"loc": (0, -0.03, -0.02)}}),
                          (19, {**hold, "Torso": [(X, 4)], "UpperArm.R": [(X, -30)], "Body": {"loc": (0, 0, 0)}})])
    _action(arm, "RecieveHit", [(1, {**hold}),
                                (4, {"Torso": [(X, -18)], "Head": [(X, -16)], "Body": {"loc": (0, 0.05, -0.01)},
                                     "UpperArm.L": [(X, -25), (Y, -25)], "UpperArm.R": [(X, -25), (Y, 25)], "LowerArm.R": [(X, -30)]}),
                                (13, {**hold})])
    _action(arm, "Death", [(1, {**hold}),
                           (9, {"Torso": [(X, -20)], "Head": [(X, -20)], "LowerLeg.L": [(X, 20)], "LowerLeg.R": [(X, 20)], "UpperArm.L": [(Y, -30)], "UpperArm.R": [(Y, 30)]}),
                           (31, {"Root": [(X, -86)], "Torso": [(X, -6)], "Head": [(X, -10)], "UpperArm.L": [(Y, -60)], "UpperArm.R": [(Y, 60)], "LowerLeg.L": [(X, 8)]})])
    arm.animation_data.action = None
    _pose(arm, {})


def dump_materials(char_name, objs):
    """Ghi bảng màu vật liệu ra JSON để Unity tạo vật liệu URP đúng màu (FBX không mang đủ phát sáng / trong suốt)."""
    import json
    out = {}
    for o in objs:
        for m in o.data.materials:
            if m is None or m.name in out: continue
            b = m.node_tree.nodes["Principled BSDF"]
            out[m.name] = {"color": list(b.inputs["Base Color"].default_value)[:3], "emit": b.inputs["Emission Strength"].default_value,
                           "metal": b.inputs["Metallic"].default_value, "rough": b.inputs["Roughness"].default_value,
                           "alpha": b.inputs["Alpha"].default_value}
    with open(os.path.join(OUT, char_name + "_materials.json"), "w") as f: json.dump(out, f, indent=1)



def export(char_name, arm, objs):
    os.makedirs(OUT, exist_ok=True)
    dump_materials(char_name, objs)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, char_name + ".fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, use_armature_deform_only=True,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, char_name + ".blend"), copy=True)


def preview(char_name, views=((0, "front"), (-38, "34"), (90, "side"), (180, "back")), gap=1.25, size=(2200, 900), bg=0.2, keys=None, suffix="_sheet"):
    scn = bpy.context.scene
    for o in COL.objects:
        if o.type == "MESH" and o.data.shape_keys:
            for kb in o.data.shape_keys.key_blocks:
                if kb.name != "Basis": kb.value = (keys or {}).get(kb.name, 0.0)
    engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items]
    scn.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else engines[0]
    scn.render.resolution_x, scn.render.resolution_y = size
    try: scn.view_settings.view_transform = "Standard"
    except Exception: pass
    world = bpy.data.worlds.new("W"); scn.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (bg, bg, bg * 1.05, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    # nhân vật gốc đứng ở view đầu, các view sau là bản sao (collection instance) xoay
    for i, (yaw, _) in enumerate(views):
        if i == 0:
            for o in COL.objects:
                if o.parent is None: o.rotation_euler.z = math.radians(yaw)
            continue
        e = bpy.data.objects.new(f"View{i}", None)
        e.instance_type = "COLLECTION"; e.instance_collection = COL
        e.location = (gap * i, 0, 0); e.rotation_euler = (0, 0, math.radians(yaw))
        bpy.context.scene.collection.objects.link(e)
    cam_d = bpy.data.cameras.new("Cam"); cam_d.type = "ORTHO"; cam_d.ortho_scale = gap * len(views) + 0.2
    cam = bpy.data.objects.new("Cam", cam_d); bpy.context.scene.collection.objects.link(cam)
    cam.location = (gap * (len(views) - 1) / 2, -8, 1.0); cam.rotation_euler = (math.radians(90), 0, 0)
    scn.camera = cam
    for nm, rot, en in (("Key", (52, 0, -35), 3.2), ("Fill", (65, 0, 40), 1.2), ("Rim", (60, 0, 170), 2.2)):
        ld = bpy.data.lights.new(nm, "SUN"); ld.energy = en
        lo = bpy.data.objects.new(nm, ld); lo.rotation_euler = [math.radians(a) for a in rot]
        bpy.context.scene.collection.objects.link(lo)
    scn.render.filepath = os.path.join(OUT, char_name + suffix + ".png")
    bpy.ops.render.render(write_still=True)


def hair_chains(z_end=0.42, sides=True, back=True):
    c = []
    if back: c.append(dict(group="back", name="Hair_Back", azs=[128, 154, 180, 206, 232], nb=3, z0=H.z - 0.12, z1=z_end, r0=0.36, r1=0.45, parent="Head"))
    if sides:
        c.append(dict(group="sideL", name="Hair_SideL", azs=[72], nb=2, z0=H.z - 0.22, z1=0.80, r0=0.32, r1=0.32, parent="Head"))
        c.append(dict(group="sideR", name="Hair_SideR", azs=[288], nb=2, z0=H.z - 0.22, z1=0.80, r0=0.32, r1=0.32, parent="Head"))
    c.append(dict(group="ahoge", name="Hair_Ahoge", azs=[0], nb=2, z0=H.z + 0.36, z1=H.z + 0.53, r0=0.0, r1=0.2, parent="Head"))
    return c


TAIL_CHAIN = dict(group="tail", name="Skirt_Tail", azs=[140, 180, 220], nb=2, z0=0.62, z1=0.18, r0=0.15, r1=0.34, ry=0.85, parent="Hips")
CAPE_CHAIN = dict(group="cape", name="Cape", azs=[95, 135, 180, 225, 265], nb=3, z0=0.90, z1=0.14, r0=0.16, r1=0.40, ry=0.85, parent="Torso")


# ============================================================ 1) TIÊN RỪNG

def build_forest():
    global PFX, MATS, BONE
    PFX = "Forest"; reset("Forest")
    MATS.update({
        "Skin": mat("Skin", (1.0, 0.80, 0.70), rough=0.6), "SkinShade": mat("EarIn", (0.98, 0.66, 0.62)),
        "Hair": mat("Hair", (0.42, 0.70, 0.20), rough=0.45), "Hair2": mat("HairDark", (0.26, 0.50, 0.13), rough=0.45),
        "Dress": mat("Dress", (0.16, 0.52, 0.20)), "DressLight": mat("DressLight", (0.40, 0.72, 0.28)),
        "White": mat("White", (0.98, 0.97, 0.94), rough=0.5), "Gold": mat("Gold", (0.95, 0.74, 0.30), metal=0.7, rough=0.3),
        "Boot": mat("Boot", (0.52, 0.32, 0.17)), "Sole": mat("Sole", (0.32, 0.19, 0.10)),
        "Wood": mat("Wood", (0.40, 0.25, 0.13), rough=0.8), "WoodDark": mat("WoodDark", (0.27, 0.16, 0.08), rough=0.8),
        "Leaf": mat("Leaf", (0.30, 0.62, 0.20)), "LeafLight": mat("LeafLight", (0.55, 0.80, 0.30)),
        "Petal": mat("Petal", (0.99, 0.98, 0.95), rough=0.4), "Pollen": mat("Pollen", (1.0, 0.78, 0.18)),
        "Iris": mat("Iris", (0.22, 0.55, 0.12)), "IrisLight": mat("IrisLight", (0.62, 0.90, 0.30)),
        "Pupil": mat("Pupil", (0.08, 0.2, 0.05)), "Lash": mat("Lash", (0.16, 0.10, 0.08)),
        "Mouth": mat("Mouth", (0.62, 0.16, 0.18)), "Tongue": mat("Tongue", (0.98, 0.52, 0.52)),
        "Blush": mat("Blush", (1.0, 0.66, 0.66)), "BlushLine": mat("BlushLine", (0.95, 0.5, 0.52)),
        "Orb": mat("Orb", (0.38, 0.92, 0.22), emit=1.1), "OrbShell": mat("OrbShell", (0.6, 1.0, 0.45), emit=0.5, alpha=0.35),
        "Swirl": mat("Swirl", (0.55, 0.95, 0.35), emit=1.6, alpha=0.6),
    })
    arm = armature(hair_chains() + [TAIL_CHAIN])
    head = build_head(M("Skin"))
    # ---- mặt: mắt trái (nhân vật) mở, mắt phải nháy ----
    for side in (-1, 1):
        eye_open(side, 0.15 * side, H.z - 0.065, head, M("Iris"), M("IrisLight"), M("Lash"), s=1.12)
    brows(head, M("Hair2"))
    nose(head, M("Blush"))
    mouth_open(H.z - 0.195, head)
    blush(head)
    elf_ears(M("Skin"), M("SkinShade"))
    # ---- tóc ----
    hair_cap(M("Hair"))
    bangs(M("Hair"), M("Hair2"), [-62, -50, -38, -27, -16, -5, 6, 17, 28, 39, 50, 62], r0=0.075, seed=4, tip_el=4)
    side_locks(M("Hair"), M("Hair2"), 0.80, r0=0.078, out=0.30, front=0.10, count=3)
    back_hair(M("Hair"), M("Hair2"), 104, 256, 22, 0.42, r0=0.11, spread=0.40, wave=0.035, seed=5)
    back_hair(M("Hair2"), M("Hair"), 124, 236, 13, 0.52, r0=0.095, spread=0.33, wave=0.03, seed=6)
    ahoge(M("Hair"))
    # ---- hoa + lá trên tóc (bên phải nhân vật) ----
    fc = hp(-58, 42, 1.13)
    flower("HairFlower", fc, (fc - H).normalized() + Vector((0, -0.5, 0)), 0.085, M("Petal"), M("Pollen"), spin=0.3)
    for k, (dz, dd) in enumerate(((0.05, (-0.6, -0.3, 0.8)), (-0.06, (-0.9, -0.1, -0.3)), (0.02, (-0.3, 0.4, 0.9)), (-0.02, (-0.7, 0.6, 0.1)))):
        leaf(f"HairLeaf{k}", fc + Vector((0.0, 0.02, dz)), dd, 0.13, 0.04, M("Leaf") if k % 2 else M("LeafLight"), normal=(-0.5, -0.8, 0.2))
    leaf("HairLeafFly", hp(-30, 75, 1.2), (-0.8, 0.2, 0.5), 0.1, 0.035, M("LeafLight"), normal=(0, -1, 0.3))
    # ---- thân ----
    body_base({"skin": M("Skin"), "top": M("Dress"), "sleeve": M("Skin"), "arm": M("Skin"), "hand": M("Skin"), "legs": M("Skin")})
    BONE = "Torso"
    # áo trắng trễ vai + thân áo xanh có viền vàng
    lathe("Blouse", [(0.06, 0.965), (0.135, 0.94), (0.145, 0.905), (0.14, 0.86)], M("White"), seg=40)
    ring("NeckTrim", (0, 0, 0.94), 0.135, 0.008, M("Gold"), scale=(1, 0.75, 1))
    lathe("Bodice", [(0.128, 0.90), (0.142, 0.84), (0.13, 0.76), (0.118, 0.70)], M("Dress"), seg=40, ry=0.78)
    ring("BodiceTrimTop", (0, 0, 0.895), 0.13, 0.007, M("Gold"), scale=(1, 0.78, 1))
    for k in range(4):   # dây đan chéo trước ngực
        z = 0.88 - k * 0.04
        tube(f"Lace{k}", [(-0.035, -0.112, z), (0.0, -0.118, z - 0.02), (0.035, -0.112, z)], 0.0045, M("Gold"))
        tube(f"LaceB{k}", [(0.035, -0.112, z), (0.0, -0.118, z - 0.02), (-0.035, -0.112, z)], 0.0045, M("Gold"))
    sphere("ChestGem", (0, -0.124, 0.775), (0.018, 0.01, 0.018), M("Orb"))
    ring("ChestGemRim", (0, -0.12, 0.775), 0.019, 0.004, M("Gold"), rot=(90, 0, 0))
    BONE = "Abdomen"
    ring("BeltLeaves", (0, 0, 0.675), 0.125, 0.012, M("DressLight"), scale=(1, 0.78, 1))
    for k in range(9):   # thắt lưng lá
        a = math.radians(-60 + k * 15)
        p = Vector((math.sin(a) * 0.13, -math.cos(a) * 0.105, 0.672))
        leaf(f"BeltLeaf{k}", p, (math.sin(a) * 0.3, -math.cos(a) * 0.3, -1), 0.07, 0.022, M("Leaf") if k % 2 else M("LeafLight"),
             normal=(math.sin(a), -math.cos(a), 0), bone="Abdomen")
    BONE = "Hips"
    cloth("Underskirt", 0.66, 0.39, 0.12, 0.29, M("White"), seg=72, folds=16, amp=0.05, ruffle=0.05, thick=0.008, seed=3)
    cloth("Skirt", 0.67, 0.43, 0.125, 0.28, M("Dress"), folds=9, amp=0.08, seed=7, power=0.9, lift_front=0.03)
    ring("SkirtHemTrim", (0, 0, 0.445), 0.27, 0.006, M("Gold"), scale=(1.0, 0.85, 1))
    # vạt sau dài nhọn như lá
    cloth("CoatTail", 0.68, 0.18, 0.13, 0.34, M("Dress"), arc=(115, 245), seg=30, folds=6, amp=0.1, jag=0.12, jag_every=5, seed=9, thick=0.01, dyn="tail")
    cloth("CoatTailIn", 0.67, 0.22, 0.125, 0.32, M("DressLight"), arc=(118, 242), seg=30, folds=6, amp=0.1, jag=0.1, jag_every=5, seed=9, thick=0.006, dyn="tail")
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"UpperArm.{n}"
        sphere(f"PuffSleeve{n}", (0.165 * s, 0, 0.86), (0.058, 0.056, 0.062), M("White"), rot=(0, -40 * s, 0), seg=24)
        for k in range(6):   # nếp nhún tay áo
            a = k / 6 * math.tau
            sphere(f"PuffFold{n}{k}", Vector((0.165 * s, 0, 0.86)) + Vector((math.cos(a) * 0.045, math.sin(a) * 0.043, -0.02)), (0.02, 0.02, 0.04), M("White"), rot=(0, -40 * s, 0))
        ring(f"SleeveBand{n}", (0.19 * s, 0, 0.825), 0.04, 0.006, M("Gold"), rot=(0, -40 * s, 0))
        BONE = f"LowerArm.{n}"
        lathe(f"Cuff{n}", [(0.032, 0.70), (0.042, 0.675), (0.04, 0.665)], M("White"), seg=20, center=(0.267 * s, -0.009))
        ring(f"Bracelet{n}", (0.27 * s, -0.009, 0.69), 0.03, 0.005, M("Gold"))
    boots(M("Boot"), top_z=0.31, cuff=True, straps=2, gold_trim=M("Gold"))
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"LowerLeg.{n}"
        leaf(f"BootLeaf{n}", (0.09 * s, -0.05, 0.31), (0.3 * s, -0.4, -1), 0.06, 0.02, M("Leaf"), normal=(0, -1, 0), bone=BONE)
    # ---- gậy gỗ xoắn + quả cầu lá (gậy nghiêng ra ngoài để đầu gậy không lẫn vào tóc) ----
    BONE = "Weapon.R"
    P0 = Vector((-0.30, -0.035, 0.61)); D = Vector((-0.24, -0.05, 1.0)).normalized()
    U = D.cross(Vector((0, 1, 0))).normalized(); V = D.cross(U).normalized()
    def at(z): return P0 + D * ((z - P0.z) / D.z)
    main = [at(0.02 + i * 0.1) + U * 0.006 * math.sin(i * 1.3) + V * 0.006 * math.cos(i * 1.1) for i in range(16)]
    tube("Staff_Shaft", main, lambda t: 0.019 - 0.004 * t, M("Wood"), res=4)
    for v in range(2):
        pts = [at(0.08 + t * 1.42) + U * math.cos(t * 9 + v * math.pi) * 0.021 + V * math.sin(t * 9 + v * math.pi) * 0.021 for t in [i / 26 for i in range(27)]]
        tube(f"Staff_Vine{v}", pts, 0.008, M("WoodDark"), res=2, bone="Weapon.R")
    top = at(1.66)
    base = at(1.47)
    for k in range(5):   # lồng dây leo ôm quả cầu
        a = k / 5 * math.tau
        def ring_pt(ang, r, h): return top + U * math.cos(ang) * r + V * math.sin(ang) * r + D * h
        pts = [base, ring_pt(a, 0.07, -0.1), ring_pt(a + 0.6, 0.11, 0.0), ring_pt(a + 1.2, 0.08, 0.1), ring_pt(a + 1.5, 0.03, 0.15)]
        tube(f"Staff_Cage{k}", pts, lambda t: 0.012 * (1 - 0.7 * t), M("Wood"), res=5, bone="Weapon.R")
    for k in range(3):
        a = k / 3 * math.tau + 0.4
        dirv = U * math.cos(a) + V * math.sin(a)
        flower(f"Staff_Flower{k}", top + dirv * 0.1 + D * (0.06 - 0.08 * k), dirv + Vector((0, -0.4, 0.5)), 0.035 + 0.008 * (k == 0),
               M("Petal"), M("Pollen"), bone="Weapon.R")
    for k in range(6):
        a = k / 6 * math.tau
        dirv = U * math.cos(a) + V * math.sin(a)
        leaf(f"Staff_Leaf{k}", top + dirv * 0.06 + D * (-0.14 + 0.03 * (k % 2)), dirv + D * (0.4 - 0.6 * (k % 2)), 0.07, 0.024,
             M("Leaf") if k % 2 else M("LeafLight"), normal=D, bone="Weapon.R")
    sx, sy = at(0.62).x, at(0.62).y
    ico("Staff_Knot", at(1.0), (0.03, 0.03, 0.04), M("WoodDark"), bone="Weapon.R")
    # Hiệu ứng: quả cầu sáng (lõi + vỏ trong suốt + biểu tượng lá), dải phép xoắn quanh người
    ico("FX_Orb", top, (0.075,) * 3, M("Orb"), sub=3, bone="Weapon.R")
    ico("FX_OrbShell", top, (0.092,) * 3, M("OrbShell"), sub=3, bone="Weapon.R")
    leaf("FX_OrbLeaf", top + Vector((0, -0.095, -0.04)), (0.0, -0.1, 1), 0.08, 0.03, M("White"), normal=(0, -1, 0), bone="Weapon.R", curl=0.0)
    swirl("FX_Swirl1", M("Swirl"), turns=1.4, z0=0.12, z1=1.15, r0=0.48, r1=0.36, phase=0.5, rr=0.012)
    swirl("FX_Swirl2", M("Swirl"), turns=1.1, z0=0.35, z1=1.45, r0=0.42, r1=0.5, phase=3.4, rr=0.009)
    swirl("FX_Swirl3", M("Swirl"), turns=0.8, z0=0.05, z1=0.55, r0=0.38, r1=0.45, phase=1.9, rr=0.008)
    objs = finalize("Forest", arm)
    animate(arm, staff=True)
    export("Forest", arm, objs)
    preview("Forest", keys={"Happy_R": 1.0})


# ============================================================ 2) QUỶ LỬA

def build_demon():
    global PFX, MATS, BONE
    PFX = "Demon"; reset("Demon")
    MATS.update({
        "Skin": mat("Skin", (1.0, 0.79, 0.68), rough=0.6),
        "Hair": mat("Hair", (0.24, 0.11, 0.08), rough=0.4), "Hair2": mat("HairHi", (0.38, 0.17, 0.11), rough=0.4),
        "Horn": mat("Horn", (0.86, 0.12, 0.09), rough=0.3), "HornDark": mat("HornDark", (0.45, 0.05, 0.05), rough=0.35),
        "Coat": mat("Coat", (0.09, 0.07, 0.08)), "CoatHi": mat("CoatHi", (0.18, 0.12, 0.12)),
        "Cape": mat("Cape", (0.78, 0.13, 0.08)), "CapeIn": mat("CapeIn", (0.42, 0.05, 0.05)),
        "Shirt": mat("Shirt", (0.95, 0.93, 0.9)), "Belt": mat("Belt", (0.22, 0.11, 0.06)),
        "Gold": mat("Gold", (0.95, 0.72, 0.28), metal=0.75, rough=0.3), "White": mat("White", (0.98, 0.97, 0.95)),
        "Boot": mat("Boot", (0.38, 0.13, 0.08)), "Sole": mat("Sole", (0.16, 0.07, 0.05)),
        "Glove": mat("Glove", (0.12, 0.08, 0.08)), "GloveRed": mat("GloveRed", (0.85, 0.24, 0.09)),
        "Iris": mat("Iris", (0.82, 0.14, 0.06)), "IrisLight": mat("IrisLight", (1.0, 0.62, 0.18)),
        "Pupil": mat("Pupil", (0.3, 0.03, 0.02)), "Lash": mat("Lash", (0.14, 0.06, 0.05)), "Nose": mat("Nose", (0.92, 0.6, 0.55)),
        "Fire": mat("Fire", (1.0, 0.42, 0.05), emit=1.1), "FireCore": mat("FireCore", (1.0, 0.82, 0.3), emit=1.4),
        "FireOuter": mat("FireOuter", (0.95, 0.16, 0.03), emit=1.0, alpha=0.9),
    })
    arm = armature(hair_chains(back=False, sides=False) + [CAPE_CHAIN])
    head = build_head(M("Skin"))
    for side in (-1, 1):
        eye_open(side, 0.15 * side, H.z - 0.07, head, M("Iris"), M("IrisLight"), M("Lash"), s=1.08)
    brows(head, M("Hair"), z=H.z + 0.035, angry=True)
    nose(head, M("Nose"))
    mouth_small(H.z - 0.195, head)
    human_ears(M("Skin"))
    # ---- tóc rối nhọn ----
    hair_cap(M("Hair"), front_cut=0.4, bottom=-0.7, k=1.06)
    rnd = random.Random(11)
    bangs(M("Hair"), M("Hair2"), [-62, -48, -34, -20, -8, 5, 18, 31, 44, 58], r0=0.06, tip_el=-4, seed=12, curl=6)
    i = 0
    for el in (55, 28, 2, -24, -46):
        n = {55: 9, 28: 12, 2: 12, -24: 11, -46: 8}[el]
        for k in range(n):
            az = 70 + (290 - 70) * (k + 0.5) / n + rnd.uniform(-6, 6) + (8 if el % 2 else 0)
            p0 = hp(az, el + 18, 0.96)
            p1 = hp(az + rnd.uniform(-6, 6), el, 1.18)
            tip = hp(az + rnd.uniform(-14, 14), el - 22 - rnd.uniform(0, 12), 1.38 + rnd.uniform(-0.05, 0.08))
            lock(f"Spike{i}", [p0, p1, tip], 0.07 * rnd.uniform(0.8, 1.15), M("Hair") if i % 4 else M("Hair2"), power=1.1); i += 1
    for k, az in enumerate((-80, -72, 72, 80)):   # tóc mai nhọn hai bên má
        s = 1 if az > 0 else -1
        lock(f"Side{k}", [hp(az * 0.8, 45, 1.0), hp(az, 5, 1.12), hp(az * 1.05, -35, 1.1), hp(az * 1.0, -55, 1.0)], 0.05, M("Hair"))
    ahoge(M("Hair"), 1.05)
    # ---- sừng cong ----
    BONE = "Head"
    for side in (-1, 1):
        base = hp(52 * side, 46, 0.98)
        pts = [base, base + Vector((0.07 * side, 0.0, 0.08)), base + Vector((0.11 * side, 0.02, 0.19)), base + Vector((0.09 * side, 0.04, 0.29)), base + Vector((0.05 * side, 0.05, 0.34))]
        tube(f"Horn{side}", pts, lambda t: 0.052 * (1 - t) ** 0.9 + 0.001, M("Horn"), res=8, bev=3)
        for k in range(3):   # vằn sừng
            q = pts[0] + (pts[1] - pts[0]) * (0.3 + 0.5 * k)
            ring(f"HornBand{side}{k}", q, 0.047 - 0.008 * k, 0.006, M("HornDark"), rot=rot_to(pts[1] - pts[0]))
        ring(f"HornCuff{side}", base + Vector((0.01 * side, 0, 0.01)), 0.055, 0.009, M("Gold"), rot=rot_to(pts[1] - pts[0]))
    # ---- thân ----
    body_base({"skin": M("Skin"), "top": M("Coat"), "sleeve": M("Coat"), "arm": M("Coat"), "hand": M("Glove"), "legs": M("Coat"),
               "glove_L": M("GloveRed")})
    BONE = "Torso"
    lathe("Jacket", [(0.07, 0.975), (0.14, 0.935), (0.148, 0.86), (0.135, 0.76), (0.125, 0.70)], M("Coat"), seg=40, ry=0.78)
    plate("ShirtV", [(-0.05, 0.08), (0.05, 0.08), (0.0, -0.06)], M("Shirt"), TRS((0, -0.116, 0.885), (90, 0, 0)), depth=0.01)
    plate("Cravat", [(-0.02, 0.0), (0.02, 0.0), (0.012, -0.05), (0.0, -0.07), (-0.012, -0.05)], M("Cape"), TRS((0, -0.124, 0.91), (90, 0, 0)), depth=0.012)
    for s in (-1, 1):   # đai chéo + khuy vàng
        tube(f"Strap{s}", [(0.12 * s, -0.06, 0.93), (0.04 * s, -0.122, 0.84), (-0.06 * s, -0.12, 0.75), (-0.12 * s, -0.06, 0.70)], 0.007, M("Belt"))
        for k in range(3):
            sphere(f"Button{s}{k}", (0.055 * s, -0.124, 0.86 - k * 0.05), (0.008, 0.005, 0.008), M("Gold"))
    tube("Chain", [(0.11, -0.09, 0.80), (0.06, -0.13, 0.74), (0.0, -0.135, 0.72), (-0.06, -0.13, 0.735)], 0.004, M("Gold"))
    for k in range(10):
        t = k / 9
        p = Vector((0.11 - 0.17 * t, -0.13 - 0.01 * math.sin(t * math.pi), 0.80 - 0.07 * math.sin(t * math.pi * 0.9)))
        ring(f"ChainLink{k}", p, 0.007, 0.0025, M("Gold"), rot=(90, (k % 2) * 90, 0), seg=10)
    # mũ trùm sau gáy + cổ áo đỏ
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=1.0)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < -0.1 or v.co.z > 0.55], context="VERTS")
    bmesh.ops.transform(bm, matrix=TRS((0, 0.06, 0.97), None, (0.17, 0.14, 0.12)), verts=bm.verts)
    solidify(mk("Hood", bm, M("Cape"), True, "Torso"), 0.012)
    lathe("Collar", [(0.115, 1.0), (0.095, 0.96), (0.085, 0.93)], M("Cape"), seg=32, ry=0.9)
    lathe("CollarIn", [(0.108, 1.0), (0.088, 0.96), (0.08, 0.935)], M("CapeIn"), seg=32, ry=0.9)
    # áo choàng đỏ rách gấu (2 lớp: ngoài đỏ, trong đỏ sẫm)
    cloth("Cape", 0.95, 0.12, 0.15, 0.40, M("Cape"), arc=(62, 298), seg=48, folds=7, amp=0.09, jag=0.16, seed=21, power=0.8, thick=0.01, dyn="cape")
    cloth("CapeLining", 0.93, 0.16, 0.14, 0.385, M("CapeIn"), arc=(66, 294), seg=48, folds=7, amp=0.09, jag=0.12, seed=21, power=0.8, thick=0.006, dyn="cape")
    # vạt áo choàng vắt trên vai
    for s in (-1, 1):
        cloth(f"Mantle{s}", 0.97, 0.80, 0.12, 0.2, M("Cape"), arc=(40 * s if s > 0 else -100, 100 if s > 0 else -40), seg=14, folds=4, amp=0.08, jag=0.05, seed=30 + s, thick=0.008, center=(0.03 * s, 0.0))
    BONE = "Hips"
    ring("Belt", (0, 0, 0.65), 0.128, 0.016, M("Belt"), scale=(1, 0.8, 1))
    plate("Buckle", [(-0.028, -0.02), (0.028, -0.02), (0.028, 0.02), (-0.028, 0.02)], M("Gold"), TRS((0, -0.114, 0.65), (90, 0, 0)), depth=0.01)
    plate("BuckleIn", [(-0.016, -0.009), (0.016, -0.009), (0.016, 0.009), (-0.016, 0.009)], M("Belt"), TRS((0, -0.12, 0.65), (90, 0, 0)), depth=0.006)
    # áo khoác dài xẻ trước
    cloth("CoatSkirt", 0.68, 0.28, 0.13, 0.25, M("Coat"), arc=(24, 336), seg=48, folds=8, amp=0.08, jag=0.07, seed=8, thick=0.01)
    cloth("CoatSkirtIn", 0.67, 0.31, 0.125, 0.24, M("CapeIn"), arc=(28, 332), seg=48, folds=8, amp=0.08, jag=0.06, seed=8, thick=0.005)
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"LowerArm.{n}"
        lathe(f"CoatCuff{n}", [(0.034, 0.715), (0.044, 0.69), (0.042, 0.672)], M("Cape"), seg=20, center=(0.265 * s, -0.009))
        ring(f"CuffTrim{n}", (0.266 * s, -0.009, 0.685), 0.041, 0.004, M("Gold"))
        BONE = f"UpperArm.{n}"
        sphere(f"ShoulderPad{n}", (0.14 * s, 0, 0.915), (0.06, 0.055, 0.035), M("CoatHi"), rot=(0, -25 * s, 0))
    boots(M("Boot"), top_z=0.32, cuff=True, straps=3, gold_trim=M("Belt"), cuff_m=M("Coat"))
    # ---- hiệu ứng lửa: cầu lửa trên tay trái, lửa cháy ở gấu áo choàng ----
    BONE = "Fist.L"
    fc = Vector((0.33, -0.09, 0.67))
    ico("FX_FireCore", fc, (0.05, 0.05, 0.055), M("FireCore"), sub=3, bone="Fist.L")
    ico("FX_Fireball", fc + Vector((0, 0, 0.01)), (0.072, 0.072, 0.075), M("Fire"), sub=3, bone="Fist.L")
    for k in range(9):
        a = k / 9 * math.tau
        base = fc + Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, 0.02))
        flame_tongue(f"FX_FireTongue{k}", base, (math.cos(a) * 0.5, math.sin(a) * 0.5, 1.4), 0.09 + 0.05 * (k % 3), 0.032,
                     M("Fire") if k % 2 else M("FireOuter"), bone="Fist.L", seed=k)
    flame_tongue("FX_FireTip", fc + Vector((0, 0, 0.05)), (0, 0, 1), 0.16, 0.04, M("FireOuter"), bone="Fist.L", seed=3)
    BONE = "Torso"
    rnd = random.Random(31)
    for k in range(16):
        a = math.radians(75 + 210 * (k + rnd.uniform(0.1, 0.9)) / 16)
        r = 0.4
        base = Vector((math.sin(a) * r, -math.cos(a) * r * 0.85, 0.12 + rnd.uniform(0, 0.12)))
        flame_tongue(f"FX_CapeFlame{k}", base, (math.sin(a) * 0.5, -math.cos(a) * 0.5, 1.0), 0.12 + rnd.uniform(0, 0.12), 0.03,
                     M("Fire") if k % 3 else M("FireOuter"), bone="Torso", seed=k + 40)["dyn"] = "cape"
    objs = finalize("Demon", arm)
    animate(arm, staff=False)
    export("Demon", arm, objs)
    preview("Demon")


# ============================================================ 3) THIÊN THẦN

def build_angel():
    global PFX, MATS, BONE
    PFX = "Angel"; reset("Angel")
    MATS.update({
        "Skin": mat("Skin", (1.0, 0.80, 0.70), rough=0.6), "SkinShade": mat("EarIn", (0.98, 0.7, 0.66)),
        "Hair": mat("Hair", (0.99, 0.86, 0.55), rough=0.4), "Hair2": mat("HairDark", (0.92, 0.72, 0.40), rough=0.4),
        "White": mat("White", (0.98, 0.97, 0.95), rough=0.5), "Cream": mat("Cream", (0.95, 0.91, 0.82)),
        "Gold": mat("Gold", (0.98, 0.76, 0.28), metal=0.8, rough=0.28), "GoldDark": mat("GoldDark", (0.70, 0.48, 0.16), metal=0.7, rough=0.35),
        "Wood": mat("Wood", (0.45, 0.28, 0.14), rough=0.6), "Sole": mat("Sole", (0.80, 0.62, 0.30), metal=0.4),
        "Iris": mat("Iris", (0.85, 0.55, 0.12)), "IrisLight": mat("IrisLight", (1.0, 0.85, 0.4)),
        "Lash": mat("Lash", (0.16, 0.10, 0.08)), "Mouth": mat("Mouth", (0.62, 0.16, 0.18)), "Tongue": mat("Tongue", (0.98, 0.52, 0.52)),
        "Blush": mat("Blush", (1.0, 0.68, 0.66)), "BlushLine": mat("BlushLine", (0.95, 0.52, 0.52)), "Pupil": mat("Pupil", (0.1, 0.1, 0.1)),
        "Halo": mat("Halo", (1.0, 0.74, 0.22), emit=0.9, metal=0.5, rough=0.3), "Crystal": mat("Crystal", (0.86, 0.95, 1.0), emit=2.0, rough=0.1),
        "Swirl": mat("Swirl", (1.0, 0.82, 0.4), emit=1.2, alpha=0.6), "Sparkle": mat("Sparkle", (1.0, 0.85, 0.45), emit=1.5),
    })
    arm = armature(hair_chains(z_end=0.40) + [TAIL_CHAIN])
    head = build_head(M("Skin"))
    for side in (-1, 1):
        eye_open(side, 0.15 * side, H.z - 0.065, head, M("Iris"), M("IrisLight"), M("Lash"), s=1.12)
    brows(head, M("Hair2"))
    nose(head, M("Blush"))
    mouth_open(H.z - 0.195, head)
    blush(head)
    elf_ears(M("Skin"), M("SkinShade"))
    # ---- tóc vàng dài lượn sóng, đuôi xoăn ----
    hair_cap(M("Hair"), k=1.08)
    bangs(M("Hair"), M("Hair2"), [-60, -47, -34, -21, -9, 3, 15, 28, 41, 54, 64], r0=0.058, seed=21, curl=-4)
    side_locks(M("Hair"), M("Hair2"), 0.78, r0=0.072, out=0.30, front=0.08, curl=True, count=3, seed=22)
    back_hair(M("Hair"), M("Hair2"), 106, 254, 20, 0.42, r0=0.1, spread=0.40, wave=0.05, seed=23, curl=False, flare=0.9)
    back_hair(M("Hair2"), M("Hair"), 128, 232, 9, 0.52, r0=0.08, spread=0.36, wave=0.04, seed=24, curl=True)
    ahoge(M("Hair"), 0.95)
    BONE = "Head"
    for side in (-1, 1):   # kẹp tóc ngôi sao
        spiky_star(f"HairStar{side}", hp(70 * side, 40, 1.14), Vector((side, -0.6, 0.4)), 0.035, 0.014, 4, M("Gold"), depth=0.012)
    # ---- thân ----
    body_base({"skin": M("Skin"), "top": M("White"), "sleeve": M("White"), "arm": M("White"), "hand": M("Skin"), "legs": M("White")})
    BONE = "Torso"
    lathe("Dress", [(0.07, 0.975), (0.14, 0.93), (0.146, 0.86), (0.13, 0.76), (0.12, 0.70)], M("White"), seg=40, ry=0.78)
    lathe("Collar", [(0.12, 0.985), (0.10, 0.955), (0.088, 0.935)], M("Gold"), seg=32, ry=0.85)
    ring("NeckTrim", (0, 0, 0.935), 0.142, 0.007, M("Gold"), scale=(1, 0.78, 1))
    for s in (-1, 1):   # đường viền vàng chạy dọc thân + hoa văn
        tube(f"FrontTrim{s}", [(0.05 * s, -0.12, 0.93), (0.07 * s, -0.122, 0.82), (0.06 * s, -0.112, 0.70)], 0.006, M("Gold"))
        tube(f"Filigree{s}", [(0.11 * s, -0.09, 0.80), (0.09 * s, -0.115, 0.77), (0.1 * s, -0.11, 0.73), (0.12 * s, -0.08, 0.745)], 0.004, M("Gold"))
    # nơ vàng to trước ngực
    bc = Vector((0, -0.13, 0.86))
    for s in (-1, 1):
        sphere(f"BowLoop{s}", bc + Vector((0.042 * s, -0.004, 0.008)), (0.042, 0.016, 0.03), M("Gold"), rot=(0, 18 * s, 0))
        sphere(f"BowLoopIn{s}", bc + Vector((0.045 * s, -0.015, 0.008)), (0.026, 0.01, 0.017), M("GoldDark"), rot=(0, 18 * s, 0))
        tube(f"BowTail{s}", [bc + Vector((0.006 * s, -0.005, -0.01)), bc + Vector((0.025 * s, -0.012, -0.06)), bc + Vector((0.034 * s, -0.008, -0.11))],
             [0.012, 0.011, 0.003], M("Gold"))
    sphere("BowKnot", bc + Vector((0, -0.01, 0.0)), (0.016, 0.013, 0.018), M("Gold"))
    BONE = "Abdomen"
    ring("Waist", (0, 0, 0.675), 0.122, 0.011, M("Gold"), scale=(1, 0.8, 1))
    ring("Waist2", (0, 0, 0.66), 0.125, 0.006, M("GoldDark"), scale=(1, 0.8, 1))
    BONE = "Hips"
    cloth("Underskirt", 0.66, 0.40, 0.12, 0.28, M("White"), seg=72, folds=16, amp=0.05, ruffle=0.05, thick=0.008, seed=3)
    cloth("Skirt", 0.67, 0.44, 0.125, 0.27, M("White"), folds=10, amp=0.08, seed=12, power=0.9, lift_front=0.02)
    cloth("SkirtHem", 0.46, 0.435, 0.255, 0.275, M("Gold"), folds=10, amp=0.08, rows=3, seed=12, thick=0.006)
    # vạt áo choàng trắng dài phía sau, viền vàng, đuôi nhọn
    cloth("CoatTail", 0.70, 0.16, 0.13, 0.36, M("White"), arc=(110, 250), seg=32, folds=6, amp=0.1, jag=0.12, jag_every=8, seed=14, thick=0.01, dyn="tail")
    cloth("CoatTailIn", 0.69, 0.19, 0.125, 0.345, M("Cream"), arc=(113, 247), seg=32, folds=6, amp=0.1, jag=0.1, jag_every=8, seed=14, thick=0.006, dyn="tail")
    cloth("CoatTailTrim", 0.19, 0.155, 0.355, 0.365, M("Gold"), arc=(110, 250), seg=32, folds=6, amp=0.1, rows=3, jag=0.12, jag_every=8, seed=14, thick=0.013, band=True, dyn="tail")
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"UpperArm.{n}"
        sphere(f"PuffSleeve{n}", (0.165 * s, 0, 0.865), (0.06, 0.058, 0.064), M("White"), rot=(0, -40 * s, 0), seg=24)
        ring(f"SleeveTrim{n}", (0.192 * s, 0, 0.825), 0.042, 0.007, M("Gold"), rot=(0, -40 * s, 0))
        BONE = f"LowerArm.{n}"
        lathe(f"Cuff{n}", [(0.032, 0.715), (0.046, 0.685), (0.046, 0.668), (0.04, 0.66)], M("White"), seg=24, center=(0.267 * s, -0.009))
        ring(f"CuffTrim{n}", (0.267 * s, -0.009, 0.672), 0.045, 0.006, M("Gold"))
        ring(f"Bracelet{n}", (0.27 * s, -0.009, 0.70), 0.033, 0.005, M("Gold"))
    boots(M("White"), top_z=0.31, cuff=True, straps=0, gold_trim=M("Gold"), cuff_m=M("Gold"))
    for s, n in ((1, "L"), (-1, "R")):
        BONE = f"LowerLeg.{n}"
        spiky_star(f"BootStar{n}", (0.09 * s, -0.05, 0.2), (0, -1, 0), 0.026, 0.01, 4, M("Gold"), depth=0.01)
        tube(f"BootLace{n}", [(0.06 * s, -0.04, 0.27), (0.09 * s, -0.052, 0.24), (0.12 * s, -0.04, 0.21)], 0.004, M("Gold"))
    # ---- gậy mặt trời ----
    BONE = "Weapon.R"
    sx, sy = -0.30, -0.035
    P0 = Vector((-0.30, -0.035, 0.61)); D = Vector((-0.2, -0.03, 1.0)).normalized()
    def at(z): return P0 + D * ((z - P0.z) / D.z)
    RD = rot_to(D)   # khung xoay theo trục gậy
    tube("Staff_Shaft", [at(0.05), at(0.8), at(1.5)], 0.014, M("Wood"), res=2)
    cone("Staff_Foot", at(-0.02), at(0.08), 0.004, 0.018, M("Gold"), bone="Weapon.R")
    for z in (0.08, 0.5, 0.98, 1.42, 1.48):
        ring(f"Staff_Band{z}", at(z), 0.017, 0.005, M("Gold"), rot=RD, bone="Weapon.R")
    tube("Staff_Neck", [at(1.44), at(1.52), at(1.56)], [0.016, 0.026, 0.02], M("Gold"), bone="Weapon.R")
    top = at(1.70)
    RS = RD @ eul((90, 0, 0))   # mặt mặt trời quay ra trước
    ring("Staff_Sun", top, 0.105, 0.017, M("Gold"), rot=RS, bone="Weapon.R", seg=40)
    ring("Staff_SunIn", top, 0.08, 0.008, M("GoldDark"), rot=RS, bone="Weapon.R", seg=32)
    R3 = RS.to_3x3()
    for k in range(12):
        a = k / 12 * math.tau
        d = R3 @ Vector((math.cos(a), math.sin(a), 0))
        L = 0.12 if k == 3 else (0.075 if k % 3 == 0 else 0.05)
        cone(f"Staff_Ray{k}", top + d * 0.11, top + d * (0.11 + L), 0.022 if k % 3 == 0 else 0.016, 0.0, M("Gold"), seg=4, scale_xy=(1, 0.5), bone="Weapon.R", smooth=False)
    nrm = R3 @ Vector((0, 0, 1))
    for k in range(4):   # gờ nhọn nhỏ hướng ra trước
        a = k / 4 * math.tau + math.pi / 4
        d = R3 @ Vector((math.cos(a), math.sin(a), 0))
        cone(f"Staff_Spur{k}", top + d * 0.1, top + d * 0.1 + nrm * 0.04, 0.012, 0.0, M("GoldDark"), seg=4, bone="Weapon.R", smooth=False)
    # Hiệu ứng: pha lê (2 chóp ghép, mặt phẳng), vòng sáng + sao trên đầu, dải sáng xoắn, lấp lánh
    bm = bmesh.new()
    rim = [bm.verts.new((math.cos(i / 8 * math.tau) * 0.072, math.sin(i / 8 * math.tau) * 0.072, 0)) for i in range(8)]
    t1 = bm.verts.new((0, 0, 0.05)); t2 = bm.verts.new((0, 0, -0.05))
    for i in range(8):
        bm.faces.new((t1, rim[i], rim[(i + 1) % 8])); bm.faces.new((t2, rim[(i + 1) % 8], rim[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(top) @ RS, verts=bm.verts)
    mk("FX_Crystal", bm, M("Crystal"), False, "Weapon.R")
    BONE = "Head"
    hc = Vector((0, 0.05, H.z + 0.47))
    ring("FX_Halo", hc, 0.30, 0.016, M("Halo"), rot=(-14, 0, 0), bone="Head", seg=48)
    ring("FX_HaloIn", hc + Vector((0, 0, -0.004)), 0.27, 0.007, M("Halo"), rot=(-14, 0, 0), bone="Head", seg=48)
    spiky_star("FX_HaloStar", hc + Vector((0, -0.29, 0.1)), (0, -1, 0.2), 0.10, 0.03, 4, M("Halo"), depth=0.03)
    spiky_star("FX_HaloStar2", hc + Vector((-0.11, -0.26, 0.08)), (0, -1, 0.2), 0.045, 0.014, 4, M("Halo"), depth=0.015)
    spiky_star("FX_HaloStar3", hc + Vector((0.11, -0.26, 0.08)), (0, -1, 0.2), 0.045, 0.014, 4, M("Halo"), depth=0.015)
    for k in range(10):   # gai sáng nhỏ quanh vòng
        a = math.radians(30 + k * 30)
        p = hc + (eul((-14, 0, 0)) @ Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 0)).to_4d()).to_3d()
        cone(f"FX_HaloSpike{k}", p, p + Vector((0, 0, 0.04 + 0.03 * (k % 2))), 0.012, 0.0, M("Halo"), seg=4, bone="Head", smooth=False)
    swirl("FX_Swirl1", M("Swirl"), turns=1.5, z0=0.1, z1=1.2, r0=0.5, r1=0.38, phase=1.0, rr=0.012)
    swirl("FX_Swirl2", M("Swirl"), turns=1.0, z0=0.3, z1=1.0, r0=0.42, r1=0.5, phase=4.0, rr=0.009)
    rnd = random.Random(5)
    for k in range(7):
        a = rnd.uniform(0, math.tau)
        spiky_star(f"FX_Sparkle{k}", (math.sin(a) * 0.5, -math.cos(a) * 0.4, rnd.uniform(0.3, 1.6)), (math.sin(a), -math.cos(a), 0), 0.03, 0.008, 4,
                   M("Sparkle"), depth=0.008, bone="Root")
    objs = finalize("Angel", arm)
    animate(arm, staff=True)
    export("Angel", arm, objs)
    preview("Angel", keys={"Happy_L": 1.0, "Happy_R": 1.0})


if __name__ == "__main__":
    which = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "all"
    jobs = {"forest": build_forest, "demon": build_demon, "angel": build_angel}
    for k, fn in jobs.items():
        if which in (k, "all"):
            fn()
    print("CHARS_OK")
