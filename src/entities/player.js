// Гладкий 3D-персонаж (Данил Мельник) + универсальный конструктор людей для NPC
import * as THREE from 'three';

function makeFaceTexture(hairColor = '#6a5646', skinColor = '#e7b89c', beard = false) {
  const c = document.createElement('canvas');
  c.width = 128; c.height = 128;
  const g = c.getContext('2d');
  g.fillStyle = skinColor;
  g.fillRect(0, 0, 128, 128);
  // волосы сверху и виски
  g.fillStyle = hairColor;
  g.fillRect(0, 0, 128, 28);
  g.fillRect(0, 22, 14, 24);
  g.fillRect(114, 22, 14, 24);
  // брови
  g.fillStyle = '#3d2e24';
  g.fillRect(30, 46, 24, 5);
  g.fillRect(74, 46, 24, 5);
  // глаза
  g.fillStyle = '#ffffff';
  g.fillRect(34, 54, 18, 9);
  g.fillRect(76, 54, 18, 9);
  g.fillStyle = '#241e1a';
  g.fillRect(40, 55, 8, 8);
  g.fillRect(82, 55, 8, 8);
  // нос
  g.fillStyle = 'rgba(150,80,60,0.28)';
  g.fillRect(59, 58, 10, 20);
  // рот
  g.fillStyle = '#a05e55';
  g.fillRect(48, 90, 32, 6);
  if (beard) {
    g.fillStyle = 'rgba(60,45,35,0.35)';
    g.fillRect(28, 92, 72, 30);
  }
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

function makeMat(color) {
  return new THREE.MeshLambertMaterial({ color });
}

function cap(r, len, mat, x, y, z, rx = 0, rz = 0) {
  const m = new THREE.Mesh(new THREE.CapsuleGeometry(r, len, 6, 12), mat);
  m.position.set(x, y, z);
  m.rotation.set(rx, 0, rz);
  m.castShadow = true;
  m.receiveShadow = true;
  return m;
}

/**
 * Универсальная гладкая модель человека:
 * role: 'danil' | 'police' | 'medic' | 'fire' | 'civil'
 */
export function buildHumanMesh(opts = {}) {
  const {
    role = 'danil',
    topColor = 0x5d6458,
    pantsColor = 0x5d6458,
    hairColor = '#6a5646',
    skinColor = '#e7b89c',
    hasBackpack = false,
    hasWatch = false,
  } = opts;

  const g = new THREE.Group();
  const topMat = makeMat(topColor);
  const topDarkMat = makeMat(new THREE.Color(topColor).multiplyScalar(0.82).getHex());
  const pantsMat = makeMat(pantsColor);
  const skinMat = makeMat(skinColor);
  const hairMat = makeMat(hairColor);
  const shoeMat = makeMat(0x202226);

  // Гладкий торс (капсула + плечи)
  const torso = new THREE.Group();
  torso.add(cap(0.22, 0.44, topMat, 0, 1.18, 0));
  const shoulders = new THREE.Mesh(new THREE.CapsuleGeometry(0.14, 0.36, 6, 12), topMat);
  shoulders.rotation.z = Math.PI / 2;
  shoulders.position.set(0, 1.41, 0);
  shoulders.castShadow = true;
  torso.add(shoulders);

  if (role === 'danil') {
    // Карман-кенгуру и шнурки худи + сложенный капюшон
    torso.add(cap(0.06, 0.24, topDarkMat, 0, 1.00, 0.19, 0, Math.PI / 2));
    const hood = new THREE.Mesh(new THREE.SphereGeometry(0.16, 12, 10), topDarkMat);
    hood.scale.set(1.2, 0.65, 0.9);
    hood.position.set(0, 1.51, -0.15);
    torso.add(hood);
    const laceMat = makeMat(0xd5dad2);
    torso.add(cap(0.012, 0.15, laceMat, -0.06, 1.38, 0.21));
    torso.add(cap(0.012, 0.15, laceMat, 0.06, 1.38, 0.21));
  } else if (role === 'police') {
    // Ремень и погоны милиции
    torso.add(cap(0.225, 0.02, makeMat(0x111111), 0, 0.95, 0));
    const badge = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.04, 0.03, 10), makeMat(0xffd54f));
    badge.rotation.x = Math.PI / 2;
    badge.position.set(0.10, 1.32, 0.22);
    torso.add(badge);
  } else if (role === 'medic') {
    // Красный крест на груди/спине
    const redMat = makeMat(0xd32f2f);
    torso.add(cap(0.025, 0.12, redMat, 0, 1.25, 0.22));
    torso.add(cap(0.025, 0.12, redMat, 0, 1.25, 0.22, 0, Math.PI / 2));
  } else if (role === 'fire') {
    // Светоотражающие полосы МЧС
    const stripeMat = makeMat(0xffeb3b);
    torso.add(cap(0.225, 0.03, stripeMat, 0, 1.08, 0));
    torso.add(cap(0.225, 0.03, stripeMat, 0, 1.26, 0));
  }

  if (hasBackpack) {
    const bagMat = makeMat(0x485c70);
    torso.add(cap(0.15, 0.24, bagMat, -0.03, 1.20, -0.24));
    torso.add(cap(0.03, 0.32, bagMat, -0.18, 1.24, 0, 0.15));
  }
  g.add(torso);

  // Голова (гладкая сфера + лицо на передней полусфере)
  const headGroup = new THREE.Group();
  headGroup.position.set(0, 1.72, 0);
  const faceMat = new THREE.MeshLambertMaterial({ map: makeFaceTexture(hairColor, skinColor) });
  const headSphere = new THREE.Mesh(new THREE.SphereGeometry(0.165, 16, 14), [faceMat]);
  headSphere.scale.set(0.92, 1.08, 0.96);
  // Поворачиваем UV сферы, чтобы лицо смотрело в +Z
  headSphere.rotation.y = -Math.PI / 2;
  headSphere.castShadow = true;
  headGroup.add(headSphere);
  headGroup.add(cap(0.075, 0.08, skinMat, 0, -0.16, 0)); // шея

  // Головные уборы для служб
  if (role === 'police') {
    const capMat = makeMat(0x162447);
    const crown = new THREE.Mesh(new THREE.CylinderGeometry(0.19, 0.16, 0.10, 14), capMat);
    crown.position.set(0, 0.14, 0.01);
    const visor = new THREE.Mesh(new THREE.CylinderGeometry(0.17, 0.17, 0.02, 12, 1, false, -Math.PI / 3, (Math.PI * 2) / 3), makeMat(0x111111));
    visor.position.set(0, 0.08, 0.05);
    const cockade = new THREE.Mesh(new THREE.SphereGeometry(0.028, 8, 8), makeMat(0xffd54f));
    cockade.position.set(0, 0.13, 0.17);
    headGroup.add(crown, visor, cockade);
  } else if (role === 'fire') {
    // Пожарный шлем
    const helm = new THREE.Mesh(new THREE.SphereGeometry(0.185, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.62), makeMat(0xfbc02d));
    helm.position.set(0, 0.04, 0);
    headGroup.add(helm);
  } else if (role === 'medic') {
    const capMed = new THREE.Mesh(new THREE.CylinderGeometry(0.155, 0.16, 0.09, 12), makeMat(0xfafafa));
    capMed.position.set(0, 0.13, 0);
    headGroup.add(capMed);
  } else {
    // Волосы-сфера сверху (для Данила короткий ёжик)
    const hairCap = new THREE.Mesh(new THREE.SphereGeometry(0.168, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.48), hairMat);
    hairCap.scale.set(0.93, 1.05, 0.97);
    hairCap.position.set(0, 0.02, -0.01);
    headGroup.add(hairCap);
  }
  g.add(headGroup);

  // Ноги (гладкие капсулы + кроссовки)
  function makeLeg(side) {
    const leg = new THREE.Group();
    leg.position.set(side * 0.13, 0.85, 0);
    leg.add(cap(0.09, 0.56, pantsMat, 0, -0.35, 0));
    leg.add(cap(0.065, 0.14, shoeMat, 0, -0.78, 0.05, Math.PI / 2));
    return leg;
  }
  const legL = makeLeg(1);
  const legR = makeLeg(-1);
  g.add(legL, legR);

  // Руки (гладкие капсулы + часы)
  function makeArm(side) {
    const arm = new THREE.Group();
    arm.position.set(side * 0.30, 1.42, 0);
    arm.add(cap(0.065, 0.44, topMat, 0, -0.27, 0));
    const hand = new THREE.Mesh(new THREE.SphereGeometry(0.06, 10, 10), skinMat);
    hand.position.set(0, -0.56, 0);
    hand.castShadow = true;
    arm.add(hand);
    if (hasWatch && side === 1) {
      const w = new THREE.Mesh(new THREE.CylinderGeometry(0.072, 0.072, 0.045, 12), makeMat(0x181818));
      w.position.set(0, -0.49, 0);
      arm.add(w);
    }
    return arm;
  }
  const armL = makeArm(1);
  const armR = makeArm(-1);
  g.add(armL, armR);

  g.userData = { torso, head: headGroup, legL, legR, armL, armR };
  return g;
}

