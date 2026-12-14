// Машины: детализированная модель седана + аркадная физика + езда по мостам
import * as THREE from 'three';

const CAR_COLORS = [0xf5f5f5, 0xb71c1c, 0x1565c0, 0x2e7d32, 0xf9a825, 0x263238, 0x6d4c41, 0x90a4ae, 0x4a148c, 0xe65100];

function box(w, h, d, mat, x, y, z, rx = 0) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  m.rotation.x = rx;
  m.castShadow = true;
  m.receiveShadow = true;
  return m;
}

export function makeCarModel(color) {
  const g = new THREE.Group();
  const body = new THREE.MeshLambertMaterial({ color });
  const dark = new THREE.MeshLambertMaterial({ color: 0x18191c });
  const glass = new THREE.MeshLambertMaterial({ color: 0x1f3447, transparent: true, opacity: 0.88 });
  const chrome = new THREE.MeshLambertMaterial({ color: 0xd0d4d8 });
  const light = new THREE.MeshBasicMaterial({ color: 0xfff8d0 });
  const rear = new THREE.MeshBasicMaterial({ color: 0xcc1111 });
  const plate = new THREE.MeshBasicMaterial({ color: 0xffffff });

  // Основной кузов (вперёд по +z) + скошенный капот и багажник
  g.add(box(1.76, 0.48, 4.18, body, 0, 0.56, 0));
  g.add(box(1.70, 0.18, 1.35, body, 0, 0.82, 1.35, 0.06));  // капот
  g.add(box(1.70, 0.16, 0.90, body, 0, 0.82, -1.55, -0.05)); // багажник

  // Салон и крыша
  g.add(box(1.52, 0.12, 1.65, body, 0, 1.40, -0.18)); // крыша
  g.add(box(1.48, 0.48, 1.60, glass, 0, 1.14, -0.18)); // боковые стёкла
  g.add(box(1.46, 0.54, 0.08, glass, 0, 1.13, 0.84, -0.52)); // лобовое стекло (наклон)
  g.add(box(1.44, 0.52, 0.08, glass, 0, 1.13, -1.16, 0.55)); // заднее стекло (наклон)

  // Стойки крыши
  for (const sx of [-0.74, 0.74]) {
    g.add(box(0.08, 0.54, 0.08, body, sx, 1.14, 0.82, -0.52));
    g.add(box(0.08, 0.52, 0.08, body, sx, 1.14, -1.14, 0.55));
    g.add(box(0.08, 0.48, 0.10, body, sx, 1.14, -0.12));
    // Боковые зеркала
    g.add(box(0.18, 0.10, 0.12, dark, sx * 1.24, 0.95, 0.55));
  }

  // Бамперы, решётка радиатора, номера
  g.add(box(1.80, 0.20, 0.18, dark, 0, 0.36, 2.08));
  g.add(box(1.80, 0.20, 0.18, dark, 0, 0.36, -2.08));
  g.add(box(0.84, 0.22, 0.06, dark, 0, 0.60, 2.09));
  g.add(box(0.52, 0.13, 0.04, plate, 0, 0.38, 2.17));
  g.add(box(0.52, 0.13, 0.04, plate, 0, 0.38, -2.17));

  // Фары и задние фонари
  g.add(box(0.32, 0.15, 0.06, light, -0.62, 0.66, 2.09));
  g.add(box(0.32, 0.15, 0.06, light, 0.62, 0.66, 2.09));
  g.add(box(0.34, 0.14, 0.06, rear, -0.62, 0.68, -2.09));
  g.add(box(0.34, 0.14, 0.06, rear, 0.62, 0.68, -2.09));

  // Колёса с дисками
  const wheelGeo = new THREE.CylinderGeometry(0.34, 0.34, 0.25, 16);
  wheelGeo.rotateZ(Math.PI / 2);
  const rimGeo = new THREE.CylinderGeometry(0.20, 0.20, 0.27, 10);
  rimGeo.rotateZ(Math.PI / 2);
  const wheels = [];
  for (const [x, z] of [[-0.84, 1.32], [0.84, 1.32], [-0.84, -1.32], [0.84, -1.32]]) {
    const pivot = new THREE.Group();
    pivot.position.set(x, 0.34, z);
    const tire = new THREE.Mesh(wheelGeo, dark);
    tire.castShadow = true;
    pivot.add(tire);
    pivot.add(new THREE.Mesh(rimGeo, chrome));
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
    this.x = x; this.y = 0; this.z = z; this.heading = heading;
    this.vx = 0; this.vz = 0;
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
    const rx = fz, rz = -fx;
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
    if (!input || (!input.forward && !input.back)) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 4 * dt);
    fwd -= fwd * 0.08 * dt;
    fwd = Math.max(-MAX_REV, Math.min(MAX_FWD, fwd));

    const handbrake = input && input.handbrake;
    const grip = handbrake ? 1.5 : 9;
    side -= side * Math.min(1, grip * dt);
    if (handbrake) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 9 * dt);

    const steerPower = Math.min(1, Math.abs(fwd) / 6) * (1 - Math.min(Math.abs(fwd) / 90, 0.5));
    this.heading += this.steer * steerPower * 1.9 * dt * Math.sign(fwd) * (handbrake ? 1.5 : 1);

    const nfx = Math.sin(this.heading), nfz = Math.cos(this.heading);
    this.vx = nfx * fwd + nfz * side;
    this.vz = nfz * fwd - nfx * side;

    this.x += this.vx * dt;
    this.z += this.vz * dt;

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

    const targetY = index.groundHeight(this.x, this.z);
    this.y += (targetY - this.y) * Math.min(1, dt * 15);
    this.wheelSpin += fwd * dt / 0.34;
    this.sync();
  }

  sync() {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    const w = this.mesh.userData.wheels;
    for (let i = 0; i < 4; i++) {
      w[i].rotation.x = this.wheelSpin;
      if (i < 2) w[i].rotation.y = this.steer * 0.5;
    }
    w[0].rotation.order = w[1].rotation.order = 'YXZ';
  }
}
