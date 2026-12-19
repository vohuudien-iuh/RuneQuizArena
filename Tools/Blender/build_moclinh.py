"""Mộc Linh — cô tiên rừng chibi tạo bằng Tripo (lưới tĩnh) → gắn xương + hoạt ảnh. Dùng chung quy trình của build_hoalong.py:
lật trái/phải (gậy sang TAY PHẢI để game IK chỉ vào boss), chuẩn hoá cao 2.0, giảm còn ~30k tam giác, bone heat + sửa tay,
ống chân riêng từng bên, dựng lại dáng đứng thẳng hai chân tách hai bên, mũi giày thẳng.

Riêng Mộc Linh:
  • Gậy gỗ + quả cầu lá là một khối cứng theo xương Weapon.R (con của Fist.R); xương StaffTip ở đỉnh để game đặt đốm sáng phép.
  • Tóc dài hai bên + sau lưng (Hair_*), vạt váy (Cape_*) lắc bằng lò xo trong Unity.
  • Động tác đặc trưng (Special): nhảy xoay một vòng, giơ gậy lên trời.

Chạy:  blender -b -P Tools/Blender/build_moclinh.py -- <file Tripo .fbx>
"""
import os, sys
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_hoalong as H          # noqa: E402
import build_characters as bc      # noqa: E402
from build_characters import X, Y, Z   # noqa: E402

J = H.J
H.NAME = "MocLinh"

# ---- đo trên lưới đã lật (nhìn về -Y; +X là bên trái người) ----
H.BONES = [
    ("Root", J(0, 0, 0), J(0, 0, 0.075), None),
    ("Body", J(0, -0.03, 0.36), J(0, -0.03, 0.39), "Root"),
    ("Hips", J(0, -0.03, 0.36), J(0, -0.03, 0.42), "Body"),
    ("Abdomen", J(0, -0.03, 0.42), J(0, -0.03, 0.47), "Hips"),
    ("Torso", J(0, -0.03, 0.47), J(0, -0.03, 0.53), "Abdomen"),
    ("Neck", J(0, -0.03, 0.53), J(0, -0.025, 0.58), "Torso"),
    ("Head", J(0, -0.025, 0.58), J(0, 0.0, 0.95), "Neck"),
    # tay phải cầm gậy
    ("Shoulder.R", J(-0.03, -0.03, 0.50), J(-0.10, -0.03, 0.50), "Torso"),
    ("UpperArm.R", J(-0.10, -0.03, 0.50), J(-0.18, -0.08, 0.45), "Shoulder.R"),
    ("LowerArm.R", J(-0.18, -0.08, 0.45), J(-0.228, -0.12, 0.51), "UpperArm.R"),
    ("Fist.R", J(-0.228, -0.12, 0.51), J(-0.25, -0.14, 0.53), "LowerArm.R"),
    ("Weapon.R", J(-0.25, -0.14, 0.53), J(-0.30, -0.165, 0.76), "Fist.R"),
    ("StaffTip", J(-0.31, -0.17, 0.80), J(-0.32, -0.17, 0.86), "Weapon.R"),
    # tay trái xoè lòng bàn tay
    ("Shoulder.L", J(0.03, -0.03, 0.50), J(0.10, -0.03, 0.50), "Torso"),
    ("UpperArm.L", J(0.10, -0.03, 0.50), J(0.132, -0.07, 0.452), "Shoulder.L"),
    ("LowerArm.L", J(0.132, -0.07, 0.452), J(0.216, -0.11, 0.416), "UpperArm.L"),
    ("Fist.L", J(0.216, -0.11, 0.416), J(0.25, -0.13, 0.41), "LowerArm.L"),
    # chân phải đứng, chân trái co lên (gối ra trước, giày treo)
    ("UpperLeg.R", J(-0.04, -0.03, 0.34), J(-0.02, -0.04, 0.20), "Body"),
    ("LowerLeg.R", J(-0.02, -0.04, 0.20), J(-0.01, -0.03, 0.085), "UpperLeg.R"),
    ("Foot.R", J(-0.01, -0.03, 0.085), J(-0.01, -0.09, 0.02), "LowerLeg.R"),
    ("UpperLeg.L", J(0.03, -0.03, 0.34), J(0.0, -0.19, 0.22), "Body"),
    ("LowerLeg.L", J(0.0, -0.19, 0.22), J(0.05, -0.075, 0.125), "UpperLeg.L"),
    ("Foot.L", J(0.05, -0.075, 0.125), J(0.055, -0.095, 0.065), "LowerLeg.L"),
]
H.CHAINS = [
    ("Hair_L", "Head", [J(0.18, 0.05, 0.70), J(0.27, 0.08, 0.56), J(0.33, 0.06, 0.42)]),
    ("Hair_R", "Head", [J(-0.18, 0.05, 0.70), J(-0.25, 0.08, 0.56), J(-0.28, 0.06, 0.45)]),
    ("Hair_Back", "Head", [J(0, 0.15, 0.72), J(0, 0.20, 0.56), J(0, 0.20, 0.42)]),
    ("Hair_Ahoge", "Head", [J(0, -0.02, 0.93), J(0, -0.06, 0.975), J(0, -0.10, 0.98)]),
    ("Cape_L", "Hips", [J(0.08, 0.0, 0.42), J(0.18, 0.03, 0.28), J(0.24, 0.02, 0.14)]),
    ("Cape_R", "Hips", [J(-0.08, 0.0, 0.42), J(-0.18, 0.03, 0.28), J(-0.24, 0.02, 0.14)]),
    ("Cape_C", "Hips", [J(0, 0.08, 0.42), J(0, 0.12, 0.28), J(0, 0.14, 0.15)]),
]
H.NEUTRAL = {"UpperLeg.L": (0.14, -0.02, -1), "LowerLeg.L": (0.04, 0.02, -1), "Foot.L": (0.05, -1, -0.45),
             "UpperLeg.R": (-0.10, -0.02, -1), "LowerLeg.R": (-0.04, 0.02, -1), "Foot.R": (-0.05, -1, -0.45)}
