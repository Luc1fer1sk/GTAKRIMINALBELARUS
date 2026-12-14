// Машины: модель (угловатая «Жига») и аркадная физика
import * as THREE from 'three';

const CAR_COLORS = [0xf5f5f5, 0xb71c1c, 0x1565c0, 0x2e7d32, 0xf9a825, 0x212121, 0x6d4c41, 0x90a4ae, 0x4a148c, 0xe65100];

function box(w, h, d, mat, x, y, z) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  return m;
}

export function makeCarModel(color) {
  const g = new THREE.Group();
  const body = new THREE.MeshLambertMaterial({ color });
  const dark = new THREE.MeshLambertMaterial({ color: 0x1a1a1a });
  const glass = new THREE.MeshLambertMaterial({ color: 0x223344, transparent: true, opacity: 0.85 });
  const chrome = new THREE.MeshLambertMaterial({ color: 0xcccccc });
  const light = new THREE.MeshBasicMaterial({ color: 0xfff8d0 });
  const rear = new THREE.MeshBasicMaterial({ color: 0xaa0000 });

  // кузов (смотрит вперёд по +z)
  g.add(box(1.7, 0.6, 4.1, body, 0, 0.65, 0));
  g.add(box(1.55, 0.55, 2.0, body, 0, 1.22, -0.25));
  g.add(box(1.5, 0.45, 0.05, glass, 0, 1.22, 0.76));
  g.add(box(1.5, 0.45, 0.05, glass, 0, 1.22, -1.26));
  g.add(box(1.57, 0.42, 1.8, glass, 0, 1.22, -0.25));
  g.add(box(1.72, 0.18, 0.12, chrome, 0, 0.45, 2.08));
  g.add(box(1.72, 0.18, 0.12, chrome, 0, 0.45, -2.08));
  g.add(box(0.3, 0.16, 0.05, light, -0.6, 0.72, 2.06));
  g.add(box(0.3, 0.16, 0.05, light, 0.6, 0.72, 2.06));
  g.add(box(0.3, 0.14, 0.05, rear, -0.6, 0.72, -2.06));
  g.add(box(0.3, 0.14, 0.05, rear, 0.6, 0.72, -2.06));

  const wheelGeo = new THREE.CylinderGeometry(0.33, 0.33, 0.25, 12);
  wheelGeo.rotateZ(Math.PI / 2);
  const wheels = [];
  for (const [x, z] of [[-0.82, 1.3], [0.82, 1.3], [-0.82, -1.3], [0.82, -1.3]]) {
    const pivot = new THREE.Group();
    pivot.position.set(x, 0.33, z);
    pivot.add(new THREE.Mesh(wheelGeo, dark));
    g.add(pivot);
    wheels.push(pivot);
  }
  g.userData.wheels = wheels;
  return g;
}

export class Car {
  constructor(scene, x, z, heading, color) {
    this.color = color ?? CAR_COLORS[Math.floor(Math.random() * CAR_COLORS.length)];
    this.mesh = makeCarModel(this.color);
    scene.add(this.mesh);
    this.x = x; this.z = z; this.heading = heading;
    this.vx = 0; this.vz = 0;     // скорость в мировых координатах, м/с
    this.steer = 0;
    this.radius = 1.9;
    this.wheelSpin = 0;
    this.sync();
  }

  get speed() {
    return this.vx * Math.sin(this.heading) + this.vz * Math.cos(this.heading);
  }

  update(dt, input, index) {
    const fx = Math.sin(this.heading), fz = Math.cos(this.heading);
    const rx = fz, rz = -fx; // вправо
    let fwd = this.vx * fx + this.vz * fz;
    let side = this.vx * rx + this.vz * rz;

    const MAX_FWD = 45, MAX_REV = 10;
    if (input) {
      if (input.forward) fwd += (fwd < 0 ? 22 : 11) * dt;
      if (input.back) fwd -= (fwd > 0 ? 22 : 7) * dt;
      const target = (input.left ? 1 : 0) - (input.right ? 1 : 0);
      this.steer += (target - this.steer) * Math.min(1, dt * 6);
    } else {
      this.steer *= 0.9;
    }
    // сопротивление
    if (!input || (!input.forward && !input.back)) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 4 * dt);
    fwd -= fwd * 0.08 * dt;
    fwd = Math.max(-MAX_REV, Math.min(MAX_FWD, fwd));

    // боковое сцепление (ручник = занос)
    const handbrake = input && input.handbrake;
    const grip = handbrake ? 1.5 : 9;
    side -= side * Math.min(1, grip * dt);
    if (handbrake) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 9 * dt);

    // поворот зависит от скорости
    const steerPower = Math.min(1, Math.abs(fwd) / 6) * (1 - Math.min(Math.abs(fwd) / 90, 0.5));
    this.heading += this.steer * steerPower * 1.9 * dt * Math.sign(fwd) * (handbrake ? 1.5 : 1);

    const nfx = Math.sin(this.heading), nfz = Math.cos(this.heading);
    this.vx = nfx * fwd + nfz * side;
    this.vz = nfz * fwd - nfx * side;

    this.x += this.vx * dt;
    this.z += this.vz * dt;

    // столкновения со зданиями
    const res = index.resolveCircle(this.x, this.z, this.radius);
    this.crash = 0;
    if (res.hit) {
      this.x = res.x; this.z = res.z;
      const vn = this.vx * res.nx + this.vz * res.nz;
      if (vn < 0) {
        this.crash = -vn;
        this.vx -= res.nx * vn * 1.4;
        this.vz -= res.nz * vn * 1.4;
        this.vx *= 0.7; this.vz *= 0.7;
      }
    }

    this.wheelSpin += fwd * dt / 0.33;
    this.sync();
  }

  sync() {
    this.mesh.position.set(this.x, 0, this.z);
    this.mesh.rotation.y = this.heading;
    const w = this.mesh.userData.wheels;
    for (let i = 0; i < 4; i++) {
      w[i].rotation.x = this.wheelSpin;
      if (i < 2) w[i].rotation.y = this.steer * 0.5;
    }
    w[0].rotation.order = w[1].rotation.order = 'YXZ';
  }
}
