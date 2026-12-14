// Гладкие 3D-модели машин (обычные, Милиция/ГАИ, Скорая, МЧС) + реалистичная физика (подвеска, гравитация, столкновения)
import * as THREE from 'three';

const CAR_COLORS = [0xf2f2f2, 0xb71c1c, 0x1565c0, 0x2e7d32, 0xf9a825, 0x263238, 0x6d4c41, 0x78909c, 0x4a148c, 0xd84315];

// Строит скруглённый профиль кузова седана через ExtrudeGeometry (не квадратный!)
function makeSedanBodyGeo() {
  const s = new THREE.Shape();
  // профиль в плоскости (z, y): зад (-2.05) -> перед (+2.05)
  s.moveTo(-2.02, 0.30);
  s.lineTo(2.02, 0.30);
  s.quadraticCurveTo(2.12, 0.32, 2.10, 0.58); // передний бампер
  s.quadraticCurveTo(2.05, 0.78, 1.85, 0.82); // нос капота
  s.lineTo(0.95, 0.90);                       // капот
  s.lineTo(0.42, 1.38);                       // лобовое стекло
  s.quadraticCurveTo(0.32, 1.44, 0.15, 1.45);
  s.lineTo(-0.62, 1.45);                      // крыша
  s.quadraticCurveTo(-0.78, 1.44, -0.88, 1.36);
  s.lineTo(-1.38, 0.92);                      // заднее стекло
  s.lineTo(-1.92, 0.86);                      // багажник
  s.quadraticCurveTo(-2.08, 0.80, -2.08, 0.50);
  s.closePath();

  const geo = new THREE.ExtrudeGeometry(s, {
    depth: 1.58,
    bevelEnabled: true,
    bevelThickness: 0.08,
    bevelSize: 0.06,
    bevelSegments: 3,
    curveSegments: 8,
  });
  // Поворачиваем, чтобы длина шла по +Z, высота по +Y, ширина по X (центрировано)
  geo.rotateY(-Math.PI / 2);
  geo.translate(0.79, 0, 0);
  geo.computeVertexNormals();
  return geo;
}

// Профиль микроавтобуса / спецмашины (Скорая помощь / МЧС)
function makeVanBodyGeo(length = 4.6, height = 1.95) {
  const h2 = length / 2;
  const s = new THREE.Shape();
  s.moveTo(-h2, 0.32);
  s.lineTo(h2, 0.32);
  s.quadraticCurveTo(h2 + 0.12, 0.36, h2 + 0.08, 0.85);
  s.lineTo(h2 - 0.38, height - 0.12);
  s.quadraticCurveTo(h2 - 0.48, height, h2 - 0.72, height);
  s.lineTo(-h2 + 0.15, height);
  s.quadraticCurveTo(-h2 - 0.05, height, -h2 - 0.05, height - 0.2);
  s.lineTo(-h2 - 0.05, 0.45);
  s.closePath();

  const geo = new THREE.ExtrudeGeometry(s, {
    depth: 1.72,
    bevelEnabled: true,
    bevelThickness: 0.09,
    bevelSize: 0.07,
    bevelSegments: 3,
    curveSegments: 6,
  });
  geo.rotateY(-Math.PI / 2);
  geo.translate(0.86, 0, 0);
  geo.computeVertexNormals();
  return geo;
}

let cachedSedanGeo = null;
let cachedVanGeo = null;
let cachedFireGeo = null;

function box(w, h, d, mat, x, y, z, rx = 0) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  m.rotation.x = rx;
  m.castShadow = true;
  m.receiveShadow = true;
  return m;
}

/**
 * type: 'civil' | 'police' | 'ambulance' | 'fire'
 */
let cachedShadowTex = null;
function makeCarShadow() {
  if (!cachedShadowTex) {
    const c = document.createElement('canvas');
    c.width = 64; c.height = 64;
    const g = c.getContext('2d');
    const gr = g.createRadialGradient(32, 32, 6, 32, 32, 30);
    gr.addColorStop(0, 'rgba(0,0,0,0.48)');
    gr.addColorStop(1, 'rgba(0,0,0,0)');
    g.fillStyle = gr;
    g.fillRect(0, 0, 64, 64);
    cachedShadowTex = new THREE.CanvasTexture(c);
  }
  const m = new THREE.Mesh(
    new THREE.PlaneGeometry(2.5, 4.9),
    new THREE.MeshBasicMaterial({ map: cachedShadowTex, transparent: true, depthWrite: false })
  );
  m.rotation.x = -Math.PI / 2;
  m.position.y = 0.04;
  return m;
}

