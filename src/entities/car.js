// Реалистичные .glb машины (GLTFLoader) + водитель внутри + физика двигателя/КПП
import * as THREE from 'three';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';

const CAR_TYPES = ['civil', 'suv', 'van', 'police', 'ambulance', 'fire', 'military', 'bike', 'scooter'];
const GLB_CACHE = {};

export async function preloadCarModels() {
  const loader = new GLTFLoader();
  const base = import.meta.env.BASE_URL + 'models/cars/';
  await Promise.all(CAR_TYPES.map((type) => new Promise((resolve) => {
    loader.load(`${base}${type}.glb`, (gltf) => {
      GLB_CACHE[type] = gltf.scene;
      resolve();
    }, undefined, () => resolve());
  })));
}

const CAR_COLORS = [0xf0f2f5, 0xb71c1c, 0x1565c0, 0x2e7d32, 0xf9a825, 0x263238, 0x5d4037, 0x607d8b, 0x311b92, 0xc62828, 0x1c1e22];

function makeBodyGeo(pts, depth = 1.62) {
  const s = new THREE.Shape();
  s.moveTo(pts[0][0], pts[0][1]);
  for (let i = 1; i < pts.length; i++) s.lineTo(pts[i][0], pts[i][1]);
  s.closePath();
  const geo = new THREE.ExtrudeGeometry(s, {
    depth,
    bevelEnabled: true,
    bevelThickness: 0.09,
    bevelSize: 0.06,
    bevelSegments: 3,
    curveSegments: 8,
  });
  geo.rotateY(-Math.PI / 2);
  geo.translate(depth / 2, 0, 0);
  geo.computeVertexNormals();
  return geo;
}

const GEO_CACHE = {};
function getBodyGeo(type) {
  if (GEO_CACHE[type]) return GEO_CACHE[type];
  if (type === 'suv') {
    GEO_CACHE[type] = makeBodyGeo([
      [-2.12, 0.36], [2.12, 0.36], [2.20, 0.72], [2.05, 0.94],
      [1.00, 1.00], [0.55, 1.62], [-1.78, 1.62], [-2.12, 1.00], [-2.16, 0.54],
    ], 1.72);
  } else if (type === 'ambulance' || type === 'van') {
    GEO_CACHE[type] = makeBodyGeo([
      [-2.30, 0.34], [2.30, 0.34], [2.42, 0.85], [2.02, 1.88],
      [1.70, 1.98], [-2.25, 1.98], [-2.35, 0.50],
    ], 1.74);
  } else if (type === 'fire') {
    GEO_CACHE[type] = makeBodyGeo([
      [-2.72, 0.36], [2.72, 0.36], [2.82, 1.10], [2.62, 2.22],
      [-2.68, 2.22], [-2.76, 0.52],
    ], 1.86);
  } else {
    // Седан (civil / police)
    GEO_CACHE[type] = makeBodyGeo([
      [-2.04, 0.31], [2.04, 0.31], [2.14, 0.58], [1.92, 0.82],
      [0.95, 0.90], [0.40, 1.40], [-0.72, 1.42], [-1.40, 0.92],
      [-2.00, 0.85], [-2.10, 0.50],
    ], 1.60);
  }
  return GEO_CACHE[type];
}

let cachedShadowTex = null;
function makeCarShadow(w = 2.5, l = 4.9) {
  if (!cachedShadowTex) {
    const c = document.createElement('canvas');
    c.width = 64; c.height = 64;
    const g = c.getContext('2d');
    const gr = g.createRadialGradient(32, 32, 6, 32, 32, 30);
    gr.addColorStop(0, 'rgba(0,0,0,0.52)');
    gr.addColorStop(1, 'rgba(0,0,0,0)');
    g.fillStyle = gr;
    g.fillRect(0, 0, 64, 64);
    cachedShadowTex = new THREE.CanvasTexture(c);
  }
  const m = new THREE.Mesh(
    new THREE.PlaneGeometry(w, l),
    new THREE.MeshBasicMaterial({ map: cachedShadowTex, transparent: true, depthWrite: false })
  );
  m.rotation.x = -Math.PI / 2;
  m.position.y = 0.04;
  return m;
}

