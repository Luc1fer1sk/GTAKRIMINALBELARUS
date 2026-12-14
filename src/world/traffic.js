// Умный дорожный трафик по графу улиц (правая полоса, светофоры, дистанция) + физика столкновений
import { Car } from '../entities/car.js';
import { NPC } from '../entities/npc.js';

// Строит граф проезжих дорог (code <= 3) для движения трафика по полосам
function buildRoadGraph(index) {
  const nodes = new Map();
  const key = (x, z) => `${Math.round(x * 2) / 2}_${Math.round(z * 2) / 2}`;
  const getNode = (x, z) => {
    const k = key(x, z);
    let n = nodes.get(k);
    if (!n) { n = { x, z, edges: [] }; nodes.set(k, n); }
    return n;
  };

  for (const s of index.segs) {
    if (s.code > 3) continue;
    const len = Math.hypot(s.x1 - s.x0, s.z1 - s.z0);
    if (len < 6) continue;
    const a = getNode(s.x0, s.z0);
    const b = getNode(s.x1, s.z1);
    a.edges.push({ to: b, width: s.width, code: s.code });
    b.edges.push({ to: a, width: s.width, code: s.code });
  }
  return Array.from(nodes.values()).filter((n) => n.edges.length > 0);
}

let cachedGraph = null;

function pickLaneOffset(width, laneIdx = 0) {
  if (width < 5.5) return 0; // однополосная дорога — по центру
  if (width < 11.5) return width * 0.24; // 2-полосная — центр правой полосы
  // 4+ полос: разделяем на правый (0) и левый попутный (1) ряды!
  return laneIdx % 2 === 0 ? width * 0.35 : width * 0.13;
}

export function spawnSpecialVehicles(scene, index, cx, cz) {
  cachedGraph = buildRoadGraph(index);
  const list = [];
  const nearNodes = cachedGraph.filter((n) => Math.hypot(n.x - cx, n.z - cz) < 950);

  const types = ['civil', 'civil', 'suv', 'van', 'civil', 'police', 'civil', 'suv', 'van', 'ambulance', 'civil', 'fire', 'civil', 'suv'];
  const spawnCount = Math.min(180, nearNodes.length);
  for (let i = 0; i < spawnCount; i++) {
    const node = nearNodes[Math.floor((i * nearNodes.length) / spawnCount)];
    const edge = node.edges[0];
    const dx = edge.to.x - node.x, dz = edge.to.z - node.z;
    const l = Math.hypot(dx, dz) || 1;
    const heading = Math.atan2(dx, dz);
    const laneIdx = i % 2;
    const laneOff = pickLaneOffset(edge.width, laneIdx);
    const rx = -dz / l, rz = dx / l;
    const sx = node.x + rx * laneOff + (dx / l) * 3;
    const sz = node.z + rz * laneOff + (dz / l) * 3;

    const type = types[i % types.length];
    const car = new Car(scene, sx, sz, heading, undefined, type, true);
    car.isTraffic = true;
    car.routeNode = node;
    car.routeTarget = edge.to;
    car.laneIdx = laneIdx;
    car.laneOff = laneOff;
    car.currentEdgeCode = edge.code;
    car.currentEdgeWidth = edge.width;
    car.yieldTimer = 0;
    list.push(car);
  }
  return list;
}

/** Вызов службы (police | ambulance | fire) к игроку */
export function dispatchService(scene, index, cars, npcs, px, pz, serviceType) {
  let best = null;
  for (const s of index.segs) {
    if (s.code > 3) continue;
    const mx = (s.x0 + s.x1) / 2, mz = (s.z0 + s.z1) / 2;
    const d = Math.hypot(mx - px, mz - pz);
    if (d > 45 && d < 105) {
      best = { x: mx, z: mz, heading: Math.atan2(px - mx, pz - mz) };
      break;
    }
  }
  const sx = best ? best.x : px + 38;
  const sz = best ? best.z : pz + 38;
  const heading = best ? best.heading : Math.atan2(px - sx, pz - sz);

  const car = new Car(scene, sx, sz, heading, undefined, serviceType, true);
  car.isTraffic = true;
  car.dispatchTarget = { x: px, z: pz, spawnedCrew: false };
  cars.push(car);
  return car;
}

