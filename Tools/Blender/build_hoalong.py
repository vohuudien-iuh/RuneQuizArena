"""Hoả Long — nhân vật chibi tạo bằng Tripo (lưới tĩnh, chưa có xương) → gắn xương + hoạt ảnh cho game.

  • Lật trái/phải để quả cầu lửa nằm ở TAY PHẢI (tay mà game dùng IK chỉ vào boss, phép tụ ở Fist.R).
  • Chuẩn hoá cao 2.0, giảm lưới còn ~30k tam giác (đủ mịn cho web / điện thoại).
  • Khung xương đặt tên giống các nhân vật Blender khác (Root, Hips, Torso, Head, UpperArm.R, Fist.R…) đặt đúng khớp
    của tư thế Tripo (chân bước, tay phải nâng lửa); trọng số tự động (bone heat) + sửa tay: lửa → Fist.R, đuôi lửa áo choàng → Cape_*.
  • Xương Cape_* (áo choàng / đuôi lửa) và Hair_* (lọn tóc) để Unity lắc bằng lò xo (SpringBones) — áo bay theo quán tính.
  • Hoạt ảnh: Idle, Run, Channel, Cast, RecieveHit, Death, Spell2 (tên khớp ClipPlayer trong game).

Chạy:  blender -b -P Tools/Blender/build_hoalong.py -- <file Tripo .fbx>
Ra:    Tools/Blender/out/chars/HoaLong.fbx, HoaLong.blend, HoaLong_sheet.png, HoaLong_weights.png, HoaLong_poses.png
"""
import bpy, math, os, sys
from mathutils import Vector, Quaternion, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_characters as bc   # noqa: E402  (dùng lại _action / mirror / trục X Y Z)
from build_characters import X, Y, Z   # noqa: E402

OUT = os.path.join(HERE, "out", "chars")
NAME = "HoaLong"
K = 2.0                     # toạ độ đo trên model cao 1.0 → nhân 2
TARGET_TRIS = 30000


def J(x, y, z):
    return Vector((x * K, y * K, z * K))


# ---- khung xương (đo trên model đã lật: tay phải -X cầm lửa, chân phải bước lên trước, nhìn về -Y) ----
BONES = [
    ("Root", J(0, 0, 0), J(0, 0, 0.075), None),
    ("Body", J(0, -0.04, 0.33), J(0, -0.04, 0.36), "Root"),
    ("Hips", J(0, -0.04, 0.33), J(0, -0.03, 0.40), "Body"),
    ("Abdomen", J(0, -0.03, 0.40), J(0, -0.025, 0.46), "Hips"),
    ("Torso", J(0, -0.025, 0.46), J(0, -0.025, 0.525), "Abdomen"),
    ("Neck", J(0, -0.025, 0.525), J(0, -0.02, 0.575), "Torso"),
    ("Head", J(0, -0.02, 0.575), J(0, 0.0, 0.95), "Neck"),
    # tay phải nâng quả cầu lửa ra trước
    ("Shoulder.R", J(-0.03, -0.03, 0.51), J(-0.10, -0.04, 0.51), "Torso"),
    ("UpperArm.R", J(-0.10, -0.04, 0.51), J(-0.165, -0.075, 0.50), "Shoulder.R"),
    ("LowerArm.R", J(-0.165, -0.075, 0.50), J(-0.22, -0.13, 0.51), "UpperArm.R"),
    ("Fist.R", J(-0.22, -0.13, 0.51), J(-0.26, -0.16, 0.535), "LowerArm.R"),
    ("Fire", J(-0.265, -0.11, 0.56), J(-0.265, -0.11, 0.70), "Fist.R"),      # quả cầu lửa (phồng to khi bùng lửa)
    # tay trái buông chéo xuống
    ("Shoulder.L", J(0.03, -0.03, 0.51), J(0.10, -0.03, 0.50), "Torso"),
    ("UpperArm.L", J(0.10, -0.03, 0.50), J(0.155, -0.02, 0.43), "Shoulder.L"),
    ("LowerArm.L", J(0.155, -0.02, 0.43), J(0.20, -0.015, 0.38), "UpperArm.L"),
    ("Fist.L", J(0.20, -0.015, 0.38), J(0.245, -0.01, 0.345), "LowerArm.L"),
    # Mẫu Tripo đứng chéo chân: cả hai chân lệch về bên phải người. Đo theo lưới: chân SAU nằm ngoài cùng bên phải (x ≈ −0,055)
    # → là chân phải; chân TRƯỚC (x ≈ −0,01) là chân trái bắt chéo sang. Sau khi gán lưới, neutral_legs() dựng lại tư thế nghỉ
    # đứng thẳng, hai chân tách hai bên.
    ("UpperLeg.L", J(0.03, -0.05, 0.32), J(-0.01, -0.125, 0.17), "Body"),
    ("LowerLeg.L", J(-0.01, -0.125, 0.17), J(-0.03, -0.165, 0.065), "UpperLeg.L"),
    ("Foot.L", J(-0.03, -0.165, 0.065), J(-0.035, -0.235, 0.02), "LowerLeg.L"),
    ("UpperLeg.R", J(-0.045, -0.02, 0.32), J(-0.055, 0.035, 0.175), "Body"),
    ("LowerLeg.R", J(-0.055, 0.035, 0.175), J(-0.05, 0.07, 0.065), "UpperLeg.R"),
    ("Foot.R", J(-0.05, 0.07, 0.065), J(-0.05, -0.01, 0.02), "LowerLeg.R"),
]
# chuỗi lò xo: (tên, cha, các điểm)
CHAINS = [
    ("Cape_C", "Torso", [J(0, 0.07, 0.47), J(0, 0.13, 0.35), J(0, 0.19, 0.22), J(0, 0.24, 0.10)]),
    ("Cape_L", "Torso", [J(0.12, 0.05, 0.45), J(0.20, 0.08, 0.33), J(0.28, 0.06, 0.20), J(0.36, 0.0, 0.06)]),
    ("Cape_R", "Torso", [J(-0.12, 0.05, 0.45), J(-0.22, 0.06, 0.35), J(-0.32, 0.03, 0.25), J(-0.40, 0.0, 0.18)]),
    ("Hair_Ahoge", "Head", [J(0, 0.0, 0.93), J(0, -0.04, 0.985), J(0, -0.09, 0.995)]),
    ("Hair_Back", "Head", [J(0, 0.17, 0.78), J(0, 0.20, 0.68), J(0, 0.19, 0.60)]),
]
FIRE_CENTER, FIRE_RADII = J(-0.265, -0.11, 0.62), J(0.10, 0.10, 0.14)


