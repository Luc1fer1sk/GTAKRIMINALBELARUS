// Строит реалистичный 3D-город из карты (public/maps/*.json)
import * as THREE from 'three';

const CHUNK = 900; // крупный чанк: в 4-5 раз меньше draw calls при том же отсечении камерой

const BUILDING_COLORS = [
  [0xe8dcc0, 0xd9c7a3, 0xf0e6d2, 0xc9b79c, 0xb5a58a], // 0 частный дом
  [0xdcdcdc, 0xc8d2d8, 0xeae6df, 0xd5c7be, 0xbec4c8], // 1 многоэтажка (панельки)
  [0x9e9e9e, 0x8d8d8d, 0xa1887f, 0x90a4ae],           // 2 промзона
  [0xfff8e1, 0xffffff, 0xe3f2fd],                     // 3 церковь
  [0xffe0b2, 0xb3e5fc, 0xe1bee7, 0xdcedc8, 0xf5f5f5], // 4 магазин / офис / школа
  [0x8d6e63, 0x795548, 0x9e9e9e, 0x757575],           // 5 гараж / сарай
  [0xd7ccc8, 0xcfd8dc, 0xe0e0e0, 0xbcaaa4],           // 6 прочее
];
const ROOF_COLORS = [0x8d3b2b, 0x5d4037, 0x455a64, 0x6d4c41, 0x3e5c3a];
const ROAD_COLORS = [0x2e2f33, 0x35363a, 0x3c3d42, 0x434449, 0x58534b, 0x9c9388];
const ROAD_Y = [0.14, 0.13, 0.12, 0.11, 0.10, 0.09];
const GREEN_COLORS = [0x5e8c38, 0x3b6826, 0x557542, 0x6f8b48, 0x48853a];

