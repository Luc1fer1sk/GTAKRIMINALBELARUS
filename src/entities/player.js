// Детализированная анатомическая 3D-модель человека (уровень GTA SA / IV) с текстурами одежды и лица
import * as THREE from 'three';

const texCache = new Map();

function makeFaceTexture(hairColor = '#6a5646', skinColor = '#e7b89c', beard = false) {
  const key = `face_${hairColor}_${skinColor}_${beard}`;
  if (texCache.has(key)) return texCache.get(key);

  const c = document.createElement('canvas');
  c.width = 256; c.height = 256;
  const g = c.getContext('2d');

  // Кожа с мягким градиентом (скулы, тени)
  g.fillStyle = skinColor;
  g.fillRect(0, 0, 256, 256);
  const shade = g.createRadialGradient(128, 125, 30, 128, 125, 130);
  shade.addColorStop(0, 'rgba(255,235,220,0.18)');
  shade.addColorStop(1, 'rgba(120,70,50,0.22)');
  g.fillStyle = shade;
  g.fillRect(0, 0, 256, 256);

  // Линия роста волос (короткий ёжик)
  g.fillStyle = hairColor;
  g.fillRect(0, 0, 256, 52);
  g.fillRect(0, 44, 24, 46);
  g.fillRect(232, 44, 24, 46);

  // Реалистичные брови
  g.fillStyle = '#382a20';
  g.beginPath(); g.moveTo(58, 92); g.lineTo(108, 96); g.lineTo(106, 105); g.lineTo(56, 101); g.fill();
  g.beginPath(); g.moveTo(198, 92); g.lineTo(148, 96); g.lineTo(150, 105); g.lineTo(200, 101); g.fill();

  // Глаза с веками, радужкой и бликом
  for (const ex of [82, 174]) {
    g.fillStyle = 'rgba(90,50,40,0.25)';
    g.beginPath(); g.ellipse(ex, 114, 21, 13, 0, 0, Math.PI * 2); g.fill();
    g.fillStyle = '#f8f8f8';
    g.beginPath(); g.ellipse(ex, 114, 17, 9, 0, 0, Math.PI * 2); g.fill();
    g.fillStyle = '#3c4f65';
    g.beginPath(); g.arc(ex, 114, 7.5, 0, Math.PI * 2); g.fill();
    g.fillStyle = '#111';
    g.beginPath(); g.arc(ex, 114, 4, 0, Math.PI * 2); g.fill();
    g.fillStyle = '#fff';
    g.beginPath(); g.arc(ex - 2, 111, 2, 0, Math.PI * 2); g.fill();
  }

  // Тень под носом и скулами
  g.fillStyle = 'rgba(130,75,55,0.24)';
  g.fillRect(118, 120, 20, 34);
  g.fillStyle = 'rgba(100,55,40,0.25)';
  g.fillRect(114, 152, 28, 5);

  // Губы
  g.fillStyle = '#a8645c';
  g.beginPath(); g.ellipse(128, 182, 24, 6, 0, 0, Math.PI * 2); g.fill();
  g.fillStyle = 'rgba(70,30,25,0.45)';
  g.fillRect(104, 181, 48, 2);

  if (beard) {
    g.fillStyle = 'rgba(55,40,30,0.22)';
    g.fillRect(46, 175, 164, 75);
  }

  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  texCache.set(key, t);
  return t;
}

