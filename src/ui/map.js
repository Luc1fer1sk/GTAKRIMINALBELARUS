// Миникарта, большая карта с микрорайонами, GPS-метками и маршрутом по дорогам
import { PLACES_LIST } from '../world/places.js';

const SCALE = 0.35; // пикселей на метр в предрендере

export function findRoadRoute(index, sx, sz, gx, gz) {
  // Простой A* по узлам roadGrid/segs в пределах 1500 шагов
  const nodes = new Map();
  const key = (x, z) => `${Math.round(x / 4) * 4}_${Math.round(z / 4) * 4}`;
  const getN = (x, z) => {
    const k = key(x, z);
    let n = nodes.get(k);
    if (!n) { n = { k, x, z, edges: [] }; nodes.set(k, n); }
    return n;
  };
  for (const s of index.segs) {
    if (s.code > 3) continue;
    const a = getN(s.x0, s.z0), b = getN(s.x1, s.z1);
    const w = Math.hypot(s.x1 - s.x0, s.z1 - s.z0);
    a.edges.push({ to: b, w });
    b.edges.push({ to: a, w });
  }
  const nearestNode = (tx, tz) => {
    let best = null, bd = Infinity;
    for (const n of nodes.values()) {
      const d = (n.x - tx) ** 2 + (n.z - tz) ** 2;
      if (d < bd) { bd = d; best = n; }
    }
    return best;
  };
  const start = nearestNode(sx, sz);
  const goal = nearestNode(gx, gz);
  if (!start || !goal) return [[sx, sz], [gx, gz]];

  const open = [start];
  const came = new Map();
  const gScore = new Map([[start.k, 0]]);
  const fScore = new Map([[start.k, Math.hypot(goal.x - start.x, goal.z - start.z)]]);
  const closed = new Set();
  let steps = 0;

  while (open.length && steps++ < 4000) {
    let bestIdx = 0;
    let bestF = fScore.get(open[0].k) ?? Infinity;
    for (let i = 1; i < open.length; i++) {
      const f = fScore.get(open[i].k) ?? Infinity;
      if (f < bestF) { bestF = f; bestIdx = i; }
    }
    const cur = open.splice(bestIdx, 1)[0];
    if (cur.k === goal.k) {
      const path = [[gx, gz]];
      let c = cur;
      while (c) {
        path.push([c.x, c.z]);
        c = came.get(c.k);
      }
      path.push([sx, sz]);
      return path.reverse();
    }
    closed.add(cur.k);
    for (const e of cur.edges) {
      if (closed.has(e.to.k)) continue;
      const tg = (gScore.get(cur.k) ?? Infinity) + e.w;
      if (tg < (gScore.get(e.to.k) ?? Infinity)) {
        came.set(e.to.k, cur);
        gScore.set(e.to.k, tg);
        fScore.set(e.to.k, tg + Math.hypot(goal.x - e.to.x, goal.z - e.to.z));
        if (!open.includes(e.to)) open.push(e.to);
      }
    }
  }
  return [[sx, sz], [gx, gz]];
}

export class MapRenderer {
  constructor(map) {
    this.map = map;
    const [W, H] = map.size;
    this.W = W; this.H = H;
    this.canvas = document.createElement('canvas');
    this.canvas.width = Math.ceil(W * SCALE);
    this.canvas.height = Math.ceil(H * SCALE);
    this._render();
  }

  // мировые координаты <-> пиксели предрендера
  px(x) { return (x + this.W / 2) * SCALE; }
  pz(z) { return (z + this.H / 2) * SCALE; }
  worldFromCanvas(clientX, clientY, canvas) {
    const rect = canvas.getBoundingClientRect();
    const cx = ((clientX - rect.left) / rect.width) * canvas.width;
    const cy = ((clientY - rect.top) / rect.height) * canvas.height;
    return { x: cx / SCALE - this.W / 2, z: cy / SCALE - this.H / 2 };
  }

  _poly(g, pts) {
    g.beginPath();
    g.moveTo(this.px(pts[0]), this.pz(pts[1]));
    for (let i = 2; i < pts.length; i += 2) g.lineTo(this.px(pts[i]), this.pz(pts[i + 1]));
  }

