// Главный герой: Данил Мельник (оливковое худи, штаны, часы на левой руке, рюкзак, короткая стрижка)
import * as THREE from 'three';

function makeFaceTexture() {
  const c = document.createElement('canvas');
  c.width = 128; c.height = 128;
  const g = c.getContext('2d');
  // кожа
  g.fillStyle = '#e7b89c';
  g.fillRect(0, 0, 128, 128);
  // короткий ёжик (волосы сверху и виски)
  g.fillStyle = '#6a5646';
  g.fillRect(0, 0, 128, 30);
  g.fillRect(0, 26, 14, 24);
  g.fillRect(114, 26, 14, 24);
  // брови (серьёзный взгляд как на фото)
  g.fillStyle = '#4c3b2e';
  g.fillRect(30, 46, 24, 6);
  g.fillRect(74, 46, 24, 6);
  // глаза
  g.fillStyle = '#ffffff';
  g.fillRect(34, 54, 18, 9);
  g.fillRect(76, 54, 18, 9);
  g.fillStyle = '#2d241e';
  g.fillRect(40, 55, 8, 8);
  g.fillRect(82, 55, 8, 8);
  // нос и тень
  g.fillStyle = '#d39f82';
  g.fillRect(59, 58, 10, 20);
  // серьёзный рот
  g.fillStyle = '#a8645a';
  g.fillRect(48, 90, 32, 6);

  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

function makeMat(color) {
  return new THREE.MeshLambertMaterial({ color });
}

function box(w, h, d, mat, x, y, z, rx = 0, rz = 0) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  m.rotation.set(rx, 0, rz);
  m.castShadow = true;
  m.receiveShadow = true;
  return m;
}

function cyl(rt, rb, h, mat, x, y, z) {
  const m = new THREE.Mesh(new THREE.CylinderGeometry(rt, rb, h, 10), mat);
  m.position.set(x, y, z);
  m.castShadow = true;
  m.receiveShadow = true;
  return m;
}

/** Создаёт 3D-модель Данила Мельника (используется и в игре, и в кат-сцене) */
export function buildDanilMesh() {
  const g = new THREE.Group();
  const khaki = makeMat(0x5d6458);       // оливково-серый костюм
  const khakiDark = makeMat(0x4c5247);   // карман-кенгуру и манжеты
  const skin = makeMat(0xe7b89c);
  const hair = makeMat(0x6a5646);        // ёжик
  const watch = makeMat(0x181818);       // тёмные часы на левой руке
  const bag = makeMat(0x485c70);         // сине-серый рюкзак
  const shoe = makeMat(0x222428);
  const lace = makeMat(0xcfd4cc);

  // Торс (худи)
  const torso = new THREE.Group();
  torso.add(box(0.54, 0.72, 0.28, khaki, 0, 1.18, 0));
  // Карман-кенгуру спереди (+z — лицо вперёд)
  torso.add(box(0.38, 0.24, 0.05, khakiDark, 0, 1.00, 0.15));
  // Шнурки капюшона
  torso.add(box(0.025, 0.18, 0.02, lace, -0.07, 1.41, 0.155));
  torso.add(box(0.025, 0.18, 0.02, lace, 0.07, 1.41, 0.155));
  // Сложенный капюшон сзади на шее
  torso.add(box(0.38, 0.14, 0.16, khakiDark, 0, 1.50, -0.14, 0.25));
  // Рюкзак за спиной (смещён чуть на левое плечо)
  torso.add(box(0.36, 0.44, 0.18, bag, -0.04, 1.20, -0.22));
  torso.add(box(0.06, 0.42, 0.32, bag, -0.18, 1.24, -0.02)); // лямка
  g.add(torso);

  // Голова (сохраняем поворот для мимики/анимации)
  const headGroup = new THREE.Group();
  headGroup.position.set(0, 1.72, 0);
  const faceMat = new THREE.MeshLambertMaterial({ map: makeFaceTexture() });
  const headMats = [skin, skin, hair, skin, faceMat, hair];
  const headBox = new THREE.Mesh(new THREE.BoxGeometry(0.29, 0.33, 0.29), headMats);
  headBox.castShadow = true;
  headGroup.add(headBox);
  // Шея
  headGroup.add(cyl(0.08, 0.09, 0.14, skin, 0, -0.17, 0));
  g.add(headGroup);

  // Ноги (штаны хаки + кроссовки)
  function makeLeg(side) {
    const leg = new THREE.Group();
    leg.position.set(side * 0.14, 0.84, 0);
    leg.add(cyl(0.105, 0.085, 0.72, khaki, 0, -0.36, 0));
    leg.add(box(0.17, 0.12, 0.27, shoe, 0, -0.78, 0.04));
    return leg;
  }
  const legL = makeLeg(1);   // +x = левая сторона персонажа (смотрит по +z)
  const legR = makeLeg(-1);
  g.add(legL, legR);

  // Руки (рукава + кисти + часы на левой руке)
  function makeArm(side, hasWatch) {
    const arm = new THREE.Group();
    arm.position.set(side * 0.35, 1.46, 0);
    arm.add(cyl(0.08, 0.065, 0.56, khaki, 0, -0.28, 0));
    arm.add(cyl(0.055, 0.05, 0.12, skin, 0, -0.59, 0));
    if (hasWatch) {
      arm.add(cyl(0.072, 0.072, 0.05, watch, 0, -0.51, 0));
    }
    return arm;
  }
  const armL = makeArm(1, true);  // левая рука с часами
  const armR = makeArm(-1, false);
  g.add(armL, armR);

  g.userData = { torso, head: headGroup, legL, legR, armL, armR };
  return g;
}

export class Player {
  constructor(scene, x, z) {
    this.mesh = buildDanilMesh();
    scene.add(this.mesh);
    this.x = x; this.y = 0; this.z = z; this.heading = 0;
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
    const targetY = index.groundHeight(this.x, this.z);
    this.y += (targetY - this.y) * Math.min(1, dt * 15);
    this.sync(dt, speed);
  }

  sync(dt, speed = 0) {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    if (speed > 0) this.walkPhase += dt * speed * 2.2;
    else this.walkPhase *= 0.8;
    const a = Math.sin(this.walkPhase) * (speed > 5 ? 0.9 : 0.55);
    const { legL, legR, armL, armR } = this.mesh.userData;
    legL.rotation.x = a; legR.rotation.x = -a;
    armL.rotation.x = -a; armR.rotation.x = a;
  }

  setVisible(v) { this.mesh.visible = v; }
}