function box(w, h, d, mat, x, y, z, rx = 0) {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat);
  m.position.set(x, y, z);
  m.rotation.x = rx;
  return m;
}

// Мини-фигурка водителя внутри салона
function makeDriverInSeat(role = 'civil') {
  const d = new THREE.Group();
  const cloth = new THREE.MeshLambertMaterial({
    color: role === 'police' ? 0x162447 : role === 'ambulance' ? 0xfafafa : role === 'fire' ? 0x2c3034 : 0x37474f,
  });
  const skin = new THREE.MeshLambertMaterial({ color: 0xe7b89c });
  const torso = new THREE.Mesh(new THREE.CapsuleGeometry(0.14, 0.22, 4, 8), cloth);
  torso.position.set(0.36, 0.96, 0.08); // левое переднее кресло (+x = лево при взгляде вперёд по +z)
  const head = new THREE.Mesh(new THREE.SphereGeometry(0.125, 10, 8), skin);
  head.position.set(0.36, 1.24, 0.10);
  d.add(torso, head);
  return d;
}

/**
 * type: 'civil' | 'suv' | 'van' | 'police' | 'ambulance' | 'fire'
 */
export function makeCarModel(color, type = 'civil', hasDriver = true) {
  const isTwo = type === 'bike' || type === 'scooter';
  const root = new THREE.Group();
  root.add(makeCarShadow(isTwo ? 0.8 : (type === 'fire' ? 2.8 : 2.5), isTwo ? 1.8 : (type === 'fire' ? 6.0 : 4.9)));
  const chassis = new THREE.Group();
  root.add(chassis);

  const driver = makeDriverInSeat(type);
  driver.visible = !isTwo && hasDriver;
  chassis.add(driver);
  root.userData.driver = driver;
  root.userData.chassis = chassis;

  const rWheel = type === 'scooter' ? 0.13 : type === 'bike' ? 0.34 : type === 'military' ? 0.44 : (type === 'suv' || type === 'fire') ? 0.39 : 0.35;
  root.userData.wheelR = rWheel;

  // Если .glb модель загружена — используем её!
  if (GLB_CACHE[type]) {
    const glb = GLB_CACHE[type].clone(true);
    const wheelGroups = { WheelFL: null, WheelFR: null, WheelRL: null, WheelRR: null };
    const wheelKeys = Object.keys(wheelGroups);
    const tails = [];
    const sirens = [];
    let bodyMat = null;

    const children = [...glb.children];
    for (const child of children) {
      if (child.material) child.material = child.material.clone();
      const nm = child.name;
      if (nm === 'Body') {
        const colHex = (type === 'civil' || type === 'suv') ? color : child.material.color.getHex();
        bodyMat = new THREE.MeshPhysicalMaterial({
          color: colHex,
          metalness: 0.55,
          roughness: 0.22,
          clearcoat: 1.0,
          clearcoatRoughness: 0.07,
          envMapIntensity: 1.35,
        });
        child.material = bodyMat;
        chassis.add(child);
      } else if (nm === 'TailL' || nm === 'TailR') {
        tails.push(child);
        chassis.add(child);
      } else if (nm === 'Siren0' || nm === 'Siren1') {
        sirens.push(child);
        chassis.add(child);
      } else {
        const wKey = wheelKeys.find((k) => nm === k || nm === `${k}_Rim`);
        if (wKey) {
          if (!wheelGroups[wKey]) {
            const pivot = new THREE.Group();
            pivot.position.copy(child.position);
            root.add(pivot);
            wheelGroups[wKey] = pivot;
          }
          child.position.set(0, 0, 0);
          wheelGroups[wKey].add(child);
        } else {
          chassis.add(child);
        }
      }
    }

    root.userData.bodyMat = bodyMat;
    root.userData.tails = tails.length ? tails : null;
    root.userData.sirens = sirens.length ? sirens : null;
    root.userData.wheels = wheelKeys.map((k) => wheelGroups[k]).filter(Boolean);
    return root;
  }

  const bodyColor = type === 'police' ? 0xf4f7fa
    : type === 'ambulance' ? 0xfafafa
    : type === 'fire' ? 0xc62828
    : type === 'van' ? 0xfbc02d // жёлтая белорусская маршрутка!
    : color;

  const bodyMat = new THREE.MeshStandardMaterial({ color: bodyColor, roughness: 0.24, metalness: 0.45 });
  const darkMat = new THREE.MeshStandardMaterial({ color: 0x17191c, roughness: 0.75 });
  const glassMat = new THREE.MeshStandardMaterial({
    color: 0x162636, roughness: 0.08, metalness: 0.65, transparent: true, opacity: 0.74,
  });
  const chromeMat = new THREE.MeshStandardMaterial({ color: 0xdce0e5, roughness: 0.18, metalness: 0.85 });
  const lightMat = new THREE.MeshBasicMaterial({ color: 0xfff8d0 });
  const rearMat = new THREE.MeshBasicMaterial({ color: 0xaa1010 });
  const plateMat = new THREE.MeshBasicMaterial({ color: 0xffffff });

  const body = new THREE.Mesh(getBodyGeo(type), bodyMat);
  chassis.add(body);

  const isTall = type === 'ambulance' || type === 'van' || type === 'fire';
  const isFire = type === 'fire';

  if (isTall) {
    const zF = isFire ? 2.74 : 2.34;
    const zR = isFire ? -2.74 : -2.32;
    // Вынесено чуть наружу (+0.04), чтобы не было z-fighting с кузовом
    chassis.add(box(1.58, 0.56, 0.08, glassMat, 0, isFire ? 1.56 : 1.44, zF - 0.16, -0.35));
    chassis.add(box(1.94, 0.46, 0.96, glassMat, 0, isFire ? 1.58 : 1.45, zF - 0.88));
    chassis.add(box(0.32, 0.16, 0.08, lightMat, -0.64, 0.68, zF + 0.10));
    chassis.add(box(0.32, 0.16, 0.08, lightMat, 0.64, 0.68, zF + 0.10));
    const tailL = box(0.34, 0.16, 0.08, rearMat.clone(), -0.64, 0.70, zR - 0.08);
    const tailR = box(0.34, 0.16, 0.08, rearMat.clone(), 0.64, 0.70, zR - 0.08);
    chassis.add(tailL, tailR);
    root.userData.tails = [tailL, tailR];

    if (type === 'ambulance') {
      const redMat = new THREE.MeshBasicMaterial({ color: 0xd32f2f });
      chassis.add(box(1.96, 0.18, 4.4, redMat, 0, 0.92, -0.1));
      for (const sx of [-0.99, 0.99]) {
        chassis.add(box(0.03, 0.48, 0.14, redMat, sx, 1.38, -0.5));
        chassis.add(box(0.03, 0.14, 0.48, redMat, sx, 1.38, -0.5));
      }
      const blueLamp = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.16, 0.16, 12), new THREE.MeshBasicMaterial({ color: 0x1e88e5 }));
      blueLamp.position.set(0, 2.10, zF - 0.7);
      chassis.add(blueLamp);
      root.userData.sirens = [blueLamp];
    } else if (type === 'fire') {
      const whiteMat = new THREE.MeshBasicMaterial({ color: 0xffffff });
      chassis.add(box(2.04, 0.20, 5.2, whiteMat, 0, 0.98, 0));
      chassis.add(box(0.75, 0.12, 3.8, chromeMat, 0, 2.36, -0.45));
      const blueLamp = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.17, 0.18, 12), new THREE.MeshBasicMaterial({ color: 0x1e88e5 }));
      blueLamp.position.set(0, 2.36, zF - 0.6);
      chassis.add(blueLamp);
      root.userData.sirens = [blueLamp];
    } else if (type === 'van') {
      chassis.add(box(0.65, 0.18, 0.05, darkMat, 0, 1.80, zF - 0.30));
    }
  } else {
    const isSuv = type === 'suv';
    const roofY = isSuv ? 1.32 : 1.18;
    // Стёкла вынесены чуть шире профиля, чтобы не мерцали (без z-fighting)
    chassis.add(box(isSuv ? 1.84 : 1.72, isSuv ? 0.44 : 0.38, isSuv ? 2.10 : 1.50, glassMat, 0, roofY, isSuv ? -0.45 : -0.22));
    chassis.add(box(1.48, 0.48, 0.08, glassMat, 0, roofY - 0.01, 0.72, -0.62));
    chassis.add(box(1.44, 0.46, 0.08, glassMat, 0, roofY - 0.01, isSuv ? -1.88 : -1.12, 0.65));

    // Дверные ручки и молдинги по бокам (чтобы читался профиль дверей!)
    const sideX = isSuv ? 0.93 : 0.87;
    for (const sx of [-sideX, sideX]) {
      chassis.add(box(0.04, 0.05, 2.3, darkMat, sx, 0.56, 0));
      chassis.add(box(0.04, 0.04, 0.14, darkMat, sx, 0.80, 0.25));
      chassis.add(box(0.04, 0.04, 0.14, darkMat, sx, 0.80, -0.55));
      chassis.add(box(0.18, 0.10, 0.12, darkMat, sx * 1.05, 0.96, 0.58));
    }
    chassis.add(box(0.88, 0.22, 0.08, darkMat, 0, 0.58, 2.15));
    chassis.add(box(0.52, 0.12, 0.04, plateMat, 0, 0.38, 2.20));
    chassis.add(box(0.52, 0.12, 0.04, plateMat, 0, 0.38, -2.16));
    chassis.add(box(0.32, 0.14, 0.08, lightMat, -0.60, 0.65, 2.14));
    chassis.add(box(0.32, 0.14, 0.08, lightMat, 0.60, 0.65, 2.14));
    const tailL = box(0.34, 0.14, 0.08, rearMat.clone(), -0.60, 0.67, -2.11);
    const tailR = box(0.34, 0.14, 0.08, rearMat.clone(), 0.60, 0.67, -2.11);
    chassis.add(tailL, tailR);
    root.userData.tails = [tailL, tailR];

    if (type === 'police') {
      const blueMat = new THREE.MeshBasicMaterial({ color: 0x1565c0 });
      chassis.add(box(1.76, 0.20, 3.7, blueMat, 0, 0.68, 0));
      chassis.add(box(1.40, 0.04, 0.90, blueMat, 0, 1.52, 1.25));
      const bar = box(1.10, 0.08, 0.26, darkMat, 0, 1.54, -0.20);
      const sBlue = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.13, 0.24), new THREE.MeshBasicMaterial({ color: 0x2979ff }));
      sBlue.position.set(-0.28, 1.60, -0.20);
      const sRed = new THREE.Mesh(new THREE.BoxGeometry(0.44, 0.13, 0.24), new THREE.MeshBasicMaterial({ color: 0xff1744 }));
      sRed.position.set(0.28, 1.60, -0.20);
      chassis.add(bar, sBlue, sRed);
      root.userData.sirens = [sBlue, sRed];
    }
  }

  // Колёса с литыми дисками
  const wheelGeo = new THREE.CylinderGeometry(rWheel, rWheel, 0.27, 20);
  wheelGeo.rotateZ(Math.PI / 2);
  const rimGeo = new THREE.CylinderGeometry(rWheel * 0.62, rWheel * 0.62, 0.285, 12);
  rimGeo.rotateZ(Math.PI / 2);
  const zWheel = isFire ? 1.65 : isTall ? 1.48 : 1.32;
  const xWheel = isTall ? 0.93 : 0.87;
  const wheels = [];
  for (const [x, z] of [[-xWheel, zWheel], [xWheel, zWheel], [-xWheel, -zWheel], [xWheel, -zWheel]]) {
    const pivot = new THREE.Group();
    pivot.position.set(x, rWheel, z);
    pivot.add(new THREE.Mesh(wheelGeo, darkMat));
    pivot.add(new THREE.Mesh(rimGeo, chromeMat));
    root.add(pivot);
    wheels.push(pivot);
  }
  root.userData.wheels = wheels;
  root.userData.chassis = chassis;
  root.userData.driver = driver;
  root.userData.wheelR = rWheel;
  root.userData.bodyMat = bodyMat;
  return root;
}

