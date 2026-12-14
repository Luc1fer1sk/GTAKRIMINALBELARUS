// Строит 3D-город из карты (public/maps/*.json), сгенерированной tools/build_map.py
import * as THREE from 'three';

const CHUNK = 400; // размер чанка в метрах (для отсечения невидимой геометрии)

// Цвета
const BUILDING_COLORS = [
  [0xe8dcc0, 0xd9c7a3, 0xf0e6d2, 0xc9b79c, 0xb5a58a], // 0 частный дом
  [0xe0e0e0, 0xcfd8dc, 0xf5f5f5, 0xd7ccc8, 0xbdbdbd], // 1 многоэтажка (панельки)
  [0x9e9e9e, 0x8d8d8d, 0xa1887f, 0x90a4ae],           // 2 промзона
  [0xfff8e1, 0xffffff, 0xe3f2fd],                     // 3 церковь
  [0xffe0b2, 0xb3e5fc, 0xe1bee7, 0xdcedc8, 0xffffff], // 4 магазин / офис / школа
  [0x8d6e63, 0x795548, 0x9e9e9e, 0x757575],           // 5 гараж / сарай
  [0xd7ccc8, 0xcfd8dc, 0xe0e0e0, 0xbcaaa4],           // 6 прочее
];
const ROOF_COLORS = [0x8d3b2b, 0x5d4037, 0x616161, 0x37474f, 0x6d4c41];
const ROAD_COLORS = [0x3a3a3c, 0x404042, 0x454547, 0x4a4a4c, 0x5a5650, 0x9e958a];
const ROAD_Y = [0.14, 0.13, 0.12, 0.11, 0.10, 0.09];
const GREEN_COLORS = [0x6a9a3c, 0x3f6e2a, 0x5f7f4a, 0x7a9450, 0x4c8c3c];

function hashRand(n) {
  const x = Math.sin(n * 12.9898) * 43758.5453;
  return x - Math.floor(x);
}

const _c = new THREE.Color();
function rgb(hex, jitter = 0, seed = 0) {
  _c.setHex(hex);
  if (jitter) {
    const j = (hashRand(seed) - 0.5) * jitter;
    _c.r = Math.min(1, Math.max(0, _c.r + j));
    _c.g = Math.min(1, Math.max(0, _c.g + j));
    _c.b = Math.min(1, Math.max(0, _c.b + j));
  }
  return [_c.r, _c.g, _c.b];
}

// Накопитель треугольников одного слоя одного чанка
class Bucket {
  constructor() { this.pos = []; this.nor = []; this.col = []; this.uv = []; }

  tri(a, b, c, n, color, ua = [0.01, 0.01], ub = ua, uc = ua) {
    // проверяем ориентацию, чтобы лицевая сторона смотрела по нормали
    const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
    const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
    const cx = aby * acz - abz * acy, cy = abz * acx - abx * acz, cz = abx * acy - aby * acx;
    if (cx * n[0] + cy * n[1] + cz * n[2] < 0) { [b, c] = [c, b]; [ub, uc] = [uc, ub]; }
    this.pos.push(...a, ...b, ...c);
    for (let i = 0; i < 3; i++) { this.nor.push(n[0], n[1], n[2]); this.col.push(color[0], color[1], color[2]); }
    this.uv.push(...ua, ...ub, ...uc);
  }

  quad(a, b, c, d, n, color, uvs) {
    if (uvs) { this.tri(a, b, c, n, color, uvs[0], uvs[1], uvs[2]); this.tri(a, c, d, n, color, uvs[0], uvs[2], uvs[3]); }
    else { this.tri(a, b, c, n, color); this.tri(a, c, d, n, color); }
  }

  toGeometry() {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(this.pos, 3));
    g.setAttribute('normal', new THREE.Float32BufferAttribute(this.nor, 3));
    g.setAttribute('color', new THREE.Float32BufferAttribute(this.col, 3));
    g.setAttribute('uv', new THREE.Float32BufferAttribute(this.uv, 2));
    g.computeBoundingSphere();
    return g;
  }
}

class Layer {
  constructor(material) { this.material = material; this.chunks = new Map(); }
  bucket(x, z) {
    const key = `${Math.floor(x / CHUNK)}_${Math.floor(z / CHUNK)}`;
    let b = this.chunks.get(key);
    if (!b) { b = new Bucket(); this.chunks.set(key, b); }
    return b;
  }
  addTo(group) {
    for (const b of this.chunks.values()) {
      if (!b.pos.length) continue;
      const m = new THREE.Mesh(b.toGeometry(), this.material);
      m.matrixAutoUpdate = false;
      group.add(m);
    }
  }
}

const UP = [0, 1, 0];

