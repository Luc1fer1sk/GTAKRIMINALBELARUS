// NPC: жители Барановичей, Милиция/ГАИ, Врачи скорой, Пожарные МЧС
import * as THREE from 'three';
import { buildHumanMesh } from './player.js';

const CIVIL_COLORS = [0x37474f, 0x6d4c41, 0x2e7d32, 0x1565c0, 0x8e24aa, 0xef6c00, 0x546e7a, 0x4e342e];
const NAMES = {
  police: ['Лейтенант Ковалёв', 'Сержант Жук', 'Капитан Савченко', 'Старшина Белов'],
  medic: ['Доктор Мороз', 'Фельдшер Ткачёва', 'Врач Соколова', 'Санитар Петрович'],
  fire: ['Спасатель Громов', 'Прапорщик Дуб', 'Пожарный Мельник (однофамилец)', 'Боец МЧС Орлов'],
  civil: ['Дядя Вася', 'Пацан Серёга', 'Студентка Алина', 'Бабушка Зина', 'Артём с Восточного', 'Виталик', 'Тётя Люда'],
};

function pick(arr) {
  return arr[Math.floor(Math.random() * arr.length)];
}

export class NPC {
  constructor(scene, x, z, role = 'civil') {
    this.role = role;
    this.name = pick(NAMES[role] || NAMES.civil);

    const opts = role === 'police'
      ? { role: 'police', topColor: 0x162447, pantsColor: 0x121c38 }
      : role === 'medic'
        ? { role: 'medic', topColor: 0xf4f7fa, pantsColor: 0x1e5788 }
        : role === 'fire'
          ? { role: 'fire', topColor: 0x2c3034, pantsColor: 0x23272b }
          : {
              role: 'civil',
              topColor: pick(CIVIL_COLORS),
              pantsColor: pick([0x212121, 0x263238, 0x3e2723, 0x1a237e]),
              hairColor: pick(['#3a2b20', '#6a5646', '#c5a06b', '#8d8d8d']),
            };

    this.mesh = buildHumanMesh(opts);
    scene.add(this.mesh);

    this.x = x; this.y = 0; this.z = z;
    this.vx = 0; this.vz = 0;
    this.heading = Math.random() * Math.PI * 2;
    this.walkPhase = Math.random() * 6;
    this.radius = 0.42;
    this.speed = role === 'civil' ? 1.7 + Math.random() * 0.7 : 2.1;
    this.turnTimer = 1 + Math.random() * 4;
    this.fleeTimer = 0;
    this.knockedTimer = 0;
    this.talking = false;
    this.sync(0, 0);
  }

  update(dt, index, targetPos, wantedLevel) {
    if (this.knockedTimer > 0) {
      this.knockedTimer -= dt;
      this.x += this.vx * dt;
      this.z += this.vz * dt;
      this.vx *= Math.max(0, 1 - dt * 5);
      this.vz *= Math.max(0, 1 - dt * 5);
      this.mesh.position.set(this.x, this.y + 0.14, this.z);
      this.mesh.rotation.x = Math.PI / 2;
      return;
    }
    this.mesh.rotation.x = 0;

    if (this.talking) {
      // В диалоге поворачиваемся к игроку и стоим
      const dx = targetPos.x - this.x, dz = targetPos.z - this.z;
      this.heading = Math.atan2(dx, dz);
      this.sync(dt, 0);
      return;
    }

    let moveSpeed = this.speed;
    const dxToPlayer = targetPos.x - this.x;
    const dzToPlayer = targetPos.z - this.z;
    const distToPlayer = Math.hypot(dxToPlayer, dzToPlayer);

    if (this.role === 'police' && wantedLevel > 0 && distToPlayer < 95) {
      // Милиция преследует нарушителя!
      this.heading = Math.atan2(dxToPlayer, dzToPlayer);
      moveSpeed = 5.4;
    } else if (this.fleeTimer > 0) {
      this.fleeTimer -= dt;
      moveSpeed = 5.0;
    } else {
      this.turnTimer -= dt;
      if (this.turnTimer <= 0) {
        this.turnTimer = 2 + Math.random() * 5;
        this.heading += (Math.random() - 0.5) * 1.8;
      }
    }

    this.vx = Math.sin(this.heading) * moveSpeed;
    this.vz = Math.cos(this.heading) * moveSpeed;
    this.x += this.vx * dt;
    this.z += this.vz * dt;

    const res = index.resolveCircle(this.x, this.z, this.radius);
    if (res.hit) {
      this.x = res.x; this.z = res.z;
      this.heading += Math.PI * 0.65;
    }

    const floorY = index.groundHeight(this.x, this.z);
    this.y += (floorY - this.y) * Math.min(1, dt * 14);
    this.sync(dt, moveSpeed);
  }

  knockDown(ix, iz) {
    this.knockedTimer = 4.5;
    this.vx = ix;
    this.vz = iz;
  }

  sync(dt, speed) {
    this.mesh.position.set(this.x, this.y, this.z);
    this.mesh.rotation.y = this.heading;
    if (speed > 0.2) this.walkPhase += dt * speed * 2.2;
    else this.walkPhase *= 0.8;
    const a = Math.sin(this.walkPhase) * (speed > 4 ? 0.85 : 0.5);
    const { legL, legR, armL, armR } = this.mesh.userData;
    legL.rotation.x = a; legR.rotation.x = -a;
    armL.rotation.x = -a; armR.rotation.x = a;
  }
}

export function spawnCityNPCs(scene, index, cx, cz) {
  const npcs = [];
  // Обязательные службы прямо в центре рядом со спавном, чтобы можно было сразу пообщаться
  const nearOffsets = [
    ['police', 12, 8],
    ['medic', -14, 10],
    ['fire', 18, -12],
    ['civil', -8, -9],
    ['civil', 6, 15],
  ];
  for (const [role, ox, oz] of nearOffsets) {
    const res = index.resolveCircle(cx + ox, cz + oz, 0.8);
    npcs.push(new NPC(scene, res.x, res.z, role));
  }

  // Ещё ~45 NPC на улицах города (в радиусе 500 м вокруг центра)
  const roles = ['civil', 'civil', 'civil', 'civil', 'police', 'medic', 'fire'];
  for (const spot of index.parkingSpots(45, 777)) {
    const d = Math.hypot(spot.x - cx, spot.z - cz);
    if (d > 600) continue;
    const role = roles[npcs.length % roles.length];
    const res = index.resolveCircle(spot.x + 2.2, spot.z + 2.2, 0.7);
    npcs.push(new NPC(scene, res.x, res.z, role));
  }
  return npcs;
}