# ============================================================ lưới

def load_mesh(src):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    for o in list(bpy.context.scene.objects):
        if o.type != "MESH": bpy.data.objects.remove(o)
    o = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    o.name = o.data.name = NAME + "_Body"
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    o.parent = None
    # lật trái/phải + chuẩn hoá cao K, chân chạm z=0
    o.scale = ((-1 if MIRROR else 1) * o.scale.x * K, o.scale.y * K, o.scale.z * K)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    zs = [v.co.z for v in o.data.vertices]
    for v in o.data.vertices: v.co.z -= min(zs)
    o.data.flip_normals() if _normals_inward(o) else None
    o.data.update()
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if tris > TARGET_TRIS:
        m = o.modifiers.new("Dec", "DECIMATE"); m.ratio = TARGET_TRIS / tris; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)
    for p in o.data.polygons: p.use_smooth = True
    mat = o.data.materials[0]
    mat.name = "M_" + NAME
    print(f"[{NAME}] tris {tris} → {sum(len(p.vertices) - 2 for p in o.data.polygons)}, verts {len(o.data.vertices)}")
    return o


def _normals_inward(o):
    """Sau khi lật trục X, kiểm tra pháp tuyến có quay vào trong không (so với tâm khối)."""
    c = sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices)
    score = 0.0
    for p in list(o.data.polygons)[::50]:
        score += p.normal.dot(p.center - c)
    return score < 0


# ============================================================ xương + trọng số

