// Пространственная сетка: столкновения со зданиями и поиск ближайшей улицы
const CELL = 40;

function key(cx, cz) { return cx * 100003 + cz; }

export class CityIndex {
  constructor(map) {
    this.map = map;
    this.buildingGrid = new Map();
    this.roadGrid = new Map();
    this.railGrid = new Map();
    this.propGrid = new Map();
    this.waterGrid = new Map();
    this.polys = [];
    this.props = [];
    this.waterPolys = [];

    map.buildings.forEach((b) => {
      const pts = b.slice(2);
      let minX = Infinity, minZ = Infinity, maxX = -Infinity, maxZ = -Infinity;
      for (let i = 0; i < pts.length; i += 2) {
        minX = Math.min(minX, pts[i]); maxX = Math.max(maxX, pts[i]);
        minZ = Math.min(minZ, pts[i + 1]); maxZ = Math.max(maxZ, pts[i + 1]);
      }
      const id = this.polys.length;
      this.polys.push({ pts, minX, minZ, maxX, maxZ, h: b[0] });
      this._insertBox(this.buildingGrid, id, minX, minZ, maxX, maxZ);
    });

    // сегменты улиц (только проезжие дороги с названием или без)
    this.segs = [];
    this.bridgeSegs = [];
    map.roads.forEach((r) => {
      const [code, width, nameId, bridge] = r;
      const pts = r.slice(4);
      let totalLen = 0;
      for (let i = 0; i < pts.length - 2; i += 2) {
        totalLen += Math.hypot(pts[i + 2] - pts[i], pts[i + 3] - pts[i + 1]);
      }
      let acc = 0;
      for (let i = 0; i < pts.length - 2; i += 2) {
        const segLen = Math.hypot(pts[i + 2] - pts[i], pts[i + 3] - pts[i + 1]);
        const id = this.segs.length;
        const seg = { x0: pts[i], z0: pts[i + 1], x1: pts[i + 2], z1: pts[i + 3], code, width, nameId, bridge };
        this.segs.push(seg);
        if (bridge) {
          this.bridgeSegs.push({ ...seg, s0: acc, s1: acc + segLen, totalLen });
        }
        acc += segLen;
        this._insertBox(this.roadGrid, id,
          Math.min(pts[i], pts[i + 2]), Math.min(pts[i + 1], pts[i + 3]),
          Math.max(pts[i], pts[i + 2]), Math.max(pts[i + 1], pts[i + 3]));
      }
    });

    // ж/д пути для исключения деревьев с рельсов
    this.railSegs = [];
    (map.rails || []).forEach((pts) => {
      for (let i = 0; i < pts.length - 2; i += 2) {
        const id = this.railSegs.length;
        this.railSegs.push({ x0: pts[i], z0: pts[i + 1], x1: pts[i + 2], z1: pts[i + 3] });
        this._insertBox(this.railGrid, id,
          Math.min(pts[i], pts[i + 2]), Math.min(pts[i + 1], pts[i + 3]),
          Math.max(pts[i], pts[i + 2]), Math.max(pts[i + 1], pts[i + 3]));
      }
    });

    // водоёмы для физики воды
    (map.water || []).forEach((pts) => {
      let minX = Infinity, minZ = Infinity, maxX = -Infinity, maxZ = -Infinity;
      for (let i = 0; i < pts.length; i += 2) {
        minX = Math.min(minX, pts[i]); maxX = Math.max(maxX, pts[i]);
        minZ = Math.min(minZ, pts[i + 1]); maxZ = Math.max(maxZ, pts[i + 1]);
      }
      const id = this.waterPolys.length;
      this.waterPolys.push({ pts, minX, minZ, maxX, maxZ });
      this._insertBox(this.waterGrid, id, minX, minZ, maxX, maxZ);
    });
  }

  /** Проверяет, находится ли точка (x,z) в водоёме */
  isInWater(x, z) {
    for (const id of this._nearby(this.waterGrid, x, z, 2)) {
      const p = this.waterPolys[id];
      if (x < p.minX || x > p.maxX || z < p.minZ || z > p.maxZ) continue;
      const pts = p.pts, n = pts.length / 2;
      let inside = false;
      for (let i = 0, j = n - 1; i < n; j = i++) {
        const xi = pts[2 * i], zi = pts[2 * i + 1], xj = pts[2 * j], zj = pts[2 * j + 1];
        if ((zi > z) !== (zj > z) && x < ((xj - xi) * (z - zi)) / (zj - zi) + xi) inside = !inside;
      }
      if (inside) return true;
    }
    return false;
  }

