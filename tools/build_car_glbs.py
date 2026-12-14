"""Генерирует настоящие бинарные glTF 2.0 (.glb) 3D-модели для всех 6 типов машин в игре:
  public/models/cars/civil.glb
  public/models/cars/suv.glb
  public/models/cars/van.glb
  public/models/cars/police.glb
  public/models/cars/ambulance.glb
  public/models/cars/fire.glb

Запуск: python tools/build_car_glbs.py
"""
import json
import math
import os
import struct

OUT_DIR = os.path.join(os.path.dirname(__file__), "..", "public", "models", "cars")


def norm3(v):
    l = math.sqrt(v[0] ** 2 + v[1] ** 2 + v[2] ** 2) or 1.0
    return (v[0] / l, v[1] / l, v[2] / l)


def sub3(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def cross3(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


class MeshBuilder:
    def __init__(self):
        self.pos = []
        self.nor = []
        self.idx = []

    def add_tri(self, a, b, c):
        n = norm3(cross3(sub3(b, a), sub3(c, a)))
        base = len(self.pos)
        self.pos.extend([a, b, c])
        self.nor.extend([n, n, n])
        self.idx.extend([base, base + 1, base + 2])

    def add_quad(self, a, b, c, d):
        self.add_tri(a, b, c)
        self.add_tri(a, c, d)

    def add_box(self, cx, cy, cz, w, h, d, tilt_x=0.0):
        hw, hh, hd = w / 2, h / 2, d / 2
        pts = [
            (-hw, -hh, -hd), (hw, -hh, -hd), (hw, hh, -hd), (-hw, hh, -hd),
            (-hw, -hh, hd), (hw, -hh, hd), (hw, hh, hd), (-hw, hh, hd),
        ]
        ct, st = math.cos(tilt_x), math.sin(tilt_x)
        wp = []
        for x, y, z in pts:
            yr = y * ct - z * st
            zr = y * st + z * ct
            wp.append((cx + x, cy + yr, cz + zr))
        faces = [
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (2, 3, 7, 6),
            (0, 4, 7, 3), (1, 2, 6, 5),
        ]
        for f in faces:
            self.add_quad(wp[f[0]], wp[f[1]], wp[f[2]], wp[f[3]])

    def add_profile_extrude(self, profile_zy, width, x_off=0.0):
        """Экструдирует сглаженный профиль (z, y) по ширине X со скошенными боковинами."""
        hw = width / 2
        # Делаем 3-ступенчатую фаску по ширине для скруглённого объёма
        slices = [
            (-hw * 0.90, 0.95),
            (-hw, 1.0),
            (hw, 1.0),
            (hw * 0.90, 0.95),
        ]
        rings = []
        cy_mid = sum(p[1] for p in profile_zy) / len(profile_zy)
        for sx, scale_y in slices:
            ring = []
            for z, y in profile_zy:
                yy = cy_mid + (y - cy_mid) * scale_y
                ring.append((x_off + sx, yy, z))
            rings.append(ring)

        n = len(profile_zy)
        # Боковые кольца
        for r_i in range(len(rings) - 1):
            r0, r1 = rings[r_i], rings[r_i + 1]
            for i in range(n):
                j = (i + 1) % n
                self.add_quad(r0[i], r0[j], r1[j], r1[i])
        # Левая и правая крышки (веером от центра)
        left_c = (x_off - hw * 0.90, cy_mid, sum(p[0] for p in profile_zy) / n)
        right_c = (x_off + hw * 0.90, cy_mid, sum(p[0] for p in profile_zy) / n)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(left_c, rings[0][j], rings[0][i])
            self.add_tri(right_c, rings[-1][i], rings[-1][j])

    def add_cylinder_x(self, cx, cy, cz, r, width, segs=18):
        hw = width / 2
        for i in range(segs):
            a0 = 2 * math.pi * i / segs
            a1 = 2 * math.pi * (i + 1) / segs
            y0, z0 = cy + math.sin(a0) * r, cz + math.cos(a0) * r
            y1, z1 = cy + math.sin(a1) * r, cz + math.cos(a1) * r
            self.add_quad((cx - hw, y0, z0), (cx + hw, y0, z0), (cx + hw, y1, z1), (cx - hw, y1, z1))
            self.add_tri((cx - hw, cy, cz), (cx - hw, y1, z1), (cx - hw, y0, z0))
            self.add_tri((cx + hw, cy, cz), (cx + hw, y0, z0), (cx + hw, y1, z1))

    def add_cylinder_y(self, cx, cy, cz, r_top, r_bot, h, segs=14):
        hh = h / 2
        for i in range(segs):
            a0 = 2 * math.pi * i / segs
            a1 = 2 * math.pi * (i + 1) / segs
            xt0, zt0 = cx + math.cos(a0) * r_top, cz + math.sin(a0) * r_top
            xt1, zt1 = cx + math.cos(a1) * r_top, cz + math.sin(a1) * r_top
            xb0, zb0 = cx + math.cos(a0) * r_bot, cz + math.sin(a0) * r_bot
            xb1, zb1 = cx + math.cos(a1) * r_bot, cz + math.sin(a1) * r_bot
            self.add_quad((xb0, cy - hh, zb0), (xb1, cy - hh, zb1), (xt1, cy + hh, zt1), (xt0, cy + hh, zt0))
            self.add_tri((cx, cy + hh, cz), (xt0, cy + hh, zt0), (xt1, cy + hh, zt1))
            self.add_tri((cx, cy - hh, cz), (xb1, cy - hh, zb1), (xb0, cy - hh, zb0))


def write_glb(path, nodes_spec, materials_spec):
    """Упаковывает меши, материалы и узлы в валидный бинарный glTF 2.0 (.glb)."""
    bin_buf = bytearray()
    buffer_views = []
    accessors = []
    meshes = []
    nodes = []

    def append_data(raw_bytes, target):
        while len(bin_buf) % 4 != 0:
            bin_buf.append(0)
        offset = len(bin_buf)
        bin_buf.extend(raw_bytes)
        bv_idx = len(buffer_views)
        buffer_views.append({"buffer": 0, "byteOffset": offset, "byteLength": len(raw_bytes), "target": target})
        return bv_idx

    for n_spec in nodes_spec:
        mb = n_spec["mesh"]
        pos_bytes = b"".join(struct.pack("<3f", *p) for p in mb.pos)
        nor_bytes = b"".join(struct.pack("<3f", *n) for n in mb.nor)
        idx_bytes = b"".join(struct.pack("<I", i) for i in mb.idx)

        xs = [p[0] for p in mb.pos]
        ys = [p[1] for p in mb.pos]
        zs = [p[2] for p in mb.pos]

        bv_pos = append_data(pos_bytes, 34962)
        bv_nor = append_data(nor_bytes, 34962)
        bv_idx = append_data(idx_bytes, 34963)

        acc_pos = len(accessors)
        accessors.append({
            "bufferView": bv_pos, "componentType": 5126, "count": len(mb.pos),
            "type": "VEC3", "min": [min(xs), min(ys), min(zs)], "max": [max(xs), max(ys), max(zs)],
        })
        acc_nor = len(accessors)
        accessors.append({
            "bufferView": bv_nor, "componentType": 5126, "count": len(mb.nor), "type": "VEC3",
        })
        acc_idx = len(accessors)
        accessors.append({
            "bufferView": bv_idx, "componentType": 5125, "count": len(mb.idx), "type": "SCALAR",
        })

        mesh_idx = len(meshes)
        meshes.append({
            "primitives": [{
                "attributes": {"POSITION": acc_pos, "NORMAL": acc_nor},
                "indices": acc_idx,
                "material": n_spec["mat"],
            }]
        })
        node_obj = {"name": n_spec["name"], "mesh": mesh_idx}
        if "translation" in n_spec:
            node_obj["translation"] = n_spec["translation"]
        nodes.append(node_obj)

    while len(bin_buf) % 4 != 0:
        bin_buf.append(0)

    gltf = {
        "asset": {"version": "2.0", "generator": "GTAKRIMINALBELARUS-glb"},
        "scene": 0,
        "scenes": [{"nodes": list(range(len(nodes)))}],
        "nodes": nodes,
        "meshes": meshes,
        "materials": materials_spec,
        "accessors": accessors,
        "bufferViews": buffer_views,
        "buffers": [{"byteLength": len(bin_buf)}],
    }
    json_bytes = json.dumps(gltf, separators=(",", ":")).encode("utf-8")
    while len(json_bytes) % 4 != 0:
        json_bytes += b" "

    total_len = 12 + 8 + len(json_bytes) + 8 + len(bin_buf)
    header = struct.pack("<3I", 0x46546C67, 2, total_len)
    json_chunk = struct.pack("<2I", len(json_bytes), 0x4E4F534A) + json_bytes
    bin_chunk = struct.pack("<2I", len(bin_buf), 0x004E4942) + bytes(bin_buf)

    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(header + json_chunk + bin_chunk)


def make_mat(rgba, metallic=0.2, roughness=0.4, emissive=None, alpha=False):
    m = {
        "pbrMetallicRoughness": {
            "baseColorFactor": list(rgba),
            "metallicFactor": metallic,
            "roughnessFactor": roughness,
        }
    }
    if emissive:
        m["emissiveFactor"] = list(emissive)
    if alpha:
        m["alphaMode"] = "BLEND"
    return m


def build_car_glb(car_type):
    # Материалы: 0=Body, 1=DarkTrim, 2=Glass, 3=Chrome, 4=Headlight, 5=TailL, 6=TailR, 7=Accent/Police, 8=Siren0, 9=Siren1
    body_col = {
        "civil": (0.85, 0.87, 0.90, 1.0),
        "suv": (0.20, 0.24, 0.28, 1.0),
        "van": (0.98, 0.78, 0.12, 1.0),
        "police": (0.95, 0.97, 0.99, 1.0),
        "ambulance": (0.98, 0.98, 0.98, 1.0),
        "fire": (0.80, 0.12, 0.12, 1.0),
        "military": (0.24, 0.31, 0.17, 1.0),
    }[car_type]

    mats = [
        make_mat(body_col, metallic=0.45, roughness=0.25),                       # 0 Body
        make_mat((0.10, 0.11, 0.13, 1.0), metallic=0.1, roughness=0.75),         # 1 DarkTrim
        make_mat((0.08, 0.15, 0.22, 0.78), metallic=0.6, roughness=0.08, alpha=True),  # 2 Glass
        make_mat((0.85, 0.88, 0.92, 1.0), metallic=0.88, roughness=0.18),        # 3 Chrome
        make_mat((1.0, 0.97, 0.82, 1.0), metallic=0.0, roughness=0.2, emissive=(1.0, 0.95, 0.75)),  # 4 Headlight
        make_mat((0.65, 0.05, 0.05, 1.0), metallic=0.0, roughness=0.3, emissive=(0.55, 0.03, 0.03)),  # 5 TailL
        make_mat((0.65, 0.05, 0.05, 1.0), metallic=0.0, roughness=0.3, emissive=(0.55, 0.03, 0.03)),  # 6 TailR
        make_mat((0.08, 0.35, 0.78, 1.0) if car_type == "police" else (0.85, 0.12, 0.12, 1.0), metallic=0.2, roughness=0.35),  # 7 Accent
        make_mat((0.15, 0.45, 1.0, 1.0), metallic=0.1, roughness=0.2, emissive=(0.1, 0.4, 1.0)),  # 8 Siren0
        make_mat((1.0, 0.10, 0.15, 1.0), metallic=0.1, roughness=0.2, emissive=(1.0, 0.05, 0.1)),  # 9 Siren1
    ]

    body = MeshBuilder()
    trim = MeshBuilder()
    glass = MeshBuilder()
    chrome = MeshBuilder()
    head = MeshBuilder()
    tail_l = MeshBuilder()
    tail_r = MeshBuilder()
    accent = MeshBuilder()
    siren0 = MeshBuilder()
    siren1 = MeshBuilder()

    is_tall = car_type in ("van", "ambulance", "fire", "military")
    is_fire = car_type in ("fire", "military")
    is_suv = car_type == "suv"

    if is_tall:
        z_f = 2.68 if is_fire else 2.28
        z_r = -2.68 if is_fire else -2.28
        h_top = 2.22 if is_fire else 1.96
        w_body = 1.92 if is_fire else 1.80
        body.add_profile_extrude([
            (z_r, 0.36), (z_f, 0.36), (z_f + 0.10, 0.92),
            (z_f - 0.25, h_top - 0.14), (z_f - 0.55, h_top),
            (z_r + 0.10, h_top), (z_r - 0.06, 0.52),
        ], w_body)
        # Стёкла
        glass.add_box(0, h_top - 0.52, z_f - 0.16, 1.62, 0.56, 0.08, tilt_x=-0.32)
        glass.add_box(0, h_top - 0.50, z_f - 0.85, w_body + 0.04, 0.48, 0.95)
        # Бамперы и решётка
        trim.add_box(0, 0.36, z_f + 0.08, w_body + 0.06, 0.22, 0.18)
        trim.add_box(0, 0.36, z_r - 0.08, w_body + 0.06, 0.22, 0.18)
        trim.add_box(0, 0.72, z_f + 0.09, 0.95, 0.24, 0.08)
        # Фары и стопы
        head.add_box(-0.64, 0.68, z_f + 0.10, 0.32, 0.16, 0.06)
        head.add_box(0.64, 0.68, z_f + 0.10, 0.32, 0.16, 0.06)
        tail_l.add_box(-0.64, 0.72, z_r - 0.07, 0.34, 0.16, 0.06)
        tail_r.add_box(0.64, 0.72, z_r - 0.07, 0.34, 0.16, 0.06)

        if car_type == "ambulance":
            accent.add_box(0, 0.92, -0.1, w_body + 0.05, 0.18, 4.4)
            for sx in (-0.93, 0.93):
                accent.add_box(sx, 1.38, -0.5, 0.04, 0.48, 0.14)
                accent.add_box(sx, 1.38, -0.5, 0.04, 0.14, 0.48)
            siren0.add_cylinder_y(0, h_top + 0.09, z_f - 0.65, 0.14, 0.16, 0.18)
        elif car_type == "fire":
            chrome.add_box(0, h_top + 0.10, -0.4, 0.76, 0.12, 3.8)
            siren0.add_cylinder_y(0, h_top + 0.10, z_f - 0.55, 0.15, 0.17, 0.20)
        elif car_type == "military":
            # Армейский тент и красная звезда на борту
            trim.add_box(0, h_top + 0.04, -0.7, w_body - 0.04, 0.12, 3.4)
            accent.add_box(0, 1.35, -0.7, w_body + 0.05, 0.30, 0.30)
        else:
            # Маршрутка: табличка маршрута
            trim.add_box(0, h_top - 0.16, z_f - 0.26, 0.68, 0.18, 0.06)
    else:
        if is_suv:
            body.add_profile_extrude([
                (-2.12, 0.36), (2.12, 0.36), (2.20, 0.70), (2.02, 0.94),
                (0.98, 1.00), (0.52, 1.62), (-1.78, 1.62), (-2.12, 0.98), (-2.16, 0.52),
            ], 1.78)
            roof_y = 1.32
            glass.add_box(0, roof_y, -0.45, 1.82, 0.44, 2.08)
            glass.add_box(0, roof_y - 0.01, 0.72, 1.50, 0.50, 0.08, tilt_x=-0.58)
            glass.add_box(0, roof_y - 0.01, -1.90, 1.46, 0.46, 0.08, tilt_x=0.60)
        else:
            body.add_profile_extrude([
                (-2.04, 0.32), (2.04, 0.32), (2.14, 0.58), (1.92, 0.84),
                (0.95, 0.90), (0.38, 1.40), (-0.72, 1.42), (-1.40, 0.92),
                (-2.00, 0.86), (-2.10, 0.50),
            ], 1.68)
            roof_y = 1.18
            glass.add_box(0, roof_y, -0.22, 1.72, 0.38, 1.50)
            glass.add_box(0, roof_y - 0.01, 0.66, 1.48, 0.48, 0.08, tilt_x=-0.65)
            glass.add_box(0, roof_y - 0.01, -1.10, 1.44, 0.46, 0.08, tilt_x=0.65)

        side_x = 0.92 if is_suv else 0.86
        for sx in (-side_x, side_x):
            trim.add_box(sx, 0.56, 0, 0.04, 0.05, 2.3)
            trim.add_box(sx, 0.80, 0.25, 0.04, 0.04, 0.14)
            trim.add_box(sx, 0.80, -0.55, 0.04, 0.04, 0.14)
            trim.add_box(sx * 1.06, 0.96, 0.58, 0.18, 0.10, 0.12)
        trim.add_box(0, 0.36, 2.12, 1.72, 0.20, 0.16)
        trim.add_box(0, 0.36, -2.08, 1.72, 0.20, 0.16)
        trim.add_box(0, 0.58, 2.13, 0.86, 0.22, 0.08)
        chrome.add_box(0, 0.38, 2.20, 0.52, 0.12, 0.04)
        chrome.add_box(0, 0.38, -2.16, 0.52, 0.12, 0.04)
        head.add_box(-0.60, 0.65, 2.14, 0.32, 0.14, 0.06)
        head.add_box(0.60, 0.65, 2.14, 0.32, 0.14, 0.06)
        tail_l.add_box(-0.60, 0.67, -2.11, 0.34, 0.14, 0.06)
        tail_r.add_box(0.60, 0.67, -2.11, 0.34, 0.14, 0.06)

        if car_type == "police":
            accent.add_box(0, 0.68, 0, 1.74, 0.20, 3.7)
            accent.add_box(0, 0.90, 1.35, 1.38, 0.04, 0.95)
            trim.add_box(0, 1.46, -0.20, 1.12, 0.08, 0.26)
            siren0.add_box(-0.28, 1.53, -0.20, 0.44, 0.13, 0.24)
            siren1.add_box(0.28, 1.53, -0.20, 0.44, 0.13, 0.24)

    nodes = [n for n in [
        {"name": "Body", "mesh": body, "mat": 0},
        {"name": "Trim", "mesh": trim, "mat": 1},
        {"name": "Glass", "mesh": glass, "mat": 2},
        {"name": "Chrome", "mesh": chrome, "mat": 3},
        {"name": "Headlights", "mesh": head, "mat": 4},
        {"name": "TailL", "mesh": tail_l, "mat": 5},
        {"name": "TailR", "mesh": tail_r, "mat": 6},
    ] if n["mesh"].pos]
    if accent.pos:
        nodes.append({"name": "Accent", "mesh": accent, "mat": 7})
    if siren0.pos:
        nodes.append({"name": "Siren0", "mesh": siren0, "mat": 8})
    if siren1.pos:
        nodes.append({"name": "Siren1", "mesh": siren1, "mat": 9})

    # 4 раздельных колеса (для вращения и поворота передних!)
    r_wheel = 0.44 if car_type == "military" else (0.39 if car_type in ("suv", "fire") else 0.35)
    z_wheel = 1.65 if is_fire else (1.48 if is_tall else 1.32)
    x_wheel = 0.93 if is_tall else 0.87
    wheel_specs = [
        ("WheelFL", x_wheel, z_wheel),
        ("WheelFR", -x_wheel, z_wheel),
        ("WheelRL", x_wheel, -z_wheel),
        ("WheelRR", -x_wheel, -z_wheel),
    ]
    for wname, wx, wz in wheel_specs:
        wm = MeshBuilder()
        wm.add_cylinder_x(0, 0, 0, r_wheel, 0.27, 20)
        nodes.append({"name": wname, "mesh": wm, "mat": 1, "translation": [wx, r_wheel, wz]})
        rm = MeshBuilder()
        rm.add_cylinder_x(0, 0, 0, r_wheel * 0.60, 0.285, 12)
        nodes.append({"name": wname + "_Rim", "mesh": rm, "mat": 3, "translation": [wx, r_wheel, wz]})

    out_path = os.path.join(OUT_DIR, f"{car_type}.glb")
    write_glb(out_path, nodes, mats)
    print(f"Created {out_path} ({os.path.getsize(out_path)} bytes)")


def build_two_wheeler_glb(kind):
    """Генерирует .glb для велосипеда (bike.glb) и электросамоката (scooter.glb)."""
    is_bike = kind == "bike"
    body_col = (0.15, 0.45, 0.82, 1.0) if is_bike else (0.10, 0.78, 0.42, 1.0)
    mats = [
        make_mat(body_col, metallic=0.5, roughness=0.3),                     # 0 Body
        make_mat((0.10, 0.11, 0.13, 1.0), metallic=0.2, roughness=0.75),       # 1 Trim/Tire
        make_mat((0.82, 0.85, 0.90, 1.0), metallic=0.85, roughness=0.2),       # 2 Chrome
        make_mat((1.0, 0.97, 0.82, 1.0), metallic=0.0, roughness=0.2, emissive=(1.0, 0.95, 0.75)),  # 3 Headlight
    ]
    body = MeshBuilder()
    trim = MeshBuilder()
    chrome = MeshBuilder()
    head = MeshBuilder()

    if is_bike:
        r_w, z_w = 0.34, 0.56
        # Рама велосипеда
        body.add_box(0, 0.54, 0.0, 0.05, 0.06, 0.68, tilt_x=0.18)
        body.add_box(0, 0.48, -0.26, 0.05, 0.48, 0.05, tilt_x=-0.22)
        body.add_box(0, 0.64, 0.44, 0.05, 0.54, 0.05, tilt_x=-0.30)
        # Руль и сиденье
        chrome.add_box(0, 0.92, 0.36, 0.54, 0.04, 0.04)
        trim.add_box(0, 0.76, -0.32, 0.14, 0.06, 0.24)
        head.add_box(0, 0.84, 0.42, 0.08, 0.06, 0.06)
    else:
        r_w, z_w = 0.13, 0.44
        # Дека электросамоката + стойка + руль
        trim.add_box(0, 0.14, 0.0, 0.18, 0.05, 0.76)
        body.add_box(0, 0.62, 0.36, 0.06, 0.92, 0.06, tilt_x=-0.16)
        body.add_box(0, 1.06, 0.28, 0.48, 0.04, 0.04)
        trim.add_box(0, 1.09, 0.28, 0.10, 0.03, 0.08)  # экран
        head.add_box(0, 0.92, 0.36, 0.06, 0.05, 0.05)

    nodes = [n for n in [
        {"name": "Body", "mesh": body, "mat": 0},
        {"name": "Trim", "mesh": trim, "mat": 1},
        {"name": "Chrome", "mesh": chrome, "mat": 2},
        {"name": "Headlights", "mesh": head, "mat": 3},
    ] if n["mesh"].pos]

    for wname, wz in (("WheelFL", z_w), ("WheelRL", -z_w)):
        wm = MeshBuilder()
        wm.add_cylinder_x(0, 0, 0, r_w, 0.07, 18)
        nodes.append({"name": wname, "mesh": wm, "mat": 1, "translation": [0, r_w, wz]})
        rm = MeshBuilder()
        rm.add_cylinder_x(0, 0, 0, r_w * 0.72, 0.08, 12)
        nodes.append({"name": wname + "_Rim", "mesh": rm, "mat": 2, "translation": [0, r_w, wz]})

    out_path = os.path.join(OUT_DIR, f"{kind}.glb")
    write_glb(out_path, nodes, mats)
    print(f"Created {out_path} ({os.path.getsize(out_path)} bytes)")


if __name__ == "__main__":
    for t in ("civil", "suv", "van", "police", "ambulance", "fire", "military"):
        build_car_glb(t)
    for t in ("bike", "scooter"):
        build_two_wheeler_glb(t)
