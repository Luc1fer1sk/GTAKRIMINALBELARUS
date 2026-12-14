import bpy
import bmesh
import math
import os

OUT_DIR = r"c:\Users\dmitr\OneDrive\Desktop\гта беларусь\unity\BaranovichiGTA\Assets\Models\RealCars"
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, color, metallic=0.5, roughness=0.2, alpha=1.0, emission=None):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*color, alpha)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if alpha < 1.0 and "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if emission and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 2.2
    return mat


def build_lofted_body(name, stations, mats, is_van=False):
    """
    Creates a single continuous, smooth lofted car body with proper normals and UVs.
    mats = [body_mat, glass_mat, trim_mat]
    Each station: (z, y_bot, y_belt, y_roof, w_bot, w_belt, w_roof, is_glass_zone)
    Ring has 6 vertices:
      0: (-w_bot,  y_bot,  z)  bottom left
      1: (-w_belt, y_belt, z)  belt left
      2: (-w_roof, y_roof, z)  roof left
      3: (+w_roof, y_roof, z)  roof right
      4: (+w_belt, y_belt, z)  belt right
      5: (+w_bot,  y_bot,  z)  bottom right
    """
    mesh = bpy.data.meshes.new(name + "_Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for m in mats:
        obj.data.materials.append(m)

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    rings = []

    for st in stations:
        z, yb, ybl, yr, wb, wbl, wr, _ = st
        pts = [
            (-wb, yb, z),
            (-wbl, ybl, z),
            (-wr, yr, z),
            (wr, yr, z),
            (wbl, ybl, z),
            (wb, yb, z),
        ]
        ring = [bm.verts.new(p) for p in pts]
        rings.append(ring)

    # Side & top faces between consecutive rings
    for i in range(len(rings) - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        is_glass_seg = stations[i][7] and stations[i + 1][7]
        is_windshield = (not stations[i][7] and stations[i + 1][7]) or (stations[i][7] and not stations[i + 1][7])
        for j in range(6):
            jn = (j + 1) % 6
            v0, v1, v2, v3 = r0[j], r0[jn], r1[jn], r1[j]
            f = bm.faces.new((v0, v1, v2, v3))
            # Slot 0 = BodyPaint, Slot 1 = Glass, Slot 2 = DarkTrim
            if j == 5:
                f.material_index = 2  # underbody dark trim
            elif (is_glass_seg or is_windshield) and j in (1, 3):
                f.material_index = 1  # side windows
            elif is_windshield and j == 2 and (not is_van or i >= len(rings) // 2):
                f.material_index = 1  # front & rear windshield (skip back roof on van)
            else:
                f.material_index = 0  # body paint
            f.smooth = True

            # Simple planar/box UVs
            for loop in f.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (co.z * 0.25 + 0.5, co.y * 0.4 + co.x * 0.15)

    # Cap rear & front ends
    f_rear = bm.faces.new(list(reversed(rings[0])))
    f_rear.material_index = 0
    f_front = bm.faces.new(rings[-1])
    f_front.material_index = 0

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # Smooth shading + edge split for crisp creases
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth()
    es = obj.modifiers.new("EdgeSplit", "EDGE_SPLIT")
    es.split_angle = math.radians(38.0)
    obj.select_set(False)
    return obj


def add_detail(name, loc, scale, mat, rot=(0, 0, 0), bevel=0.02):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    obj.rotation_euler = rot
    if bevel > 0:
        bev = obj.modifiers.new("Bevel", "BEVEL")
        bev.width = bevel
        bev.segments = 2
    bpy.ops.object.shade_smooth()
    obj.data.materials.append(mat)
    return obj


def build_car_fbx(filename, kind, paint_rgb):
    clear_scene()

    body_mat = make_mat("BodyPaint", paint_rgb, metallic=0.72, roughness=0.16)
    glass_mat = make_mat("Glass", (0.06, 0.12, 0.20), metallic=0.25, roughness=0.04, alpha=0.42)
    trim_mat = make_mat("DarkTrim", (0.06, 0.06, 0.07), metallic=0.12, roughness=0.60)
    chrome_mat = make_mat("Chrome", (0.86, 0.88, 0.90), metallic=0.95, roughness=0.10)
    head_mat = make_mat("Headlight", (1.0, 0.96, 0.85), metallic=0.1, roughness=0.08, emission=(1.0, 0.95, 0.80))
    tail_mat = make_mat("Taillight", (0.90, 0.06, 0.06), metallic=0.1, roughness=0.12, emission=(0.95, 0.06, 0.06))

    is_suv = kind == "suv"
    is_van = kind == "van"
    hw = 0.96 if is_van else (0.94 if is_suv else 0.90)
    hl = 2.32 if is_van else (2.28 if is_suv else 2.22)

    if is_van:
        stations = [
            (-hl,        0.24, 0.65, 1.58, hw * 0.92, hw * 0.95, hw * 0.84, False),
            (-hl * 0.85, 0.24, 0.72, 1.72, hw * 0.96, hw * 0.99, hw * 0.88, True),
            ( hl * 0.35, 0.24, 0.74, 1.72, hw * 0.96, hw * 0.99, hw * 0.88, True),
            ( hl * 0.65, 0.24, 0.72, 0.96, hw * 0.95, hw * 0.98, hw * 0.86, False),
            ( hl * 0.92, 0.22, 0.62, 0.68, hw * 0.90, hw * 0.92, hw * 0.82, False),
            ( hl,        0.22, 0.48, 0.52, hw * 0.84, hw * 0.86, hw * 0.78, False),
        ]
    elif is_suv:
        stations = [
            (-hl,        0.25, 0.74, 0.78, hw * 0.88, hw * 0.92, hw * 0.84, False),
            (-hl * 0.86, 0.25, 0.84, 0.92, hw * 0.94, hw * 0.99, hw * 0.88, False),
            (-hl * 0.42, 0.25, 0.88, 1.44, hw * 0.96, hw * 1.00, hw * 0.78, True),
            ( hl * 0.14, 0.25, 0.86, 1.42, hw * 0.96, hw * 1.00, hw * 0.78, True),
            ( hl * 0.42, 0.25, 0.82, 0.86, hw * 0.95, hw * 0.98, hw * 0.88, False),
            ( hl * 0.86, 0.24, 0.72, 0.75, hw * 0.90, hw * 0.92, hw * 0.82, False),
            ( hl,        0.23, 0.56, 0.58, hw * 0.82, hw * 0.84, hw * 0.76, False),
        ]
    else:
        # Sleek sedan (Passat B5 / BMW E39)
        stations = [
            (-hl,        0.22, 0.68, 0.72, hw * 0.88, hw * 0.92, hw * 0.82, False),
            (-hl * 0.86, 0.22, 0.76, 0.80, hw * 0.94, hw * 0.98, hw * 0.88, False),
            (-hl * 0.58, 0.22, 0.80, 0.84, hw * 0.96, hw * 1.00, hw * 0.90, False),
            (-hl * 0.30, 0.22, 0.81, 1.32, hw * 0.96, hw * 1.00, hw * 0.76, True),
            ( hl * 0.14, 0.22, 0.80, 1.30, hw * 0.96, hw * 1.00, hw * 0.76, True),
            ( hl * 0.42, 0.22, 0.76, 0.80, hw * 0.95, hw * 0.98, hw * 0.88, False),
            ( hl * 0.86, 0.21, 0.64, 0.67, hw * 0.90, hw * 0.92, hw * 0.82, False),
            ( hl,        0.20, 0.48, 0.50, hw * 0.82, hw * 0.84, hw * 0.74, False),
        ]

    build_lofted_body("CarBody_Smooth", stations, [body_mat, glass_mat, trim_mat], is_van=is_van)

    # Crisp exterior trim, grille, headlights, taillights, mirrors, exhaust
    add_detail("Bumper_Front", (0, 0.28, hl - 0.02), (hw * 1.72, 0.16, 0.14), trim_mat, bevel=0.03)
    add_detail("Bumper_Rear", (0, 0.29, -hl + 0.02), (hw * 1.76, 0.18, 0.14), trim_mat, bevel=0.03)
    add_detail("Grille", (0, 0.46, hl + 0.01), (0.72, 0.16, 0.05), chrome_mat, bevel=0.015)

    for sx in (-0.58, 0.58):
        add_detail(f"Head_{sx}", (sx, 0.48, hl - 0.01), (0.32, 0.10, 0.06), head_mat, bevel=0.015)
        add_detail(f"Tail_{sx}", (sx, 0.62, -hl + 0.01), (0.34, 0.10, 0.06), tail_mat, bevel=0.015)
        add_detail(f"Mirror_{sx}", (sx * 1.62, 0.84, 0.48), (0.15, 0.07, 0.09), body_mat, bevel=0.02)
        add_detail(f"Exhaust_{sx}", (sx * 0.72, 0.23, -hl - 0.02), (0.07, 0.07, 0.10), chrome_mat, bevel=0.015)

    out_path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(filepath=out_path, use_selection=False, apply_scale_options='FBX_SCALE_ALL')
    print(f"Exported {out_path}")


if __name__ == "__main__":
    build_car_fbx("Passat_B5.fbx", "sedan", (0.12, 0.25, 0.48))
    build_car_fbx("BMW_E39.fbx", "sedan", (0.06, 0.07, 0.09))
    build_car_fbx("Geely_Atlas.fbx", "suv", (0.65, 0.12, 0.14))
    build_car_fbx("Sprinter_Van.fbx", "van", (0.85, 0.68, 0.12))
