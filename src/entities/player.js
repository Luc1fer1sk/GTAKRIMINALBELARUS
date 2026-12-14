// Пешеход (игрок)
import * as THREE from 'three';

function part(w, h, d, color, x, y, z) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), new THREE.MeshLambertMaterial({ color }));
  m.position.set(x, y, z);
  return m;
}

export class Player {
  constructor(scene, x, z) {
    this.mesh = new THREE.Group();
    // спортивный костюм «три полоски» — классика
    this.body = part(0.55, 0.7, 0.3, 0x1a237e, 0, 1.2, 0);
    this.head = part(0.32, 0.32, 0.32, 0xf1c27d, 0, 1.75, 0);
    this.cap = part(0.34, 0.1, 0.4, 0x111111, 0, 1.93, 0.04);
    this.legL = part(0.22, 0.85, 0.24, 0x1a237e, -0.14, 0.43, 0);
    this.legR = part(0.22, 0.85, 0.24, 0x1a237e, 0.14, 0.43, 0);
    this.armL = part(0.16, 0.7, 0.2, 0x1a237e, -0.37, 1.2, 0);
    this.armR = part(0.16, 0.7, 0.2, 0x1a237e, 0.37, 1.2, 0);
    for (const l of [this.legL, this.legR, this.armL, this.armR]) l.geometry.translate(0, -0.35, 0), (l.position.y += 0.35);
    this.mesh.add(this.body, this.head, this.cap, this.legL, this.legR, this.armL, this.armR);
    scene.add(this.mesh);
    this.x = x; this.z = z; this.heading = 0;
    this.walkPhase = 0;
    this.radius = 0.4;
    this.sync(0);
  }

  update(dt, input, camYaw, index) {
    let mx = 0, mz = 0;
    if (input.forward) mz += 1;
    if (input.back) mz -= 1;
    if (input.left) mx += 1;
    if (input.right) mx -= 1;
    let speed = 0;
    if (mx || mz) {
      const l = Math.hypot(mx, mz);
      mx /= l; mz /= l;
      // направление относительно камеры
      const s = Math.sin(camYaw), c = Math.cos(camYaw);
      const dx = mx * c + mz * s;
      const dz = -mx * s + mz * c;
      speed = input.run ? 7.5 : 3.2;
      this.x += dx * speed * dt;
      this.z += dz * speed * dt;
      const target = Math.atan2(dx, dz);
      let diff = target - this.heading;
      diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      this.heading += diff * Math.min(1, dt * 12);
    }
    const res = index.resolveCircle(this.x, this.z, this.radius);
    this.x = res.x; this.z = res.z;
    this.sync(dt, speed);
  }

  sync(dt, speed = 0) {
    this.mesh.position.set(this.x, 0, this.z);
    this.mesh.rotation.y = this.heading;
    if (speed > 0) this.walkPhase += dt * speed * 2.2;
    else this.walkPhase *= 0.8;
    const a = Math.sin(this.walkPhase) * (speed > 5 ? 0.9 : 0.55);
    this.legL.rotation.x = a; this.legR.rotation.x = -a;
    this.armL.rotation.x = -a; this.armR.rotation.x = a;
  }

  setVisible(v) { this.mesh.visible = v; }
}