  /** Регистрирует твёрдый объект (дерево / столб), через который нельзя проехать насквозь */
  addPropCollider(x, z, r) {
    const id = this.props.length;
    this.props.push({ x, z, r });
    this._insertBox(this.propGrid, id, x - r, z - r, x + r, z + r);
  }

  /** Проверяет, лежит ли точка (x,z) на проезжей дороге или ж/д путях */
  isOnRoadOrRail(x, z, margin = 1.8) {
    for (const id of this._nearby(this.roadGrid, x, z, 14 + margin)) {
      const s = this.segs[id];
      if (s.code > 4) continue;
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0, l2 = dx * dx + dz * dz || 1;
      let t = ((x - s.x0) * dx + (z - s.z0) * dz) / l2;
      t = Math.max(0, Math.min(1, t));
      const d = Math.hypot(x - (s.x0 + dx * t), z - (s.z0 + dz * t));
      if (d < s.width / 2 + margin) return true;
    }
    for (const id of this._nearby(this.railGrid, x, z, 4 + margin)) {
      const s = this.railSegs[id];
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0, l2 = dx * dx + dz * dz || 1;
      let t = ((x - s.x0) * dx + (z - s.z0) * dz) / l2;
      t = Math.max(0, Math.min(1, t));
      const d = Math.hypot(x - (s.x0 + dx * t), z - (s.z0 + dz * t));
      if (d < 2.2 + margin) return true;
    }
    return false;
  }

  /** Высота дороги/моста под точкой (x, z) */
  groundHeight(x, z) {
    let bestY = 0;
    for (const s of this.bridgeSegs) {
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0, l2 = dx * dx + dz * dz || 1;
      let t = ((x - s.x0) * dx + (z - s.z0) * dz) / l2;
      if (t < -0.05 || t > 1.05) continue;
      t = Math.max(0, Math.min(1, t));
      const d = Math.hypot(x - (s.x0 + dx * t), z - (s.z0 + dz * t));
      if (d > s.width / 2 + 1) continue;
      const pos = s.s0 + (s.s1 - s.s0) * t;
      const maxH = s.totalLen > 35 ? 5.2 : 2.6;
      const u = Math.min(1, Math.max(0, pos / (s.totalLen || 1)));
      const ramp = Math.min(0.28, 18 / (s.totalLen || 1));
      let y = maxH;
      if (u < ramp) y = 0.14 + (maxH - 0.14) * Math.sin((u / ramp) * Math.PI * 0.5);
      else if (u > 1 - ramp) y = 0.14 + (maxH - 0.14) * Math.sin(((1 - u) / ramp) * Math.PI * 0.5);
      if (y > bestY) bestY = y;
    }
    return bestY;
  }

  _insertBox(grid, id, minX, minZ, maxX, maxZ) {
    const cx0 = Math.floor(minX / CELL), cx1 = Math.floor(maxX / CELL);
    const cz0 = Math.floor(minZ / CELL), cz1 = Math.floor(maxZ / CELL);
    for (let cx = cx0; cx <= cx1; cx++) {
      for (let cz = cz0; cz <= cz1; cz++) {
        const k = key(cx, cz);
        let arr = grid.get(k);
        if (!arr) { arr = []; grid.set(k, arr); }
        arr.push(id);
      }
    }
  }

  _nearby(grid, x, z, r) {
    const out = new Set();
    const cx0 = Math.floor((x - r) / CELL), cx1 = Math.floor((x + r) / CELL);
    const cz0 = Math.floor((z - r) / CELL), cz1 = Math.floor((z + r) / CELL);
    for (let cx = cx0; cx <= cx1; cx++) {
      for (let cz = cz0; cz <= cz1; cz++) {
        const arr = grid.get(key(cx, cz));
        if (arr) for (const id of arr) out.add(id);
      }
    }
    return out;
  }

