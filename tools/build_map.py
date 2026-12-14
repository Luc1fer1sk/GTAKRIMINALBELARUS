"""Превращает сырые данные OSM в компактную карту для игры.

Запуск:  python tools/build_map.py
Вход:    tools/raw/baranovichi_osm.json
Выход:   public/maps/baranovichi.json

Координаты переводятся в метры относительно центра карты:
  x — на восток, z — на юг (как в Three.js, где -z = север).
"""
import json
import math
import os
import zlib

HERE = os.path.dirname(__file__)
RAW = os.path.join(HERE, "raw", "baranovichi_osm.json")
OUT = os.path.join(HERE, "..", "public", "maps", "baranovichi.json")

# Точка спавна — центр Барановичей (район пл. Ленина)
SPAWN_LATLON = (53.1327, 26.0139)

ROAD_TYPES = {
    # тип: (код, ширина в метрах)
    "motorway": (0, 16), "trunk": (0, 15), "primary": (0, 13),
    "motorway_link": (1, 8), "trunk_link": (1, 8), "primary_link": (1, 8),
    "secondary": (1, 11), "secondary_link": (1, 7),
    "tertiary": (2, 9), "tertiary_link": (2, 6),
    "residential": (3, 7), "unclassified": (3, 7), "living_street": (3, 6), "road": (3, 7),
    "service": (4, 4.5), "track": (4, 3.5),
    "pedestrian": (5, 6), "footway": (5, 2.5), "path": (5, 2), "cycleway": (5, 2.5),
    "steps": (5, 2.5), "bridleway": (5, 2),
}

GREEN_KIND = {
    "park": 0, "garden": 0, "grass": 0, "village_green": 0, "recreation_ground": 0, "meadow": 0,
    "forest": 1, "wood": 1,
    "cemetery": 2, "allotments": 3, "pitch": 4, "stadium": 4,
}


def stable_rand(seed):
    return (zlib.crc32(str(seed).encode()) % 10000) / 10000.0


def parse_float(v):
    if v is None:
        return None
    try:
        return float(str(v).replace(",", ".").split(";")[0].strip().split(" ")[0])
    except ValueError:
        return None


def polygon_area(pts):
    a = 0.0
    n = len(pts) // 2
    for i in range(n):
        x1, z1 = pts[2 * i], pts[2 * i + 1]
        x2, z2 = pts[2 * ((i + 1) % n)], pts[2 * ((i + 1) % n) + 1]
        a += x1 * z2 - x2 * z1
    return abs(a) / 2


def building_info(el, area):
    """Возвращает (высота, вид). Вид: 0 дом, 1 многоэтажка, 2 промзона, 3 церковь, 4 магазин/офис, 5 гараж, 6 прочее."""
    t = el.get("tags", {})
    b = t.get("building", "yes")
    r = stable_rand(el["id"])

    if b in ("house", "detached", "semidetached_house", "bungalow", "farm", "hut", "cabin"):
        kind = 0
    elif b in ("apartments", "residential", "dormitory", "terrace"):
        kind = 1
    elif b in ("industrial", "warehouse", "factory", "manufacture", "hangar", "train_station", "transportation"):
        kind = 2
    elif b in ("church", "cathedral", "chapel", "mosque", "synagogue", "temple", "religious") or t.get("amenity") == "place_of_worship":
        kind = 3
    elif b in ("commercial", "retail", "office", "supermarket", "kiosk", "public", "civic", "school",
               "university", "hospital", "kindergarten", "college", "government", "hotel"):
        kind = 4
    elif b in ("garage", "garages", "shed", "roof", "carport", "greenhouse", "service"):
        kind = 5
    else:
        kind = 6

    h = parse_float(t.get("height"))
    if h is None:
        lv = parse_float(t.get("building:levels"))
        if lv is not None:
            h = lv * 3.0 + 1.0
    if h is None:
        if kind == 0:
            h = 4.5 + r * 3
        elif kind == 1:
            h = (5 if r < 0.6 else 9) * 3.0 + 1.0
        elif kind == 2:
            h = 6 + r * 6
        elif kind == 3:
            h = 14 + r * 10
        elif kind == 4:
            h = 8 + r * 8
        elif kind == 5:
            h = 2.8 + r * 0.6
        else:
            # неизвестный тип: решаем по площади
            if area < 60:
                h, kind = 3.0, 5
            elif area < 250:
                h, kind = 4.5 + r * 3, 0
            elif area < 1200:
                h = 10 + r * 9
            else:
                h = 8 + r * 10
    return round(min(h, 90), 1), kind


