// Движущийся трафик (включая Милицию, Скорую, МЧС) и физика столкновений
import { Car } from '../entities/car.js';
import { NPC } from '../entities/npc.js';

export function spawnSpecialVehicles(scene, index, cx, cz) {
  const list = [];
  const nearSpots = index.parkingSpots(60, 123)
    .filter((p) => Math.hypot(p.x - cx, p.z - cz) < 380);

  const types = ['police', 'ambulance', 'fire', 'police', 'civil', 'civil', 'civil', 'civil', 'civil', 'civil'];
  for (let i = 0; i < Math.min(nearSpots.length, 24); i++) {
    const p = nearSpots[i];
    const type = types[i % types.length];
    const car = new Car(scene, p.x, p.z, p.heading, undefined, type);
    car.isTraffic = true;
    list.push(car);
  }
  return list;
}

/** Вызов службы (police | ambulance | fire) к игроку: приезжает машина с мигалкой и выходит сотрудник */
export function dispatchService(scene, index, cars, npcs, px, pz, serviceType) {
  // Ищем дорогу на расстоянии ~50-90м
  let best = null;
  for (const s of index.segs) {
    if (s.code > 3) continue;
    const mx = (s.x0 + s.x1) / 2, mz = (s.z0 + s.z1) / 2;
    const d = Math.hypot(mx - px, mz - pz);
    if (d > 40 && d < 95) {
      best = { x: mx, z: mz, heading: Math.atan2(px - mx, pz - mz) };
      break;
    }
  }
  const sx = best ? best.x : px + 35;
  const sz = best ? best.z : pz + 35;
  const heading = best ? best.heading : Math.atan2(px - sx, pz - sz);

  const car = new Car(scene, sx, sz, heading, undefined, serviceType);
  car.isTraffic = true;
  car.dispatchTarget = { x: px, z: pz, spawnedCrew: false };
  cars.push(car);
  return car;
}

/** Обновляет AI трафика и преследование милиции */
export function updateTrafficAI(dt, cars, currentCar, targetPos, index, scene, npcs, wantedLevel) {
  for (const c of cars) {
    if (c === currentCar || !c.isTraffic) continue;

    // Если машина спецслужбы едет по вызову или полиция в погоне
    let goal = null;
    let desiredSpeed = 9.5;
    if (c.dispatchTarget && !c.dispatchTarget.spawnedCrew) {
      goal = c.dispatchTarget;
      desiredSpeed = 16;
      const d = Math.hypot(goal.x - c.x, goal.z - c.z);
      if (d < 12) {
        c.dispatchTarget.spawnedCrew = true;
        const role = c.type === 'police' ? 'police' : c.type === 'ambulance' ? 'medic' : 'fire';
        const crew = new NPC(scene, c.x + Math.cos(c.heading) * 2.3, c.z - Math.sin(c.heading) * 2.3, role);
        npcs.push(crew);
      }
    } else if (c.type === 'police' && wantedLevel > 0) {
      const d = Math.hypot(targetPos.x - c.x, targetPos.z - c.z);
      if (d < 180 && d > 9) {
        goal = targetPos;
        desiredSpeed = 17 + wantedLevel * 2;
      }
    }

    if (goal) {
      const wantAng = Math.atan2(goal.x - c.x, goal.z - c.z);
      let diff = wantAng - c.heading;
      diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      const input = {
        forward: Math.abs(c.speed) < desiredSpeed,
        back: false,
        left: diff > 0.12,
        right: diff < -0.12,
        handbrake: false,
      };
      c.update(dt, input, index);
    } else if (!c.dispatchTarget) {
      // Спокойная езда по прямой, поворот при приближении к зданию
      const lookX = c.x + Math.sin(c.heading) * 14;
      const lookZ = c.z + Math.cos(c.heading) * 14;
      const ahead = index.resolveCircle(lookX, lookZ, 2.2);
      const input = {
        forward: Math.abs(c.speed) < 8.5,
        back: false,
        left: ahead.hit,
        right: false,
        handbrake: false,
      };
      c.update(dt, input, index);
    } else {
      c.update(dt, null, index);
    }
  }
}