export function makeCarModel(color, type = 'civil') {
  const root = new THREE.Group();
  root.add(makeCarShadow());
  const chassis = new THREE.Group(); // качается на подвеске!
  root.add(chassis);

  const bodyColor = type === 'police' ? 0xf5f7fa
    : type === 'ambulance' ? 0xfafafa
    : type === 'fire' ? 0xc62828
    : color;

  const bodyMat = new THREE.MeshStandardMaterial({ color: bodyColor, roughness: 0.38, metalness: 0.25 });
  const darkMat = new THREE.MeshLambertMaterial({ color: 0x1a1c20 });
  const glassMat = new THREE.MeshStandardMaterial({ color: 0x1b3042, roughness: 0.15, metalness: 0.4, transparent: true, opacity: 0.88 });
  const chromeMat = new THREE.MeshStandardMaterial({ color: 0xd8dde2, roughness: 0.25, metalness: 0.7 });
  const lightMat = new THREE.MeshBasicMaterial({ color: 0xfff8d0 });
  const rearMat = new THREE.MeshBasicMaterial({ color: 0xd50000 });

  if (type === 'ambulance' || type === 'fire') {
    const isFire = type === 'fire';
    if (!cachedVanGeo) cachedVanGeo = makeVanBodyGeo(4.6, 1.95);
    if (!cachedFireGeo) cachedFireGeo = makeVanBodyGeo(5.4, 2.25);
    const body = new THREE.Mesh(isFire ? cachedFireGeo : cachedVanGeo, bodyMat);
    body.castShadow = true;
    body.receiveShadow = true;
    chassis.add(body);

    const zF = isFire ? 2.68 : 2.28;
    const zR = isFire ? -2.68 : -2.28;

    // Лобовое стекло и боковые окна кабины
    chassis.add(box(1.56, 0.62, 0.08, glassMat, 0, isFire ? 1.55 : 1.40, zF - 0.22, -0.35));
    chassis.add(box(1.88, 0.48, 0.92, glassMat, 0, isFire ? 1.56 : 1.42, zF - 0.85));

    // Полосы и знаки
    if (type === 'ambulance') {
      const redMat = new THREE.MeshBasicMaterial({ color: 0xd32f2f });
      chassis.add(box(1.90, 0.18, 4.4, redMat, 0, 0.92, -0.1));
      // Красный крест по бокам
      for (const sx of [-0.95, 0.95]) {
        chassis.add(box(0.03, 0.48, 0.14, redMat, sx, 1.38, -0.5));
        chassis.add(box(0.03, 0.14, 0.48, redMat, sx, 1.38, -0.5));
      }
    } else {
      // Пожарная (МЧС): белая полоса и лестница на крыше
      const whiteMat = new THREE.MeshBasicMaterial({ color: 0xffffff });
      chassis.add(box(1.90, 0.20, 5.2, whiteMat, 0, 0.95, 0));
      chassis.add(box(0.75, 0.12, 3.6, chromeMat, 0, 2.38, -0.45));
    }

    // Фары и номера
    chassis.add(box(0.32, 0.16, 0.08, lightMat, -0.64, 0.66, zF + 0.08));
    chassis.add(box(0.32, 0.16, 0.08, lightMat, 0.64, 0.66, zF + 0.08));
    chassis.add(box(0.34, 0.16, 0.08, rearMat, -0.64, 0.68, zR - 0.05));
    chassis.add(box(0.34, 0.16, 0.08, rearMat, 0.64, 0.68, zR - 0.05));

    // Мигалки
    const blueLamp = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.16, 0.16, 12), new THREE.MeshBasicMaterial({ color: 0x1e88e5 }));
    blueLamp.position.set(0, isFire ? 2.38 : 2.08, zF - 0.7);
    chassis.add(blueLamp);
    root.userData.sirens = [blueLamp];
  } else {
    if (!cachedSedanGeo) cachedSedanGeo = makeSedanBodyGeo();
    const body = new THREE.Mesh(cachedSedanGeo, bodyMat);
    body.castShadow = true;
    body.receiveShadow = true;
    chassis.add(body);

    // Стёкла (врезаны поверх профиля)
    chassis.add(box(1.48, 0.42, 1.56, glassMat, 0, 1.15, -0.22));
    chassis.add(box(1.42, 0.48, 0.08, glassMat, 0, 1.14, 0.68, -0.66));
    chassis.add(box(1.40, 0.48, 0.08, glassMat, 0, 1.14, -1.12, 0.68));

    // Зеркала, решётка, фары
    for (const sx of [-0.88, 0.88]) {
      chassis.add(box(0.18, 0.10, 0.12, darkMat, sx, 0.94, 0.55));
    }
    chassis.add(box(0.84, 0.22, 0.08, darkMat, 0, 0.58, 2.12));
    chassis.add(box(0.32, 0.14, 0.08, lightMat, -0.60, 0.64, 2.11));
    chassis.add(box(0.32, 0.14, 0.08, lightMat, 0.60, 0.64, 2.11));
    chassis.add(box(0.34, 0.14, 0.08, rearMat, -0.60, 0.66, -2.08));
    chassis.add(box(0.34, 0.14, 0.08, rearMat, 0.60, 0.66, -2.08));

    // Если это МИЛИЦИЯ / ГАИ — синие полосы и люстра на крыше
    if (type === 'police') {
      const blueMat = new THREE.MeshBasicMaterial({ color: 0x1565c0 });
      chassis.add(box(1.74, 0.20, 3.7, blueMat, 0, 0.68, 0));
      chassis.add(box(1.40, 0.04, 0.90, blueMat, 0, 1.54, 1.25)); // капот
      // Люстра (красный + синий маячки)
      const bar = box(1.10, 0.08, 0.26, darkMat, 0, 1.56, -0.20);
      const sBlue = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.13, 0.24), new THREE.MeshBasicMaterial({ color: 0x2979ff }));
      sBlue.position.set(-0.28, 1.62, -0.20);
      const sRed = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.13, 0.24), new THREE.MeshBasicMaterial({ color: 0xff1744 }));
      sRed.position.set(0.28, 1.62, -0.20);
      chassis.add(bar, sBlue, sRed);
      root.userData.sirens = [sBlue, sRed];
    }
  }

  // Колёса скруглённые (покрышка + литой диск)
  const wheelGeo = new THREE.CylinderGeometry(0.35, 0.35, 0.26, 18);
  wheelGeo.rotateZ(Math.PI / 2);
  const rimGeo = new THREE.CylinderGeometry(0.21, 0.21, 0.28, 12);
  rimGeo.rotateZ(Math.PI / 2);
  const zWheel = type === 'fire' ? 1.65 : 1.32;
  const xWheel = (type === 'ambulance' || type === 'fire') ? 0.92 : 0.86;
  const wheels = [];
  for (const [x, z] of [[-xWheel, zWheel], [xWheel, zWheel], [-xWheel, -zWheel], [xWheel, -zWheel]]) {
    const pivot = new THREE.Group();
    pivot.position.set(x, 0.35, z);
    const tire = new THREE.Mesh(wheelGeo, darkMat);
    tire.castShadow = true;
    pivot.add(tire);
    pivot.add(new THREE.Mesh(rimGeo, chromeMat));
    root.add(pivot);
    wheels.push(pivot);
  }
  root.userData.wheels = wheels;
  root.userData.chassis = chassis;
  return root;
}