H.TOE_TWIST = {"L": 4.0, "R": 22.0}     # đo mũi giày: trái gần thẳng, phải xoè ~13°
H.EQUALIZE = True
H.CUT_STRETCH = 3.0

PROP_BONE = "Weapon.R"   # xương nhận gậy / đạo cụ cứng theo tay ("Fire" để đạo cụ phồng to được như lửa Hoả Long)
STAFF_A, STAFF_B, STAFF_R = J(-0.12, -0.11, 0.03), J(-0.32, -0.17, 0.86), 0.04 * H.K   # thân gậy
ORB_C, ORB_R = J(-0.31, -0.17, 0.78), 0.10 * H.K                                     # quả cầu lá ở đầu gậy


def fix_weights(o, arm):
    """Gậy + quả cầu → Weapon.R (cứng theo tay); đỉnh chưa có trọng số → xương gần nhất."""
    bones = {b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in arm.data.bones}
    groups = {g.name: g for g in o.vertex_groups}
    def g(n):
        if n not in groups: groups[n] = o.vertex_groups.new(name=n)
        return groups[n]
    n_staff = n_empty = 0
    # bàn tay phải nằm trong thân gậy: không lấy vùng sát nắm tay (giữ cho Fist.R)
    fist = bones["Fist.R"][0]
    for v in o.data.vertices:
        p = v.co
        in_staff = (STAFF_R > 0 and H.seg_dist(p, STAFF_A, STAFF_B) < STAFF_R) or (p - ORB_C).length < ORB_R
        if in_staff and (p - fist).length > 0.035 * H.K:
            for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([v.index])
            g(PROP_BONE).add([v.index], 1.0, "REPLACE"); n_staff += 1
        elif not v.groups:
            n = min(bones, key=lambda b: H.seg_dist(p, *bones[b]))
            g(n).add([v.index], 1.0, "REPLACE"); n_empty += 1
        else:
            # thân gậy bone heat gán cho nắm tay: xa bàn tay mà gần đường gậy → cũng là gậy
            gname = {gr.index: gr.name for gr in o.vertex_groups}
            best = max(v.groups, key=lambda e: e.weight)
            if STAFF_R > 0 and gname[best.group] in ("Fist.R", "LowerArm.R") and (p - fist).length > 0.06 * H.K \
                    and H.seg_dist(p, STAFF_A, STAFF_B) < 2.2 * STAFF_R:
                for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([v.index])
                g(PROP_BONE).add([v.index], 1.0, "REPLACE"); n_staff += 1
    if "StaffTip" in groups: o.vertex_groups.remove(groups["StaffTip"])
    print(f"[{H.NAME}] gậy: {n_staff} đỉnh, đỉnh trống: {n_empty}")
    cut_staff_bridges(o)


def cut_staff_bridges(o):
    """Tripo dính liền gậy với tóc / làn khí / vạt váy → khi gậy chuyển động các mặt nối bị kéo thành thanh dài → cắt bỏ,
    rồi dọn mảnh vụn nhỏ lơ lửng."""
    import bmesh
    gname = {g.index: g.name for g in o.vertex_groups}
    hand = {PROP_BONE, "Fist.R", "LowerArm.R"}
    def kind(v):
        best = max(v.groups, key=lambda e: e.weight, default=None)
        if best is None: return "other"
        n = gname[best.group]
        return "staff" if n == PROP_BONE else ("hand" if n in hand else "other")
    kinds = [kind(v) for v in o.data.vertices]
    bm = bmesh.new(); bm.from_mesh(o.data)
    dead = [f for f in bm.faces if {kinds[v.index] for v in f.verts} >= {"staff", "other"}]
    bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] cắt {len(dead)} mặt nối gậy với tóc / váy")