  /**
   * Выталкивает круг (x, z, радиус r) из зданий.
   * Возвращает { x, z, hit, nx, nz } — новую позицию и нормаль удара.
   */
  resolveCircle(x, z, r) {
    let hit = false, hnx = 0, hnz = 0;
    for (let iter = 0; iter < 3; iter++) {
      let moved = false;
      for (const id of this._nearby(this.buildingGrid, x, z, r)) {
        const p = this.polys[id];
        if (x + r < p.minX || x - r > p.maxX || z + r < p.minZ || z - r > p.maxZ) continue;
        const pts = p.pts, n = pts.length / 2;
        let inside = false, best = Infinity, bx = 0, bz = 0;
        for (let i = 0, j = n - 1; i < n; j = i++) {
          const xi = pts[2 * i], zi = pts[2 * i + 1], xj = pts[2 * j], zj = pts[2 * j + 1];
          if ((zi > z) !== (zj > z) && x < ((xj - xi) * (z - zi)) / (zj - zi) + xi) inside = !inside;
          const dx = xj - xi, dz = zj - zi, l2 = dx * dx + dz * dz || 1;
          let t = ((x - xi) * dx + (z - zi) * dz) / l2;
          t = Math.max(0, Math.min(1, t));
          const px = xi + dx * t, pz = zi + dz * t;
          const d2 = (x - px) ** 2 + (z - pz) ** 2;
          if (d2 < best) { best = d2; bx = px; bz = pz; }
        }
        const d = Math.sqrt(best);
        if (!inside && d >= r) continue;
        let nx = x - bx, nz = z - bz;
        const nl = Math.hypot(nx, nz) || 1;
        nx /= nl; nz /= nl;
        if (inside) { nx = -nx; nz = -nz; }
        const push = inside ? d + r : r - d;
        x += nx * push; z += nz * push;
        hit = true; hnx = nx; hnz = nz; moved = true;
      }
      // Твёрдые деревья и столбы
      for (const id of this._nearby(this.propGrid, x, z, r + 1)) {
        const p = this.props[id];
        const dx = x - p.x, dz = z - p.z;
        const minD = r + p.r;
        const d2 = dx * dx + dz * dz;
        if (d2 >= minD * minD || d2 < 1e-6) continue;
        const d = Math.sqrt(d2);
        const nx = dx / d, nz = dz / d;
        const push = minD - d;
        x += nx * push; z += nz * push;
        hit = true; hnx = nx; hnz = nz; moved = true;
      }
      if (!moved) break;
    }
    return { x, z, hit, nx: hnx, nz: hnz };
  }

  /** Ближайшая улица в радиусе maxDist: { name, code, dist } или null */
  nearestRoad(x, z, maxDist = 25, namedOnly = true) {
    let best = null, bestD = maxDist;
    for (const id of this._nearby(this.roadGrid, x, z, maxDist)) {
      const s = this.segs[id];
      if (namedOnly && s.nameId < 0) continue;
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0, l2 = dx * dx + dz * dz || 1;
      let t = ((x - s.x0) * dx + (z - s.z0) * dz) / l2;
      t = Math.max(0, Math.min(1, t));
      const d = Math.hypot(x - (s.x0 + dx * t), z - (s.z0 + dz * t));
      if (d < bestD) { bestD = d; best = s; }
    }
    if (!best) return null;
    return { name: best.nameId >= 0 ? this.map.names[best.nameId] : '', code: best.code, dist: bestD, seg: best };
  }

  nearestPlace(x, z) {
    let best = null, bestD = Infinity;
    for (const [name, px, pz] of this.map.places) {
      const d = (px - x) ** 2 + (pz - z) ** 2;
      if (d < bestD) { bestD = d; best = name; }
    }
    return best;
  }

  /** Случайные точки на обочинах дорог для припаркованных машин */
  parkingSpots(count, seed = 1) {
    const out = [];
    const cand = this.segs.filter((s) => s.code >= 2 && s.code <= 3 && Math.hypot(s.x1 - s.x0, s.z1 - s.z0) > 20);
    let r = seed;
    const rand = () => { r = (r * 16807) % 2147483647; return r / 2147483647; };
    for (let i = 0; i < count && cand.length; i++) {
      const s = cand[Math.floor(rand() * cand.length)];
      const t = 0.2 + rand() * 0.6;
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0, l = Math.hypot(dx, dz);
      const side = rand() < 0.5 ? -1 : 1;
      const off = s.width / 2 - 1.3;
      const x = s.x0 + dx * t + (-dz / l) * off * side;
      const z = s.z0 + dz * t + (dx / l) * off * side;
      const heading = Math.atan2(dx, dz) + (side < 0 ? Math.PI : 0);
      out.push({ x, z, heading });
    }
    return out;
  }
}