/** Обновляет AI трафика: езда по графу дорог, полоса, светофоры, дистанция, перенос далёких, погоня */
export function updateTrafficAI(dt, cars, currentCar, targetPos, index, scene, npcs, wantedLevel, trafficLights, effects, onExplode) {
  for (const c of cars) {
    if (c === currentCar || !c.isTraffic) continue;

    // Если машина трафика уехала дальше 520м — возвращаем на дорогу на безопасной дистанции (160..380м)
    if (!c.dispatchTarget && !c.exploded && Math.hypot(c.x - targetPos.x, c.z - targetPos.z) > 520 && cachedGraph && cachedGraph.length) {
      for (let tries = 0; tries < 8; tries++) {
        const node = cachedGraph[Math.floor(Math.random() * cachedGraph.length)];
        const d = Math.hypot(node.x - targetPos.x, node.z - targetPos.z);
        if (d > 160 && d < 380) {
          const edge = node.edges[0];
          c.x = node.x; c.z = node.z;
          c.vx = 0; c.vz = 0;
          c.heading = Math.atan2(edge.to.x - node.x, edge.to.z - node.z);
          c.routeNode = node;
          c.routeTarget = edge.to;
          break;
        }
      }
    }

    let goalX = null, goalZ = null;
    let desiredSpeed = 10.5;
    let mustStop = false;

    if (c.dispatchTarget && !c.dispatchTarget.spawnedCrew) {
      goalX = c.dispatchTarget.x;
      goalZ = c.dispatchTarget.z;
      desiredSpeed = 18;
      if (Math.hypot(goalX - c.x, goalZ - c.z) < 12) {
        c.dispatchTarget.spawnedCrew = true;
        c.setDriverVisible(false);
        const role = c.type === 'police' ? 'police' : c.type === 'ambulance' ? 'medic' : 'fire';
        npcs.push(new NPC(scene, c.x + Math.cos(c.heading) * 2.3, c.z - Math.sin(c.heading) * 2.3, role));
        mustStop = true;
      }
    } else if (c.type === 'police' && wantedLevel > 0 && Math.hypot(targetPos.x - c.x, targetPos.z - c.z) < 200) {
      goalX = targetPos.x;
      goalZ = targetPos.z;
      desiredSpeed = 19 + wantedLevel * 2.5;
    } else if (c.routeTarget) {
      // Точное следование своей полосе с точкой упреждения (look-ahead 10м), без срезания углов!
      const dx = c.routeTarget.x - c.routeNode.x;
      const dz = c.routeTarget.z - c.routeNode.z;
      const l = Math.hypot(dx, dz) || 1;
      const ux = dx / l, uz = dz / l;
      const laneOff = c.laneOff ?? 1.8;
      // Проекция машины на текущий сегмент
      const proj = (c.x - c.routeNode.x) * ux + (c.z - c.routeNode.z) * uz;
      const look = Math.min(l, Math.max(0, proj) + 10);
      goalX = c.routeNode.x + ux * look + (-uz) * laneOff;
      goalZ = c.routeNode.z + uz * look + (ux) * laneOff;

      if (proj >= l - 4.5) {
        const nextNode = c.routeTarget;
        const choices = nextNode.edges.filter((e) => e.to !== c.routeNode);
        const nextEdge = choices.length
          ? choices[Math.floor(Math.random() * choices.length)]
          : nextNode.edges[0];
        c.routeNode = nextNode;
        c.routeTarget = nextEdge.to;
        c.laneOff = pickLaneOffset(nextEdge.width, c.laneIdx || 0);
        c.currentEdgeCode = nextEdge.code;
        c.currentEdgeWidth = nextEdge.width;
        c.yieldTimer = 0;
      }

      // Правила приоритета на перекрёстках (главная дорога + помеха справа, с защитой от пробок)
      if (proj >= l - 15 && proj < l - 2 && c.routeTarget.edges.length >= 3) {
        const myCode = c.currentEdgeCode ?? 2;
        const fx = Math.sin(c.heading), fz = Math.cos(c.heading);
        let shouldYield = false;
        for (const other of cars) {
          if (other === c || other.exploded) continue;
          if (Math.hypot(other.x - c.routeTarget.x, other.z - c.routeTarget.z) > 18) continue;
          if (Math.abs(other.speed) < 0.8) continue;
          const ofx = Math.sin(other.heading), ofz = Math.cos(other.heading);
          const sameOrOpp = Math.abs(fx * ofx + fz * ofz);
          if (sameOrOpp > 0.78) continue; // не уступаем своей же дороге
          const otherCode = other.currentEdgeCode ?? 2;
          // Помеха справа: вектор к другой машине справа от нашего курса (fx * odz - fz * odx < 0 -> справа в left/right-handed)
          const dxO = other.x - c.x, dzO = other.z - c.z;
          const onRight = (fx * dzO - fz * dxO) < -1.2;
          if (otherCode < myCode || (otherCode === myCode && onRight)) {
            shouldYield = true;
            break;
          }
        }
        if (shouldYield) {
          c.yieldTimer = (c.yieldTimer || 0) + dt;
          if (c.yieldTimer < 3.6) mustStop = true;
        } else {
          c.yieldTimer = 0;
        }
      }

      if (trafficLights && trafficLights.shouldStop(c.x, c.z, c.heading)) {
        mustStop = true;
      }
    }

    // Проверка препятствия + обгон (перестроение на многополосной дороге)
    if (!mustStop) {
      const fx = Math.sin(c.heading), fz = Math.cos(c.heading);
      for (const other of cars) {
        if (other === c) continue;
        const dx = other.x - c.x, dz = other.z - c.z;
        const d2 = dx * dx + dz * dz;
        if (d2 > 14 * 14) continue;
        const fwdDot = dx * fx + dz * fz;
        const sideDot = Math.abs(dx * fz - dz * fx);
        const sameDir = fx * Math.sin(other.heading) + fz * Math.cos(other.heading);
        if (fwdDot > 2.2 && sideDot < (sameDir < -0.3 ? 1.1 : 2.1)) {
          // Если впереди тихоход или припаркованная машина на 4+ полосной дороге — пробуем перестроиться и обогнать!
          if ((c.currentEdgeWidth || 0) >= 11.5 && Math.abs(other.speed) < 3.5) {
            const altLane = (c.laneIdx || 0) ^ 1;
            const altOff = pickLaneOffset(c.currentEdgeWidth, altLane);
            const rx = -fz, rz = fx;
            const tx = c.x + rx * (altOff - (c.laneOff || 0)), tz = c.z + rz * (altOff - (c.laneOff || 0));
            const laneBlocked = cars.some((o2) => o2 !== c && o2 !== other && Math.hypot(o2.x - tx, o2.z - tz) < 8.5);
            if (!laneBlocked) {
              c.laneIdx = altLane;
              c.laneOff = altOff;
              continue;
            }
          }
          mustStop = true;
          break;
        }
      }
      // Тормозим перед пешеходами на дороге (если это не погоня)
      if (!mustStop && !(c.type === 'police' && wantedLevel > 0)) {
        for (const n of npcs) {
          if (n.knockedTimer > 0) continue;
          const dx = n.x - c.x, dz = n.z - c.z;
          if (dx * dx + dz * dz > 8 * 8) continue;
          const fwdDot = dx * fx + dz * fz;
          const sideDot = Math.abs(dx * fz - dz * fx);
          if (fwdDot > 1.8 && sideDot < 1.6) {
            mustStop = true;
            break;
          }
        }
      }
    }

    if (goalX !== null) {
      const wantAng = Math.atan2(goalX - c.x, goalZ - c.z);
      let diff = wantAng - c.heading;
      diff = Math.atan2(Math.sin(diff), Math.cos(diff));
      const spd = c.speed;
      const input = {
        forward: !mustStop && spd < desiredSpeed,
        back: mustStop && spd > 1.5,
        steerVal: Math.max(-1, Math.min(1, diff * 1.9)),
        handbrake: mustStop && spd <= 1.5,
      };
      c.update(dt, input, index, effects, onExplode);
    } else {
      c.update(dt, null, index, effects, onExplode);
    }
  }
}