def dump_glow_uv(o):
    """Ghi tam giác UV của quả cầu lá (đỉnh gậy) → prep_hoalong_textures.py chỉ cho vùng đó phát sáng (tóc, lá cũng xanh nhạt)."""
    import json
    uv = o.data.uv_layers.active.data
    tris = []
    for poly in o.data.polygons:
        if (poly.center - ORB_C).length < ORB_R * 1.1:
            pts = [tuple(uv[li].uv) for li in poly.loop_indices]
            for k in range(1, len(pts) - 1): tris.append([pts[0], pts[k], pts[k + 1]])
    with open(os.path.join(H.OUT, H.NAME + "_glow_uv.json"), "w") as f: json.dump(tris, f)
    print(f"[{H.NAME}] vùng phát sáng: {len(tris)} tam giác UV")


AURA_MODE = "grow"      # "grow": lọc màu xanh vàng nhạt + lan từ chỗ xa thân (dải hào quang dính liền thân); "islands": mảnh rời nhạt màu
AURA_HEAD = (0, 0.03, 0.74)
AURA_TEST = lambda r, g, b, lum: False     # mode "both": màu của dải hào quang
AURA_KEEP = []                              # mode "both": (tâm, bán kính) vùng giữ lại (đạo cụ, đầu…)
AURA_SEED_RAD = 0.30
AURA_TEST_LOW = None       # mode "both": màu (nhạt hơn) chỉ áp cho vùng sát đất
AURA_SEED_LOW = 0.0        # mode "both": mặt hợp màu nằm sát đất (dưới độ cao này) cũng là hào quang (dải băng dính vào giày)