def build_armature():
    data = bpy.data.armatures.new("CharacterArmature")
    arm = bpy.data.objects.new("CharacterArmature", data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for n, h, t, p in BONES:
        eb = data.edit_bones.new(n); eb.head = h; eb.tail = t
        if p: eb.parent = data.edit_bones[p]
    for name, parent, pts in CHAINS:
        prev = parent
        for j in range(len(pts) - 1):
            eb = data.edit_bones.new(f"{name}_{j}"); eb.head = pts[j]; eb.tail = pts[j + 1]
            eb.parent = data.edit_bones[prev]; prev = eb.name
    # các xương thân đều thẳng đứng hướng +Z, cùng roll 0 như nhân vật khác
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (a + ab * t - p).length


def fix_weights(o, arm):
    """Bổ sung cho bone heat: đỉnh chưa có trọng số → xương gần nhất; quả cầu lửa → Fist.R; đuôi lửa hai bên áo choàng → Cape_*."""
    bones = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}
    groups = {g.name: g for g in o.vertex_groups}
    def g(n):
        if n not in groups: groups[n] = o.vertex_groups.new(name=n)
        return groups[n]
    gidx = {g.index: g.name for g in o.vertex_groups}
    # độ sáng texture ở từng đỉnh (lửa sáng rực, tóc / áo tối)
    img = None
    for node in o.data.materials[0].node_tree.nodes:
        if node.type == "TEX_IMAGE" and "BaseColor" in (node.image.name if node.image else ""): img = node.image
    lum = {}
    if img is not None and img.size[0] > 0:
        W, H = img.size; px = img.pixels[:]
        uv = o.data.uv_layers.active.data
        for poly in o.data.polygons:
            for li in poly.loop_indices:
                vi = o.data.loops[li].vertex_index
                if vi in lum: continue
                u, v = uv[li].uv
                x = min(W - 1, max(0, int((u % 1.0) * W))); y = min(H - 1, max(0, int((v % 1.0) * H)))
                k = (y * W + x) * 4
                r, gg, b = px[k], px[k + 1], px[k + 2]
                lum[vi] = (0.3 * r + 0.59 * gg + 0.11 * b, max(r, gg, b) - min(r, gg, b))
    fixed = {"empty": 0, "fire": 0, "flame": 0}
    for v in o.data.vertices:
        p = v.co
        ws = {gidx[e.group]: e.weight for e in v.groups if e.weight > 1e-4}
        d = Vector(((p.x - FIRE_CENTER.x) / FIRE_RADII.x, (p.y - FIRE_CENTER.y) / FIRE_RADII.y, (p.z - FIRE_CENTER.z) / FIRE_RADII.z)).length
        L, S = lum.get(v.index, (0.0, 0.0))
        target = None
        if d < 1.0 and ((L > 0.45 and p.z > 0.545 * K) or (d < 0.6 and p.z > 0.58 * K)):
            target = {"Fire": 1.0}; fixed["fire"] += 1
        elif "Fire" in ws:
            ws.pop("Fire")
            target = ws or {"Fist.R": 1.0}
        elif p.z < 0.36 * K and abs(p.x) > 0.27 * K:
            side = "Cape_L" if p.x > 0 else "Cape_R"
            near = sorted((seg_dist(p, *bones[f"{side}_{j}"]), j) for j in range(3))[:2]
            (d0, j0), (d1, j1) = near
            w0 = d1 / (d0 + d1) if d0 + d1 > 1e-6 else 1.0
            target = {f"{side}_{j0}": w0, f"{side}_{j1}": 1 - w0}; fixed["flame"] += 1
        elif not ws:
            n = min(bones, key=lambda b: seg_dist(p, *bones[b]))
            target = {n: 1.0}; fixed["empty"] += 1
        if target:
            for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([v.index])
            for n, w in target.items(): g(n).add([v.index], w, "REPLACE")
    print(f"[{NAME}] sửa trọng số: {fixed}")


LEG_R = {"UpperLeg": 0.085, "LowerLeg": 0.07, "Foot": 0.075}   # bán kính ống chân (đơn vị model cao 1)