  _render() {
    const g = this.canvas.getContext('2d');
    const m = this.map;
    g.fillStyle = '#7c8a5a';
    g.fillRect(0, 0, this.canvas.width, this.canvas.height);

    const greens = ['#6f9a48', '#4f7a37', '#6d8a58', '#8aa060', '#5c9a48'];
    for (const gr of m.green) { g.fillStyle = greens[gr[0]] || greens[0]; this._poly(g, gr.slice(1)); g.fill(); }
    g.fillStyle = '#4a7fb0';
    for (const w of m.water) { this._poly(g, w); g.fill(); }
    g.strokeStyle = '#4a7fb0';
    g.lineCap = 'round'; g.lineJoin = 'round';
    for (const w of m.waterways) { g.lineWidth = Math.max(1, w[0] * SCALE); this._poly(g, w.slice(1)); g.stroke(); }

    g.fillStyle = '#b9b2a6';
    for (const b of m.buildings) { this._poly(g, b.slice(2)); g.fill(); }

    const roadCols = ['#f2c94c', '#f5e08a', '#ffffff', '#e8e8e8', '#d8d8d8', '#c8bfb2'];
    for (let code = 5; code >= 0; code--) {
      g.strokeStyle = roadCols[code];
      for (const r of m.roads) {
        if (r[0] !== code) continue;
        g.lineWidth = Math.max(code === 5 ? 0.6 : 1.2, r[1] * SCALE * 1.4);
        this._poly(g, r.slice(4)); g.stroke();
      }
    }
    g.strokeStyle = '#5a4a4a'; g.lineWidth = 2; g.setLineDash([4, 3]);
    for (const p of m.rails) { this._poly(g, p); g.stroke(); }
    g.setLineDash([]);
  }