function makeClothTexture(baseHex, role) {
  const key = `cloth_${baseHex}_${role}`;
  if (texCache.has(key)) return texCache.get(key);

  const c = document.createElement('canvas');
  c.width = 256; c.height = 256;
  const g = c.getContext('2d');
  const col = new THREE.Color(baseHex);
  g.fillStyle = `#${col.getHexString()}`;
  g.fillRect(0, 0, 256, 256);

  // Текстура ткани + складки
  for (let i = 0; i < 900; i++) {
    g.fillStyle = i % 2 === 0 ? 'rgba(255,255,255,0.035)' : 'rgba(0,0,0,0.045)';
    g.fillRect((i * 73) % 256, (i * 41) % 256, 3, 2);
  }
  // Мягкие складки одежды
  g.strokeStyle = 'rgba(0,0,0,0.12)';
  g.lineWidth = 3;
  for (let y = 40; y < 230; y += 45) {
    g.beginPath();
    g.moveTo(20, y);
    g.quadraticCurveTo(128, y + 14, 236, y - 4);
    g.stroke();
  }

  if (role === 'danil') {
    // Карман-кенгуру и швы худи
    g.fillStyle = 'rgba(0,0,0,0.14)';
    g.fillRect(68, 155, 120, 62);
    g.strokeStyle = 'rgba(255,255,255,0.16)';
    g.lineWidth = 2;
    g.strokeRect(70, 157, 116, 58);
  } else if (role === 'police') {
    // Погоны, карманы, планка с пуговицами
    g.fillStyle = 'rgba(255,255,255,0.1)';
    g.fillRect(124, 0, 8, 256);
    g.fillStyle = '#ffd54f';
    g.fillRect(126, 35, 4, 4);
    g.fillRect(126, 85, 4, 4);
    g.fillRect(126, 135, 4, 4);
    g.strokeStyle = 'rgba(0,0,0,0.35)';
    g.strokeRect(52, 72, 46, 52);
    g.strokeRect(158, 72, 46, 52);
  } else if (role === 'medic') {
    // Медицинский халат + красный крест
    g.strokeStyle = 'rgba(0,0,0,0.18)';
    g.lineWidth = 3;
    g.beginPath(); g.moveTo(128, 10); g.lineTo(128, 256); g.stroke();
    g.fillStyle = '#d32f2f';
    g.fillRect(164, 70, 10, 34);
    g.fillRect(152, 82, 34, 10);
  } else if (role === 'fire') {
    // Светоотражающие полосы МЧС
    g.fillStyle = '#fdd835';
    g.fillRect(0, 135, 256, 16);
    g.fillRect(0, 195, 256, 16);
    g.fillStyle = '#eceff1';
    g.fillRect(0, 139, 256, 8);
    g.fillRect(0, 199, 256, 8);
  } else if (role === 'military') {
    // Армейский камуфляж (пятна + ремень)
    const camCols = ['#2b381e', '#4c5b32', '#6b6543', '#232b19'];
    for (let i = 0; i < 45; i++) {
      g.fillStyle = camCols[i % camCols.length];
      g.beginPath();
      g.ellipse((i * 53) % 256, (i * 89) % 256, 22, 14, i, 0, Math.PI * 2);
      g.fill();
    }
  }

  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  texCache.set(key, t);
  return t;
}

// Анатомическая форма торса через LatheGeometry (грудь шире, талия уже, бёдра)
let cachedTorsoGeo = null;
function getTorsoGeo() {
  if (cachedTorsoGeo) return cachedTorsoGeo;
  const pts = [
    new THREE.Vector2(0.01, -0.34),
    new THREE.Vector2(0.165, -0.32), // бёдра
    new THREE.Vector2(0.155, -0.14), // талия
    new THREE.Vector2(0.195, 0.08),  // грудь
    new THREE.Vector2(0.205, 0.22),  // плечи
    new THREE.Vector2(0.11, 0.30),   // воротник
    new THREE.Vector2(0.01, 0.31),
  ];
  const g = new THREE.LatheGeometry(pts, 14);
  g.scale(1.18, 1.0, 0.72); // сплющиваем спереди-назад
  g.computeVertexNormals();
  cachedTorsoGeo = g;
  return g;
}

// Контактная мягкая тень под ногами (без тяжёлых shadowMap!)
let cachedShadowTex = null;
function makeGroundShadow() {
  if (!cachedShadowTex) {
    const c = document.createElement('canvas');
    c.width = 64; c.height = 64;
    const g = c.getContext('2d');
    const gr = g.createRadialGradient(32, 32, 4, 32, 32, 30);
    gr.addColorStop(0, 'rgba(0,0,0,0.42)');
    gr.addColorStop(1, 'rgba(0,0,0,0)');
    g.fillStyle = gr;
    g.fillRect(0, 0, 64, 64);
    cachedShadowTex = new THREE.CanvasTexture(c);
  }
  const m = new THREE.Mesh(
    new THREE.PlaneGeometry(0.95, 0.95),
    new THREE.MeshBasicMaterial({ map: cachedShadowTex, transparent: true, depthWrite: false })
  );
  m.rotation.x = -Math.PI / 2;
  m.position.y = 0.03;
  return m;
}

