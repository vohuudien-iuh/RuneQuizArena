"""Thư viện dựng model low-poly trau chuốt bằng Blender (chạy nền: blender -b -P script.py).
Mọi vật liệu đặt tên M_<Tên> để Unity đổi sang vật liệu URP cùng tên/bảng màu khi nhập."""
import bpy, bmesh, math, os
from mathutils import Vector

PALETTE = {
    "Stone":      (0.86, 0.80, 0.90),
    "StoneDark":  (0.62, 0.56, 0.74),
    "Wall":       (0.97, 0.90, 0.80),
    "Timber":     (0.50, 0.36, 0.30),
    "RoofPurple": (0.36, 0.26, 0.74),
    "RoofBlue":   (0.24, 0.32, 0.78),
    "Gold":       (0.98, 0.76, 0.32),
    "GlowWarm":   (1.00, 0.80, 0.42),
    "GlowPurple": (0.64, 0.38, 1.00),
    "GlowCyan":   (0.35, 0.85, 1.00),
    "Leaf":       (0.36, 0.70, 0.38),
    "LeafMagic":  (0.62, 0.45, 0.92),
    "LeafLight":  (0.52, 0.80, 0.40),
    "Trunk":      (0.46, 0.32, 0.26),
    "Grass":      (0.34, 0.70, 0.40),
    "Rock":       (0.56, 0.52, 0.70),
    "Banner":     (0.30, 0.28, 0.76),
    "Water":      (0.35, 0.72, 1.00),
    "Glass":      (0.40, 0.70, 0.95),
}
EMISSIVE = {"GlowWarm": 1.2, "GlowPurple": 1.8, "GlowCyan": 1.8}

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name):
    m = bpy.data.materials.get("M_" + name)
    if m: return m
    m = bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    c = PALETTE[name]
    bsdf.inputs["Base Color"].default_value = (*c, 1)
    bsdf.inputs["Roughness"].default_value = 0.65
    if name in EMISSIVE:
        bsdf.inputs["Emission Color"].default_value = (*c, 1)
        bsdf.inputs["Emission Strength"].default_value = EMISSIVE[name]
    if name in ("Gold",):
        bsdf.inputs["Metallic"].default_value = 0.6; bsdf.inputs["Roughness"].default_value = 0.35
    m.diffuse_color = (*c, 1)
    return m

def assign(obj, name):
    obj.data.materials.clear(); obj.data.materials.append(mat(name))
    return obj

def finish(obj, bevel=0.0, segments=2, smooth_angle=35):
    """Vát cạnh (cho vẻ trau chuốt) rồi áp modifier, tô bóng theo góc."""
    bpy.context.view_layer.objects.active = obj
    if bevel > 0:
        b = obj.modifiers.new("bevel", "BEVEL"); b.width = bevel; b.segments = segments; b.limit_method = "ANGLE"; b.angle_limit = math.radians(30)
    for m in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.shade_auto_smooth(angle=math.radians(smooth_angle)) if hasattr(bpy.ops.object, "shade_auto_smooth") else bpy.ops.object.shade_smooth()
    return obj

def select_only(obj):
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj

def box(name, loc, size, material, bevel=0.03, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    assign(o, material); return finish(o, bevel)

def cyl(name, loc, r, h, material, verts=12, bevel=0.03, r_top=None, rot=(0, 0, 0)):
    if r_top is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=(loc[0], loc[1], loc[2] + h / 2), rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r_top, depth=h, location=(loc[0], loc[1], loc[2] + h / 2), rotation=rot)
    o = bpy.context.active_object; o.name = name
    assign(o, material); return finish(o, bevel)

