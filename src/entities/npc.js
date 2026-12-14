// Живые NPC Барановичей: общение друг с другом, ОПГ, Милиция/ГАИ, Врачи, МЧС + динамический спавн вокруг игрока
import * as THREE from 'three';
import { buildHumanMesh } from './player.js';

const CIVIL_COLORS = [0x37474f, 0x6d4c41, 0x2e7d32, 0x1565c0, 0x8e24aa, 0xef6c00, 0x546e7a, 0x4e342e, 0x455a64];
const NAMES = {
  police: ['Лейтенант Ковалёв', 'Сержант Жук', 'Капитан Савченко', 'Старшина Белов', 'Инспектор ГАИ Крот'],
  medic: ['Доктор Мороз', 'Фельдшер Ткачёва', 'Врач Соколова', 'Санитар Петрович'],
  fire: ['Спасатель Громов', 'Прапорщик Дуб', 'Боец МЧС Орлов'],
  military: ['Рядовой Сидоров', 'Сержант Кравчук', 'Прапорщик Бойко', 'Капитан Зубков'],
  civil: ['Дядя Вася', 'Пацан Серёга', 'Студентка Алина', 'Бабушка Зина', 'Артём с Восточного', 'Виталик', 'Тётя Люда', 'Макс Боксёр', 'Жека'],
};

const SMALL_TALK = [
  'Слышь, вчера на Тексере пацаны тачку разбили в хлам.',
  'На Чкалова менты опять шмонают всех подряд, аккуратней.',
  'Заебали эти пробки на Советской, хоть пешком иди.',
  'Видел, как какой-то чел в туалете головой в толчок улетел?',
  'Бабки есть? Надо бы по пивку после смены въебать.',
  'Говорят, Мельник свою ОПГ собирает, скоро кипиш будет.',
];

const PLAYER_REMARKS = {
  wanted: ['Ёб твою, за тобой мусора летят! Вали в дворы!', 'Слышь, братан, гасись — ГОВД на хвосте!', 'Опять кто-то беспредел устроил, пиздец...'],
  injured: ['Ебать тебя помяло, чувак! Вызывай скорую 103!', 'Ты чё, с моста сиганул? Весь в крови!'],
  opg: ['Салам, босс! Кого сегодня щемить будем?', 'Данил, погнали на район, покажем кто тут главный!'],
  normal: ['О, Мельник! Говорят, ты в толчке знатно поплавал, ха-ха!', 'Чё смотришь, братан? Проблемы или по делу?', 'Не гони мимо ГАИ на Советской, права нахуй отберут.', 'Есть сигарета или 5 рублей на опохмел?'],
};

function pick(arr) {
  return arr[Math.floor(Math.random() * arr.length)];
}

function makeSpeechSprite(text) {
  const c = document.createElement('canvas');
  c.width = 512; c.height = 96;
  const g = c.getContext('2d');
  g.fillStyle = 'rgba(15, 18, 24, 0.85)';
  g.beginPath();
  g.roundRect(8, 8, 496, 80, 18);
  g.fill();
  g.strokeStyle = '#8bc34a';
  g.lineWidth = 4;
  g.stroke();
  g.fillStyle = '#ffffff';
  g.font = 'bold 26px Segoe UI, Arial';
  g.textAlign = 'center';
  g.textBaseline = 'middle';
  g.fillText(text, 256, 48);
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  const sp = new THREE.Sprite(new THREE.SpriteMaterial({ map: t, transparent: true, depthWrite: false }));
  sp.scale.set(2.8, 0.52, 1);
  sp.position.set(0, 2.25, 0);
  return sp;
}