function hashRand(n) {
  const x = Math.sin(n * 12.9898 + 78.233) * 43758.5453;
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

class Bucket {
  constructor() { this.pos = []; this.nor = []; this.col = []; this.uv = []; }

  tri(a, b, c, n, color, ua = [0.01, 0.01], ub = ua, uc = ua, ca = 1, cb = 1, cc = 1) {
    const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
    const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
    const cx = aby * acz - abz * acy, cy = abz * acx - abx * acz, cz = abx * acy - aby * acx;
    if (cx * n[0] + cy * n[1] + cz * n[2] < 0) {
      [b, c] = [c, b]; [ub, uc] = [uc, ub]; [cb, cc] = [cc, cb];
    }
    this.pos.push(...a, ...b, ...c);
    this.nor.push(n[0], n[1], n[2], n[0], n[1], n[2], n[0], n[1], n[2]);
    this.col.push(color[0] * ca, color[1] * ca, color[2] * ca);
    this.col.push(color[0] * cb, color[1] * cb, color[2] * cb);
    this.col.push(color[0] * cc, color[1] * cc, color[2] * cc);
    this.uv.push(...ua, ...ub, ...uc);
  }

  // Треугольник с вычисляемой нормалью (для скатных крыш и наклонных аппарелей)
  triAuto(a, b, c, color, ua = [0.01, 0.01], ub = ua, uc = ua) {
    const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
    const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
    let nx = aby * acz - abz * acy, ny = abz * acx - abx * acz, nz = abx * acy - aby * acx;
    const l = Math.hypot(nx, ny, nz) || 1;
    nx /= l; ny /= l; nz /= l;
    if (ny < 0) { [b, c] = [c, b]; [ub, uc] = [uc, ub]; nx = -nx; ny = -ny; nz = -nz; }
    this.pos.push(...a, ...b, ...c);
    for (let i = 0; i < 3; i++) { this.nor.push(nx, ny, nz); this.col.push(color[0], color[1], color[2]); }
    this.uv.push(...ua, ...ub, ...uc);
  }

  quad(a, b, c, d, n, color, uvs, ao = null) {
    const k0 = ao ? ao[0] : 1, k1 = ao ? ao[1] : 1, k2 = ao ? ao[2] : 1, k3 = ao ? ao[3] : 1;
    if (uvs) {
      this.tri(a, b, c, n, color, uvs[0], uvs[1], uvs[2], k0, k1, k2);
      this.tri(a, c, d, n, color, uvs[0], uvs[2], uvs[3], k0, k2, k3);
    } else {
      this.tri(a, b, c, n, color, undefined, undefined, undefined, k0, k1, k2);
      this.tri(a, c, d, n, color, undefined, undefined, undefined, k0, k2, k3);
    }
  }

  quadAny(a, b, c, d, color, uvs) {
    const abx = b[0] - a[0], aby = b[1] - a[1], abz = b[2] - a[2];
    const acx = c[0] - a[0], acy = c[1] - a[1], acz = c[2] - a[2];
    let nx = aby * acz - abz * acy, ny = abz * acx - abx * acz, nz = abx * acy - aby * acx;
    const l = Math.hypot(nx, ny, nz) || 1;
    const n = [nx / l, ny / l, nz / l];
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
  constructor(material, castShadow = false, receiveShadow = true) {
    this.material = material;
    this.castShadow = castShadow;
    this.receiveShadow = receiveShadow;
    this.chunks = new Map();
  }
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
      m.castShadow = this.castShadow;
      m.receiveShadow = this.receiveShadow;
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

function flatPolygon(bucket, pts, y, color, uvScale = 0) {
  const contour = toVec2List(pts);
  let tris;
  try { tris = THREE.ShapeUtils.triangulateShape(contour, []); } catch { return; }
  for (const t of tris) {
    const a = contour[t[0]], b = contour[t[1]], c = contour[t[2]];
    if (uvScale > 0) {
      bucket.tri([a.x, y, a.y], [b.x, y, b.y], [c.x, y, c.y], UP, color,
        [a.x * uvScale, a.y * uvScale], [b.x * uvScale, b.y * uvScale], [c.x * uvScale, c.y * uvScale]);
    } else {
      bucket.tri([a.x, y, a.y], [b.x, y, b.y], [c.x, y, c.y], UP, color);
    }
  }
}

function polylineLength(pts) {
  let total = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    total += Math.hypot(pts[i + 2] - pts[i], pts[i + 3] - pts[i + 1]);
  }
  return total;
}

// Профиль высоты моста (0 на концах, подъём в середине до maxH)
function bridgeHeightAt(s, totalLen, maxH = 4.8) {
  if (totalLen < 10) return 0.6;
  const t = Math.min(1, Math.max(0, s / totalLen));
  const ramp = Math.min(0.28, 18 / totalLen);
  if (t < ramp) return 0.14 + (maxH - 0.14) * Math.sin((t / ramp) * Math.PI * 0.5);
  if (t > 1 - ramp) return 0.14 + (maxH - 0.14) * Math.sin(((1 - t) / ramp) * Math.PI * 0.5);
  return maxH;
}

function ribbon(bucket, pts, offset0, offset1, y, color, heights = null) {
  const n = pts.length / 2;
  if (n < 2) return;
  const L = [], R = [];
  for (let i = 0; i < n; i++) {
    const x = pts[2 * i], z = pts[2 * i + 1];
    const yi = heights ? heights[i] : y;
    let tx = 0, tz = 0;
    if (i > 0) { const dx = x - pts[2 * i - 2], dz = z - pts[2 * i - 1]; const l = Math.hypot(dx, dz) || 1; tx += dx / l; tz += dz / l; }
    if (i < n - 1) { const dx = pts[2 * i + 2] - x, dz = pts[2 * i + 3] - z; const l = Math.hypot(dx, dz) || 1; tx += dx / l; tz += dz / l; }
    const tl = Math.hypot(tx, tz) || 1; tx /= tl; tz /= tl;
    let miter = 1;
    if (i > 0 && i < n - 1) {
      const dx = x - pts[2 * i - 2], dz = z - pts[2 * i - 1]; const l = Math.hypot(dx, dz) || 1;
      const cos = (dx / l) * tx + (dz / l) * tz;
      miter = Math.min(1 / Math.max(cos, 0.65), 1.35);
    }
    const nx = -tz * miter, nz = tx * miter;
    L.push([x + nx * offset0, yi, z + nz * offset0]);
    R.push([x + nx * offset1, yi, z + nz * offset1]);
  }
  for (let i = 0; i < n - 1; i++) {
    const a = L[i], b = R[i], c = R[i + 1], d = L[i + 1];
    const uvs = [
      [a[0] * 0.14, a[2] * 0.14],
      [b[0] * 0.14, b[2] * 0.14],
      [c[0] * 0.14, c[2] * 0.14],
      [d[0] * 0.14, d[2] * 0.14],
    ];
    if (heights) bucket.quadAny(a, b, c, d, color, uvs);
    else bucket.quad(a, b, c, d, UP, color, uvs);
  }
  return { L, R };
}

// Круглая асфальтовая заглушка на стыках и перекрёстках дорог (убирает щели и углы)
function roadCap(bucket, x, z, r, y, color) {
  const segs = 10;
  const c = [x, y, z];
  for (let i = 0; i < segs; i++) {
    const a0 = (i / segs) * Math.PI * 2;
    const a1 = ((i + 1) / segs) * Math.PI * 2;
    const p0 = [x + Math.cos(a0) * r, y, z + Math.sin(a0) * r];
    const p1 = [x + Math.cos(a1) * r, y, z + Math.sin(a1) * r];
    bucket.tri(c, p0, p1, UP, color, [x * 0.14, z * 0.14], [p0[0] * 0.14, p0[2] * 0.14], [p1[0] * 0.14, p1[2] * 0.14]);
  }
}

// 3D мост / путепровод с плитой, перилами и бетонными опорами
function buildBridge(roadsBucket, structBucket, pts, width, baseY) {
  // разбиваем длинные сегменты моста, чтобы профиль подъёма был плавным
  const dense = [pts[0], pts[1]];
  for (let i = 0; i < pts.length - 2; i += 2) {
    const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
    const len = Math.hypot(x1 - x0, z1 - z0);
    const steps = Math.max(1, Math.ceil(len / 10));
    for (let s = 1; s <= steps; s++) {
      dense.push(x0 + (x1 - x0) * (s / steps), z0 + (z1 - z0) * (s / steps));
    }
  }
  const totalLen = polylineLength(dense);
  const maxH = totalLen > 35 ? 5.2 : 2.6;
  const heights = [baseY];
  let acc = 0;
  for (let i = 2; i < dense.length; i += 2) {
    acc += Math.hypot(dense[i] - dense[i - 2], dense[i + 1] - dense[i - 1]);
    heights.push(Math.max(baseY, bridgeHeightAt(acc, totalLen, maxH)));
  }

  const hw = width / 2;
  const deckCol = rgb(0x3a3b40);
  const sideCol = rgb(0x8e9296);
  const railCol = rgb(0xc8cdd2);
  const pillarCol = rgb(0x7c8085);

  const res = ribbon(roadsBucket, dense, -hw, hw, baseY, deckCol, heights);
  if (!res) return;
  const { L, R } = res;

  // Бортики/парапеты моста + толщина пролёта
  const railH = 1.05;
  const slabD = 0.75;
  for (let i = 0; i < L.length - 1; i++) {
    const l0 = L[i], l1 = L[i + 1], r0 = R[i], r1 = R[i + 1];
    // Левое ограждение (снаружи и внутри)
    structBucket.quadAny(l0, [l0[0], l0[1] + railH, l0[2]], [l1[0], l1[1] + railH, l1[2]], l1, railCol);
    structBucket.quadAny(l1, [l1[0], l1[1] + railH, l1[2]], [l0[0], l0[1] + railH, l0[2]], l0, railCol);
    // Правое ограждение
    structBucket.quadAny(r0, [r0[0], r0[1] + railH, r0[2]], [r1[0], r1[1] + railH, r1[2]], r1, railCol);
    structBucket.quadAny(r1, [r1[0], r1[1] + railH, r1[2]], [r0[0], r0[1] + railH, r0[2]], r0, railCol);
    // Боковины плиты моста
    structBucket.quadAny([l0[0], l0[1] - slabD, l0[2]], l0, l1, [l1[0], l1[1] - slabD, l1[2]], sideCol);
    structBucket.quadAny([r0[0], r0[1] - slabD, r0[2]], r0, r1, [r1[0], r1[1] - slabD, r1[2]], sideCol);
    // Днище моста
    structBucket.quadAny(
      [l0[0], l0[1] - slabD, l0[2]],
      [r0[0], r0[1] - slabD, r0[2]],
      [r1[0], r1[1] - slabD, r1[2]],
      [l1[0], l1[1] - slabD, l1[2]],
      sideCol
    );
  }

  // Круглые железобетонные опоры (быки) там, где мост поднят над землёй
  for (let i = 2; i < L.length - 2; i += 3) {
    const yTop = heights[i] - slabD;
    if (yTop < 1.2) continue;
    const cx = (L[i][0] + R[i][0]) / 2;
    const cz = (L[i][2] + R[i][2]) / 2;
    const r = 0.72;
    const segs = 10;
    for (let k = 0; k < segs; k++) {
      const a0 = (k / segs) * Math.PI * 2;
      const a1 = ((k + 1) / segs) * Math.PI * 2;
      const x0 = cx + Math.cos(a0) * r, z0 = cz + Math.sin(a0) * r;
      const x1 = cx + Math.cos(a1) * r, z1 = cz + Math.sin(a1) * r;
      const nx = Math.cos((a0 + a1) / 2), nz = Math.sin((a0 + a1) / 2);
      structBucket.quad([x0, 0, z0], [x1, 0, z1], [x1, yTop, z1], [x0, yTop, z0], [nx, 0, nz], pillarCol);
    }
  }
}

function dashes(bucket, pts, y, color, offset = 0, dash = 3.2, gap = 6.5, halfW = 0.10) {
  let carry = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
    const len = Math.hypot(x1 - x0, z1 - z0);
    if (len < 0.01) continue;
    const dx = (x1 - x0) / len, dz = (z1 - z0) / len;
    const perpX = -dz, perpZ = dx;
    const nx = perpX * halfW, nz = perpZ * halfW;
    const ox = perpX * offset, oz = perpZ * offset;
    let s = carry;
    while (s < len) {
      const e = Math.min(s + dash, len);
      const ax = x0 + dx * s + ox, az = z0 + dz * s + oz;
      const bx = x0 + dx * e + ox, bz = z0 + dz * e + oz;
      bucket.quad([ax + nx, y, az + nz], [ax - nx, y, az - nz], [bx - nx, y, bz - nz], [bx + nx, y, bz + nz], UP, color);
      s += dash + gap;
    }
    carry = s - len;
  }
}

// Шпалы вдоль ж/д путей
function sleepers(bucket, pts, y, color, step = 1.6, halfLen = 1.25, halfW = 0.14) {
  let carry = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
    const len = Math.hypot(x1 - x0, z1 - z0);
    if (len < 0.01) continue;
    const dx = (x1 - x0) / len, dz = (z1 - z0) / len;
    const nx = -dz * halfLen, nz = dx * halfLen;
    let s = carry;
    while (s < len) {
      const cx = x0 + dx * s, cz = z0 + dz * s;
      const fx = dx * halfW, fz = dz * halfW;
      bucket.quad(
        [cx - fx + nx, y, cz - fz + nz],
        [cx - fx - nx, y, cz - fz - nz],
        [cx + fx - nx, y, cz + fz - nz],
        [cx + fx + nx, y, cz + fz + nz],
        UP, color
      );
      s += step;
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

function centroid(pts) {
  let sx = 0, sz = 0;
  const n = pts.length / 2;
  for (let i = 0; i < n; i++) { sx += pts[2 * i]; sz += pts[2 * i + 1]; }
  return [sx / n, sz / n];
}

// Текстура фасада (256x256): реальная фототекстура Poly Haven (штукатурка / кирпич / офис) + окна с отражением
function makeFacadeTexture(texFile = 'plaster_diff.jpg', warmWindows = false) {
  const c = document.createElement('canvas');
  c.width = 256; c.height = 256;
  const g = c.getContext('2d');

  const drawOverlay = () => {
    // межпанельные швы / цокольные линии
    g.fillStyle = 'rgba(0,0,0,0.16)';
    g.fillRect(0, 0, 256, 5);
    g.fillRect(0, 0, 4, 256);
    // проём окна
    g.fillStyle = '#1d2630';
    g.fillRect(54, 54, 148, 134);
    const grad = g.createLinearGradient(0, 54, 0, 188);
    if (warmWindows) {
      grad.addColorStop(0, '#789cc2');
      grad.addColorStop(0.65, '#46617a');
      grad.addColorStop(1, '#314456');
    } else {
      grad.addColorStop(0, '#8db4d8');
      grad.addColorStop(0.55, '#506f8c');
      grad.addColorStop(1, '#28394a');
    }
    g.fillStyle = grad;
    g.fillRect(62, 62, 62, 118);
    g.fillRect(132, 62, 62, 118);
    g.fillStyle = '#f2f2f2';
    g.fillRect(124, 54, 8, 134);
    g.fillRect(54, 54, 148, 6);
    g.fillStyle = '#b9bcc0';
    g.fillRect(46, 188, 164, 10);
    g.fillStyle = 'rgba(0,0,0,0.22)';
    g.fillRect(48, 198, 160, 6);
  };

  g.fillStyle = texFile.includes('brick') ? '#c49682' : '#eae8e3';
  g.fillRect(0, 0, 256, 256);
  drawOverlay();

  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 8;
  t.magFilter = THREE.LinearFilter;

  const img = new Image();
  img.onload = () => {
    g.drawImage(img, 0, 0, 256, 256);
    drawOverlay();
    t.needsUpdate = true;
  };
  img.src = import.meta.env.BASE_URL + 'textures/' + texFile;
  return t;
}

// Несколько отделений милиции / ГОВД по разным районам Барановичей
export const GOVD_STATIONS = [
  { name: 'Барановичский ГОВД (ул. Чкалова, 5)', x: 642.8, z: 161.5 },
  { name: 'Опорный пункт ГОВД (Вокзал Полесские)', x: 280.0, z: 950.0 },
  { name: 'Отделение милиции (Северный мкр-н)', x: -950.0, z: -1350.0 },
];
export const GOVD_POS = GOVD_STATIONS[0];

// Воинские части Барановичей (61-я истребительная авиабаза на ул. Войкова, 4 + В/ч 7404)
export const MILITARY_BASES = [
  { name: 'В/ч 54804 • 61-я Авиабаза (ул. Войкова, 4)', x: 1550.4, z: 1107.4, radius: 36, hasJet: true },
  { name: 'В/ч 7404 • Закрытая территория', x: -1950.0, z: 350.0, radius: 34, hasJet: false },
];

// Анимированный шейдер реалистичной воды (волны, блики солнца, отражение неба)
function makeWaterMaterial() {
  return new THREE.ShaderMaterial({
    uniforms: {
      uTime: { value: 0 },
      uSunDir: { value: new THREE.Vector3(-0.5, 0.75, 0.35).normalize() },
    },
    vertexShader: `
      varying vec3 vWorldPos;
      void main() {
        vec4 wp = modelMatrix * vec4(position, 1.0);
        vWorldPos = wp.xyz;
        gl_Position = projectionMatrix * viewMatrix * wp;
      }
    `,
    fragmentShader: `
      uniform float uTime;
      uniform vec3 uSunDir;
      varying vec3 vWorldPos;

      float wave(vec2 p, float t) {
        return sin(p.x * 0.45 + t * 1.4) * 0.5
             + cos(p.y * 0.55 - t * 1.1) * 0.5
             + sin((p.x + p.y) * 0.32 + t * 0.9) * 0.4;
      }

      void main() {
        vec2 p = vWorldPos.xz;
        float e = 0.25;
        float h0 = wave(p, uTime);
        float hx = wave(p + vec2(e, 0.0), uTime);
        float hz = wave(p + vec2(0.0, e), uTime);
        vec3 n = normalize(vec3((h0 - hx) * 0.28, 1.0, (h0 - hz) * 0.28));

        vec3 viewDir = normalize(cameraPosition - vWorldPos);
        float fresnel = pow(1.0 - max(dot(viewDir, n), 0.0), 3.0);

        vec3 deepCol = vec3(0.06, 0.22, 0.36);
        vec3 shallowCol = vec3(0.11, 0.38, 0.52);
        vec3 skyCol = vec3(0.62, 0.80, 0.96);

        vec3 col = mix(deepCol, shallowCol, clamp(h0 * 0.25 + 0.5, 0.0, 1.0));
        col = mix(col, skyCol, clamp(fresnel * 0.75 + 0.12, 0.0, 0.85));

        // Солнечные блики на ряби
        vec3 halfV = normalize(uSunDir + viewDir);
        float spec = pow(max(dot(n, halfV), 0.0), 90.0);
        col += vec3(1.0, 0.95, 0.82) * spec * 1.15;

        gl_FragColor = vec4(col, 0.92);
      }
    `,
    transparent: true,
  });
}

function buildGOVDLandmark(group) {
  for (const st of GOVD_STATIONS) {
    const g = new THREE.Group();
    g.position.set(st.x, 0, st.z);

    const pad = new THREE.Mesh(
      new THREE.PlaneGeometry(34, 26),
      new THREE.MeshStandardMaterial({ color: 0x35373b, roughness: 0.9 })
    );
    pad.rotation.x = -Math.PI / 2;
    pad.position.y = 0.16;
    g.add(pad);

    const c = document.createElement('canvas');
    c.width = 512; c.height = 128;
    const ctx = c.getContext('2d');
    ctx.fillStyle = '#12223d';
    ctx.fillRect(0, 0, 512, 128);
    ctx.strokeStyle = '#ffd54f';
    ctx.lineWidth = 6;
    ctx.strokeRect(4, 4, 504, 120);
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 30px Segoe UI, Arial';
    ctx.textAlign = 'center';
    ctx.fillText('МИЛИЦИЯ • ГОВД 102', 256, 54);
    ctx.fillStyle = '#ffd54f';
    ctx.font = 'bold 20px Segoe UI, Arial';
    ctx.fillText(st.name, 256, 94);
    const signTex = new THREE.CanvasTexture(c);
    signTex.colorSpace = THREE.SRGBColorSpace;

    const signBoard = new THREE.Mesh(
      new THREE.BoxGeometry(8.5, 2.2, 0.25),
      new THREE.MeshBasicMaterial({ map: signTex })
    );
    signBoard.position.set(0, 5.2, -11);
    g.add(signBoard);

    const postMat = new THREE.MeshStandardMaterial({ color: 0x454a50, metalness: 0.5, roughness: 0.4 });
    for (const sx of [-3.8, 3.8]) {
      const post = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.14, 5.2, 8), postMat);
      post.position.set(sx, 2.6, -11);
      g.add(post);
    }
    const bar = new THREE.Mesh(new THREE.BoxGeometry(5.5, 0.12, 0.12), new THREE.MeshBasicMaterial({ color: 0xd32f2f }));
    bar.position.set(0, 1.1, 10);
    g.add(bar);

    group.add(g);
  }
}

// Реальная 1K PBR-текстура травы с Poly Haven (CC0) с фоллбеком
function makeGroundTexture() {
  const loader = new THREE.TextureLoader();
  const t = loader.load(import.meta.env.BASE_URL + 'textures/grass_diff.jpg');
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(900, 900);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

// Реальная 1K PBR-текстура асфальта с Poly Haven (CC0)
function makeAsphaltTextures() {
  const loader = new THREE.TextureLoader();
  const base = import.meta.env.BASE_URL + 'textures/';
  const map = loader.load(base + 'asphalt_diff.jpg');
  const normalMap = loader.load(base + 'asphalt_nor.jpg');
  for (const tex of [map, normalMap]) {
    tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(1, 1);
    tex.anisotropy = 4;
  }
  map.colorSpace = THREE.SRGBColorSpace;
  return { map, normalMap };
}

// Реалистичные многоярусные деревья и столбы с кронштейнами + проверка, что НЕ на дороге и НЕ в здании
function buildProps(map, group, index) {
  const treePositions = [];
  const canPlaceTree = (x, z) => {
    if (index && (index.isOnRoadOrRail(x, z, 2.6) || index.resolveCircle(x, z, 0.9).hit)) return false;
    return true;
  };

  // Деревья в парках и лесополосах
  for (const g of map.green) {
    const kind = g[0];
    const pts = g.slice(1);
    let minX = Infinity, minZ = Infinity, maxX = -Infinity, maxZ = -Infinity;
    for (let i = 0; i < pts.length; i += 2) {
      minX = Math.min(minX, pts[i]); maxX = Math.max(maxX, pts[i]);
      minZ = Math.min(minZ, pts[i + 1]); maxZ = Math.max(maxZ, pts[i + 1]);
    }
    const area = (maxX - minX) * (maxZ - minZ);
    if (area < 300 || kind === 4) continue;
    const count = Math.min(kind === 1 ? 14 : 6, Math.max(1, Math.floor(area / 4500)));
    for (let k = 0; k < count; k++) {
      const rx = minX + hashRand(pts[0] + k * 13.7) * (maxX - minX);
      const rz = minZ + hashRand(pts[1] + k * 29.1) * (maxZ - minZ);
      if (canPlaceTree(rx, rz)) {
        treePositions.push([rx, rz, 0.8 + hashRand(rx + rz) * 0.55]);
        if (index) index.addPropCollider(rx, rz, 0.45);
      }
      if (treePositions.length >= 2400) break;
    }
    if (treePositions.length >= 2400) break;
  }

  // Деревья и фонари строго вдоль обочин/тротуаров крупных дорог
  const lampPositions = [];
  for (let ri = 0; ri < map.roads.length; ri++) {
    const r = map.roads[ri];
    const [code, width, , bridge] = r;
    if (code > 2 || bridge) continue;
    const pts = r.slice(4);
    let acc = 0;
    for (let i = 0; i < pts.length - 2; i += 2) {
      const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
      const len = Math.hypot(x1 - x0, z1 - z0);
      if (len < 1) continue;
      const dx = (x1 - x0) / len, dz = (z1 - z0) / len;
      const nx = -dz, nz = dx;
      for (let s = 15; s < len - 5; s += 44) {
        acc += 44;
        const px = x0 + dx * s, pz = z0 + dz * s;
        const side = (Math.floor(acc / 44) % 2 === 0) ? 1 : -1;
        const off = width / 2 + 1.4;
        const lx = px + nx * off * side, lz = pz + nz * off * side;
        const yaw = Math.atan2(-nx * side, -nz * side);
        if (lampPositions.length < 1800 && (!index || !index.isOnRoadOrRail(lx, lz, 0.9))) {
          lampPositions.push([lx, lz, yaw]);
          if (index) index.addPropCollider(lx, lz, 0.35);
        }
        const tx = px + nx * (off + 2.8) * (-side), tz = pz + nz * (off + 2.8) * (-side);
        if (treePositions.length < 3200 && hashRand(lx + lz) > 0.48 && canPlaceTree(tx, tz)) {
          treePositions.push([tx, tz, 0.78 + hashRand(px) * 0.45]);
          if (index) index.addPropCollider(tx, tz, 0.45);
        }
      }
    }
  }

  // Строим реалистичные многоярусные деревья (ствол + 3 яруса сглаженной кроны)
  if (treePositions.length) {
    const trunkGeo = new THREE.CylinderGeometry(0.15, 0.29, 3.5, 8);
    trunkGeo.translate(0, 1.75, 0);
    const trunkMat = new THREE.MeshStandardMaterial({ color: 0x4e3629, roughness: 0.95 });
    const trunks = new THREE.InstancedMesh(trunkGeo, trunkMat, treePositions.length);

    const crownMat = new THREE.MeshStandardMaterial({ color: 0x4a7c36, roughness: 0.85 });
    const c1Geo = new THREE.SphereGeometry(1.9, 10, 8);
    c1Geo.scale(1.15, 0.85, 1.15);
    c1Geo.translate(0, 3.9, 0);
    const c2Geo = new THREE.SphereGeometry(1.45, 10, 8);
    c2Geo.translate(0.45, 4.9, 0.35);
    const c3Geo = new THREE.SphereGeometry(1.25, 10, 8);
    c3Geo.translate(-0.4, 5.3, -0.3);

    const c1 = new THREE.InstancedMesh(c1Geo, crownMat, treePositions.length);
    const c2 = new THREE.InstancedMesh(c2Geo, crownMat, treePositions.length);
    const c3 = new THREE.InstancedMesh(c3Geo, crownMat, treePositions.length);

    const dummy = new THREE.Object3D();
    const col = new THREE.Color();
    treePositions.forEach(([x, z, sc], i) => {
      dummy.position.set(x, 0, z);
      dummy.rotation.set(0, hashRand(i) * Math.PI * 2, 0);
      dummy.scale.set(sc, sc * (0.9 + hashRand(i + 5) * 0.3), sc);
      dummy.updateMatrix();
      trunks.setMatrixAt(i, dummy.matrix);
      c1.setMatrixAt(i, dummy.matrix);
      c2.setMatrixAt(i, dummy.matrix);
      c3.setMatrixAt(i, dummy.matrix);
      col.setHSL(0.26 + (hashRand(i * 3) - 0.5) * 0.06, 0.44, 0.28 + hashRand(i * 7) * 0.12);
      c1.setColorAt(i, col);
      col.offsetHSL(0.01, 0, 0.04);
      c2.setColorAt(i, col);
      col.offsetHSL(-0.01, 0, 0.03);
      c3.setColorAt(i, col);
    });
    group.add(trunks, c1, c2, c3);
  }

  // Строим реалистичные уличные фонари (цоколь + конусная опора + кронштейн + плафон)
  if (lampPositions.length) {
    const baseGeo = new THREE.CylinderGeometry(0.18, 0.22, 0.55, 8);
    baseGeo.translate(0, 0.275, 0);
    const poleGeo = new THREE.CylinderGeometry(0.07, 0.13, 6.9, 8);
    poleGeo.translate(0, 3.45, 0);
    const armGeo = new THREE.CylinderGeometry(0.04, 0.05, 1.35, 6);
    armGeo.rotateX(Math.PI / 2 - 0.25);
    armGeo.translate(0, 7.05, 0.62);
    const poleMat = new THREE.MeshStandardMaterial({ color: 0x3b4046, metalness: 0.55, roughness: 0.45 });

    const bases = new THREE.InstancedMesh(baseGeo, poleMat, lampPositions.length);
    const poles = new THREE.InstancedMesh(poleGeo, poleMat, lampPositions.length);
    const arms = new THREE.InstancedMesh(armGeo, poleMat, lampPositions.length);

    const bulbGeo = new THREE.BoxGeometry(0.30, 0.12, 0.72);
    bulbGeo.translate(0, 7.18, 1.18);
    const bulbMat = new THREE.MeshBasicMaterial({ color: 0xfff5cc });
    const bulbs = new THREE.InstancedMesh(bulbGeo, bulbMat, lampPositions.length);

    const dummy = new THREE.Object3D();
    lampPositions.forEach(([x, z, yaw], i) => {
      dummy.position.set(x, 0, z);
      dummy.rotation.set(0, yaw, 0);
      dummy.scale.set(1, 1, 1);
      dummy.updateMatrix();
      bases.setMatrixAt(i, dummy.matrix);
      poles.setMatrixAt(i, dummy.matrix);
      arms.setMatrixAt(i, dummy.matrix);
      bulbs.setMatrixAt(i, dummy.matrix);
    });
    group.add(bases, poles, arms, bulbs);
    group.userData.lampPositions = lampPositions.map(([x, z, yaw]) => [x + Math.sin(yaw) * 1.18, z + Math.cos(yaw) * 1.18]);
    group.userData.bulbMat = bulbMat;
  }
}

// Часть 1: Центр Барановичей — Площадь Ленина (брусчатка, фонтан, памятник), Октябрь, Горизонт
function buildCenterDistrict(group, waterMat, index) {
  const center = new THREE.Group();

  // Площадь Ленина (167, 0): вымощенная брусчатка + гранитный фонтан + памятник
  const sq = new THREE.Group();
  sq.position.set(167.0, 0, 0.0);

  const pavingLoader = new THREE.TextureLoader();
  const pavDiff = pavingLoader.load(import.meta.env.BASE_URL + 'textures/paving_diff.jpg');
  const pavNor = pavingLoader.load(import.meta.env.BASE_URL + 'textures/paving_nor.jpg');
  for (const pt of [pavDiff, pavNor]) { pt.wrapS = pt.wrapT = THREE.RepeatWrapping; pt.repeat.set(16, 12); }
  pavDiff.colorSpace = THREE.SRGBColorSpace;

  const plaza = new THREE.Mesh(
    new THREE.PlaneGeometry(54, 42),
    new THREE.MeshStandardMaterial({ map: pavDiff, normalMap: pavNor, roughness: 0.85 })
  );
  plaza.rotation.x = -Math.PI / 2;
  plaza.position.y = 0.06;
  sq.add(plaza);

  // Круглый фонтан с живой водой
  const rim = new THREE.Mesh(
    new THREE.TorusGeometry(6.5, 0.45, 10, 28),
    new THREE.MeshStandardMaterial({ color: 0x7a4e48, roughness: 0.5 })
  );
  rim.rotation.x = Math.PI / 2;
  rim.position.set(-10, 0.35, 0);
  const fWater = new THREE.Mesh(new THREE.CircleGeometry(6.3, 24), waterMat);
  fWater.rotation.x = -Math.PI / 2;
  fWater.position.set(-10, 0.42, 0);
  sq.add(rim, fWater);
  if (index) index.addPropCollider(167.0 - 10, 0, 6.8);

  // Памятник на гранитном постаменте
  const ped = new THREE.Mesh(
    new THREE.CylinderGeometry(2.1, 2.5, 3.6, 8),
    new THREE.MeshStandardMaterial({ color: 0x6e2a26, roughness: 0.45 })
  );
  ped.position.set(10, 1.8, 0);
  const statue = new THREE.Mesh(
    new THREE.CapsuleGeometry(0.48, 2.1, 6, 10),
    new THREE.MeshStandardMaterial({ color: 0x2e2e2e, metalness: 0.65, roughness: 0.35 })
  );
  statue.position.set(10, 4.9, 0);
  sq.add(ped, statue);
  if (index) index.addPropCollider(167.0 + 10, 0, 2.5);

  center.add(sq);

  // Узнаваемые вывески знаковых зданий Центра: Кинотеатр «Октябрь» и Гостиница «Горизонт»
  const makeSign = (title, sub, x, z, bg, fg) => {
    const c = document.createElement('canvas');
    c.width = 512; c.height = 128;
    const ctx = c.getContext('2d');
    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, 512, 128);
    ctx.strokeStyle = fg;
    ctx.lineWidth = 5;
    ctx.strokeRect(4, 4, 504, 120);
    ctx.fillStyle = '#ffffff';
    ctx.font = 'bold 34px Segoe UI, Arial';
    ctx.textAlign = 'center';
    ctx.fillText(title, 256, 56);
    ctx.fillStyle = fg;
    ctx.font = 'bold 22px Segoe UI, Arial';
    ctx.fillText(sub, 256, 98);
    const tex = new THREE.CanvasTexture(c);
    tex.colorSpace = THREE.SRGBColorSpace;
    const board = new THREE.Mesh(new THREE.BoxGeometry(7.5, 1.9, 0.2), new THREE.MeshBasicMaterial({ map: tex }));
    board.position.set(x, 6.0, z);
    center.add(board);
  };

  makeSign('КИНОТЕАТР «ОКТЯБРЬ»', 'ул. Ленина, 2 • Барановичи', 333.9, 33.2, '#4a1414', '#ffd54f');
  makeSign('ГОСТИНИЦА «ГОРИЗОНТ»', 'ул. Советская, 82', 60.1, 44.2, '#1b365d', '#81d4fa');

  // --- Район СЕВЕРНЫЙ: Ледовый дворец (пр-т Советский, 20: -1017.3, -1716.5) ---
  const ice = new THREE.Group();
  ice.position.set(-1017.3, 0, -1716.5);
  const icePlaza = new THREE.Mesh(
    new THREE.PlaneGeometry(95, 75),
    new THREE.MeshStandardMaterial({ color: 0x6c7278, roughness: 0.9 })
  );
  icePlaza.rotation.x = -Math.PI / 2;
  icePlaza.position.y = 0.08;
  // Купольная овальная крыша арены
  const dome = new THREE.Mesh(
    new THREE.SphereGeometry(28, 20, 12, 0, Math.PI * 2, 0, Math.PI * 0.45),
    new THREE.MeshStandardMaterial({ color: 0x3b6ea5, metalness: 0.45, roughness: 0.3 })
  );
  dome.scale.set(1.3, 0.48, 1.0);
  dome.position.y = 6.5;
  ice.add(icePlaza, dome);
  center.add(ice);
  makeSign('ЛЕДОВЫЙ ДВОРЕЦ', 'Северный мкр-н • пр-т Советский, 20', -1017.3, -1675.0, '#0d3b66', '#4fc3f7');

  // --- Район ТЕКСТИЛЬНЫЙ: ДК «Текстильщиков» / БПХО (ул. Кирова, 62: 1766.5, -1597.6) ---
  const teks = new THREE.Group();
  teks.position.set(1766.5, 0, -1597.6);
  const teksPlaza = new THREE.Mesh(
    new THREE.PlaneGeometry(75, 55),
    new THREE.MeshStandardMaterial({ color: 0x8e887f, roughness: 0.92 })
  );
  teksPlaza.rotation.x = -Math.PI / 2;
  teksPlaza.position.y = 0.08;
  // Колоннада и вывеска
  const colMat = new THREE.MeshStandardMaterial({ color: 0xf0ece1, roughness: 0.7 });
  for (const cx of [-12, -6, 0, 6, 12]) {
    const col = new THREE.Mesh(new THREE.CylinderGeometry(0.45, 0.52, 8, 10), colMat);
    col.position.set(cx, 4, 14);
    teks.add(col);
  }
  teks.add(teksPlaza);
  center.add(teks);
  makeSign('ДК «ТЕКСТИЛЬЩИКОВ»', 'Текстильный мкр-н • ул. Кирова, 62', 1766.5, -1575.0, '#4e342e', '#ffd54f');

  // --- Воинские части Барановичей (КПП, плац, вышки и памятник МиГ-29) ---
  for (const mb of MILITARY_BASES) {
    const bg = new THREE.Group();
    bg.position.set(mb.x, 0, mb.z);
    const pad = new THREE.Mesh(
      new THREE.PlaneGeometry(58, 52),
      new THREE.MeshStandardMaterial({ color: 0x454844, roughness: 0.92 })
    );
    pad.rotation.x = -Math.PI / 2;
    pad.position.y = 0.08;
    bg.add(pad);

    // Периметр и вышка часового
    const fenceMat = new THREE.MeshStandardMaterial({ color: 0x3b4a2b, roughness: 0.85 });
    for (const [fx, fz, fw, fd] of [[0, -25, 58, 0.5], [-29, 0, 0.5, 52], [29, 0, 0.5, 52]]) {
      const wall = new THREE.Mesh(new THREE.BoxGeometry(fw, 2.8, fd), fenceMat);
      wall.position.set(fx, 1.4, fz);
      bg.add(wall);
    }
    const tower = new THREE.Mesh(new THREE.BoxGeometry(2.4, 6.5, 2.4), fenceMat);
    tower.position.set(25, 3.25, 22);
    bg.add(tower);

    // Памятник истребителю МиГ-29 у КПП 61-й авиабазы
    if (mb.hasJet) {
      const jetMat = new THREE.MeshStandardMaterial({ color: 0x7c868e, metalness: 0.65, roughness: 0.35 });
      const ped = new THREE.Mesh(new THREE.BoxGeometry(2.5, 4.2, 4.5), new THREE.MeshStandardMaterial({ color: 0x55585c }));
      ped.position.set(-14, 2.1, 18);
      const jet = new THREE.Group();
      jet.position.set(-14, 5.2, 18);
      jet.rotation.x = -0.35;
      const fuse = new THREE.Mesh(new THREE.CylinderGeometry(0.4, 0.85, 11.5, 10), jetMat);
      fuse.rotation.x = Math.PI / 2;
      const wings = new THREE.Mesh(new THREE.BoxGeometry(8.2, 0.14, 3.4), jetMat);
      wings.position.set(0, 0, -0.8);
      const tail = new THREE.Mesh(new THREE.BoxGeometry(0.14, 2.0, 1.8), jetMat);
      tail.position.set(0.8, 1.0, -4.4);
      const tail2 = tail.clone(); tail2.position.x = -0.8;
      jet.add(fuse, wings, tail, tail2);
      bg.add(ped, jet);
    }

    center.add(bg);
    makeSign('ВОИНСКАЯ ЧАСТЬ • ВХОД ЗАПРЕЩЁН', mb.name, mb.x, mb.z + 25.5, '#2b381e', '#ff5252');
  }

  // --- Свято-Покровский собор (-754.7, 33.2): белые стены + лазурные (голубые) купола ---
  const sobor = new THREE.Group();
  sobor.position.set(-754.7, 0, 33.2);
  const azureMat = new THREE.MeshStandardMaterial({ color: 0x1976d2, metalness: 0.45, roughness: 0.25 });
  const goldMat = new THREE.MeshStandardMaterial({ color: 0xffd54f, metalness: 0.85, roughness: 0.2 });
  for (const [dx, dz, hDome, rDome] of [[0, 0, 18, 3.6], [0, 8, 22, 2.5], [-6, -5, 16, 2.0], [6, -5, 16, 2.0]]) {
    const dome = new THREE.Mesh(new THREE.SphereGeometry(rDome, 14, 10), azureMat);
    dome.scale.set(1, 1.3, 1);
    dome.position.set(dx, hDome, dz);
    const cross = new THREE.Mesh(new THREE.BoxGeometry(0.18, 2.4, 0.18), goldMat);
    cross.position.set(dx, hDome + rDome * 1.45, dz);
    const crossBar = new THREE.Mesh(new THREE.BoxGeometry(1.1, 0.18, 0.18), goldMat);
    crossBar.position.set(dx, hDome + rDome * 1.45 + 0.4, dz);
    sobor.add(dome, cross, crossBar);
  }
  center.add(sobor);
  makeSign('СВЯТО-ПОКРОВСКИЙ СОБОР', 'ул. Куйбышева • Барановичи', -754.7, 50.0, '#102a43', '#81d4fa');

  // --- Вокзал Барановичи-Полесские (280, 950): исторический красный кирпич ---
  makeSign('ВОКЗАЛ «БАРАНОВИЧИ-ПОЛЕССКИЕ»', 'Беларуская чыгунка', 280.0, 915.0, '#4a1812', '#ffd54f');

  group.add(center);
}

export function buildCity(map, index = null) {
  const group = new THREE.Group();
  group.name = 'city';

  const flatMat = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.88, metalness: 0.05 });
  const asphaltPBR = makeAsphaltTextures();
  const roadMat = new THREE.MeshStandardMaterial({
    vertexColors: true,
    map: asphaltPBR.map,
    normalMap: asphaltPBR.normalMap,
    normalScale: new THREE.Vector2(0.55, 0.55),
    roughness: 0.82,
    metalness: 0.05,
  });
  const texLoader = new THREE.TextureLoader();
  const facadeTex = makeFacadeTexture('plaster_diff.jpg', true);
  const plasterNor = texLoader.load(import.meta.env.BASE_URL + 'textures/plaster_nor.jpg');
  plasterNor.wrapS = plasterNor.wrapT = THREE.RepeatWrapping;
  const buildingMat = new THREE.MeshStandardMaterial({
    vertexColors: true,
    map: facadeTex,
    normalMap: plasterNor,
    normalScale: new THREE.Vector2(0.45, 0.45),
    roughness: 0.72,
    metalness: 0.08,
  });

  const brickTex = makeFacadeTexture('brick_diff.jpg', false);
  const brickNor = texLoader.load(import.meta.env.BASE_URL + 'textures/brick_nor.jpg');
  brickNor.wrapS = brickNor.wrapT = THREE.RepeatWrapping;
  const brickMat = new THREE.MeshStandardMaterial({
    vertexColors: true,
    map: brickTex,
    normalMap: brickNor,
    normalScale: new THREE.Vector2(0.55, 0.55),
    roughness: 0.78,
    metalness: 0.05,
  });

  const waterMat = makeWaterMaterial();

  const grassTex = makeGroundTexture();
  const parkMat = new THREE.MeshStandardMaterial({ vertexColors: true, map: grassTex, roughness: 0.92, metalness: 0.02 });
  const ground = new Layer(parkMat, false, false);
  const waterLayer = new Layer(waterMat, false, false);
  const roads = new Layer(roadMat, false, false);
  const structures = new Layer(flatMat, false, false);
  const buildings = new Layer(buildingMat, false, false);
  const brickBuildings = new Layer(brickMat, false, false);

  // Земля с текстурой травы
  const [W, H] = map.size;
  const groundGeo = new THREE.PlaneGeometry(W + 6000, H + 6000);
  groundGeo.rotateX(-Math.PI / 2);
  const groundMesh = new THREE.Mesh(groundGeo, new THREE.MeshLambertMaterial({ map: makeGroundTexture() }));
  groundMesh.receiveShadow = false;
  groundMesh.name = 'ground';
  group.add(groundMesh);

  // Зелень (с реальной текстурой травы Poly Haven) и вода
  for (const g of map.green) {
    const kind = g[0], pts = g.slice(1);
    flatPolygon(ground.bucket(pts[0], pts[1]), pts, 0.02 + kind * 0.003, rgb(GREEN_COLORS[kind] ?? GREEN_COLORS[0], 0.04, pts[0]), 0.08);
  }
  const waterColor = rgb(0x2d6294);
  for (const w of map.water) flatPolygon(waterLayer.bucket(w[0], w[1]), w, 0.07, waterColor);
  for (const w of map.waterways) {
    const width = w[0], pts = w.slice(1);
    ribbon(waterLayer.bucket(pts[0], pts[1]), pts, -width / 2, width / 2, 0.07, waterColor);
  }

  // Дороги и мосты
  const markColor = rgb(0xeeeeee);
  for (const r of map.roads) {
    const [code, width, , bridge] = r;
    const pts = r.slice(4);
    const b = roads.bucket(pts[0], pts[1]);
    if (bridge) {
      buildBridge(b, structures.bucket(pts[0], pts[1]), pts, width, ROAD_Y[code] ?? 0.12);
      continue;
    }
    if (code <= 3) {
      ribbon(b, pts, -width / 2 - 1.6, width / 2 + 1.6, ROAD_Y[code] - 0.04, rgb(0x88847d));
    }
    const rCol = rgb(ROAD_COLORS[code]);
    ribbon(b, pts, -width / 2, width / 2, ROAD_Y[code], rCol);
    if (code <= 3 && pts.length >= 4) {
      roadCap(b, pts[0], pts[1], width / 2, ROAD_Y[code], rCol);
      roadCap(b, pts[pts.length - 2], pts[pts.length - 1], width / 2, ROAD_Y[code], rCol);
    }
    if (code <= 2 && width >= 5.5) {
      const markY = ROAD_Y[code] + 0.025;
      if (width >= 11.5) {
        // Многополосная дорога (4+ полос): двойная сплошная по центру + прерывистые по полосам
        ribbon(b, pts, -0.22, -0.06, markY, markColor);
        ribbon(b, pts, 0.06, 0.22, markY, markColor);
        dashes(b, pts, markY, markColor, -width * 0.25);
        dashes(b, pts, markY, markColor, width * 0.25);
      } else {
        // Обычная 2-полосная дорога
        dashes(b, pts, markY, markColor, 0);
      }
    }
  }

  // Железная дорога со шпалами (Барановичи — крупный ж/д узел!)
  const ballast = rgb(0x63574b), steel = rgb(0xc2c6ca), sleeperCol = rgb(0x3e3229);
  for (const pts of map.rails) {
    const b = roads.bucket(pts[0], pts[1]);
    ribbon(b, pts, -1.7, 1.7, 0.08, ballast);
    sleepers(b, pts, 0.11, sleeperCol);
    ribbon(b, pts, -0.82, -0.68, 0.17, steel);
    ribbon(b, pts, 0.68, 0.82, 0.17, steel);
  }

  // Здания с крышами и деталями
  const PLAIN = [0.02, 0.02];
  for (let bi = 0; bi < map.buildings.length; bi++) {
    const bd = map.buildings[bi];
    const h = bd[0], kind = bd[1];
    const pts = bd.slice(2);
    const n = pts.length / 2;
    const b = (kind === 0) ? brickBuildings.bucket(pts[0], pts[1]) : buildings.bucket(pts[0], pts[1]);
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
      // Vertex AO: лёгкое затенение у земли (0.76), верх светлый (1.0)
      b.quad([x0, 0, z0], [x1, 0, z1], [x1, h, z1], [x0, h, z0], normal, wallColor, uvs, [0.76, 0.76, 1.0, 1.0]);
      along += len;
    }

    // Крыша: у частных домов и церквей — скатная/шатровая, у многоэтажек — с бортиком
    const roofColor = kind === 1 || kind === 2 || kind === 4
      ? rgb(0x63676b, 0.08, bi)
      : kind === 3
        ? rgb(0xd4af37, 0.05, bi)
        : rgb(ROOF_COLORS[Math.floor(hashRand(bi + 7) * ROOF_COLORS.length)], 0.05, bi);

    if ((kind === 0 || kind === 3) && n <= 12) {
      // Пирамидальная / шатровая скатная крыша к центру полигона
      const [cx, cz] = centroid(pts);
      const peakH = h + (kind === 3 ? 7.5 : 2.1 + hashRand(bi) * 1.3);
      for (let i = 0; i < n; i++) {
        const j = (i + 1) % n;
        const p0 = [pts[2 * i], h, pts[2 * i + 1]];
        const p1 = [pts[2 * j], h, pts[2 * j + 1]];
        b.triAuto(p0, p1, [cx, peakH, cz], roofColor, PLAIN, PLAIN, PLAIN);
      }
    } else {
      const contour = toVec2List(pts);
      let tris;
      try { tris = THREE.ShapeUtils.triangulateShape(contour, []); } catch { tris = []; }
      for (const t of tris) {
        const a = contour[t[0]], c1 = contour[t[1]], c2 = contour[t[2]];
        b.tri([a.x, h, a.y], [c1.x, h, c1.y], [c2.x, h, c2.y], UP, roofColor, PLAIN, PLAIN, PLAIN);
      }
      // Парапет и надстройка на плоской крыше многоэтажек
      if (kind === 1) {
        const parH = h + 0.55;
        const parCol = rgb(0x888c90);
        for (let i = 0; i < n; i++) {
          const j = (i + 1) % n;
          const x0 = pts[2 * i], z0 = pts[2 * i + 1], x1 = pts[2 * j], z1 = pts[2 * j + 1];
          b.quadAny([x0, h, z0], [x1, h, z1], [x1, parH, z1], [x0, parH, z0], parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
        }
        // Лифтовая надстройка по центру крыши
        const [cx, cz] = centroid(pts);
        const bw = 1.6, bh = h + 2.2;
        const p0 = [cx - bw, h, cz - bw], p1 = [cx + bw, h, cz - bw];
        const p2 = [cx + bw, h, cz + bw], p3 = [cx - bw, h, cz + bw];
        const q0 = [cx - bw, bh, cz - bw], q1 = [cx + bw, bh, cz - bw];
        const q2 = [cx + bw, bh, cz + bw], q3 = [cx - bw, bh, cz + bw];
        b.quad(p0, p1, q1, q0, [0, 0, -1], parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
        b.quad(p1, p2, q2, q1, [1, 0, 0], parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
        b.quad(p2, p3, q3, q2, [0, 0, 1], parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
        b.quad(p3, p0, q0, q3, [-1, 0, 0], parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
        b.quad(q0, q1, q2, q3, UP, parCol, [PLAIN, PLAIN, PLAIN, PLAIN]);
      }
    }
  }

  ground.addTo(group);
  waterLayer.addTo(group);
  roads.addTo(group);
  structures.addTo(group);
  buildings.addTo(group);
  brickBuildings.addTo(group);
  buildProps(map, group, index);
  buildGOVDLandmark(group);
  buildCenterDistrict(group, waterMat, index);
  group.userData.waterMaterial = waterMat;
  return group;
}