def leg_weights(o, arm):
    """Xương chân chỉ được kéo đúng ống quần + giày: đỉnh nằm trong "ống" quanh xương đùi / ống chân / bàn chân của bên nào
    thì gán cho bên đó (trộn mềm ở gối, cổ chân; trộn với Hips ở bẹn). Mọi đỉnh khác (bụng, thắt lưng, vạt áo…) bỏ hết
    trọng số chân mà bone heat lỡ gán — trước đây vạt áo trước và cả bụng đi theo chân phải nên bước chân xô cả người."""
    segs = {}
    for side in "LR":
        for part in ("UpperLeg", "LowerLeg", "Foot"):
            b = arm.data.bones[f"{part}.{side}"]
            segs[(side, part)] = (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local)
    leg_names = {f"{p}.{s}" for s in "LR" for p in ("UpperLeg", "LowerLeg", "Foot")}
    groups = {g.name: g for g in o.vertex_groups}
    def g(n):
        if n not in groups: groups[n] = o.vertex_groups.new(name=n)
        return groups[n]
    gname = {gr.index: gr.name for gr in o.vertex_groups}
    hip_z = 0.32 * K
    n_leg = n_strip = 0
    for v in o.data.vertices:
        p = v.co
        best = None
        if p.z < hip_z + 0.03 * K:
            for side in "LR":
                d = {part: seg_dist(p, *segs[(side, part)]) / (LEG_R[part] * K) for part in LEG_R}
                m = min(d.values())
                if best is None or m < best[0]: best = (m, side, d)
        ws = {gname[e.group]: e.weight for e in v.groups}
        if best is not None and best[0] < 1.0:
            _, side, d = best
            inv = {part: 1.0 / max(dd, 0.05) ** 4 for part, dd in d.items()}
            tot = sum(inv.values())
            new = {f"{part}.{side}": w / tot for part, w in inv.items() if w / tot > 0.02}
            # bẹn: trộn dần với Hips để ống quần không rách khi đùi xoay
            t = max(0.0, min(1.0, (p.z - (hip_z - 0.07 * K)) / (0.09 * K)))
            if t > 0:
                new = {k: w * (1 - t) for k, w in new.items()}
                new["Hips"] = new.get("Hips", 0) + t
            n_leg += 1
        else:
            new = {k: w for k, w in ws.items() if k not in leg_names}
            if len(new) == len(ws): continue
            if sum(new.values()) < 1e-4: new = {"Hips": 1.0}
            n_strip += 1
        for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([v.index])
        tot = sum(new.values())
        for k, w in new.items(): g(k).add([v.index], w / tot, "REPLACE")
    print(f"[{NAME}] trọng số chân: {n_leg} đỉnh thuộc chân, {n_strip} đỉnh bỏ trọng số chân thừa")
    # xương Root (dưới đất, đứng yên) không được kéo lưới: mép áo gắn vào Root bị giữ lại khi người nhún / chạy → thành gai
    if "Root" in groups:
        root = groups["Root"]; moved = 0
        for v in o.data.vertices:
            for e in v.groups:
                if e.group == root.index and e.weight > 0:
                    w = e.weight; root.remove([v.index]); g("Hips").add([v.index], w, "ADD"); moved += 1
                    break
        print(f"[{NAME}] chuyển {moved} đỉnh từ Root sang Hips")
    # dọn đỉnh lạc: mép vạt áo / đuôi lửa sát giày bị gán theo chân → khi bước bị kéo thành gai. Đỉnh có trọng số chân
    # mà quá nửa đỉnh kề không thuộc chân thì trả về theo đỉnh kề.
    nb = [[] for _ in o.data.vertices]
    for e in o.data.edges:
        a, b = e.vertices; nb[a].append(b); nb[b].append(a)
    gname = {gr.index: gr.name for gr in o.vertex_groups}
    for it in range(3):
        legw = [sum(e.weight for e in v.groups if gname[e.group] in leg_names) for v in o.data.vertices]
        fix = []
        for v in o.data.vertices:
            if legw[v.index] < 0.05 or not nb[v.index]: continue
            outside = sum(1 for j in nb[v.index] if legw[j] < 0.05)
            if outside * 2 > len(nb[v.index]): fix.append(v.index)
        for vi in fix:
            acc = {}
            for j in nb[vi]:
                if legw[j] >= 0.05: continue
                for e in o.data.vertices[j].groups:
                    acc[gname[e.group]] = acc.get(gname[e.group], 0) + e.weight
            if not acc: acc = {"Hips": 1.0}
            v = o.data.vertices[vi]
            for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([vi])
            tot = sum(acc.values())
            for k, w in acc.items(): g(k).add([vi], w / tot, "REPLACE")
        print(f"[{NAME}] dọn đỉnh lạc lần {it + 1}: {len(fix)}")
        if not fix: break
    # ngược lại: đỉnh đế giày / ống quần hơi ngoài "ống" nhưng quá nửa đỉnh kề thuộc chân → theo chân (trung bình đỉnh kề),
    # nếu không sẽ bị giữ lại khi chân dời đi và kéo thành gai
    for it in range(4):
        legw = [sum(e.weight for e in v.groups if gname[e.group] in leg_names) for v in o.data.vertices]
        fill = [v.index for v in o.data.vertices
                if legw[v.index] < 0.05 and nb[v.index] and v.co.z < 0.36 * K
                and sum(1 for j in nb[v.index] if legw[j] >= 0.05) * 2 > len(nb[v.index])]
        for vi in fill:
            acc = {}
            for j in nb[vi]:
                if legw[j] < 0.05: continue
                for e in o.data.vertices[j].groups:
                    acc[gname[e.group]] = acc.get(gname[e.group], 0) + e.weight
            v = o.data.vertices[vi]
            for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([vi])
            tot = sum(acc.values())
            for k, w in acc.items(): g(k).add([vi], w / tot, "REPLACE")
        print(f"[{NAME}] bù đỉnh chân lần {it + 1}: {len(fill)}")
        if not fill: break


NEUTRAL = {"UpperLeg.L": (0.30, -0.02, -1), "LowerLeg.L": (0.06, 0.02, -1), "Foot.L": (0.05, -1, -0.45),
           "UpperLeg.R": (-0.10, -0.02, -1), "LowerLeg.R": (-0.06, 0.02, -1), "Foot.R": (-0.05, -1, -0.45)}   # hướng xương ở dáng đứng
TOE_TWIST = {"L": 30.0, "R": 8.0}
MIRROR = True          # lật trái/phải để đạo cụ sang tay phải (tay game dùng IK); False nếu mẫu đã cầm tay phải
EQUALIZE = False       # nâng hông chân dài cho hai cổ chân ngang nhau (mẫu đứng co một chân)
CUT_STRETCH = 0.0      # > 0: cắt mặt dưới hông bị giãn quá N lần khi dựng dáng đứng   # độ, + = mũi giày quay sang +X (bên trái người)


def cut_leg_bridges(o):
    """Mặt lưới nối thẳng chân trái với chân phải (Tripo dính liền chỗ hai chân chạm nhau) → khi bước sẽ thành mảng căng → cắt bỏ."""
    import bmesh
    gname = {g.index: g.name for g in o.vertex_groups}
    def side(v):
        wl = sum(e.weight for e in v.groups if gname[e.group].endswith(".L") and ("Leg" in gname[e.group] or "Foot" in gname[e.group]))
        wr = sum(e.weight for e in v.groups if gname[e.group].endswith(".R") and ("Leg" in gname[e.group] or "Foot" in gname[e.group]))
        if max(wl, wr) < 0.3: return None
        return "L" if wl > wr else "R"
    sides = [side(v) for v in o.data.vertices]
    bm = bmesh.new(); bm.from_mesh(o.data)
    dead = [f for f in bm.faces if {sides[v.index] for v in f.verts} >= {"L", "R"}]
    bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{NAME}] cắt {len(dead)} mặt nối hai chân")