/** Упругие столкновения машина–машина (в радиусе 180м) и машина–NPC */
export function resolveCollisions(cars, currentCar, npcs, player, onCrime, effects) {
  const px = currentCar ? currentCar.x : player.x;
  const pz = currentCar ? currentCar.z : player.z;
  const nearCars = [];
  for (let i = 0; i < cars.length; i++) {
    const c = cars[i];
    if (c === currentCar || c.isTraffic || (Math.abs(c.x - px) < 180 && Math.abs(c.z - pz) < 180)) {
      nearCars.push(c);
    }
  }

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
        if (impact > 4.5) {
          const multA = a === currentCar ? 1.0 : 0.35;
          const multB = b === currentCar ? 1.0 : 0.35;
          a.applyDamage(Math.round(impact * 1.1 * multA), effects);
          b.applyDamage(Math.round(impact * 1.1 * multB), effects);
        }
        if ((a === currentCar || b === currentCar) && impact > 5) {
          const cur = a === currentCar ? a : b;
          cur.crash = Math.max(cur.crash, impact);
          if (impact > 9) player.hp = Math.max(0, player.hp - Math.round((impact - 8) * 1.6));
          if ((a.type === 'police' || b.type === 'police') && impact > 6) onCrime(1);
        }
      }
    }
  }

  const nearNpcs = npcs.filter((n) => n.knockedTimer <= 0 && Math.abs(n.x - px) < 180 && Math.abs(n.z - pz) < 180);
  for (const c of nearCars) {
    const spd = Math.hypot(c.vx, c.vz);
    if (spd < 1.5) continue;
    for (const n of nearNpcs) {
      const dx = n.x - c.x, dz = n.z - c.z;
      const minD = c.radius + n.radius;
      if (dx * dx + dz * dz < minD * minD && Math.abs(c.y - n.y) < 2) {
        const d = Math.hypot(dx, dz) || 1;
        n.knockDown((dx / d) * Math.max(6, spd * 0.9), (dz / d) * Math.max(6, spd * 0.9));
        if (c === currentCar) onCrime(1);
      }
    }
  }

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