export class NPC {
  constructor(scene, x, z, role = 'civil') {
    this.scene = scene;
    this.role = role;
    this.name = pick(NAMES[role] || NAMES.civil);

    const opts = role === 'police'
      ? { role: 'police', topColor: 0x162447, pantsColor: 0x121c38 }
      : role === 'medic'
        ? { role: 'medic', topColor: 0xf4f7fa, pantsColor: 0x1e5788 }
        : role === 'fire'
          ? { role: 'fire', topColor: 0x2c3034, pantsColor: 0x23272b }
          : role === 'military'
            ? { role: 'military', topColor: 0x3b4a2b, pantsColor: 0x354226 }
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
    this.speed = role === 'civil' ? 1.65 + Math.random() * 0.75 : 2.1;
    this.turnTimer = 1 + Math.random() * 4;
    this.sidewalkSide = Math.random() < 0.5 ? 1 : -1;
    this.walkDir = Math.random() < 0.5 ? 1 : -1;
    this.crossingTimer = 0;
    this.fleeTimer = 0;
    this.knockedTimer = 0;
    this.talking = false;
    this.inOPG = false;
    this.ridingWithPlayer = false;
    this.rivalNpc = null; // с кем из NPC сейчас дерётся на улице
    this.hp = 100;
    this.hostile = false;
    this.hitCooldown = 0;
    this.chatPartner = null;
    this.chatTimer = 0;
    this.chatCooldown = 4 + Math.random() * 12;
    this.bubble = null;
    this.sync(0, 0);
  }

  say(text, duration = 3.5) {
    if (this.bubble) {
      this.mesh.remove(this.bubble);
      this.bubble.material.map.dispose();
      this.bubble.material.dispose();
    }
    this.bubble = makeSpeechSprite(text);
    this.mesh.add(this.bubble);
    this.chatTimer = Math.max(this.chatTimer, duration);
  }

  clearBubble() {
    if (this.bubble) {
      this.mesh.remove(this.bubble);
      this.bubble.material.map.dispose();
      this.bubble.material.dispose();
      this.bubble = null;
    }
  }