export class Car {
  constructor(scene, x, z, heading, color, type = 'civil') {
    this.type = type;
    this.color = color ?? CAR_COLORS[Math.floor(Math.random() * CAR_COLORS.length)];
    this.mesh = makeCarModel(this.color, type);
    scene.add(this.mesh);
    this.x = x; this.y = 0; this.z = z;
    this.vx = 0; this.vy = 0; this.vz = 0;
    this.heading = heading;
    this.steer = 0;
    this.radius = type === 'fire' ? 2.4 : 1.95;
    this.mass = type === 'fire' ? 3.5 : type === 'ambulance' ? 2.0 : 1.2;
    this.wheelSpin = 0;
    this.pitch = 0;
    this.roll = 0;
    this.sirenOn = type !== 'civil';
    this.aiTarget = null;
    this.crash = 0;
    this.sync(0);
  }

  get speed() {
    return this.vx * Math.sin(this.heading) + this.vz * Math.cos(this.heading);
  }

  update(dt, input, index) {
    const fx = Math.sin(this.heading), fz = Math.cos(this.heading);
    const rx = fz, rz = -fx;
    let fwd = this.vx * fx + this.vz * fz;
    let side = this.vx * rx + this.vz * rz;

    const MAX_FWD = this.type === 'police' ? 52 : this.type === 'fire' ? 36 : 45;
    const MAX_REV = 12;
    const prevFwd = fwd;
    const prevSide = side;

    if (input) {
      if (input.forward) fwd += (fwd < 0 ? 25 : 13) * dt;
      if (input.back) fwd -= (fwd > 0 ? 26 : 8) * dt;
      const target = (input.left ? 1 : 0) - (input.right ? 1 : 0);
      this.steer += (target - this.steer) * Math.min(1, dt * 7);
    } else {
      this.steer *= 0.88;
    }

    if (!input || (!input.forward && !input.back)) {
      fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 4.5 * dt);
    }
    fwd -= fwd * 0.08 * dt;
    fwd = Math.max(-MAX_REV, Math.min(MAX_FWD, fwd));