/** Упругие столкновения машина–машина (только в радиусе 180м) и машина–NPC */
export function resolveCollisions(cars, currentCar, npcs, player, onCrime) {
  const px = currentCar ? currentCar.x : player.x;
  const pz = currentCar ? currentCar.z : player.z;
  const nearCars = [];
  for (let i = 0; i < cars.length; i++) {
    const c = cars[i];
    if (c === currentCar || c.isTraffic || (Math.abs(c.x - px) < 180 && Math.abs(c.z - pz) < 180)) {
      nearCars.push(c);
    }
  }

  // Машина <-> Машина
  for (let i = 0; i < nearCars.length; i++) {
    const a = nearCars[i];
    for (let j = i + 1; j < nearCars.length; j++) {
      const b = nearCars[j];
      const dx = b.x - a.x, dz = b.z - a.z;
      const minD = a.radius + b.radius;
      const d2 = dx * dx + dz * dz;
      if (d2 >= minD * minD || d2 < 0.0001) continue;
      if (Math.abs(a.y - b.y) > 2.2) continue;

      const d = Math.sqrt(d2);
      const nx = dx / d, nz = dz / d;
      const overlap = minD - d;
      const invMassA = 1 / a.mass, invMassB = 1 / b.mass;
      const totalInv = invMassA + invMassB;

      a.x -= nx * overlap * (invMassA / totalInv);
      a.z -= nz * overlap * (invMassA / totalInv);
      b.x += nx * overlap * (invMassB / totalInv);
      b.z += nz * overlap * (invMassB / totalInv);

      const rvx = b.vx - a.vx, rvz = b.vz - a.vz;
      const velAlongNormal = rvx * nx + rvz * nz;
      if (velAlongNormal < 0) {
        const restitution = 0.55;
        const jImp = -(1 + restitution) * velAlongNormal / totalInv;
        a.vx -= jImp * invMassA * nx;
        a.vz -= jImp * invMassA * nz;
        b.vx += jImp * invMassB * nx;
        b.vz += jImp * invMassB * nz;
        const impact = -velAlongNormal;
        if (a === currentCar && impact > 5) {
          a.crash = Math.max(a.crash, impact);
          if (b.type === 'police' && impact > 7) onCrime(1);
        }
      }
    }
  }

  // Машина <-> NPC
  for (const c of nearCars) {
    const spd = Math.hypot(c.vx, c.vz);
    if (spd < 1.5) continue;
    for (const n of npcs) {
      if (n.knockedTimer > 0) continue;
      const dx = n.x - c.x, dz = n.z - c.z;
      const minD = c.radius + n.radius;
      if (dx * dx + dz * dz < minD * minD && Math.abs(c.y - n.y) < 2) {
        const d = Math.hypot(dx, dz) || 1;
        n.knockDown((dx / d) * Math.max(6, spd * 0.9), (dz / d) * Math.max(6, spd * 0.9));
        if (c === currentCar) onCrime(1);
      }
    }
  }

  // Машина <-> Пешеход-игрок
  if (!currentCar) {
    for (const c of nearCars) {
      const dx = player.x - c.x, dz = player.z - c.z;
      const minD = c.radius + player.radius;
      if (dx * dx + dz * dz < minD * minD && Math.abs(c.y - player.y) < 2) {
        const d = Math.hypot(dx, dz) || 1;
        const push = minD - d;
        player.x += (dx / d) * push;
        player.z += (dz / d) * push;
        const spd = Math.hypot(c.vx, c.vz);
        if (spd > 4) {
          player.vx += (dx / d) * spd * 0.6;
          player.vz += (dz / d) * spd * 0.6;
          player.hp = Math.max(0, player.hp - Math.round(spd * 1.5));
        }
      }
    }
  }
}