def _face_colors(o):
    import math
    bsdf = [n for n in o.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED"][0]
    img = bsdf.inputs["Base Color"].links[0].from_node.image
    W, Hh = img.size; px = img.pixels[:]; uv = o.data.uv_layers.active.data
    out = []
    for p in o.data.polygons:
        acc = [0, 0, 0]
        for l in p.loop_indices:
            u, v = uv[l].uv; k = (min(Hh - 1, int((v % 1) * Hh)) * W + min(W - 1, int((u % 1) * W))) * 4
            acc[0] += px[k]; acc[1] += px[k + 1]; acc[2] += px[k + 2]
        out.append(tuple(a / len(p.loop_indices) for a in acc))
    return out


def aura_faces(o):
    """Các dải hào quang / làn khí lượn quanh người: Tripo dựng thành tấm đặc trông như miếng nhựa → tách vật liệu riêng
    (Unity vẽ trong suốt cộng sáng)."""
    import math
    K = H.K
    cols = _face_colors(o)
    lum = [0.3 * r + 0.59 * g + 0.11 * b for r, g, b in cols]
    edge_faces = {}
    for p in o.data.polygons:
        for ek in p.edge_keys: edge_faces.setdefault(ek, []).append(p.index)
    def grow(seeds, cand):
        sel = set(seeds); stack = list(seeds)
        while stack:
            f = stack.pop()
            for ek in o.data.polygons[f].edge_keys:
                for g2 in edge_faces[ek]:
                    if g2 in cand and g2 not in sel: sel.add(g2); stack.append(g2)
        return sel
    if AURA_MODE == "color":
        # xoá hết: mọi mặt mang màu hào quang (bất kể dính liền thân) trừ vùng giữ lại
        def kept(p): return any((p.center - Vector(c) * K).length < r * K for c, r in AURA_KEEP)
        return {p.index for p in o.data.polygons if AURA_TEST(*cols[p.index], lum[p.index]) and not kept(p)}
    if AURA_MODE == "both":
        # mảnh rời có màu hào quang (trừ đạo cụ cầm tay) + phần dính liền thân: lọc màu, lan từ chỗ xa thân
        everything = set(range(len(o.data.polygons)))
        comps, seen = [], set()
        for f in everything:
            if f in seen: continue
            c = grow([f], everything); seen |= c; comps.append(c)
        comps.sort(key=len, reverse=True)
        def kept(p): return any((p.center - Vector(c) * K).length < r * K for c, r in AURA_KEEP)
        sel = set()
        for c in comps[1:]:
            hits = sum(1 for f in c if AURA_TEST(*cols[f], lum[f]))
            if hits > 0.5 * len(c) and not any(kept(o.data.polygons[f]) for f in c): sel |= c
        main = comps[0]
        cand, seeds = set(), []
        for f in main:
            p = o.data.polygons[f]
            low = AURA_TEST_LOW is not None and p.center.z < AURA_SEED_LOW * K and AURA_TEST_LOW(*cols[f], lum[f])
            if not (AURA_TEST(*cols[f], lum[f]) or low) or kept(p): continue
            cand.add(f)
            c0 = p.center / K
            if math.hypot(c0.x, c0.y) > AURA_SEED_RAD or c0.y > 0.22 or c0.z < AURA_SEED_LOW: seeds.append(f)
        return sel | grow(seeds, cand)
    if AURA_MODE == "islands":
        everything = set(range(len(o.data.polygons)))
        comps, seen = [], set()
        for f in everything:
            if f in seen: continue
            c = grow([f], everything); seen |= c; comps.append(c)
        comps.sort(key=len, reverse=True)
        sel = set()
        for c in comps[1:]:
            if sum(lum[f] for f in c) / len(c) > 0.85 and len(c) > 20: sel |= c
        return sel
    head = Vector(AURA_HEAD) * K
    cand, seeds = set(), []
    for p in o.data.polygons:
        r, g, b = cols[p.index]
        c0 = p.center / K
        lime = lum[p.index] > 0.60 and g >= r - 0.03 and b < g - 0.10
        # đoạn hào quang màu trắng nằm sau lưng (tay áo, váy lót trắng thì ở trước / dưới nên không dính)
        white_back = lum[p.index] > 0.75 and max(r, g, b) - min(r, g, b) < 0.18 and c0.y > 0.10 and 0.30 < c0.z < 0.78
        if not (lime or white_back): continue
        rad = math.hypot(c0.x, c0.y)
        behind = c0.y > 0.16          # vòng hào quang sau gáy được lấy; vùng đầu phía trước (tóc mái) thì chặn
        if (p.center - ORB_C).length < 0.13 * K: continue
        if not behind and ((p.center - head).length < 0.33 * K or (c0.z > 0.60 and rad < 0.30)): continue
        cand.add(p.index)
        if (rad > 0.28 and c0.z < 0.7) or (behind and c0.y > 0.24): seeds.append(p.index)
    return grow(seeds, cand)


def fix_hair_face(o, arm):
    """Mặt / hộp sọ chỉ theo xương Head: bone heat lỡ chia một phần da mặt cho xương tóc lò xo (Hair_*) → khi xoay người tóc
    lắc làm mặt méo theo. Đỉnh nằm trong khối đầu (trừ phần tóc xoã xa) bỏ trọng số Hair_*, dồn về Head."""
    K = H.K
    hb = arm.data.bones["Head"]
    head0, head1 = arm.matrix_world @ hb.head_local, arm.matrix_world @ hb.tail_local
    center = head0 + (head1 - head0) * 0.42
    R = (head1 - head0).length * 0.48
    groups = {g.name: g for g in o.vertex_groups}
    gname = {g.index: g.name for g in o.vertex_groups}
    if "Head" not in groups: return
    moved = 0
    for v in o.data.vertices:
        d = (v.co - center).length
        if d > R: continue
        hw = [(e.group, e.weight) for e in v.groups if gname[e.group].startswith("Hair_")]
        if not hw: continue
        # gần tâm đầu (mặt, trán, sọ) bỏ hẳn; vành ngoài giảm dần để tóc vẫn mềm
        keep = max(0.0, min(1.0, (d - 0.75 * R) / (0.25 * R)))
        for gi, w in hw:
            nw = w * keep
            if nw < 1e-3: o.vertex_groups[gi].remove([v.index])
            else: o.vertex_groups[gi].add([v.index], nw, "REPLACE")
            groups["Head"].add([v.index], w - nw, "ADD")
        moved += 1
    print(f"[{H.NAME}] mặt / sọ không theo tóc lò xo: {moved} đỉnh")
    lock_face(o, arm)


def lock_face(o, arm):
    """Mặt phía trước (má, mắt, miệng, cằm) chỉ theo xương Head — bone heat còn chia má cho xương tóc, vai, cánh tay
    nên tóc lắc / tay cử động là má rung theo. Khối elip theo kích thước xương đầu; sát cổ thì trộn dần với Neck."""
    K = H.K
    hb = arm.data.bones["Head"]
    h0, h1 = arm.matrix_world @ hb.head_local, arm.matrix_world @ hb.tail_local
    L = (h1 - h0).length
    c = Vector((h0.x, h0.y, h0.z + 0.30 * L))
    rx, ry, rz = 0.56 * L, 0.60 * L, 0.34 * L
    groups = {g.name: g for g in o.vertex_groups}
    for n in ("Head", "Neck"):
        if n not in groups: groups[n] = o.vertex_groups.new(name=n)
    n_lock = 0
    for v in o.data.vertices:
        d = v.co - c
        if d.y > 0.02 * K: continue                      # chỉ nửa trước của đầu
        q = (d.x / rx) ** 2 + (d.y / ry) ** 2 + (d.z / rz) ** 2
        if q > 1.0: continue
        # sát mép elip trộn nhẹ với trọng số cũ để không có đường gãy
        edge = max(0.0, min(1.0, (q - 0.8) / 0.2))
        old = {o.vertex_groups[e.group].name: e.weight for e in v.groups}
        neck = max(0.0, min(1.0, (h0.z + 0.06 * L - v.co.z) / (0.12 * L)))
        new = {"Head": (1 - neck), "Neck": neck}
        mix = {}
        for k2, w in new.items(): mix[k2] = mix.get(k2, 0) + w * (1 - edge)
        for k2, w in old.items(): mix[k2] = mix.get(k2, 0) + w * edge
        for gi in [e.group for e in v.groups]: o.vertex_groups[gi].remove([v.index])
        tot = sum(mix.values()) or 1.0
        for k2, w in mix.items():
            if w / tot > 1e-3: groups[k2].add([v.index], w / tot, "REPLACE")
        n_lock += 1
    print(f"[{H.NAME}] khoá mặt theo đầu: {n_lock} đỉnh")


def remove_aura(o):
    """Bỏ hẳn dải hào quang (đã thử vẽ trong suốt nhưng vẫn rối mắt) → xoá các mặt đó khỏi lưới."""
    import bmesh
    sel = aura_faces(o)
    if not sel: return
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sel], context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] xoá {len(sel)} mặt hào quang")
    # mảnh rời nhỏ sáng màu còn sót của dải hào quang
    cols = _face_colors(o)
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    seen, dead = set(), []
    for f in bm.faces:
        if f.index in seen: continue
        comp, stack = [], [f]; seen.add(f.index)
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.edges:
                for y in e.link_faces:
                    if y.index not in seen: seen.add(y.index); stack.append(y)
        L = sum(0.3 * cols[x.index][0] + 0.59 * cols[x.index][1] + 0.11 * cols[x.index][2] for x in comp) / len(comp)
        if len(comp) < 300 and L > 0.72: dead += comp
    bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] xoá {len(dead)} mặt mảnh sáng còn sót")