def neutral_legs(o, arm):
    """Dựng lại tư thế nghỉ: hai chân đứng thẳng dưới hông, chân trái lệch trái, chân phải lệch phải, bàn chân hướng tới trước.
    Uốn lưới theo tư thế đó rồi lấy làm tư thế gốc mới → mọi hoạt ảnh (đi, chạy…) tính từ dáng đứng chuẩn."""
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")
    target = {k: Vector(v) for k, v in NEUTRAL.items()}
    for name in ("UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R"):
        pb = arm.pose.bones[name]
        bpy.context.view_layer.update()
        M = pb.matrix.copy()
        cur = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
        q = cur.rotation_difference(target[name].normalized())
        R = q.to_matrix().to_4x4()
        pb.matrix = Matrix.Translation(M.translation) @ R @ M.to_3x3().to_4x4()
    # xoay cả ống chân quanh trục dọc để mũi giày hướng thẳng tới trước (hơi xoè ~5°):
    # đo trên lưới, giày trái của mẫu Tripo chụm vào trong ~20°, giày phải xoè ra ~10°
    for name, deg in (("UpperLeg.L", TOE_TWIST["L"]), ("UpperLeg.R", TOE_TWIST["R"])):
        pb = arm.pose.bones[name]
        bpy.context.view_layer.update()
        M = pb.matrix.copy(); h = M.translation.copy()
        pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, "Z") @ Matrix.Translation(-h) @ M
    bpy.context.view_layer.update()
    if EQUALIZE:
        # chân mẫu Tripo dài ngắn khác nhau (chân đang co dài hơn khi duỗi) → nâng khớp hông chân dài cho hai cổ chân ngang nhau
        zl, zr = (arm.pose.bones[f"Foot.{s}"].head.z for s in "LR")
        lower = "L" if zl < zr else "R"
        pb = arm.pose.bones[f"UpperLeg.{lower}"]
        M = pb.matrix.copy(); M.translation.z += abs(zl - zr); pb.matrix = M
        bpy.context.view_layer.update()
        print(f"[{NAME}] cân chân: nâng hông {lower} {abs(zl - zr) / K:.3f}")
    bpy.ops.object.mode_set(mode="OBJECT")
    # uốn lưới theo tư thế mới, lấy làm hình gốc
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    area0 = [p.area for p in o.data.polygons]
    mod = [m for m in o.modifiers if m.type == "ARMATURE"][0]
    bpy.ops.object.modifier_apply(modifier=mod.name)
    if CUT_STRETCH:
        # mảng lưới Tripo dính liền hai chân (gối chạm đùi) bị kéo giãn khi tách chân → cắt bỏ (nằm khuất dưới váy, giữa hai chân)
        import bmesh
        bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        dead = [f for f in bm.faces if f.calc_center_median().z < 0.40 * K and area0[f.index] > 1e-9
                and f.calc_area() > CUT_STRETCH * area0[f.index]]
        bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
        loose = [v for v in bm.verts if not v.link_faces]
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
        bm.to_mesh(o.data); bm.free()
        print(f"[{NAME}] cắt {len(dead)} mặt bị kéo giãn giữa hai chân")
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    m = o.modifiers.new("Armature", "ARMATURE"); m.object = arm
    # chân duỗi thẳng nên dài hơn dáng bước: nâng cả nhân vật cho đế giày chạm z = 0
    dz = -min(v.co.z for v in o.data.vertices)
    for v in o.data.vertices: v.co.z += dz
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in arm.data.edit_bones:
        eb.head.z += dz; eb.tail.z += dz
    bpy.ops.object.mode_set(mode="OBJECT")
    feet = {s: (arm.data.bones[f"Foot.{s}"].head_local.x / K) for s in "LR"}
    print(f"[{NAME}] tư thế nghỉ mới: nâng {dz / K:+.3f}, cổ chân trái x={feet['L']:+.3f}, phải x={feet['R']:+.3f}")


def bind(o, arm):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True); arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    fix_weights(o, arm)
    leg_weights(o, arm)
    # giới hạn 4 xương / đỉnh, chuẩn hoá
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    if CUT_STRETCH: cut_leg_bridges(o)
    neutral_legs(o, arm)


# ============================================================ hoạt ảnh