function makePantsTexture(baseHex) {
  const key = `pants_${baseHex}`;
  if (texCache.has(key)) return texCache.get(key);
  const c = document.createElement('canvas');
  c.width = 128; c.height = 128;
  const g = c.getContext('2d');
  const col = new THREE.Color(baseHex);
  g.fillStyle = `#${col.getHexString()}`;
  g.fillRect(0, 0, 128, 128);
  for (let i = 0; i < 600; i++) {
    g.fillStyle = i % 2 === 0 ? 'rgba(255,255,255,0.04)' : 'rgba(0,0,0,0.06)';
    g.fillRect((i * 37) % 128, (i * 59) % 128, 2, 3);
  }
  // Швы и полосы спортивных штанов / джинс
  g.fillStyle = 'rgba(0,0,0,0.18)';
  g.fillRect(62, 0, 4, 128);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  texCache.set(key, t);
  return t;
}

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
  g.add(makeGroundShadow());

  const topMat = new THREE.MeshStandardMaterial({ map: makeClothTexture(topColor, role), roughness: 0.78 });
  const topPlainMat = new THREE.MeshStandardMaterial({ color: topColor, roughness: 0.78 });
  const topDarkMat = new THREE.MeshStandardMaterial({ color: new THREE.Color(topColor).multiplyScalar(0.8).getHex(), roughness: 0.82 });
  const pantsMat = new THREE.MeshStandardMaterial({ map: makePantsTexture(pantsColor), roughness: 0.85 });
  const skinMat = new THREE.MeshStandardMaterial({ color: skinColor, roughness: 0.65 });
  const hairMat = new THREE.MeshStandardMaterial({ color: hairColor, roughness: 0.9 });
  const shoeMat = new THREE.MeshStandardMaterial({ color: 0x22252a, roughness: 0.65 });
  const soleMat = new THREE.MeshStandardMaterial({ color: 0xe6e6e6, roughness: 0.8 });

  // Торс (анатомический)
  const torso = new THREE.Group();
  const chest = new THREE.Mesh(getTorsoGeo(), topMat);
  chest.position.set(0, 1.18, 0);
  torso.add(chest);

  // Плечевой пояс
  const shoulderBar = new THREE.Mesh(new THREE.CapsuleGeometry(0.085, 0.34, 6, 10), topPlainMat);
  shoulderBar.rotation.z = Math.PI / 2;
  shoulderBar.position.set(0, 1.41, 0);
  torso.add(shoulderBar);

  if (role === 'danil') {
    // Сложенный капюшон + шнурки
    const hood = new THREE.Mesh(new THREE.TorusGeometry(0.12, 0.055, 8, 14, Math.PI * 1.25), topDarkMat);
    hood.rotation.set(Math.PI / 2 + 0.35, 0, Math.PI * 0.88);
    hood.position.set(0, 1.48, -0.05);
    torso.add(hood);
    const laceMat = new THREE.MeshLambertMaterial({ color: 0xd8ddd5 });
    for (const sx of [-0.055, 0.055]) {
      const l = new THREE.Mesh(new THREE.CylinderGeometry(0.008, 0.008, 0.16, 6), laceMat);
      l.position.set(sx, 1.36, 0.17);
      torso.add(l);
    }
  } else if (role === 'police') {
    // Ремень с бляхой
    const belt = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.18, 0.05, 14), new THREE.MeshLambertMaterial({ color: 0x151515 }));
    belt.scale.set(1.15, 1, 0.75);
    belt.position.set(0, 0.92, 0);
    torso.add(belt);
  }

  if (hasBackpack) {
    const bagMat = new THREE.MeshStandardMaterial({ color: 0x455a70, roughness: 0.8 });
    const bag = new THREE.Mesh(new THREE.CapsuleGeometry(0.125, 0.22, 6, 10), bagMat);
    bag.scale.set(1.15, 1, 0.60);
    bag.position.set(0, 1.20, -0.18);
    torso.add(bag);
  }
  g.add(torso);

  // Голова (анатомический овал + 3D-нос + уши + волосы)
  const headGroup = new THREE.Group();
  headGroup.position.set(0, 1.70, 0);
  const faceMat = new THREE.MeshStandardMaterial({ map: makeFaceTexture(hairColor, skinColor), roughness: 0.65 });
  const headGeo = new THREE.SphereGeometry(0.155, 18, 14);
  const headMesh = new THREE.Mesh(headGeo, faceMat);
  headMesh.scale.set(0.88, 1.08, 0.95);
  headMesh.rotation.y = -Math.PI / 2;
  headGroup.add(headMesh);

  // 3D нос и уши (убирают «кукольность» лица!)
  const nose = new THREE.Mesh(new THREE.ConeGeometry(0.024, 0.06, 6), skinMat);
  nose.rotation.x = Math.PI / 2.2;
  nose.position.set(0, -0.01, 0.15);
  headGroup.add(nose);
  for (const sx of [-0.135, 0.135]) {
    const ear = new THREE.Mesh(new THREE.SphereGeometry(0.028, 8, 8), skinMat);
    ear.scale.set(0.45, 1.1, 0.7);
    ear.position.set(sx, -0.01, -0.01);
    headGroup.add(ear);
  }
  // Шея
  const neck = new THREE.Mesh(new THREE.CylinderGeometry(0.065, 0.08, 0.14, 10), skinMat);
  neck.position.set(0, -0.15, 0);
  headGroup.add(neck);

  if (role === 'police') {
    const capMat = new THREE.MeshStandardMaterial({ color: 0x162447, roughness: 0.7 });
    const crown = new THREE.Mesh(new THREE.CylinderGeometry(0.18, 0.145, 0.09, 14), capMat);
    crown.position.set(0, 0.13, 0.01);
    const visor = new THREE.Mesh(new THREE.CylinderGeometry(0.16, 0.16, 0.018, 12, 1, false, -Math.PI / 3, (Math.PI * 2) / 3), new THREE.MeshLambertMaterial({ color: 0x111111 }));
    visor.position.set(0, 0.075, 0.05);
    const cockade = new THREE.Mesh(new THREE.SphereGeometry(0.022, 8, 8), new THREE.MeshLambertMaterial({ color: 0xffd54f }));
    cockade.position.set(0, 0.12, 0.16);
    headGroup.add(crown, visor, cockade);
  } else if (role === 'fire') {
    const helm = new THREE.Mesh(new THREE.SphereGeometry(0.175, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.58), new THREE.MeshStandardMaterial({ color: 0xfbc02d, roughness: 0.35 }));
    helm.position.set(0, 0.04, 0);
    headGroup.add(helm);
  } else if (role === 'medic') {
    const capMed = new THREE.Mesh(new THREE.CylinderGeometry(0.145, 0.15, 0.08, 12), new THREE.MeshLambertMaterial({ color: 0xfafafa }));
    capMed.position.set(0, 0.125, 0);
    headGroup.add(capMed);
  } else if (role === 'military') {
    const beret = new THREE.Mesh(new THREE.SphereGeometry(0.17, 12, 8, 0, Math.PI * 2, 0, Math.PI * 0.45), new THREE.MeshLambertMaterial({ color: 0x2f3d21 }));
    beret.position.set(0.02, 0.08, 0);
    beret.rotation.z = -0.18;
    headGroup.add(beret);
  } else {
    const hairCap = new THREE.Mesh(new THREE.SphereGeometry(0.158, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.46), hairMat);
    hairCap.scale.set(0.89, 1.05, 0.96);
    hairCap.position.set(0, 0.02, -0.01);
    headGroup.add(hairCap);
  }
  g.add(headGroup);

  // Ноги: бедро (конус) + голень (конус) + кроссовки с подошвой
  function makeLeg(side) {
    const leg = new THREE.Group();
    leg.position.set(side * 0.115, 0.86, 0);
    const thigh = new THREE.Mesh(new THREE.CylinderGeometry(0.092, 0.074, 0.38, 10), pantsMat);
    thigh.position.set(0, -0.19, 0);
    const shin = new THREE.Mesh(new THREE.CylinderGeometry(0.072, 0.056, 0.38, 10), pantsMat);
    shin.position.set(0, -0.55, 0);
    const shoe = new THREE.Mesh(new THREE.CapsuleGeometry(0.055, 0.13, 5, 8), shoeMat);
    shoe.rotation.x = Math.PI / 2;
    shoe.position.set(0, -0.78, 0.045);
    const sole = new THREE.Mesh(new THREE.BoxGeometry(0.11, 0.025, 0.23), soleMat);
    sole.position.set(0, -0.83, 0.045);
    leg.add(thigh, shin, shoe, sole);
    return leg;
  }
  const legL = makeLeg(1);
  const legR = makeLeg(-1);
  g.add(legL, legR);

  // Руки: сфера-плечо (без щели!) + бицепс + предплечье + кисть + часы
  function makeArm(side) {
    const arm = new THREE.Group();
    arm.position.set(side * 0.235, 1.40, 0);
    const joint = new THREE.Mesh(new THREE.SphereGeometry(0.072, 10, 8), topPlainMat);
    const upper = new THREE.Mesh(new THREE.CylinderGeometry(0.068, 0.056, 0.27, 10), topPlainMat);
    upper.position.set(0, -0.14, 0);
    const lower = new THREE.Mesh(new THREE.CylinderGeometry(0.055, 0.044, 0.26, 10), topPlainMat);
    lower.position.set(0, -0.39, 0.02);
    lower.rotation.x = -0.12;
    const hand = new THREE.Mesh(new THREE.SphereGeometry(0.048, 10, 8), skinMat);
    hand.scale.set(0.85, 1.15, 0.75);
    hand.position.set(0, -0.54, 0.04);
    arm.add(joint, upper, lower, hand);
    if (hasWatch && side === 1) {
      const w = new THREE.Mesh(new THREE.CylinderGeometry(0.056, 0.056, 0.04, 12), new THREE.MeshStandardMaterial({ color: 0x151515, roughness: 0.3, metalness: 0.5 }));
      w.position.set(0, -0.48, 0.03);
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
    pantsColor: 0x555c50,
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
    this.money = 120;
    this.hasBat = false;
    this.attackTimer = 0;
    this.sync(0);
  }

  equipBat() {
    if (this.hasBat) return;
    this.hasBat = true;
    const bat = new THREE.Mesh(
      new THREE.CylinderGeometry(0.036, 0.018, 0.78, 8),
      new THREE.MeshStandardMaterial({ color: 0xb8864b, roughness: 0.6 })
    );
    bat.rotation.x = Math.PI / 2;
    bat.position.set(0, -0.54, 0.36);
    this.mesh.userData.armR.add(bat);
  }

  punch() {
    if (this.attackTimer > 0) return false;
    this.attackTimer = 0.36;
    return true;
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

    if (input.jump && this.grounded) {
      this.vy = 6.2;
      this.grounded = false;
    }

    this.x += this.vx * dt;
    this.z += this.vz * dt;

    const floorY = index.groundHeight(this.x, this.z);
    this.inWater = floorY < 0.2 && index.isInWater(this.x, this.z);

    if (this.inWater) {
      // В воде: плаваем по грудь и медленнее двигаемся
      this.vx *= 0.85;
      this.vz *= 0.85;
      this.y += (-0.95 - this.y) * Math.min(1, dt * 8);
      this.vy = 0;
      this.grounded = true;
    } else if (!this.grounded || this.y > floorY + 0.05) {
      this.vy -= 18 * dt;
      this.y += this.vy * dt;
      if (this.y <= floorY) {
        if (this.vy < -10) {
          this.hp = Math.max(0, this.hp - Math.round((-this.vy - 9) * 5));
        }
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
    if (this.attackTimer > 0) this.attackTimer = Math.max(0, this.attackTimer - dt);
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
    armL.rotation.x = -a;
    if (this.attackTimer > 0) {
      armR.rotation.x = -1.6 * Math.sin((this.attackTimer / 0.36) * Math.PI);
    } else {
      armR.rotation.x = a;
    }
  }

  setVisible(v) { this.mesh.visible = v; }
}