AURA_ACTION = "remove"  # "orbit": tách thành mảnh bay vòng quanh người (Unity AuraOrbit, chỉ Băng Tâm); "remove": xoá


def extract_aura(o, arm):
    """Tách dải hào quang / tinh thể bay thành mảnh riêng (không gắn xương) để Unity cho bay vòng quanh người như vệ tinh.
    Mảnh lớn che sau lưng (quay vòng sẽ che mặt) → Aura_Sway_* chỉ đung đưa; còn lại Aura_Orbit_*; mảnh vụn gộp chung."""
    import bmesh, math
    K = H.K
    sel = set(aura_faces(o))
    if not sel: return []
    # mảnh nhỏ sáng màu còn dính lại trên thân sau khi tách cũng là hào quang
    cols = _face_colors(o)
    edge_faces = {}
    for p in o.data.polygons:
        for ek in p.edge_keys: edge_faces.setdefault(ek, []).append(p.index)
    rest = set(range(len(o.data.polygons))) - sel
    seen = set()
    for f in list(rest):
        if f in seen: continue
        comp, stack = [f], [f]; seen.add(f)
        while stack:
            x = stack.pop()
            for ek in o.data.polygons[x].edge_keys:
                for y in edge_faces[ek]:
                    if y in rest and y not in seen: seen.add(y); stack.append(y); comp.append(y)
        L = sum(0.3 * cols[x][0] + 0.59 * cols[x][1] + 0.11 * cols[x][2] for x in comp) / len(comp)
        if len(comp) < 300 and L > 0.6: sel |= set(comp)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.duplicate()
    a = bpy.context.active_object
    def keep_only(ob, faces, invert):
        bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
        dead = [bm.faces[i] for i in range(len(bm.faces)) if (i in faces) != invert]
        bmesh.ops.delete(bm, geom=dead, context="FACES_ONLY")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.to_mesh(ob.data); bm.free()
    keep_only(o, sel, invert=False)        # thân: bỏ các mặt hào quang
    keep_only(a, sel, invert=True)         # bản sao: chỉ giữ hào quang
    a.vertex_groups.clear()
    for m in list(a.modifiers): a.modifiers.remove(m)
    mat = o.data.materials[0].copy(); mat.name = f"M_{H.NAME}_Aura"
    a.data.materials.clear(); a.data.materials.append(mat)
    a.parent = arm
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = a; a.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="LOOSE"); bpy.ops.object.mode_set(mode="OBJECT")
    pieces = [ob for ob in bpy.context.selected_objects]
    tiny = [ob for ob in pieces if len(ob.data.polygons) < 40]
    if len(tiny) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for ob in tiny: ob.select_set(True)
        bpy.context.view_layer.objects.active = tiny[0]
        bpy.ops.object.join()
        pieces = [ob for ob in pieces if ob not in tiny] + [tiny[0]]
    out = []
    for i, ob in enumerate(sorted(pieces, key=lambda q: -len(q.data.polygons))):
        vs = [v.co for v in ob.data.vertices]
        angs = sorted(math.degrees(math.atan2(v.x, -v.y)) % 360 for v in vs)
        gaps = [b - a2 for a2, b in zip(angs, angs[1:])] + [angs[0] + 360 - angs[-1]]
        span = 360 - max(gaps)
        cy = sum(v.y for v in vs) / len(vs) / K
        # dải lớn nằm lệch sau lưng → quay vòng sẽ che mặt → chỉ đung đưa; dải quấn kín quanh người (> 250°) thì xoay vòng
        kind = "Sway" if (len(ob.data.polygons) > 1500 and span < 250 and cy > 0.06) else "Orbit"
        ob.name = ob.data.name = f"Aura_{kind}_{i}"
        out.append(ob)
        print(f"[{H.NAME}] {ob.name}: {len(ob.data.polygons)} mặt, trải {span:.0f}°, y={cy:+.2f}")
    return out