def fire_scale(arm, action, keys):
    """Khoá khung độ to của quả cầu lửa (xương Fire) trong một action."""
    arm.animation_data.action = bpy.data.actions[action]
    pb = arm.pose.bones["Fire"]
    for f, k in keys:
        pb.scale = (k, k, k)
        pb.keyframe_insert("scale", frame=f)
    pb.scale = (1, 1, 1)


def animate(arm):
    if "Fire" not in bc.MAIN_BONES: bc.MAIN_BONES.append("Fire")
    A = bc._action
    hold = {}   # tay phải giữ nguyên tư thế nâng lửa của Tripo

    def idle(k):
        return {"Body": {"loc": (0, 0, -0.014 * k)}, "Torso": [(X, 1.5 - 3 * k)], "Abdomen": [(X, 1 - 2 * k)],
                "Head": [(X, -1 + 3 * k), (Z, 4 * k - 2)], "Neck": [(Y, 1.5 * k)],
                "UpperArm.R": [(Y, 3 * k), (Z, 2 * k)], "LowerArm.R": [(Y, 4 * k)], "Fist.R": [(X, -4 * k)],
                "UpperArm.L": [(X, -4 * k), (Y, -3 * k)], "LowerArm.L": [(X, -6 * k)],
                "UpperLeg.R": [(X, 1.5 * k)], "UpperLeg.L": [(X, 1.5 * k)], "LowerLeg.R": [(X, -2 * k)], "LowerLeg.L": [(X, -2 * k)]}
    A(arm, "Idle", [(1, idle(0)), (31, idle(1)), (61, idle(0))])

    # chạy: 4 nhịp mỗi bước (chạm đất → hạ người → chân sau co gối vượt lên → bật lên), 16 khung một chu kỳ.
    # Góc tuyệt đối so với tư thế nghỉ đứng thẳng (đùi: + là ra trước; gối: độ gập). Bàn chân bù để gần như song song mặt đất.
    def leg(side, thigh, bend, toe=0.0):
        return {f"UpperLeg.{side}": [(X, -thigh)], f"LowerLeg.{side}": [(X, bend)],
                f"Foot.{side}": [(X, 0.75 * (thigh - bend) + toe)]}

    def runpose(r, l, z, twist, arm_l):
        lr, ll = leg("R", *r), leg("L", *l)
        return {**hold, **lr, **ll, "Body": {"loc": (0, 0, z)},
                "Hips": [(Z, -twist * 0.6)], "Torso": [(X, 12), (Z, twist)], "Head": [(X, -9), (Z, -twist * 0.7)],
                "UpperArm.R": [(Y, 4 + 3 * z / 0.05)], "LowerArm.R": [(Y, 3)],
                "UpperArm.L": [(X, -arm_l), (Y, -10)], "LowerArm.L": [(X, -25 - max(0, arm_l) * 0.4)]}

    contact_r = runpose((30, 10), (-30, 25), 0.0, 8, 32)
    down_r = runpose((18, 35), (-38, 55), -0.05, 6, 24)
    pass_r = runpose((0, 20), (15, 95), -0.01, 0, 0)
    up_r = runpose((-25, 5), (40, 60), 0.055, -6, -24)
    contact_l = runpose((-30, 25), (30, 10), 0.0, -8, -32)
    down_l = runpose((-38, 55), (18, 35), -0.05, -6, -24)
    pass_l = runpose((15, 95), (0, 20), -0.01, 0, 0)
    up_l = runpose((40, 60), (-25, 5), 0.055, 6, 24)
    A(arm, "Run", [(1, contact_r), (3, down_r), (5, pass_r), (7, up_r),
                   (9, contact_l), (11, down_l), (13, pass_l), (15, up_l), (17, contact_r)])

    # niệm phép (người chơi đang vẽ): bay nhẹ, tay lửa nâng cao, tay trái dang ra
    def chan(k):
        return {"Body": {"loc": (0, 0, 0.03 + 0.03 * k)}, "Torso": [(X, -5)], "Head": [(X, -6)],
                "UpperArm.R": [(Y, 22 + 4 * k), (Z, 8)], "LowerArm.R": [(Y, 10)], "Fist.R": [(X, -10)],
                "UpperArm.L": [(Y, -55 - 6 * k), (X, -15)], "LowerArm.L": [(Y, -15), (X, -10)],
                "UpperLeg.R": [(X, 10 - 4 * k)], "LowerLeg.R": [(X, 16 + 6 * k)], "UpperLeg.L": [(X, -8)], "LowerLeg.L": [(X, 22)]}
    A(arm, "Channel", [(1, chan(0)), (19, chan(1)), (37, chan(0))])

    # ra chiêu: kéo quả cầu lửa ra sau rồi phóng tới trước
    A(arm, "Cast", [(1, {**hold}),
                    (6, {"Torso": [(X, -6), (Z, -16)], "Head": [(Z, 8)], "UpperArm.R": [(Z, -35), (Y, 14)], "LowerArm.R": [(Z, -20)],
                         "UpperArm.L": [(X, -20), (Y, -20)], "Body": {"loc": (0, 0.02, 0)}}),
                    (11, {"Torso": [(X, 12), (Z, 14)], "Head": [(Z, -6), (X, -4)], "UpperArm.R": [(Z, 40), (Y, 6)], "LowerArm.R": [(Z, 25)],
                          "Fist.R": [(X, -15)], "UpperArm.L": [(X, 25), (Y, -25)], "UpperLeg.R": [(X, -8)], "UpperLeg.L": [(X, 10)],
                          "Body": {"loc": (0, -0.05, -0.02)}}),
                    (19, {"Torso": [(X, 4)], "UpperArm.R": [(Z, 10)], "Body": {"loc": (0, 0, 0)}})])

    A(arm, "RecieveHit", [(1, {**hold}),
                          (4, {"Torso": [(X, -18)], "Head": [(X, -16)], "Body": {"loc": (0, 0.06, -0.01)},
                               "UpperArm.R": [(Y, 25), (Z, -15)], "UpperArm.L": [(Y, -30), (X, -20)], "LowerArm.L": [(X, -30)]}),
                          (13, {**hold})])

    A(arm, "Death", [(1, {**hold}),
                     (9, {"Torso": [(X, -20)], "Head": [(X, -20)], "LowerLeg.R": [(X, 20)], "LowerLeg.L": [(X, 20)],
                          "UpperArm.R": [(Y, -40)], "UpperArm.L": [(Y, -30)]}),
                     (31, {"Root": [(X, -86)], "Torso": [(X, -6)], "Head": [(X, -10)], "UpperArm.R": [(Y, -70)], "UpperArm.L": [(Y, -60)],
                           "UpperLeg.R": [(X, 25)], "LowerLeg.L": [(X, 8)]})])

    # mừng thắng: nhún, nhảy lên, giơ cao quả cầu lửa
    jump = {"Body": {"loc": (0, 0, 0.16)}, "Torso": [(X, -8)], "Head": [(X, -12)], "UpperArm.R": [(Y, 40), (Z, -35)], "LowerArm.R": [(Y, 15)],
            "UpperArm.L": [(Y, -75)], "LowerArm.L": [(Y, -20)], "UpperLeg.R": [(X, 20)], "LowerLeg.R": [(X, 40)], "UpperLeg.L": [(X, -10)], "LowerLeg.L": [(X, 45)]}
    crouch = {"Body": {"loc": (0, 0, -0.06)}, "Torso": [(X, 12)], "UpperLeg.R": [(X, -25)], "LowerLeg.R": [(X, 45)],
              "UpperLeg.L": [(X, -25)], "LowerLeg.L": [(X, 45)], "UpperArm.L": [(X, 20)]}
    A(arm, "Spell2", [(1, {}), (7, crouch), (14, jump), (22, {**jump, "Body": {"loc": (0, 0, 0.12)}}), (30, crouch), (38, {})])

    # động tác đặc trưng ở sảnh: ôm lửa vào ngực rồi giơ cao, ngọn lửa bùng to lên rồi thu lại
    gather = {"Body": {"loc": (0, 0, -0.03)}, "Torso": [(X, 8)], "Head": [(X, 6)], "UpperArm.R": [(Z, -30), (Y, -8)], "LowerArm.R": [(Z, -25)],
              "UpperArm.L": [(X, -15), (Y, -10)], "LowerArm.L": [(X, -30)], "UpperLeg.R": [(X, -6)], "LowerLeg.R": [(X, 10)]}
    burst = {"Body": {"loc": (0, 0, 0.05)}, "Torso": [(X, -8), (Z, -6)], "Head": [(X, -12), (Z, -8)], "Neck": [(X, -4)],
             "UpperArm.R": [(Y, 22), (Z, 18)], "LowerArm.R": [(Y, 10), (Z, 12)], "Fist.R": [(X, -12)],
             "Fire": {"loc": (-0.32, -0.22, 0.14)},
             "UpperArm.L": [(Y, -55), (X, 10)], "LowerArm.L": [(Y, -20)], "UpperLeg.L": [(X, 6)], "LowerLeg.L": [(X, 8)]}
    hold_b = {**burst, "Body": {"loc": (0, 0, 0.035)}, "Head": [(X, -9), (Z, -4)]}
    A(arm, "Special", [(1, {}), (10, gather), (16, gather), (22, burst), (40, hold_b), (52, {**idle(0.5)}), (62, {})])
    fire_scale(arm, "Special", [(1, 1.0), (10, 0.75), (16, 0.7), (20, 1.6), (23, 2.0), (28, 1.75), (33, 1.95), (40, 1.8), (50, 1.15), (62, 1.0)])
    # lửa cháy phập phồng nhẹ khi đứng / chạy / niệm phép
    fire_scale(arm, "Idle", [(1, 1.0), (16, 1.08), (31, 0.96), (46, 1.06), (61, 1.0)])
    fire_scale(arm, "Run", [(1, 1.0), (5, 1.06), (9, 0.97), (13, 1.06), (17, 1.0)])
    fire_scale(arm, "Channel", [(1, 1.15), (10, 1.3), (19, 1.2), (28, 1.32), (37, 1.15)])
    fire_scale(arm, "Cast", [(1, 1.0), (6, 1.3), (11, 1.6), (19, 1.0)])

    arm.animation_data.action = None
    bc._pose(arm, {})