// Передаточные пороги (макс скорость в м/с на 1..5 передачах)
const GEAR_MAX = [12.5, 23.0, 34.5, 44.5, 52.5];

export class Car {
  constructor(scene, x, z, heading, color, type = 'civil', hasDriver = false) {
    this.type = type;
    this.isTwoWheeler = type === 'bike' || type === 'scooter';
    this.color = color ?? CAR_COLORS[Math.floor(Math.random() * CAR_COLORS.length)];
    this.mesh = makeCarModel(this.color, type, hasDriver);
    scene.add(this.mesh);
    this.x = x; this.y = 0; this.z = z;
    this.vx = 0; this.vy = 0; this.vz = 0;
    this.heading = heading;
    this.steer = 0;
    this.radius = this.isTwoWheeler ? 0.72 : (type === 'fire' || type === 'military') ? 2.45 : 1.98;
    this.mass = this.isTwoWheeler ? 0.18 : type === 'military' ? 4.4 : type === 'fire' ? 3.8 : (type === 'ambulance' || type === 'van') ? 2.1 : type === 'suv' ? 1.7 : 1.25;
    this.wheelSpin = 0;
    this.pitch = 0;
    this.roll = 0;
    this.sirenOn = type === 'police' || type === 'ambulance' || type === 'fire';
    this.gear = 1;
    this.rpm = 900;
    this.fuel = 100;
    this.damage = 0;
    this.fireTimer = 0;
    this.exploded = false;
    this.inWater = false;
    this.crash = 0;
    this.engineLevel = 0;
    this.hasNitro = false;
    this.hasSpoiler = false;
    this.setDriverVisible(hasDriver);
    this.sync(0, false);
  }