def cone(name, loc, r, h, material, verts=12, flare=0.0):
    """Mái nhọn; flare > 0 làm mép mái loe cong ra ngoài như mái tranh vẽ."""
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=0, depth=h, location=(loc[0], loc[1], loc[2] + h / 2))
    o = bpy.context.active_object; o.name = name
    if flare > 0:
        bpy.ops.object.mode_set(mode="EDIT")
        bm = bmesh.from_edit_mesh(o.data)
        bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if abs(e.verts[0].co.z - e.verts[1].co.z) > 0.01], cuts=3)
        for v in bm.verts:
            t = (v.co.z + h / 2) / h      # 0 ở đáy, 1 ở đỉnh
            k = 1 + flare * (1 - t) ** 3   # mép dưới loe
            k *= 1 - 0.18 * math.sin(t * math.pi) * (1 - t)  # hơi lõm giữa mái
            v.co.x *= k; v.co.y *= k
        bmesh.update_edit_mesh(o.data); bpy.ops.object.mode_set(mode="OBJECT")
    assign(o, material); return finish(o, 0.0, smooth_angle=60)

def arch_shape(name, loc, w, h, depth, facing_deg, material):
    """Khối vòm (chữ nhật + nửa tròn trên), mặt quay theo facing_deg (0 = nhìn về -Y)."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=w / 2, depth=depth, location=(0, 0, h - w / 2), rotation=(math.radians(90), 0, 0))
    top = bpy.context.active_object; bpy.ops.object.transform_apply(rotation=True)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, (h - w / 2) / 2))
    bot = bpy.context.active_object; bot.scale = (w, depth, h - w / 2); bpy.ops.object.transform_apply(scale=True)
    select_only(top); bot.select_set(True); bpy.context.view_layer.objects.active = top; bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name
    o.rotation_euler = (0, 0, math.radians(facing_deg)); o.location = loc
    bpy.ops.object.transform_apply(location=False, rotation=True)
    assign(o, material); return finish(o, 0.0, smooth_angle=50)

def arch_window(name, loc, w, h, facing_deg, glow="GlowWarm", frame="Gold", depth=0.18):
    """Cửa sổ vòm: khung vàng + kính phát sáng nhô nhẹ ra trước."""
    a = math.radians(facing_deg)
    out = Vector((math.sin(a), -math.cos(a), 0))
    f = arch_shape(name + "Frame", Vector(loc) + Vector((0, 0, -0.08)), w + 0.22, h + 0.16, depth, facing_deg, frame)
    g = arch_shape(name, Vector(loc) + out * 0.04, w, h, depth, facing_deg, glow)
    return [f, g]

def pyramid(name, loc, half, h, material, flare=0.3):
    """Mái chóp 4 mặt có mép loe cong (giống mái vẽ trong tranh)."""
    o = cone(name, loc, half * 1.41, h, material, verts=4, flare=flare)
    o.rotation_euler = (0, 0, math.radians(45)); bpy.ops.object.transform_apply(rotation=True)
    return o

def join_all(name):
    bpy.ops.object.select_all(action="SELECT")
    meshes = [o for o in bpy.context.selected_objects if o.type == "MESH"]
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name
    return o

def export_fbx(path):
    bpy.ops.object.select_all(action="SELECT")
    for o in bpy.context.selected_objects:
        if o.type != "MESH": o.select_set(False)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True)

def render_preview(path, target=(0, 0, 2), dist=12, height=6, yaw=35, size=(900, 700)):
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
    scn.render.resolution_x, scn.render.resolution_y = size
    scn.render.film_transparent = False
    world = bpy.data.worlds.new("W"); scn.world = world; world.use_nodes = True
    bg = world.node_tree.nodes["Background"]; bg.inputs[0].default_value = (0.5, 0.62, 0.92, 1); bg.inputs[1].default_value = 0.55
    a = math.radians(yaw)
    cam_loc = Vector(target) + Vector((math.sin(a) * dist, -math.cos(a) * dist, height))
    bpy.ops.object.camera_add(location=cam_loc); cam = bpy.context.active_object
    d = Vector(target) - cam_loc; cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler(); scn.camera = cam
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), 0, math.radians(30))); bpy.context.active_object.data.energy = 3.5
    try:
        scn.view_settings.view_transform = "Standard"   # giữ màu gần với Unity (AgX làm bạc màu)
    except Exception:
        pass
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(70), 0, math.radians(200))); bpy.context.active_object.data.energy = 1.0
    scn.render.filepath = path
    bpy.ops.render.render(write_still=True)