# ============================================================ xuất + ảnh kiểm tra

def export(arm, o):
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True); o.select_set(True)
    for ob in bpy.context.scene.objects:          # mảnh hào quang bay quanh người (không gắn xương)
        if ob.name.startswith("Aura_"): ob.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, use_armature_deform_only=True,
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", path_mode="STRIP", embed_textures=False)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, NAME + ".blend"), copy=True)


def _camera(yaw, center, dist, ortho=None):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new("cam")
    if ortho: cam.type = "ORTHO"; cam.ortho_scale = ortho
    co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co)
    a = math.radians(yaw)
    co.location = center + Vector((math.sin(a) * dist, -math.cos(a) * dist, 0.15))
    co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = co
    return co


def render_views(path, views, color_type="TEXTURE", frames=None, arm=None):
    """Ghép nhiều ảnh nhỏ thành 1 tấm (dùng compositor đơn giản: render từng ảnh rồi dán bằng pixel)."""
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading; sh.light = os.environ.get("RMM_LIGHT", "STUDIO"); sh.color_type = color_type
    sc.render.resolution_x = 520; sc.render.resolution_y = 620
    sc.render.film_transparent = False
    if sc.world is None: sc.world = bpy.data.worlds.new("w")
    sc.world.color = (0.18, 0.18, 0.2)
    tiles = []
    center = Vector((0, 0, 1.0))
    for i, (yaw, action, frame) in enumerate(views):
        if arm is not None:
            if action:
                arm.animation_data.action = bpy.data.actions[action]
                sc.frame_set(frame)
            else:
                arm.animation_data.action = None; bc._pose(arm, {})
        co = _camera(yaw, center, 6.0, ortho=2.6)
        tmp = path + f".tile{i}.png"
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        tiles.append(tmp)
        bpy.data.objects.remove(co)
    # dán ngang
    imgs = [bpy.data.images.load(t) for t in tiles]
    W, H = imgs[0].size
    out = bpy.data.images.new("sheet", W * len(imgs), H)
    px = [0.0] * (W * len(imgs) * H * 4)
    for k, im in enumerate(imgs):
        src = im.pixels[:]
        for y in range(H):
            row = src[y * W * 4:(y + 1) * W * 4]
            start = (y * W * len(imgs) + k * W) * 4
            px[start:start + W * 4] = row
    out.pixels = px
    out.filepath_raw = path; out.file_format = "PNG"; out.save()
    for t in tiles: os.remove(t)


