// Система 3D-эффектов: реалистичный огонь, густой дым, взрывы машин, искры при ДТП
import * as THREE from 'three';

function makeSoftCircleTexture() {
  const c = document.createElement('canvas');
  c.width = 64; c.height = 64;
  const g = c.getContext('2d');
  const gr = g.createRadialGradient(32, 32, 2, 32, 32, 31);
  gr.addColorStop(0, 'rgba(255,255,255,1)');
  gr.addColorStop(0.4, 'rgba(255,255,255,0.65)');
  gr.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = gr;
  g.fillRect(0, 0, 64, 64);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export class EffectsSystem {
  constructor(scene) {
    this.scene = scene;
    this.particles = [];
    this.tex = makeSoftCircleTexture();
    this.pool = [];
  }

  _getSprite(color, additive = false) {
    let sp = this.pool.pop();
    if (!sp) {
      const mat = new THREE.SpriteMaterial({
        map: this.tex,
        color,
        transparent: true,
        depthWrite: false,
      });
      sp = new THREE.Sprite(mat);
      this.scene.add(sp);
    }
    sp.material.color.setHex(color);
    sp.material.blending = additive ? THREE.AdditiveBlending : THREE.NormalBlending;
    sp.material.opacity = 1;
    sp.visible = true;
    return sp;
  }

  emitSmoke(x, y, z, dark = false) {
    if (this.particles.length > 260) return;
    const sp = this._getSprite(dark ? 0x262626 : 0x8a8d91, false);
    sp.position.set(x + (Math.random() - 0.5) * 0.4, y, z + (Math.random() - 0.5) * 0.4);
    const s = 0.6 + Math.random() * 0.5;
    sp.scale.set(s, s, 1);
    this.particles.push({
      sp,
      vx: (Math.random() - 0.5) * 1.1,
      vy: 2.2 + Math.random() * 1.6,
      vz: (Math.random() - 0.5) * 1.1,
      life: 0,
      maxLife: 1.1 + Math.random() * 0.7,
      grow: 2.2,
      kind: 'smoke',
    });
  }

  emitFire(x, y, z, scale = 1.0) {
    if (this.particles.length > 260) return;
    const col = Math.random() < 0.45 ? 0xfff176 : Math.random() < 0.75 ? 0xff7043 : 0xd32f2f;
    const sp = this._getSprite(col, true);
    sp.position.set(x + (Math.random() - 0.5) * 0.5 * scale, y, z + (Math.random() - 0.5) * 0.5 * scale);
    const s = (0.7 + Math.random() * 0.6) * scale;
    sp.scale.set(s, s, 1);
    this.particles.push({
      sp,
      vx: (Math.random() - 0.5) * 1.4,
      vy: 2.8 + Math.random() * 2.2,
      vz: (Math.random() - 0.5) * 1.4,
      life: 0,
      maxLife: 0.45 + Math.random() * 0.3,
      grow: -0.4,
      kind: 'fire',
    });
  }

  emitSpark(x, y, z) {
    if (this.particles.length > 260) return;
    const sp = this._getSprite(0xffd54f, true);
    sp.position.set(x, y, z);
    sp.scale.set(0.22, 0.22, 1);
    this.particles.push({
      sp,
      vx: (Math.random() - 0.5) * 8,
      vy: 2 + Math.random() * 4,
      vz: (Math.random() - 0.5) * 8,
      life: 0,
      maxLife: 0.35 + Math.random() * 0.2,
      grow: -0.3,
      kind: 'spark',
    });
  }

  explode(x, y, z) {
    for (let i = 0; i < 24; i++) this.emitFire(x, y + 0.5, z, 2.5);
    for (let i = 0; i < 18; i++) this.emitSmoke(x, y + 1.0, z, true);
    for (let i = 0; i < 14; i++) this.emitSpark(x, y + 0.8, z);
  }

  update(dt) {
    for (let i = this.particles.length - 1; i >= 0; i--) {
      const p = this.particles[i];
      p.life += dt;
      if (p.life >= p.maxLife) {
        p.sp.visible = false;
        this.pool.push(p.sp);
        this.particles.splice(i, 1);
        continue;
      }
      if (p.kind === 'spark') p.vy -= 14 * dt;
      p.sp.position.x += p.vx * dt;
      p.sp.position.y += p.vy * dt;
      p.sp.position.z += p.vz * dt;
      const t = p.life / p.maxLife;
      const s = Math.max(0.05, p.sp.scale.x + p.grow * dt);
      p.sp.scale.set(s, s, 1);
      p.sp.material.opacity = 1 - t;
    }
  }
}