def main():
    with open(RAW, encoding="utf-8") as f:
        raw = json.load(f)
    s, w, n, e = raw["bbox"]
    lat0, lon0 = (s + n) / 2, (w + e) / 2
    kx = 111320.0 * math.cos(math.radians(lat0))
    kz = 110540.0

    def proj(lat, lon):
        return round((lon - lon0) * kx, 1), round(-(lat - lat0) * kz, 1)

    def flat(geom, closed=False):
        pts = []
        for p in geom:
            x, z = proj(p["lat"], p["lon"])
            if pts and pts[-2] == x and pts[-1] == z:
                continue
            pts += [x, z]
        if closed and len(pts) >= 4 and pts[0] == pts[-2] and pts[1] == pts[-1]:
            pts = pts[:-2]
        return pts

    buildings, roads, rails, water, waterways, green, places = [], [], [], [], [], [], []
    names = []
    name_idx = {}

    def name_id(name):
        if not name:
            return -1
        if name not in name_idx:
            name_idx[name] = len(names)
            names.append(name)
        return name_idx[name]

    for el in raw["elements"]:
        t = el.get("tags", {})
        if el["type"] == "node":
            if t.get("name"):
                x, z = proj(el["lat"], el["lon"])
                places.append([t["name"], x, z])
            continue
        geom = el.get("geometry")
        if not geom or len(geom) < 2:
            continue

        if "building" in t and t.get("building") not in ("no", "construction"):
            pts = flat(geom, closed=True)
            if len(pts) < 6:
                continue
            area = polygon_area(pts)
            if area < 8:
                continue
            h, kind = building_info(el, area)
            buildings.append([h, kind] + pts)
        elif "highway" in t:
            hw = t["highway"]
            if hw not in ROAD_TYPES or t.get("area") == "yes":
                continue
            code, width = ROAD_TYPES[hw]
            lanes = parse_float(t.get("lanes"))
            if lanes and code <= 3:
                width = round(max(3.8, lanes * 3.5), 1)
            elif t.get("oneway") == "yes" and code >= 2:
                width = min(width, 4.5)
            pts = flat(geom)
            if len(pts) < 4:
                continue
            bridge = 1 if t.get("bridge") in ("yes", "viaduct") else 0
            roads.append([code, width, name_id(t.get("name")), bridge] + pts)
        elif "railway" in t:
            pts = flat(geom)
            if len(pts) >= 4:
                rails.append(pts)
        elif t.get("natural") == "water":
            pts = flat(geom, closed=True)
            if len(pts) >= 6:
                water.append(pts)
        elif "waterway" in t:
            pts = flat(geom)
            if len(pts) >= 4:
                wtype = t["waterway"]
                width = 12 if wtype == "river" else 4 if wtype in ("stream", "canal") else 2
                waterways.append([width] + pts)
        else:
            k = t.get("leisure") or t.get("landuse") or t.get("natural")
            if k in GREEN_KIND:
                pts = flat(geom, closed=True)
                if len(pts) >= 6:
                    green.append([GREEN_KIND[k]] + pts)

    sx, sz = proj(*SPAWN_LATLON)
    # спавн — ближайшая точка на крупной дороге
    best, spawn = 1e18, [sx, sz, 0]
    for r in roads:
        if r[0] > 3:
            continue
        p = r[4:]
        for i in range(0, len(p) - 2, 2):
            d = (p[i] - sx) ** 2 + (p[i + 1] - sz) ** 2
            if d < best:
                best = d
                ang = math.atan2(p[i + 2] - p[i], p[i + 3] - p[i + 1])
                spawn = [p[i], p[i + 1], round(ang, 3)]

    half_w = round((e - w) / 2 * kx)
    half_h = round((n - s) / 2 * kz)
    out = {
        "name": "Барановичи",
        "center": [lat0, lon0],
        "size": [half_w * 2, half_h * 2],
        "spawn": spawn,
        "names": names,
        "buildings": buildings,
        "roads": roads,
        "rails": rails,
        "water": water,
        "waterways": waterways,
        "green": green,
        "places": places,
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, separators=(",", ":"))
    print(f"Здания: {len(buildings)}, дороги: {len(roads)}, ж/д: {len(rails)}, вода: {len(water) + len(waterways)}, "
          f"зелень: {len(green)}, районы: {len(places)}")
    print("Размер карты:", out["size"], "м  ->", os.path.normpath(OUT), f"({os.path.getsize(OUT) // 1024} КБ)")


if __name__ == "__main__":
    main()
