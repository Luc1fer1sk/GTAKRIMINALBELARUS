// Остановки общественного транспорта Барановичей и рабочие городские автобусы МАЗ-103
import * as THREE from 'three';
import { Car } from '../entities/car.js';

export const BUS_STOPS_RAW = [
  { name: 'Площадь Ленина (Центр)', x: 28, z: 22, routes: '№7, №14, №16' },
  { name: 'Полесский вокзал', x: 540, z: -320, routes: '№7, №14, №21' },
  { name: 'Ул. Советская / ГОВД', x: -240, z: 360, routes: '№14, №16' },
  { name: 'Текстильный (ДК)', x: 1680, z: -1540, routes: '№7, №21' },
  { name: 'Северный микрорайон', x: -950, z: -1600, routes: '№14, №16' },
  { name: 'Южный (50 лет ВЛКСМ)', x: -800, z: 2320, routes: '№7, №16' },
  { name: 'Боровки (Евроопт)', x: 3080, z: 1750, routes: '№16, №21' },
  { name: 'Ледовый дворец (Восточный)', x: 1120, z: 420, routes: '№14, №21' },
];

function snapToRoad(index, rx, rz) {
  let best = { x: rx, z: rz, heading: 0 };
  let bd = Infinity;
  for (const s of index.segs) {
    if (s.code > 3) continue;
    const mx = (s.x0 + s.x1) / 2;
    const mz = (s.z0 + s.z1) / 2;
    const d = Math.hypot(mx - rx, mz - rz);
    if (d < bd) {
      bd = d;
      const dx = s.x1 - s.x0, dz = s.z1 - s.z0;
      const l = Math.hypot(dx, dz) || 1;
      const sideOff = s.width / 2 + 1.8;
      best = {
        x: mx + (-dz / l) * sideOff,
        z: mz + (dx / l) * sideOff,
        roadX: mx,
        roadZ: mz,
        heading: Math.atan2(dx, dz),
      };
    }
  }
  return best;
}

function buildStopMesh(stop) {
  const g = new THREE.Group();
  const metal = new THREE.MeshStandardMaterial({ color: 0x263238, metalness: 0.6, roughness: 0.4 });
  const glass = new THREE.MeshStandardMaterial({ color: 0x90caf9, transparent: true, opacity: 0.38, roughness: 0.1 });
  const benchMat = new THREE.MeshLambertMaterial({ color: 0x6d4c41 });

  // Павильон остановки
  const roof = new THREE.Mesh(new THREE.BoxGeometry(4.4, 0.14, 1.8), metal);
  roof.position.set(0, 2.55, 0);
  const back = new THREE.Mesh(new THREE.BoxGeometry(4.2, 2.3, 0.08), glass);
  back.position.set(0, 1.3, -0.78);
  const bench = new THREE.Mesh(new THREE.BoxGeometry(2.4, 0.1, 0.5), benchMat);
  bench.position.set(-0.3, 0.52, -0.4);
  g.add(roof, back, bench);

  for (const px of [-2.05, 2.05]) {
    const post = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 2.55, 8), metal);
    post.position.set(px, 1.28, -0.78);
    g.add(post);
  }

  // Табличка остановки
  const c = document.createElement('canvas');
  c.width = 512; c.height = 144;
  const ctx = c.getContext('2d');
  ctx.fillStyle = '#0f2c1b';
  ctx.fillRect(0, 0, 512, 144);
  ctx.strokeStyle = '#fbc02d';
  ctx.lineWidth = 6;
  ctx.strokeRect(4, 4, 504, 136);
  ctx.fillStyle = '#fbc02d';
  ctx.font = 'bold 30px Segoe UI, Arial';
  ctx.fillText('А', 26, 48);
  ctx.fillStyle = '#ffffff';
  ctx.font = 'bold 26px Segoe UI, Arial';
  ctx.fillText(stop.name, 66, 48);
  ctx.fillStyle = '#a5d6a7';
  ctx.font = 'bold 20px Segoe UI, Arial';
  ctx.fillText(`Маршруты: ${stop.routes} • Проезд 1 BYN`, 26, 92);
  ctx.fillStyle = '#82b1ff';
  ctx.font = '18px Segoe UI, Arial';
  ctx.fillText('Нажми E — расписание / поездка • F — сесть в автобус', 26, 124);

  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  const board = new THREE.Mesh(new THREE.BoxGeometry(3.8, 0.95, 0.12), new THREE.MeshBasicMaterial({ map: tex }));
  board.position.set(0, 3.18, 0);
  g.add(board);

  const ring = new THREE.Mesh(
    new THREE.RingGeometry(2.1, 2.5, 20),
    new THREE.MeshBasicMaterial({ color: 0xfbc02d, side: THREE.DoubleSide })
  );
  ring.rotation.x = -Math.PI / 2;
  ring.position.set(0, 0.14, 1.6);
  g.add(ring);

  g.position.set(stop.x, 0, stop.z);
  g.rotation.y = stop.heading;
  return g;
}

export class BusSystem {
  constructor(scene, index) {
    this.stops = BUS_STOPS_RAW.map((s) => {
      const snapped = snapToRoad(index, s.x, s.z);
      const stop = { ...s, ...snapped };
      scene.add(buildStopMesh(stop));
      return stop;
    });

    this.buses = [];
    const routes = [
      { label: '№7', dir: 1, startIdx: 0 },
      { label: '№14', dir: -1, startIdx: 2 },
      { label: '№16', dir: 1, startIdx: 4 },
      { label: '№21', dir: -1, startIdx: 6 },
    ];
    for (const r of routes) {
      const st = this.stops[r.startIdx];
      const car = new Car(scene, st.roadX ?? st.x, st.roadZ ?? st.z, st.heading, 0x2e7d32, 'bus', true, `Автобус МАЗ-103 ${r.label}`);
      car.isCityBus = true;
      car.busRoute = r.label;
      car.busDir = r.dir;
      car.busStopIdx = (r.startIdx + r.dir + this.stops.length) % this.stops.length;
      car.busWait = 0;
      this.buses.push(car);
    }
  }

  nearestStop(x, z, maxD = 8.5) {
    let best = null, bd = maxD;
    for (const s of this.stops) {
      const d = Math.hypot(s.x - x, s.z - z);
      if (d < bd) { bd = d; best = s; }
    }
    return best;
  }

  update(dt, index, effects, passengerBus = null, onArriveStop = null) {
    for (const b of this.buses) {
      if (b.exploded) continue;
      if (b.busWait > 0) {
        b.busWait -= dt;
        b.update(dt, { forward: false, back: true, steerVal: 0, handbrake: true }, index, effects);
        continue;
      }

      const targetStop = this.stops[b.busStopIdx];
      const tx = targetStop.roadX ?? targetStop.x;
      const tz = targetStop.roadZ ?? targetStop.z;
      const dist = Math.hypot(tx - b.x, tz - b.z);
      if (dist < 14) {
        b.busWait = 4.5;
        b.busStopIdx = (b.busStopIdx + b.busDir + this.stops.length) % this.stops.length;
        if (passengerBus === b && onArriveStop) {
          onArriveStop(targetStop);
        }
        continue;
      }

      const wantAng = Math.atan2(tx - b.x, tz - b.z);
      let diff = wantAng - b.heading;
      diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      const spd = b.speed;
      const input = {
        forward: spd < 12.5,
        back: false,
        steerVal: Math.max(-1, Math.min(1, diff * 1.8)),
        handbrake: false,
      };
      b.update(dt, input, index, effects);
    }
  }
}