  drawMinimap(ctx, x, z, yaw, zoom = 1.4, target = null, routePts = null) {
    const c = ctx.canvas, S = c.width;
    ctx.save();
    ctx.fillStyle = '#7c8a5a';
    ctx.fillRect(0, 0, S, S);
    ctx.beginPath(); ctx.arc(S / 2, S / 2, S / 2, 0, Math.PI * 2); ctx.clip();
    ctx.translate(S / 2, S / 2);
    // карта вращается так, чтобы взгляд игрока смотрел вверх
    ctx.rotate(Math.PI + yaw);
    ctx.scale(zoom, zoom);
    ctx.drawImage(this.canvas, -this.px(x), -this.pz(z));

    if (routePts && routePts.length >= 2) {
      ctx.strokeStyle = '#e040fb';
      ctx.lineWidth = 4 / zoom;
      ctx.lineCap = 'round';
      ctx.lineJoin = 'round';
      ctx.beginPath();
      ctx.moveTo(this.px(routePts[0][0]) - this.px(x), this.pz(routePts[0][1]) - this.pz(z));
      for (let i = 1; i < routePts.length; i++) {
        ctx.lineTo(this.px(routePts[i][0]) - this.px(x), this.pz(routePts[i][1]) - this.pz(z));
      }
      ctx.stroke();
    }

    if (target) {
      ctx.fillStyle = target.color || '#00e676';
      ctx.strokeStyle = '#fff';
      ctx.lineWidth = 2 / zoom;
      ctx.beginPath();
      ctx.arc(this.px(target.x) - this.px(x), this.pz(target.z) - this.pz(z), 5.5 / zoom, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();
    }
    ctx.restore();
    // стрелка игрока
    ctx.save();
    ctx.translate(S / 2, S / 2);
    ctx.fillStyle = '#ff1744'; ctx.strokeStyle = '#fff'; ctx.lineWidth = 2;
    ctx.beginPath(); ctx.moveTo(0, -9); ctx.lineTo(7, 8); ctx.lineTo(0, 4); ctx.lineTo(-7, 8); ctx.closePath();
    ctx.fill(); ctx.stroke();
    ctx.restore();
  }

  drawBigMap(canvas, x, z, places, gpsPin = null, routePts = null) {
    canvas.width = this.canvas.width; canvas.height = this.canvas.height;
    const g = canvas.getContext('2d');
    g.drawImage(this.canvas, 0, 0);

    // Зоны микрорайонов Барановичей (крупно и контрастно!)
    const districts = [...places, ['Центр', 100, 0], ['Северный', -1000, -1700], ['Текстильный', 1750, -1600], ['Боровки', 3000, 2000], ['Южный', -850, 2400]];
    g.font = 'bold 20px Segoe UI, Arial'; g.textAlign = 'center';
    for (const [name, px, pz] of districts) {
      const mx = this.px(px), mz = this.pz(pz);
      g.fillStyle = 'rgba(255, 213, 79, 0.08)';
      g.beginPath(); g.arc(mx, mz, 90, 0, Math.PI * 2); g.fill();
      g.lineWidth = 5; g.strokeStyle = 'rgba(0,0,0,.78)'; g.strokeText(name, mx, mz);
      g.fillStyle = '#fff9c4'; g.fillText(name, mx, mz);
    }

    // Все магазины, СТО и АЗС на карте
    g.font = 'bold 14px Segoe UI, Arial';
    for (const pl of PLACES_LIST) {
      const px = this.px(pl.x), pz = this.pz(pl.z);
      const col = pl.kind === 'sto' ? '#ff9800' : pl.kind === 'azs' ? '#2979ff' : '#00e676';
      g.fillStyle = col; g.strokeStyle = '#000'; g.lineWidth = 2;
      g.beginPath(); g.arc(px, pz, 5.5, 0, Math.PI * 2); g.fill(); g.stroke();
      g.fillStyle = col; g.strokeText(pl.name.split(' (')[0], px, pz - 9);
      g.fillText(pl.name.split(' (')[0], px, pz - 9);
    }

    // Маршрут до GPS-метки
    if (routePts && routePts.length >= 2) {
      g.strokeStyle = '#e040fb';
      g.lineWidth = 5;
      g.lineCap = 'round';
      g.lineJoin = 'round';
      g.beginPath();
      g.moveTo(this.px(routePts[0][0]), this.pz(routePts[0][1]));
      for (let i = 1; i < routePts.length; i++) g.lineTo(this.px(routePts[i][0]), this.pz(routePts[i][1]));
      g.stroke();
    }
    if (gpsPin) {
      const gx = this.px(gpsPin.x), gz = this.pz(gpsPin.z);
      g.fillStyle = '#e040fb'; g.strokeStyle = '#fff'; g.lineWidth = 3;
      g.beginPath(); g.arc(gx, gz, 9, 0, Math.PI * 2); g.fill(); g.stroke();
      g.fillStyle = '#f3e5f5'; g.fillText('МЕТКА GPS', gx, gz - 14);
    }

    // Метки отделений ГОВД / Милиции
    const govds = [
      ['ГОВД (Чкалова, 5)', 642.8, 161.5],
      ['ГОВД (Вокзал)', 280.0, 950.0],
      ['ГОВД (Северный)', -950.0, -1350.0],
    ];
    for (const [label, gx0, gz0] of govds) {
      const gx = this.px(gx0), gz = this.pz(gz0);
      g.fillStyle = '#2979ff'; g.strokeStyle = '#fff'; g.lineWidth = 2;
      g.beginPath(); g.arc(gx, gz, 7, 0, Math.PI * 2); g.fill(); g.stroke();
      g.fillStyle = '#ffd54f'; g.fillText(label, gx, gz - 12);
    }
    const pois = [
      ['Ледовый дворец', -1017.3, -1716.5, '#4fc3f7'],
      ['ДК Текстильщиков', 1766.5, -1597.6, '#ffab91'],
      ['В/ч 54804 (61 Авиабаза)', 1550.4, 1107.4, '#ff5252'],
      ['В/ч 7404 (Закрытая зона)', -1950.0, 350.0, '#ff5252'],
    ];
    for (const [label, px0, pz0, col] of pois) {
      const px = this.px(px0), pz = this.pz(pz0);
      g.fillStyle = col; g.strokeStyle = '#000'; g.lineWidth = 2;
      g.beginPath(); g.arc(px, pz, 6, 0, Math.PI * 2); g.fill(); g.stroke();
      g.fillStyle = col; g.fillText(label, px, pz - 11);
    }
    g.fillStyle = '#ff1744'; g.strokeStyle = '#fff'; g.lineWidth = 3;
    g.beginPath(); g.arc(this.px(x), this.pz(z), 9, 0, Math.PI * 2); g.fill(); g.stroke();
    g.font = 'bold 34px Segoe UI, Arial'; g.textAlign = 'left';
    g.lineWidth = 6; g.strokeStyle = '#000'; g.strokeText(`${this.map.name} (Клик — поставить GPS-метку)`, 24, 52);
    g.fillStyle = '#fff'; g.fillText(`${this.map.name} (Клик — поставить GPS-метку)`, 24, 52);
  }
}