def cut_anim_stretch(o, arm, ratio=3.0, zmax=0.45):
    """Cho nhân vật chạy thử các động tác ngay trong Blender: mặt lưới nối chân với áo / thân (một bên theo chân, một bên không)
    mà bị giãn quá `ratio` lần ở bất kỳ khung nào → cắt bỏ (đuôi áo dài dính vào chân bị kéo thành dải căng khi bước)."""
    import bmesh
    K = H.K
    gname = {g.index: g.name for g in o.vertex_groups}
    legn = {f"{p}.{s}" for s in "LR" for p in ("UpperLeg", "LowerLeg", "Foot")}
    def legw(v): return sum(e.weight for e in v.groups if gname[e.group] in legn)
    lw = [legw(v) for v in o.data.vertices]
    mixed = [p.index for p in o.data.polygons if p.center.z < zmax * K
             and max(lw[i] for i in p.vertices) > 0.5 and min(lw[i] for i in p.vertices) < 0.2]
    if not mixed: return
    rest = {i: o.data.polygons[i].area for i in mixed}
    worst = {i: 1.0 for i in mixed}
    sc = bpy.context.scene
    for act, frames in (("Run", range(1, 17, 2)), ("Idle", (31,)), ("Channel", (19,)), ("Cast", (6, 11)), ("Special", (14, 23, 30))):
        if act not in bpy.data.actions: continue
        arm.animation_data.action = bpy.data.actions[act]
        for f in frames:
            sc.frame_set(f)
            me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
            for i in mixed:
                if rest[i] > 1e-10: worst[i] = max(worst[i], me.polygons[i].area / rest[i])
            o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    arm.animation_data.action = None; bc._pose(arm, {}); sc.frame_set(1)
    dead = {i for i, w in worst.items() if w > ratio}
    if not dead: return
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in dead], context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] cắt {len(dead)} mặt chân–áo bị giãn khi chạy thử (trong {len(mixed)} mặt nối)")


def drop_ground_debris(o, zmax=0.035, arm=None):
    """Mảnh nằm bệt sát đất mà không thuộc chân / đạo cụ (chân sét, đuôi hào quang trải trên nền): không đi theo chân nên
    nằm lại như tấm thảm và bị giày kéo giãn → xoá."""
    import bmesh
    K = H.K
    gname = {g.index: g.name for g in o.vertex_groups}
    keepn = {f"{p}.{s}" for s in "LR" for p in ("UpperLeg", "LowerLeg", "Foot")} | {PROP_BONE, "Fist.R", "LowerArm.R"}
    def kw(v): return sum(e.weight for e in v.groups if gname[e.group] in keepn)
    w = [kw(v) for v in o.data.vertices]
    dead = [p.index for p in o.data.polygons if p.center.z < zmax * K and max(w[i] for i in p.vertices) < 0.2]
    if arm is not None:
        # tấm sát đất bị tính vào bàn chân nhưng nằm xa xương bàn chân (ngoài chiếc giày): đuôi áo trải trên nền
        feet = [(arm.matrix_world @ arm.data.bones[f"Foot.{s}"].head_local, arm.matrix_world @ arm.data.bones[f"Foot.{s}"].tail_local) for s in "LR"]
        for p in o.data.polygons:
            if p.center.z < zmax * K and p.index not in dead and min(H.seg_dist(p.center, a, b) for a, b in feet) > 0.085 * K:
                dead.append(p.index)
    if not dead: return
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in dead], context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] xoá {len(dead)} mặt nằm bệt sát đất")