function toVec2List(pts) {
  const out = [];
  for (let i = 0; i < pts.length; i += 2) out.push(new THREE.Vector2(pts[i], pts[i + 1]));
  return out;
}

function flatPolygon(bucket, pts, y, color) {
  const contour = toVec2List(pts);
  let tris;
  try { tris = THREE.ShapeUtils.triangulateShape(contour, []); } catch { return; }
  for (const t of tris) {
    const a = contour[t[0]], b = contour[t[1]], c = contour[t[2]];
    bucket.tri([a.x, y, a.y], [b.x, y, b.y], [c.x, y, c.y], UP, color);
  }
}

// Лента вдоль полилинии (дороги, рельсы, реки)
function ribbon(bucket, pts, offset0, offset1, y, color) {
  const n = pts.length / 2;
  if (n < 2) return;
  const L = [], R = [];
  for (let i = 0; i < n; i++) {
    const x = pts[2 * i], z = pts[2 * i + 1];
    let tx = 0, tz = 0;
    if (i > 0) { const dx = x - pts[2 * i - 2], dz = z - pts[2 * i - 1]; const l = Math.hypot(dx, dz) || 1; tx += dx / l; tz += dz / l; }
    if (i < n - 1) { const dx = pts[2 * i + 2] - x, dz = pts[2 * i + 3] - z; const l = Math.hypot(dx, dz) || 1; tx += dx / l; tz += dz / l; }
    const tl = Math.hypot(tx, tz) || 1; tx /= tl; tz /= tl;
    // миттер-коэффициент для стыков
    let miter = 1;
    if (i > 0 && i < n - 1) {
      const dx = x - pts[2 * i - 2], dz = z - pts[2 * i - 1]; const l = Math.hypot(dx, dz) || 1;
      const cos = (dx / l) * tx + (dz / l) * tz;
      miter = Math.min(1 / Math.max(cos, 0.35), 2.5);
    }
    const nx = -tz * miter, nz = tx * miter;
    L.push([x + nx * offset0, y, z + nz * offset0]);
    R.push([x + nx * offset1, y, z + nz * offset1]);
  }
  for (let i = 0; i < n - 1; i++) bucket.quad(L[i], R[i], R[i + 1], L[i + 1], UP, color);
}

// Прерывистая разметка по центру дороги
function dashes(bucket, pts, y, color, dash = 3, gap = 6, halfW = 0.12) {
  let carry = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
    const len = Math.hypot(x1 - x0, z1 - z0);
    if (len < 0.01) continue;
    const dx = (x1 - x0) / len, dz = (z1 - z0) / len, nx = -dz * halfW, nz = dx * halfW;
    let s = carry;
    while (s < len) {
      const e = Math.min(s + dash, len);
      const ax = x0 + dx * s, az = z0 + dz * s, bx = x0 + dx * e, bz = z0 + dz * e;
      bucket.quad([ax + nx, y, az + nz], [ax - nx, y, az - nz], [bx - nx, y, bz - nz], [bx + nx, y, bz + nz], UP, color);
      s += dash + gap;
    }
    carry = s - len;
  }
}

function signedArea(pts) {
  let a = 0;
  const n = pts.length / 2;
  for (let i = 0; i < n; i++) {
    const j = (i + 1) % n;
    a += pts[2 * i] * pts[2 * j + 1] - pts[2 * j] * pts[2 * i + 1];
  }
  return a / 2;
}

// Текстура фасада: одна ячейка = один этаж x одно окно
function makeFacadeTexture() {
  const c = document.createElement('canvas');
  c.width = 64; c.height = 64;
  const g = c.getContext('2d');
  g.fillStyle = '#ffffff';
  g.fillRect(0, 0, 64, 64);
  g.fillStyle = '#5b6b7a';
  g.fillRect(16, 18, 32, 30);
  g.fillStyle = '#7f93a6';
  g.fillRect(18, 20, 13, 26);
  g.fillRect(33, 20, 13, 26);
  g.fillStyle = '#d0d0d0';
  g.fillRect(14, 48, 36, 3);
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 4;
  t.magFilter = THREE.LinearFilter;
  return t;
}

