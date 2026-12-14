"""Скачивает данные OpenStreetMap для Барановичей через Overpass API.

Запуск:  python tools/fetch_osm.py
Результат: tools/raw/baranovichi_osm.json (сырые данные, в git не коммитятся)

Город качается кусками (тайлами), потому что публичные серверы Overpass
не любят большие запросы.
"""
import json
import os
import sys
import time
import urllib.parse
import urllib.request

# Границы карты (юг, запад, север, восток) — весь город Барановичи
BBOX = (53.100, 25.950, 53.165, 26.080)
TILES_LAT = 4
TILES_LON = 4

FILTERS = [
    'way["building"]',
    'way["highway"]',
    'way["railway"~"rail|tram|light_rail"]',
    'way["natural"~"water|wood"]',
    'way["waterway"]',
    'way["landuse"~"grass|forest|meadow|recreation_ground|cemetery|allotments|village_green"]',
    'way["leisure"~"park|garden|pitch|stadium"]',
    'node["place"~"suburb|neighbourhood|quarter"]',
]

SERVERS = [
    "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
    "https://overpass-api.de/api/interpreter",
    "https://overpass.kumi.systems/api/interpreter",
]


def query_for(s, w, n, e):
    body = "".join(f"  {f}({s},{w},{n},{e});\n" for f in FILTERS)
    return f"[out:json][timeout:120];\n(\n{body});\nout geom tags;"


def fetch(q, attempts=2):
    data = urllib.parse.urlencode({"data": q}).encode()
    for attempt in range(attempts):
        for url in SERVERS:
            try:
                req = urllib.request.Request(url, data=data, headers={"User-Agent": "GTAKRIMINALBELARUS/0.1"})
                with urllib.request.urlopen(req, timeout=180) as resp:
                    body = resp.read()
                return json.loads(body)
            except Exception as e:  # noqa: BLE001
                print("   ошибка", url, "->", str(e)[:80])
        time.sleep(5 * (attempt + 1))
    raise RuntimeError("Все серверы Overpass недоступны, попробуйте позже")


def main():
    out_dir = os.path.join(os.path.dirname(__file__), "raw")
    os.makedirs(out_dir, exist_ok=True)
    out_path = os.path.join(out_dir, "baranovichi_osm.json")

    s0, w0, n0, e0 = BBOX
    dlat = (n0 - s0) / TILES_LAT
    dlon = (e0 - w0) / TILES_LON
    cache_dir = os.path.join(out_dir, "tiles")
    os.makedirs(cache_dir, exist_ok=True)
    elements = {}

    def load_tile(s, w, n, e, depth=0):
        """Качает тайл (с кэшем). Если сервер не справился — делит тайл на 4 части."""
        s, w, n, e = (round(v, 5) for v in (s, w, n, e))
        cache = os.path.join(cache_dir, f"{s}_{w}_{n}_{e}.json")
        if os.path.exists(cache):
            with open(cache, encoding="utf-8") as f:
                res = json.load(f)
        else:
            try:
                res = fetch(query_for(s, w, n, e), attempts=1 if depth < 2 else 3)
            except RuntimeError:
                if depth >= 3:
                    raise
                print("   тайл тяжёлый, делим на 4 части")
                ms, mw = (s + n) / 2, (w + e) / 2
                for part in ((s, w, ms, mw), (s, mw, ms, e), (ms, w, n, mw), (ms, mw, n, e)):
                    load_tile(*part, depth=depth + 1)
                return
            with open(cache, "w", encoding="utf-8") as f:
                json.dump(res, f)
        for el in res.get("elements", []):
            elements[(el["type"], el["id"])] = el

    for i in range(TILES_LAT):
        for j in range(TILES_LON):
            s, n = s0 + i * dlat, s0 + (i + 1) * dlat
            w, e = w0 + j * dlon, w0 + (j + 1) * dlon
            print(f"Тайл {i * TILES_LON + j + 1}/{TILES_LAT * TILES_LON}", flush=True)
            load_tile(s, w, n, e)
            print("   всего объектов:", len(elements), flush=True)

    with open(out_path, "w", encoding="utf-8") as f:
        json.dump({"bbox": BBOX, "elements": list(elements.values())}, f, ensure_ascii=False)
    print("Готово ->", out_path)


if __name__ == "__main__":
    try:
        main()
    except RuntimeError as err:
        print(err)
        sys.exit(1)