export function buildDanilMesh() {
  return buildHumanMesh({
    role: 'danil',
    topColor: 0x5d6458,
    pantsColor: 0x5d6458,
    hairColor: '#6a5646',
    skinColor: '#e7b89c',
    hasBackpack: true,
    hasWatch: true,
  });
}

export class Player {
  constructor(scene, x, z) {
    this.mesh = buildDanilMesh();
    scene.add(this.mesh);
    this.x = x; this.y = 0; this.z = z;
    this.vx = 0; this.vy = 0; this.vz = 0;
    this.heading = 0;
    this.walkPhase = 0;
    this.radius = 0.42;
    this.grounded = true;
    this.hp = 100;
    this.money = 120; // BYN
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
      const s = Math.sin(camYaw), c = Math.cos(camYaw);
      const dx = mx * c + mz * s;
      const dz = -mx * s + mz * c;
      speed = input.run ? 7.8 : 3.4;
      this.vx += (dx * speed - this.vx) * Math.min(1, dt * 12);
      this.vz += (dz * speed - this.vz) * Math.min(1, dt * 12);
      const target = Math.atan2(dx, dz);
      let diff = target - this.heading;
      diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      this.heading += diff * Math.min(1, dt * 12);
    } else {
      this.vx *= Math.max(0, 1 - dt * 12);
      this.vz *= Math.max(0, 1 - dt * 12);
    }