def weight_colors(o):
    """Tô màu đỉnh theo xương nặng nhất để soát trọng số."""
    import colorsys
    names = [g.name for g in o.vertex_groups]
    col = o.data.color_attributes.new("W", "BYTE_COLOR", "POINT")
    for v in o.data.vertices:
        best = max(v.groups, key=lambda e: e.weight, default=None)
        if best is None: c = (0, 0, 0)
        else:
            h = (names.index(o.vertex_groups[best.group].name) * 0.137) % 1.0
            c = colorsys.hsv_to_rgb(h, 0.85, 1.0)
        col.data[v.index].color = (*c, 1)
    o.data.color_attributes.active_color = col


def main():
    src = sys.argv[sys.argv.index("--") + 1]
    o = load_mesh(src)
    arm = build_armature()
    bind(o, arm)
    animate(arm)
    export(arm, o)
    arm.animation_data_create() if arm.animation_data is None else None
    render_views(os.path.join(OUT, NAME + "_sheet.png"), [(0, None, 1), (-38, None, 1), (90, None, 1), (180, None, 1)], arm=arm)
    render_views(os.path.join(OUT, NAME + "_poses.png"),
                 [(-30, "Idle", 31), (-60, "Run", 1), (-60, "Run", 10), (-30, "Channel", 19)], arm=arm)
    render_views(os.path.join(OUT, NAME + "_poses2.png"),
                 [(-30, "Cast", 11), (-30, "Special", 13), (-30, "Special", 23), (0, "Run", 1), (0, "Run", 9)], arm=arm)
    from collections import Counter
    dom = Counter(o.vertex_groups[max(v.groups, key=lambda e: e.weight).group].name for v in o.data.vertices if v.groups)
    print("DOMINANT", sorted(dom.items(), key=lambda kv: -kv[1]))
    weight_colors(o)
    render_views(os.path.join(OUT, NAME + "_weights.png"), [(0, None, 1), (90, None, 1), (180, None, 1)], color_type="VERTEX", arm=arm)
    print("HOALONG_OK")


if __name__ == "__main__":
    main()