export function buildCity(map) {
  const group = new THREE.Group();
  group.name = 'city';

  const flatMat = new THREE.MeshLambertMaterial({ vertexColors: true });
  const facadeTex = makeFacadeTexture();
  const buildingMat = new THREE.MeshLambertMaterial({ vertexColors: true, map: facadeTex });

  const ground = new Layer(flatMat);
  const roads = new Layer(flatMat);
  const buildings = new Layer(buildingMat);

  // Земля
  const [W, H] = map.size;
  const groundGeo = new THREE.PlaneGeometry(W + 6000, H + 6000);
  groundGeo.rotateX(-Math.PI / 2);
  const groundMesh = new THREE.Mesh(groundGeo, new THREE.MeshLambertMaterial({ color: 0x6f7d4a }));
  groundMesh.name = 'ground';
  group.add(groundMesh);

  // Зелень, вода
  for (const g of map.green) {
    const kind = g[0], pts = g.slice(1);
    flatPolygon(ground.bucket(pts[0], pts[1]), pts, 0.02 + kind * 0.003, rgb(GREEN_COLORS[kind] ?? GREEN_COLORS[0], 0.04, pts[0]));
  }
  const waterColor = rgb(0x3d6f9c);
  for (const w of map.water) flatPolygon(ground.bucket(w[0], w[1]), w, 0.05, waterColor);
  for (const w of map.waterways) {
    const width = w[0], pts = w.slice(1);
    ribbon(ground.bucket(pts[0], pts[1]), pts, -width / 2, width / 2, 0.05, waterColor);
  }

  // Дороги
  const markColor = rgb(0xeeeeee);
  for (const r of map.roads) {
    const [code, width, , ] = r;
    const pts = r.slice(4);
    const b = roads.bucket(pts[0], pts[1]);
    if (code <= 3) {
      // обочина / тротуар
      ribbon(b, pts, -width / 2 - 1.6, width / 2 + 1.6, ROAD_Y[code] - 0.04, rgb(0x8a8680));
    }
    ribbon(b, pts, -width / 2, width / 2, ROAD_Y[code], rgb(ROAD_COLORS[code]));
    if (code <= 2) dashes(b, pts, ROAD_Y[code] + 0.02, markColor);
  }

  // Железная дорога (Барановичи — крупный ж/д узел!)
  const ballast = rgb(0x6b5e52), steel = rgb(0xb0b0b0);
  for (const pts of map.rails) {
    const b = roads.bucket(pts[0], pts[1]);
    ribbon(b, pts, -1.6, 1.6, 0.08, ballast);
    ribbon(b, pts, -0.8, -0.68, 0.16, steel);
    ribbon(b, pts, 0.68, 0.8, 0.16, steel);
  }

  // Здания
  const PLAIN = [0.02, 0.02]; // участок текстуры без окон
  for (let bi = 0; bi < map.buildings.length; bi++) {
    const bd = map.buildings[bi];
    const h = bd[0], kind = bd[1];
    const pts = bd.slice(2);
    const n = pts.length / 2;
    const b = buildings.bucket(pts[0], pts[1]);
    const palette = BUILDING_COLORS[kind] ?? BUILDING_COLORS[6];
    const wallColor = rgb(palette[Math.floor(hashRand(bi) * palette.length)], 0.06, bi + 1);
    const ccw = signedArea(pts) > 0;
    const hasWindows = kind !== 5;
    const floorH = kind === 2 ? 5 : 3;
    const winW = kind === 0 ? 4.5 : kind === 2 ? 6 : 3.2;

    let along = 0;
    for (let i = 0; i < n; i++) {
      const j = (i + 1) % n;
      const x0 = pts[2 * i], z0 = pts[2 * i + 1], x1 = pts[2 * j], z1 = pts[2 * j + 1];
      const dx = x1 - x0, dz = z1 - z0;
      const len = Math.hypot(dx, dz);
      if (len < 0.01) continue;
      let nx = dz / len, nz = -dx / len;
      if (!ccw) { nx = -nx; nz = -nz; }
      const normal = [nx, 0, nz];
      let uvs;
      if (hasWindows) {
        const u0 = along / winW, u1 = (along + len) / winW, v = h / floorH;
        uvs = [[u0, 0], [u1, 0], [u1, v], [u0, v]];
      } else {
        uvs = [PLAIN, PLAIN, PLAIN, PLAIN];
      }
      b.quad([x0, 0, z0], [x1, 0, z1], [x1, h, z1], [x0, h, z0], normal, wallColor, uvs);
      along += len;
    }

    // Крыша
    const roofColor = kind === 1 || kind === 2 || kind === 4
      ? rgb(0x707070, 0.08, bi)
      : rgb(ROOF_COLORS[Math.floor(hashRand(bi + 7) * ROOF_COLORS.length)], 0.05, bi);
    const contour = toVec2List(pts);
    let tris;
    try { tris = THREE.ShapeUtils.triangulateShape(contour, []); } catch { tris = []; }
    for (const t of tris) {
      const a = contour[t[0]], c1 = contour[t[1]], c2 = contour[t[2]];
      b.tri([a.x, h, a.y], [c1.x, h, c1.y], [c2.x, h, c2.y], UP, roofColor, PLAIN, PLAIN, PLAIN);
    }
  }

  ground.addTo(group);
  roads.addTo(group);
  buildings.addTo(group);
  return group;
}