  repair() {
    this.damage = 0;
    this.fireTimer = 0;
    this.exploded = false;
    if (this.mesh.userData.bodyMat) this.mesh.userData.bodyMat.color.setHex(this.color);
  }

  setPaint(hex) {
    this.color = hex;
    if (this.mesh.userData.bodyMat) this.mesh.userData.bodyMat.color.setHex(hex);
  }

  addSpoiler() {
    if (this.hasSpoiler || !this.mesh.userData.chassis) return;
    this.hasSpoiler = true;
    const spMat = new THREE.MeshStandardMaterial({ color: 0x151518, roughness: 0.3, metalness: 0.6 });
    const ch = this.mesh.userData.chassis;
    ch.add(box(1.48, 0.06, 0.24, spMat, 0, 1.06, -1.92));
    ch.add(box(0.06, 0.18, 0.16, spMat, -0.52, 0.96, -1.92));
    ch.add(box(0.06, 0.18, 0.16, spMat, 0.52, 0.96, -1.92));
  }

  applyDamage(amount, effects) {
    if (this.exploded) return;
    this.damage = Math.min(100, this.damage + amount);
    if (effects && amount > 4) {
      const fx = Math.sin(this.heading), fz = Math.cos(this.heading);
      for (let i = 0; i < 6; i++) effects.emitSpark(this.x + fx * 1.8, this.y + 0.6, this.z + fz * 1.8);
    }
    if (this.damage > 30 && this.mesh.userData.bodyMat) {
      const f = Math.max(0.25, 1 - (this.damage - 30) / 90);
      this.mesh.userData.bodyMat.color.setHex(this.color).multiplyScalar(f);
    }
  }