def drop_crumbs(o, max_verts=24):
    """Xoá mảnh lưới rời quá nhỏ (vụn còn lại sau khi cắt mặt nối)."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    seen = set(); dead = []
    for v in bm.verts:
        if v.index in seen: continue
        comp = []; stack = [v]; seen.add(v.index)
        while stack:
            x = stack.pop(); comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen: seen.add(y.index); stack.append(y)
        if len(comp) <= max_verts: dead += comp
    bmesh.ops.delete(bm, geom=dead, context="VERTS")
    bm.to_mesh(o.data); bm.free()
    print(f"[{H.NAME}] xoá {len(dead)} đỉnh vụn")


H.fix_weights = fix_weights


def animate(arm):
    A = bc._action

    def idle(k):
        return {"Body": {"loc": (0, 0, -0.014 * k)}, "Torso": [(X, 1.5 - 3 * k), (Z, 2 * k - 1)], "Abdomen": [(X, 1 - 2 * k)],
                "Head": [(X, -1 + 3 * k), (Y, 4 * k - 2)], "Neck": [(Y, 1.5 * k)],
                "UpperArm.R": [(Y, 2 * k)], "LowerArm.R": [(Y, 2 * k)],
                "UpperArm.L": [(X, -5 * k), (Y, -4 * k)], "LowerArm.L": [(X, -6 * k)], "Fist.L": [(X, 8 * k)],
                "UpperLeg.R": [(X, 1.5 * k)], "UpperLeg.L": [(X, 1.5 * k)], "LowerLeg.R": [(X, -2 * k)], "LowerLeg.L": [(X, -2 * k)]}
    A(arm, "Idle", [(1, idle(0)), (31, idle(1)), (61, idle(0))])

    def leg(side, thigh, bend):
        return {f"UpperLeg.{side}": [(X, -thigh)], f"LowerLeg.{side}": [(X, bend)], f"Foot.{side}": [(X, 0.75 * (thigh - bend))]}

    def runpose(r, l, z, twist, arm_l):
        return {**leg("R", *r), **leg("L", *l), "Body": {"loc": (0, 0, z)},
                "Hips": [(Z, -twist * 0.6)], "Torso": [(X, 10), (Z, twist)], "Head": [(X, -8), (Z, -twist * 0.7)],
                "UpperArm.R": [(Y, 3 + 3 * z / 0.05)], "LowerArm.R": [(Y, 3)],
                "UpperArm.L": [(X, -arm_l), (Y, -10)], "LowerArm.L": [(X, -25 - max(0, arm_l) * 0.4)]}
    keys = [runpose((30, 10), (-30, 25), 0.0, 8, 32), runpose((18, 35), (-38, 55), -0.05, 6, 24),
            runpose((0, 20), (15, 95), -0.01, 0, 0), runpose((-25, 5), (40, 60), 0.055, -6, -24),
            runpose((-30, 25), (30, 10), 0.0, -8, -32), runpose((-38, 55), (18, 35), -0.05, -6, -24),
            runpose((15, 95), (0, 20), -0.01, 0, 0), runpose((40, 60), (-25, 5), 0.055, 6, 24)]
    A(arm, "Run", [(1 + 2 * i, k) for i, k in enumerate(keys)] + [(17, keys[0])])

    def chan(k):   # niệm phép: nâng gậy, tay trái xoè ra, bay nhẹ
        return {"Body": {"loc": (0, 0, 0.03 + 0.03 * k)}, "Torso": [(X, -5)], "Head": [(X, -6)],
                "UpperArm.R": [(Y, 25 + 4 * k)], "LowerArm.R": [(Y, 8)],
                "UpperArm.L": [(Y, -45 - 6 * k), (X, -15)], "LowerArm.L": [(Y, -15)], "Fist.L": [(X, 15)],
                "UpperLeg.R": [(X, -6)], "LowerLeg.R": [(X, 14 + 6 * k)], "UpperLeg.L": [(X, -14)], "LowerLeg.L": [(X, 30)]}
    A(arm, "Channel", [(1, chan(0)), (19, chan(1)), (37, chan(0))])

    A(arm, "Cast", [(1, {}),
                    (6, {"Torso": [(X, -8), (Z, -14)], "UpperArm.R": [(Y, 40), (Z, -20)], "LowerArm.R": [(Y, 15)],
                         "UpperArm.L": [(X, -20), (Y, -20)], "Body": {"loc": (0, 0.02, 0.01)}}),
                    (11, {"Torso": [(X, 12), (Z, 14)], "Head": [(X, -4)], "UpperArm.R": [(Z, 40), (Y, 4)], "LowerArm.R": [(Z, 20)],
                          "UpperArm.L": [(X, 25), (Y, -25)], "UpperLeg.R": [(X, -8)], "UpperLeg.L": [(X, 10)],
                          "Body": {"loc": (0, -0.05, -0.02)}}),
                    (19, {"Torso": [(X, 4)], "UpperArm.R": [(Z, 8)], "Body": {"loc": (0, 0, 0)}})])

    A(arm, "RecieveHit", [(1, {}),
                          (4, {"Torso": [(X, -18)], "Head": [(X, -16)], "Body": {"loc": (0, 0.06, -0.01)},
                               "UpperArm.R": [(Y, 20)], "UpperArm.L": [(Y, -30), (X, -20)], "LowerArm.L": [(X, -30)]}),
                          (13, {})])

    A(arm, "Death", [(1, {}),
                     (9, {"Torso": [(X, -20)], "Head": [(X, -20)], "LowerLeg.R": [(X, 20)], "LowerLeg.L": [(X, 20)],
                          "UpperArm.R": [(Y, -30)], "UpperArm.L": [(Y, -30)]}),
                     (31, {"Root": [(X, -86)], "Torso": [(X, -6)], "Head": [(X, -10)], "UpperArm.R": [(Y, -60)], "UpperArm.L": [(Y, -60)],
                           "UpperLeg.R": [(X, 20)], "LowerLeg.L": [(X, 8)]})])

    jump = {"Body": {"loc": (0, 0, 0.16)}, "Torso": [(X, -8)], "Head": [(X, -12)], "UpperArm.R": [(Y, 22)], "LowerArm.R": [(Y, 8)],
            "UpperArm.L": [(Y, -75)], "LowerArm.L": [(Y, -20)], "UpperLeg.R": [(X, -15)], "LowerLeg.R": [(X, 50)],
            "UpperLeg.L": [(X, -30)], "LowerLeg.L": [(X, 70)]}
    crouch = {"Body": {"loc": (0, 0, -0.06)}, "Torso": [(X, 12)], "UpperLeg.R": [(X, -25)], "LowerLeg.R": [(X, 45)],
              "UpperLeg.L": [(X, -25)], "LowerLeg.L": [(X, 45)], "UpperArm.L": [(X, 20)]}
    A(arm, "Spell2", [(1, {}), (7, crouch), (14, jump), (22, {**jump, "Body": {"loc": (0, 0, 0.12)}}), (30, crouch), (38, {})])

    # động tác đặc trưng ở sảnh: nhún, bật lên xoay một vòng, giơ gậy lên trời, đáp xuống nháy mắt
    def spin(deg, z, staff_up):
        return {"Root": [(Z, deg)], "Body": {"loc": (0, 0, z)}, "Torso": [(X, -6)], "Head": [(X, -10)],
                "UpperArm.R": [(Y, 18 + 14 * staff_up)], "LowerArm.R": [(Y, 6 + 6 * staff_up)],
                "UpperArm.L": [(Y, -60)], "LowerArm.L": [(Y, -15)], "Fist.L": [(X, 15)],
                "UpperLeg.R": [(X, -10 * staff_up)], "LowerLeg.R": [(X, 30 * staff_up)],
                "UpperLeg.L": [(X, -25)], "LowerLeg.L": [(X, 60)]}
    A(arm, "Special", [(1, {}), (8, crouch), (14, spin(90, 0.10, 0.6)), (19, spin(179, 0.18, 1.0)), (24, spin(270, 0.18, 1.0)),
                       (29, spin(359, 0.10, 0.8)), (34, {**crouch, "Root": [(Z, 360)]}), (40, {**spin(360, 0.0, 1.0), "Body": {"loc": (0, 0, 0)},
                       "UpperLeg.R": [], "LowerLeg.R": []}), (52, {"Root": [(Z, 360)]}), (60, {"Root": [(Z, 360)]})])
    arm.animation_data.action = None
    bc._pose(arm, {})


def main():
    src = sys.argv[sys.argv.index("--") + 1]
    o = H.load_mesh(src)
    arm = H.build_armature()
    H.bind(o, arm)
    fix_hair_face(o, arm)
    drop_crumbs(o)
    if AURA_ACTION == "orbit": extract_aura(o, arm)
    else: remove_aura(o)
    drop_ground_debris(o, arm=arm)
    drop_crumbs(o)
    dump_glow_uv(o)
    animate(arm)
    cut_anim_stretch(o, arm)
    drop_crumbs(o)
    H.export(arm, o)
    out = H.OUT
    H.render_views(os.path.join(out, H.NAME + "_sheet.png"), [(0, None, 1), (-38, None, 1), (90, None, 1), (180, None, 1)], arm=arm)
    H.render_views(os.path.join(out, H.NAME + "_poses.png"),
                   [(-30, "Idle", 31), (0, "Run", 1), (0, "Run", 9), (90, "Run", 5), (-30, "Channel", 19), (-30, "Cast", 11),
                    (-30, "Special", 19), (-30, "Spell2", 14)], arm=arm)
    print("MOCLINH_OK")


if __name__ == "__main__":
    main()