    const handbrake = input && input.handbrake;
    const grip = handbrake ? 1.8 : 9.5;
    side -= side * Math.min(1, grip * dt);
    if (handbrake) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 10 * dt);

    const steerPower = Math.min(1, Math.abs(fwd) / 5.5) * (1 - Math.min(Math.abs(fwd) / 90, 0.45));
    this.heading += this.steer * steerPower * 2.0 * dt * Math.sign(fwd) * (handbrake ? 1.45 : 1);

    const nfx = Math.sin(this.heading), nfz = Math.cos(this.heading);
    this.vx = nfx * fwd + nfz * side;
    this.vz = nfz * fwd - nfx * side;

    this.x += this.vx * dt;
    this.z += this.vz * dt;

    // Гравитация и высота мостов
    const floorY = index.groundHeight(this.x, this.z);
    if (this.y > floorY + 0.05 || this.vy > 0) {
      this.vy -= 18 * dt;
      this.y += this.vy * dt;
      if (this.y <= floorY) {
        if (this.vy < -4) this.pitch -= 0.06; // просадка подвески при приземлении
        this.y = floorY;
        this.vy = 0;
      }
    } else {
      this.y += (floorY - this.y) * Math.min(1, dt * 16);
    }

    // Столкновения со зданиями
    const res = index.resolveCircle(this.x, this.z, this.radius);
    this.crash = 0;
    if (res.hit) {
      this.x = res.x; this.z = res.z;
      const vn = this.vx * res.nx + this.vz * res.nz;
      if (vn < 0) {
        this.crash = -vn;
        this.vx -= res.nx * vn * 1.35;
        this.vz -= res.nz * vn * 1.35;
        this.vx *= 0.68; this.vz *= 0.68;
      }
    }

    // Крен кузова и продольная раскачка (физика подвески)
    const accelFwd = (fwd - prevFwd) / (dt || 0.016);
    const accelSide = (side - prevSide) / (dt || 0.016);
    const targetPitch = Math.max(-0.06, Math.min(0.06, -accelFwd * 0.0025));
    const targetRoll = Math.max(-0.08, Math.min(0.08, accelSide * 0.004 + this.steer * Math.min(1, Math.abs(fwd) / 20) * 0.03));
    this.pitch += (targetPitch - this.pitch) * Math.min(1, dt * 8);
    this.roll += (targetRoll - this.roll) * Math.min(1, dt * 8);

    this.wheelSpin += fwd * dt / 0.35;
    this.sync(dt);
  }

  sync(dt = 0.016) {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    const chassis = this.mesh.userData.chassis;
    if (chassis) {
      chassis.rotation.x = this.pitch;
      chassis.rotation.z = this.roll;
    }
    const w = this.mesh.userData.wheels;
    for (let i = 0; i < 4; i++) {
      w[i].rotation.x = this.wheelSpin;
      if (i < 2) w[i].rotation.y = this.steer * 0.5;
    }
    w[0].rotation.order = w[1].rotation.order = 'YXZ';

    // Мигалки у спецтранспорта
    const sirens = this.mesh.userData.sirens;
    if (sirens && this.sirenOn) {
      const phase = Math.floor(performance.now() / 180) % 2;
      if (sirens.length === 2) {
        sirens[0].material.color.setHex(phase === 0 ? 0x2979ff : 0x0d2b5c);
        sirens[1].material.color.setHex(phase === 1 ? 0xff1744 : 0x5c0a17);
      } else {
        sirens[0].material.color.setHex(phase === 0 ? 0x2979ff : 0x103875);
      }
    }
  }
}