  setDriverVisible(v) {
    if (this.mesh.userData.driver) this.mesh.userData.driver.visible = !this.isTwoWheeler && v;
  }

  get speed() {
    return this.vx * Math.sin(this.heading) + this.vz * Math.cos(this.heading);
  }

  update(dt, input, index, effects = null, onExplode = null) {
    if (this.exploded) {
      this.vx *= 0.9; this.vz *= 0.9;
      if (effects && Math.random() < 0.2) effects.emitSmoke(this.x, this.y + 0.9, this.z, true);
      this.sync(dt, false);
      return;
    }

    // Дым и возгорание двигателя при сильном уроне
    if (effects && this.damage >= 65) {
      const fx = Math.sin(this.heading), fz = Math.cos(this.heading);
      const hoodX = this.x + fx * 1.45, hoodZ = this.z + fz * 1.45;
      if (Math.random() < (this.damage >= 90 ? 0.85 : 0.35)) {
        effects.emitSmoke(hoodX, this.y + 1.0, hoodZ, this.damage >= 85);
      }
      if (this.damage >= 90) {
        this.fireTimer += dt;
        if (Math.random() < 0.9) effects.emitFire(hoodX, this.y + 0.95, hoodZ, 1.15);
        if (this.fireTimer >= 5.5) {
          this.exploded = true;
          this.sirenOn = false;
          this.vy = 5.5;
          if (this.mesh.userData.bodyMat) this.mesh.userData.bodyMat.color.setHex(0x1a1a1a);
          effects.explode(this.x, this.y, this.z);
          if (onExplode) onExplode(this);
          return;
        }
      }
    }

    const fx = Math.sin(this.heading), fz = Math.cos(this.heading);
    const rx = fz, rz = -fx;
    let fwd = this.vx * fx + this.vz * fz;
    let side = this.vx * rx + this.vz * rz;

    const topMult = (this.type === 'scooter' ? 0.16 : this.type === 'bike' ? 0.19 : this.type === 'police' ? 1.06 : this.type === 'fire' ? 0.72 : this.type === 'van' ? 0.82 : 1.0)
      * (1 + this.engineLevel * 0.22);
    const dmgPenalty = this.damage > 60 ? Math.min(0.4, (this.damage - 60) * 0.01) : 0;
    const nitroBoost = (this.hasNitro && input && input.run && input.forward) ? 1.45 : 1.0;
    if (nitroBoost > 1 && effects) {
      const fx0 = Math.sin(this.heading), fz0 = Math.cos(this.heading);
      effects.emitFire(this.x - fx0 * 2.1, this.y + 0.35, this.z - fz0 * 2.1, 0.55);
    }
    const maxSpeed = 51 * topMult * nitroBoost * (1 - dmgPenalty);
    const MAX_REV = 12;

    const prevFwd = fwd;
    const prevSide = side;
    let braking = false;

    // Расчёт текущей передачи и RPM
    const absFwd = Math.abs(fwd);
    if (fwd < -0.5) {
      this.gear = 'R';
      this.rpm = 1100 + (absFwd / MAX_REV) * 4800;
    } else if (absFwd < 0.3 && (!input || !input.forward)) {
      this.gear = 'N';
      this.rpm += (850 - this.rpm) * Math.min(1, dt * 6);
    } else {
      let g = 1;
      for (let i = 0; i < GEAR_MAX.length; i++) {
        if (absFwd > GEAR_MAX[i] * topMult) g = Math.min(5, i + 2);
      }
      this.gear = g;
      const prevCeiling = g > 1 ? GEAR_MAX[g - 2] * topMult * 0.65 : 0;
      const curCeiling = GEAR_MAX[g - 1] * topMult;
      const ratio = Math.max(0, Math.min(1, (absFwd - prevCeiling) / (curCeiling - prevCeiling || 1)));
      this.rpm = 1600 + ratio * 5100;
    }

    // Расход топлива при езде (у велика бесконечное)
    if (!this.isTwoWheeler && input && input.forward && this.fuel > 0) {
      this.fuel = Math.max(0, this.fuel - dt * (0.12 + absFwd * 0.004));
    }

    if (input && (this.isTwoWheeler || this.fuel > 0) && !this.inWater) {
      if (input.forward) {
        if (fwd < -0.5) {
          fwd += 28 * dt;
          braking = true;
        } else {
          // Кривая тяги: на 1-й передаче резвее, к максималке тяга падает
          const torque = Math.max(2.2, 13.5 * (1 + this.engineLevel * 0.28) * nitroBoost * (1 - absFwd / (maxSpeed * 1.08)));
          fwd += torque * dt;
        }
      }
      if (input.back) {
        if (fwd > 0.5) {
          fwd -= 29 * dt; // реальные тормоза
          braking = true;
        } else {
          fwd -= 7.5 * dt;
        }
      }
      const targetSteer = input.steerVal !== undefined ? input.steerVal : ((input.left ? 1 : 0) - (input.right ? 1 : 0));
      this.steer += (targetSteer - this.steer) * Math.min(1, dt * 7.5);
    } else {
      this.steer *= 0.88;
    }

    // Аэродинамическое сопротивление (квадрат скорости) + трение качения
    const aeroDrag = 0.0042 * fwd * Math.abs(fwd);
    const rolling = (!input || (!input.forward && !input.back)) ? Math.sign(fwd) * Math.min(Math.abs(fwd), 3.6 * dt) : 0;
    fwd -= aeroDrag * dt + rolling;
    fwd = Math.max(-MAX_REV, Math.min(maxSpeed, fwd));

    // Боковое сцепление шин (на большой скорости или с ручником возможен занос)
    const handbrake = input && input.handbrake;
    if (handbrake) braking = true;
    const grip = handbrake ? 1.6 : Math.max(5.5, 10.5 - absFwd * 0.08);
    side -= side * Math.min(1, grip * dt);
    if (handbrake) fwd -= Math.sign(fwd) * Math.min(Math.abs(fwd), 11 * dt);

    const steerPower = Math.min(1, absFwd / 4.5) * (1 - Math.min(absFwd / 75, 0.52));
    this.heading += this.steer * steerPower * 2.05 * dt * Math.sign(fwd) * (handbrake ? 1.45 : 1);

    const nfx = Math.sin(this.heading), nfz = Math.cos(this.heading);
    this.vx = nfx * fwd + nfz * side;
    this.vz = nfz * fwd - nfx * side;

    this.x += this.vx * dt;
    this.z += this.vz * dt;

    // Гравитация, высота мостов и физика воды (машина тонет и глохнет)
    const floorY = index.groundHeight(this.x, this.z);
    this.inWater = floorY < 0.2 && index.isInWater(this.x, this.z);
    if (this.inWater) {
      this.vx *= 0.88;
      this.vz *= 0.88;
      this.y += (-0.55 - this.y) * Math.min(1, dt * 6);
      this.vy = 0;
      if (!this.isTwoWheeler && this.damage < 85) {
        this.applyDamage(dt * 30, effects);
      }
    } else if (this.y > floorY + 0.05 || this.vy > 0) {
      this.vy -= 18 * dt;
      this.y += this.vy * dt;
      if (this.y <= floorY) {
        if (this.vy < -4) this.pitch -= 0.07;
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
        if (this.crash > 6) this.applyDamage(Math.round(this.crash * 1.4), effects);
        this.vx -= res.nx * vn * 1.35;
        this.vz -= res.nz * vn * 1.35;
        this.vx *= 0.65; this.vz *= 0.65;
      }
    }

    // Физика подвески
    const accelFwd = (fwd - prevFwd) / (dt || 0.016);
    const accelSide = (side - prevSide) / (dt || 0.016);
    const targetPitch = Math.max(-0.07, Math.min(0.07, -accelFwd * 0.0028));
    const targetRoll = this.isTwoWheeler
      ? Math.max(-0.35, Math.min(0.35, -this.steer * Math.min(1, absFwd / 6) * 0.32))
      : Math.max(-0.09, Math.min(0.09, accelSide * 0.0042 + this.steer * Math.min(1, absFwd / 18) * 0.032));
    this.pitch += (targetPitch - this.pitch) * Math.min(1, dt * 8);
    this.roll += (targetRoll - this.roll) * Math.min(1, dt * 8);

    this.wheelSpin += fwd * dt / (this.mesh.userData.wheelR || 0.35);
    this.sync(dt, braking);
  }

  sync(dt = 0.016, braking = false) {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    const chassis = this.mesh.userData.chassis;
    if (chassis) {
      chassis.rotation.x = this.pitch;
      chassis.rotation.z = this.roll;
    }
    const w = this.mesh.userData.wheels;
    for (let i = 0; i < w.length; i++) {
      w[i].rotation.x = this.wheelSpin;
      if (i < (this.isTwoWheeler ? 1 : 2)) w[i].rotation.y = this.steer * 0.5;
      w[i].rotation.order = 'YXZ';
    }

    const tails = this.mesh.userData.tails;
    if (tails) {
      const hex = braking ? 0xff1744 : 0x880e0e;
      tails[0].material.color.setHex(hex);
      tails[1].material.color.setHex(hex);
    }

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