  update(dt, index, targetPos, wantedLevel, trafficLights = null) {
    if (this.ridingWithPlayer) {
      this.mesh.visible = false;
      this.clearBubble();
      return;
    }
    this.mesh.visible = true;

    if (this.knockedTimer > 0) {
      this.clearBubble();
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

    if (this.chatCooldown > 0) this.chatCooldown -= dt;

    if (this.talking) {
      this.clearBubble();
      const dx = targetPos.x - this.x, dz = targetPos.z - this.z;
      this.heading = Math.atan2(dx, dz);
      this.sync(dt, 0);
      return;
    }

    // Общение двух NPC между собой
    if (this.chatTimer > 0) {
      this.chatTimer -= dt;
      if (this.chatTimer <= 0) {
        this.clearBubble();
        this.chatPartner = null;
        this.chatCooldown = 10 + Math.random() * 15;
      } else if (this.chatPartner) {
        this.heading = Math.atan2(this.chatPartner.x - this.x, this.chatPartner.z - this.z);
        this.sync(dt, 0);
        return;
      }
    }

    let moveSpeed = this.speed;
    const dxToPlayer = targetPos.x - this.x;
    const dzToPlayer = targetPos.z - this.z;
    const distToPlayer = Math.hypot(dxToPlayer, dzToPlayer);

    if (this.inOPG) {
      // Участник ОПГ игрока следует за ним и бьёт враждебных NPC рядом!
      if (distToPlayer > 55) {
        const res = index.resolveCircle(targetPos.x - Math.sin(this.heading) * 14, targetPos.z - Math.cos(this.heading) * 14, 0.8);
        this.x = res.x; this.z = res.z;
      } else if (distToPlayer > 3.5) {
        this.heading = Math.atan2(dxToPlayer, dzToPlayer);
        moveSpeed = distToPlayer > 8 ? 6.8 : 3.2;
      } else {
        moveSpeed = 0;
        this.heading = Math.atan2(dxToPlayer, dzToPlayer);
      }
    } else if (this.rivalNpc && this.rivalNpc.knockedTimer <= 0) {
      // Уличная разборка между двумя NPC!
      const dxR = this.rivalNpc.x - this.x, dzR = this.rivalNpc.z - this.z;
      const dR = Math.hypot(dxR, dzR);
      this.heading = Math.atan2(dxR, dzR);
      if (dR > 1.5 && dR < 25) {
        moveSpeed = 4.6;
      } else if (dR <= 1.5) {
        moveSpeed = 0;
        if (this.hitCooldown <= 0) {
          this.hitCooldown = 1.1;
          const ko = this.rivalNpc.takeHit(22, Math.sin(this.heading) * 3, Math.cos(this.heading) * 3);
          if (ko) {
            this.say('Лежать, блядь!', 2.5);
            this.rivalNpc = null;
          }
        }
      } else {
        this.rivalNpc = null;
      }
    } else if (this.hostile && distToPlayer < 45) {
      // Враждебный NPC догоняет и бьёт игрока
      this.heading = Math.atan2(dxToPlayer, dzToPlayer);
      moveSpeed = 5.1;
    } else if ((this.role === 'police' || this.role === 'military') && wantedLevel > 0 && distToPlayer < 110) {
      this.heading = Math.atan2(dxToPlayer, dzToPlayer);
      moveSpeed = 5.8;
      if (this.role === 'police' && !this.bubble && this.chatCooldown <= 0) {
        this.say(pick(['Стоять, милиция Барановичей!', 'Всем постам, преследую нарушителя!', 'Не двигаться, руки на капот!']), 2.8);
        this.chatCooldown = 7;
      }
      if (this.role === 'military' && wantedLevel >= 3) this.hostile = true;
    } else if (this.role === 'police' && this.rivalNpc && this.rivalNpc.knockedTimer <= 0) {
      // Мент сам бежит разнимать уличную драку!
      const dxR = this.rivalNpc.x - this.x, dzR = this.rivalNpc.z - this.z;
      const dR = Math.hypot(dxR, dzR);
      this.heading = Math.atan2(dxR, dzR);
      if (dR > 1.8 && dR < 40) {
        moveSpeed = 5.4;
      } else if (dR <= 1.8) {
        this.rivalNpc.knockDown(Math.sin(this.heading) * 2.5, Math.cos(this.heading) * 2.5);
        this.rivalNpc.rivalNpc = null;
        this.say('Драку прекратили! Оформляю хулиганку!', 3.0);
        this.rivalNpc = null;
        moveSpeed = 0;
      } else {
        this.rivalNpc = null;
      }
    } else if (this.fleeTimer > 0) {
      this.fleeTimer -= dt;
      moveSpeed = 5.2;
    } else {
      // Движение пешехода строго по тротуару вдоль дороги и переход по зебре на перекрёстках
      if (this.crossingTimer > 0) this.crossingTimer -= dt;
      const roadInfo = index.nearestRoad(this.x, this.z, 26, false);
      if (roadInfo && roadInfo.seg && roadInfo.seg.code <= 3) {
        const s = roadInfo.seg;
        const dx = s.x1 - s.x0, dz = s.z1 - s.z0;
        const l = Math.hypot(dx, dz) || 1;
        const ux = dx / l, uz = dz / l;
        const rx = -uz, rz = ux;
        const t = Math.max(0, Math.min(1, ((this.x - s.x0) * dx + (this.z - s.z0) * dz) / (l * l)));
        if (t > 0.92 && this.walkDir > 0) {
          if (Math.random() < 0.35 && (!trafficLights || !trafficLights.shouldStop(this.x, this.z, Math.atan2(rx * -this.sidewalkSide, rz * -this.sidewalkSide)))) {
            this.sidewalkSide *= -1;
            this.crossingTimer = 4.2;
          }
          this.walkDir = -1;
        } else if (t < 0.08 && this.walkDir < 0) {
          if (Math.random() < 0.35 && (!trafficLights || !trafficLights.shouldStop(this.x, this.z, Math.atan2(rx * -this.sidewalkSide, rz * -this.sidewalkSide)))) {
            this.sidewalkSide *= -1;
            this.crossingTimer = 4.2;
          }
          this.walkDir = 1;
        }
        const sideDist = s.width / 2 + 1.55;
        const lookT = Math.max(0, Math.min(1, t + this.walkDir * (6 / l)));
        const gx = s.x0 + dx * lookT + rx * this.sidewalkSide * sideDist;
        const gz = s.z0 + dz * lookT + rz * this.sidewalkSide * sideDist;
        this.heading = Math.atan2(gx - this.x, gz - this.z);
      } else {
        this.turnTimer -= dt;
        if (this.turnTimer <= 0) {
          this.turnTimer = 2 + Math.random() * 5;
          this.heading += (Math.random() - 0.5) * 1.8;
        }
      }
    }

    if (moveSpeed > 0.05) {
      this.vx = Math.sin(this.heading) * moveSpeed;
      this.vz = Math.cos(this.heading) * moveSpeed;
      this.x += this.vx * dt;
      this.z += this.vz * dt;

      const res = index.resolveCircle(this.x, this.z, this.radius);
      if (res.hit) {
        this.x = res.x; this.z = res.z;
        this.heading += Math.PI * 0.65;
      }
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

  takeHit(dmg, ix, iz) {
    this.hp -= dmg;
    this.vx = ix;
    this.vz = iz;
    if (this.hp <= 0) {
      this.knockDown(ix * 1.4, iz * 1.4);
      this.hostile = false;
      this.hp = 100;
      return true; // нокаут!
    }
    if (!this.inOPG) {
      this.hostile = true;
      this.say(pick(['Ах ты сука!', 'Ща пизды получишь!', 'Бей его!']), 2.5);
    }
    return false;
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

/**
 * Умное поведение NPC:
 * 1) Уклоняются и отскакивают от едущих прямо на них машин
 * 2) Сами заговаривают с игроком, реагируя на розыск, здоровье и ОПГ
 * 3) Общаются друг с другом, далёких переносим поближе
 */
export function updateNPCSocialAndCrowd(npcs, index, px, pz, cars = [], wanted = 0, playerHp = 100, cityFeed = null) {
  for (const n of npcs) {
    if (n.inOPG || n.talking) continue;
    if (Math.hypot(n.x - px, n.z - pz) > 280) {
      // Переносим на безопасную дистанцию (140..250м) вне проезжей части
      const ang = Math.random() * Math.PI * 2;
      const dist = 140 + Math.random() * 110;
      const res = index.resolveCircle(px + Math.cos(ang) * dist, pz + Math.sin(ang) * dist, 0.8);
      if (!index.isOnRoadOrRail(res.x, res.z, 1.5)) {
        n.x = res.x; n.z = res.z;
      }
    }
  }

  // Уклонение от машин + спонтанные реплики в адрес игрока
  for (const n of npcs) {
    if (n.knockedTimer > 0 || n.talking) continue;
    const distP = Math.hypot(n.x - px, n.z - pz);

    // Проверка приближающейся машины ИЛИ горящей/взорвавшейся машины (паника!)
    if (distP < 90) {
      for (const c of cars) {
        const dx = n.x - c.x, dz = n.z - c.z;
        const d2 = dx * dx + dz * dz;
        if (c.damage >= 85 && !c.exploded && d2 < 16 * 16) {
          n.heading = Math.atan2(dx, dz);
          n.fleeTimer = 2.5;
          if (!n.bubble && n.chatCooldown <= 0) {
            n.say(pick(['Пиздец, ща рванёт!!', 'Бежим от тачки, горит!!']), 2.8);
            n.chatCooldown = 7;
          }
          break;
        }
        const spd = Math.hypot(c.vx, c.vz);
        if (spd < 3.5 || d2 > 11 * 11) continue;
        const dot = dx * c.vx + dz * c.vz;
        if (dot > 0) {
          const nx = -c.vz, nz = c.vx;
          const side = (dx * nx + dz * nz) >= 0 ? 1 : -1;
          n.heading = Math.atan2(nx * side, nz * side);
          n.fleeTimer = 1.6;
          if (!n.bubble && n.chatCooldown <= 0) {
            n.say(pick(['Куда прёшь?!', 'Псих за рулём!', 'Осторожнее!']), 2.2);
            n.chatCooldown = 6;
          }
          break;
        }
      }
    }

    // NPC сами начинают разговор с игроком, когда он рядом (< 4.8 м)
    if (distP < 4.8 && !n.bubble && n.chatCooldown <= 0 && Math.random() < 0.04) {
      n.heading = Math.atan2(px - n.x, pz - n.z);
      if (n.role === 'police' && wanted > 0) n.say(pick(PLAYER_REMARKS.wanted), 3.0);
      else if (n.role === 'medic' && playerHp < 75) n.say(pick(PLAYER_REMARKS.injured), 3.5);
      else if (n.inOPG) n.say(pick(PLAYER_REMARKS.opg), 3.0);
      else if (wanted > 0) n.say(pick(PLAYER_REMARKS.wanted), 3.0);
      else if (cityFeed?.lastBreaking && Math.random() < 0.35) n.say(`Читал в Барановичи 24? ${cityFeed.lastBreaking.slice(0, 52)}...`, 3.5);
      else n.say(pick(PLAYER_REMARKS.normal), 3.5);
      n.chatCooldown = 14 + Math.random() * 10;
    }
  }

  // Патрульные реагируют на уличные драки рядом и докладывают по рации
  for (const cop of npcs) {
    if (cop.role !== 'police' || cop.knockedTimer > 0 || cop.talking || cop.rivalNpc) continue;
    if (Math.hypot(cop.x - px, cop.z - pz) > 90) continue;
    for (const fighter of npcs) {
      if (fighter.rivalNpc && fighter.knockedTimer <= 0 && Math.hypot(fighter.x - cop.x, fighter.z - cop.z) < 34) {
        cop.rivalNpc = fighter;
        cop.say('Милиция! Разойдись, щас всех в ГОВД!', 2.8);
        if (cityFeed) cityFeed.addPost('Сводка ГОВД 102', `🚓 Патруль ППС пресёк драку в районе ${index.nearestPlace(cop.x, cop.z) || 'Центр'}.`, index.nearestPlace(cop.x, cop.z) || 'Центр', false);
        break;
      }
    }
  }

  // Случайные диалоги и уличные разборки двух прохожих друг с другом
  for (let i = 0; i < npcs.length; i++) {
    const a = npcs[i];
    if (a.role !== 'civil' || a.inOPG || a.talking || a.chatPartner || a.rivalNpc || a.chatCooldown > 0 || a.knockedTimer > 0) continue;
    if (Math.hypot(a.x - px, a.z - pz) > 55) continue;
    for (let j = i + 1; j < npcs.length; j++) {
      const b = npcs[j];
      if (b.role !== 'civil' || b.inOPG || b.talking || b.chatPartner || b.rivalNpc || b.chatCooldown > 0 || b.knockedTimer > 0) continue;
      if (Math.hypot(a.x - b.x, a.z - b.z) < 2.6) {
        if (Math.random() < 0.14) {
          // Редкая уличная драка между двумя NPC!
          a.rivalNpc = b;
          b.rivalNpc = a;
          a.say(pick(['Чё ты толкнул, черт?!', 'Ща ебало набью!']), 3.0);
          if (cityFeed) cityFeed.reportEvent('fight', index.nearestPlace(a.x, a.z) || 'Центр', a.name);
          b.say(pick(['Сам напросился, сука!', 'Иди сюда, бля!']), 3.0);
          a.chatCooldown = 25;
          b.chatCooldown = 25;
        } else {
          a.chatPartner = b;
          b.chatPartner = a;
          a.say(pick(SMALL_TALK), 4.0);
          b.chatTimer = 4.0;
        }
        break;
      }
    }
  }
}

export function spawnCityNPCs(scene, index, cx, cz) {
  const npcs = [];
  const nearOffsets = [
    ['police', 12, 8],
    ['medic', -14, 10],
    ['fire', 18, -12],
    ['civil', -8, -9],
    ['civil', 6, 15],
    ['civil', -5, 6],
    ['civil', 11, -5],
  ];
  for (const [role, ox, oz] of nearOffsets) {
    const res = index.resolveCircle(cx + ox, cz + oz, 0.8);
    npcs.push(new NPC(scene, res.x, res.z, role));
  }

  const roles = ['civil', 'civil', 'civil', 'civil', 'civil', 'police', 'medic', 'fire'];
  const spots = index.parkingSpots(260, 555).filter((p) => Math.hypot(p.x - cx, p.z - cz) < 480);
  for (let i = 0; i < Math.min(143, spots.length); i++) {
    const sp = spots[i];
    const sideX = Math.cos(sp.heading) * 2.1;
    const sideZ = -Math.sin(sp.heading) * 2.1;
    const res = index.resolveCircle(sp.x + sideX, sp.z + sideZ, 0.8);
    npcs.push(new NPC(scene, res.x, res.z, roles[i % roles.length]));
  }
  return npcs;
}
