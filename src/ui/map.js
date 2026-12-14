// Миникарта и большая карта города
const SCALE = 0.35; // пикселей на метр в предрендере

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

  // мировые координаты -> пиксели предрендера
  px(x) { return (x + this.W / 2) * SCALE; }
  pz(z) { return (z + this.H / 2) * SCALE; }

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

  drawMinimap(ctx, x, z, yaw, zoom = 1.4, target = null) {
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
    if (target) {
      ctx.fillStyle = '#00e676';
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

  drawBigMap(canvas, x, z, places) {
    canvas.width = this.canvas.width; canvas.height = this.canvas.height;
    const g = canvas.getContext('2d');
    g.drawImage(this.canvas, 0, 0);
    g.font = 'bold 16px Segoe UI, Arial'; g.textAlign = 'center';
    for (const [name, px, pz] of places) {
      g.lineWidth = 4; g.strokeStyle = 'rgba(0,0,0,.6)'; g.strokeText(name, this.px(px), this.pz(pz));
      g.fillStyle = '#fff'; g.fillText(name, this.px(px), this.pz(pz));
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
    // Ключевые районы, СТО и Евроопт
    const pois = [
      ['Ледовый дворец (Северный)', -1017.3, -1716.5, '#4fc3f7'],
      ['ДК Текстильщиков (Текстильный)', 1766.5, -1597.6, '#ffab91'],
      ['Евроопт', -45, -15, '#69f0ae'],
      ['СТО Тюнинг', 210, 85, '#ff9800'],
      ['СТО Северный', -920, -1580, '#ff9800'],
      ['Евроопт Текстильный', 1650, -1520, '#69f0ae'],
    ];
    for (const [label, px0, pz0, col] of pois) {
      const px = this.px(px0), pz = this.pz(pz0);
      g.fillStyle = col; g.strokeStyle = '#000'; g.lineWidth = 2;
      g.beginPath(); g.arc(px, pz, 6, 0, Math.PI * 2); g.fill(); g.stroke();
      g.fillStyle = col; g.fillText(label, px, pz - 11);
    }
    g.fillStyle = '#ff1744'; g.strokeStyle = '#fff'; g.lineWidth = 3;
    g.beginPath(); g.arc(this.px(x), this.pz(z), 9, 0, Math.PI * 2); g.fill(); g.stroke();
    g.font = 'bold 40px Segoe UI, Arial'; g.textAlign = 'left';
    g.lineWidth = 6; g.strokeStyle = '#000'; g.strokeText(this.map.name, 24, 56);
    g.fillStyle = '#fff'; g.fillText(this.map.name, 24, 56);
  }
}