    // Прыжок
    if (input.jump && this.grounded) {
      this.vy = 6.2;
      this.grounded = false;
    }

    this.x += this.vx * dt;
    this.z += this.vz * dt;

    // Гравитация и высота мостов
    const floorY = index.groundHeight(this.x, this.z);
    if (!this.grounded || this.y > floorY + 0.05) {
      this.vy -= 18 * dt;
      this.y += this.vy * dt;
      if (this.y <= floorY) {
        this.y = floorY;
        this.vy = 0;
        this.grounded = true;
      }
    } else {
      this.y += (floorY - this.y) * Math.min(1, dt * 16);
      this.grounded = true;
    }

    const res = index.resolveCircle(this.x, this.z, this.radius);
    this.x = res.x; this.z = res.z;
    this.sync(dt, Math.hypot(this.vx, this.vz));
  }

  sync(dt, speed = 0) {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    if (speed > 0.3 && this.grounded) this.walkPhase += dt * speed * 2.1;
    else this.walkPhase *= 0.82;
    const a = Math.sin(this.walkPhase) * (speed > 5 ? 0.85 : 0.55);
    const { legL, legR, armL, armR } = this.mesh.userData;
    legL.rotation.x = a; legR.rotation.x = -a;
    armL.rotation.x = -a; armR.rotation.x = a;
  }

  setVisible(v) { this.mesh.visible = v; }
}
