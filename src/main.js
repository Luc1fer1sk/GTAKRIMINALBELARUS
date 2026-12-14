import * as THREE from 'three';
import { buildCity } from './world/cityBuilder.js';
import { CityIndex } from './world/cityIndex.js';
import { Car } from './entities/car.js';
import { Player } from './entities/player.js';
import { spawnCityNPCs } from './entities/npc.js';
import { spawnSpecialVehicles, dispatchService, updateTrafficAI, resolveCollisions } from './world/traffic.js';
import { MapRenderer } from './ui/map.js';
import { DialogUI } from './ui/dialog.js';
import { playToiletCutscene } from './cutscene/toiletCutscene.js';

const $ = (id) => document.getElementById(id);
const MAP_URL = import.meta.env.BASE_URL + 'maps/baranovichi.json';

// ---------- Загрузка карты с прогрессом ----------
async function loadMap(url) {
  const resp = await fetch(url);
  if (!resp.ok) throw new Error(`Не удалось загрузить карту (${resp.status})`);
  const total = Number(resp.headers.get('content-length')) || 0;
  const reader = resp.body.getReader();
  const chunks = [];
  let got = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    chunks.push(value);
    got += value.length;
    if (total) $('loading-bar').style.width = `${Math.round((got / total) * 70)}%`;
  }
  const blob = new Blob(chunks);
  return JSON.parse(await blob.text());
}

const nextFrame = () => new Promise((r) => requestAnimationFrame(() => r()));

async function main() {
  // ---------- Рендер ----------
  const canvas = $('game');
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, logarithmicDepthBuffer: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.5));
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.shadowMap.enabled = false; // Отключаем тяжёлый 2-й проход рендера ради стабильных 60 FPS

  const scene = new THREE.Scene();
  const SKY = 0xb8d4eb;
  scene.background = new THREE.Color(SKY);
  scene.fog = new THREE.Fog(SKY, 280, 1700);

  // Реалистичное градиентное небо (скайдом)
  const skyGeo = new THREE.SphereGeometry(2200, 24, 16);
  const skyMat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      topColor: { value: new THREE.Color(0x4a82c2) },
      bottomColor: { value: new THREE.Color(0xd2e4f2) },
    },
    vertexShader: 'varying vec3 vW; void main(){ vW = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }',
    fragmentShader: 'uniform vec3 topColor; uniform vec3 bottomColor; varying vec3 vW; void main(){ float h = normalize(vW).y; gl_FragColor = vec4(mix(bottomColor, topColor, pow(max(h,0.0), 0.55)), 1.0); }',
  });
  scene.add(new THREE.Mesh(skyGeo, skyMat));

  const camera = new THREE.PerspectiveCamera(65, window.innerWidth / window.innerHeight, 0.3, 2500);
  scene.add(new THREE.HemisphereLight(0xdceeff, 0x5c5346, 1.35));
  const sun = new THREE.DirectionalLight(0xfff3db, 2.0);
  sun.position.set(-120, 180, 90);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.camera.near = 10;
  sun.shadow.camera.far = 500;
  sun.shadow.camera.left = -160;
  sun.shadow.camera.right = 160;
  sun.shadow.camera.top = 160;
  sun.shadow.camera.bottom = -160;
  sun.shadow.bias = -0.0005;
  scene.add(sun);
  scene.add(sun.target);

  window.addEventListener('resize', () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
  });

  // ---------- Город ----------
  $('loading-text').textContent = 'Загрузка карты Барановичей...';
  const map = await loadMap(MAP_URL);
  $('loading-text').textContent = `Строим город: ${map.buildings.length} зданий, ${map.roads.length} улиц...`;
  $('loading-bar').style.width = '75%';
  await nextFrame();
  scene.add(buildCity(map));
  $('loading-bar').style.width = '90%';
  await nextFrame();
  const index = new CityIndex(map);
  const mapRenderer = new MapRenderer(map);
  $('loading-bar').style.width = '100%';

  // ---------- Игрок, машины и NPC ----------
  const [sx, sz, sh] = map.spawn;
  const player = new Player(scene, sx, sz);
  const cars = [];
  // своя машина рядом со спавном
  const sfx = Math.sin(sh), sfz = Math.cos(sh);
  cars.push(new Car(scene, sx - sfz * 2.5, sz + sfx * 2.5, sh, 0xf5f5f5));
  player.x = sx + sfz * 5; player.z = sz - sfx * 5; player.heading = sh;
  for (const p of index.parkingSpots(220, 42)) cars.push(new Car(scene, p.x, p.z, p.heading));
  // Трафик (включая Милицию, Скорую и Пожарных МЧС)
  cars.push(...spawnSpecialVehicles(scene, index, sx, sz));
  const npcs = spawnCityNPCs(scene, index, sx, sz);

  // ---------- Розыск, диалоги и вызов служб ----------
  let wanted = 0;
  let toastText = '';
  let toastTimer = 0;
  const showToast = (msg, sec = 3.0) => { toastText = msg; toastTimer = sec; };

  const gameState = {
    player,
    get wanted() { return wanted; },
    setWanted(v) { wanted = Math.max(0, Math.min(5, v)); },
    addWanted(dv) { wanted = Math.max(0, Math.min(5, wanted + dv)); },
  };
  const dialog = new DialogUI(gameState);

  // ---------- Управление ----------
  const keys = new Set();
  let paused = true;
  let showBigMap = false;
  window.addEventListener('keydown', (e) => {
    if (dialog.isOpen) {
      if (e.code === 'Escape' || e.code === 'KeyE') {
        dialog.close();
        canvas.requestPointerLock();
      } else if (e.code === 'Digit1') dialog.choose(0);
      else if (e.code === 'Digit2') dialog.choose(1);
      else if (e.code === 'Digit3') dialog.choose(2);
      else if (e.code === 'Digit4') dialog.choose(3);
      return;
    }

    keys.add(e.code);
    if (e.code === 'KeyF' && !paused) toggleCar();
    if (e.code === 'KeyE' && !paused && !currentCar) {
      const npc = nearestNPC(3.8);
      if (npc) dialog.open(npc);
    }
    if (!paused && !currentCar && e.code === 'Digit1') {
      const p = activePos();
      dispatchService(scene, index, cars, npcs, p.x, p.z, 'police');
      showToast('Вызван наряд Милиции (102) — уже едут!');
    }
    if (!paused && !currentCar && e.code === 'Digit2') {
      const p = activePos();
      dispatchService(scene, index, cars, npcs, p.x, p.z, 'ambulance');
      showToast('Вызвана Скорая помощь (103) — уже в пути!');
    }
    if (!paused && !currentCar && e.code === 'Digit3') {
      const p = activePos();
      dispatchService(scene, index, cars, npcs, p.x, p.z, 'fire');
      showToast('Вызван расчёт МЧС (101) — выехали с мигалками!');
    }
    if (e.code === 'KeyM' && !paused) {
      showBigMap = !showBigMap;
      $('bigmap').classList.toggle('hidden', !showBigMap);
      if (showBigMap) {
        const p = activePos();
        mapRenderer.drawBigMap($('bigmap'), p.x, p.z, map.places);
      }
    }
  });
  window.addEventListener('keyup', (e) => keys.delete(e.code));
  window.addEventListener('blur', () => keys.clear());

  let camYaw = sh, camPitch = 0.25, lastMouse = 0;
  window.addEventListener('mousemove', (e) => {
    if (document.pointerLockElement !== canvas) return;
    camYaw -= e.movementX * 0.0025;
    camPitch = Math.max(-0.3, Math.min(1.2, camPitch + e.movementY * 0.0025));
    lastMouse = performance.now();
  });

  let cutscenePlayed = false;
  let inCutscene = false;

  function startCutscene() {
    if (inCutscene) return;
    inCutscene = true;
    $('start').classList.add('hidden');
    $('hud').classList.add('hidden');
    playToiletCutscene(renderer, () => {
      inCutscene = false;
      cutscenePlayed = true;
      $('replay-cutscene').classList.remove('hidden');
      $('play').textContent = 'ПРОДОЛЖИТЬ';
      canvas.requestPointerLock();
      // Если браузер заблокировал pointerLock без клика — показываем меню
      setTimeout(() => {
        if (document.pointerLockElement !== canvas) $('start').classList.remove('hidden');
      }, 150);
    });
  }

  $('loading').classList.add('hidden');
  $('start').classList.remove('hidden');
  $('play').addEventListener('click', () => {
    if (!cutscenePlayed) startCutscene();
    else canvas.requestPointerLock();
  });
  $('replay-cutscene').addEventListener('click', () => startCutscene());
  canvas.addEventListener('click', () => {
    if (!inCutscene && !dialog.isOpen && $('start').classList.contains('hidden')) {
      canvas.requestPointerLock();
    }
  });
  document.addEventListener('pointerlockchange', () => {
    paused = document.pointerLockElement !== canvas;
    if (!inCutscene) {
      $('start').classList.toggle('hidden', !paused || dialog.isOpen);
      $('hud').classList.toggle('hidden', paused && !dialog.isOpen);
    }
    if (cutscenePlayed) $('play').textContent = 'ПРОДОЛЖИТЬ';
  });

  let currentCar = null;
  function activePos() { return currentCar ?? player; }

  function nearestCar(maxD) {
    let best = null, bd = maxD;
    for (const c of cars) {
      const d = Math.hypot(c.x - player.x, c.z - player.z);
      if (d < bd) { bd = d; best = c; }
    }
    return best;
  }

  function nearestNPC(maxD) {
    let best = null, bd = maxD;
    for (const n of npcs) {
      if (n.knockedTimer > 0) continue;
      const d = Math.hypot(n.x - player.x, n.z - player.z);
      if (d < bd) { bd = d; best = n; }
    }
    return best;
  }

  function toggleCar() {
    if (currentCar) {
      if (Math.abs(currentCar.speed) > 3) return;
      const c = currentCar;
      // выходим с левой стороны
      player.x = c.x + Math.cos(c.heading) * 1.8;
      player.z = c.z - Math.sin(c.heading) * 1.8;
      player.heading = c.heading;
      currentCar = null;
      player.setVisible(true);
    } else {
      const c = nearestCar(4);
      if (c) { currentCar = c; player.setVisible(false); camYaw = c.heading; }
    }
  }

  // ---------- Игровой цикл ----------
  const clock = new THREE.Clock();
  const mini = $('minimap').getContext('2d');
  const camTarget = new THREE.Vector3();
  const camPos = new THREE.Vector3();
  let shake = 0, hudTimer = 0;

  function frame() {
    requestAnimationFrame(frame);
    const dt = Math.min(clock.getDelta(), 0.05);
    if (inCutscene) return;

    const input = {
      forward: keys.has('KeyW') || keys.has('ArrowUp'),
      back: keys.has('KeyS') || keys.has('ArrowDown'),
      left: keys.has('KeyA') || keys.has('ArrowLeft'),
      right: keys.has('KeyD') || keys.has('ArrowRight'),
      run: keys.has('ShiftLeft') || keys.has('ShiftRight'),
      handbrake: keys.has('Space'),
      jump: keys.has('Space'),
    };

    if (!paused && !dialog.isOpen) {
      if (currentCar) currentCar.update(dt, input, index);
      else player.update(dt, input, camYaw, index);

      // Прочие машины: трафик и физика столкновений
      for (const c of cars) {
        if (c !== currentCar && !c.isTraffic && (Math.abs(c.vx) + Math.abs(c.vz) > 0.01 || c.y > 0.1)) {
          c.update(dt, null, index);
        }
      }
      const targetPos = activePos();
      updateTrafficAI(dt, cars, currentCar, targetPos, index, scene, npcs, wanted);
      for (const n of npcs) n.update(dt, index, targetPos, wanted);
      resolveCollisions(cars, currentCar, npcs, player, (dv) => gameState.addWanted(dv));

      // Если у игрока закончилось HP — в больницу и на точку спавна
      if (player.hp <= 0) {
        player.hp = 100;
        player.x = sx; player.y = 0; player.z = sz;
        currentCar = null; player.setVisible(true);
        wanted = 0;
        showToast('Данил очнулся в Барановичах (100 HP)', 4);
      }

      if (currentCar && currentCar.crash > 6) shake = Math.min(1, currentCar.crash / 25);
    }

    // камера и позиция игрока/машины (учитывая высоту на мосту)
    const target = activePos();
    const baseY = target.y || 0;
    let dist, height;
    if (currentCar) {
      dist = 8.5 + Math.abs(currentCar.speed) * 0.06; height = baseY + 1.6;
      if (performance.now() - lastMouse > 1500 && Math.abs(currentCar.speed) > 1) {
        let diff = currentCar.heading - camYaw;
        diff = Math.atan2(Math.sin(diff), Math.cos(diff));
        camYaw += diff * Math.min(1, dt * 2.5);
        camPitch += (0.22 - camPitch) * Math.min(1, dt * 2);
      }
    } else {
      dist = 4.5; height = baseY + 1.7;
    }
    camTarget.set(target.x, height, target.z);
    const cp = Math.cos(camPitch);
    camPos.set(
      target.x - Math.sin(camYaw) * cp * dist,
      height + Math.sin(camPitch) * dist + 0.6,
      target.z - Math.cos(camYaw) * cp * dist,
    );
    if (camPos.y < baseY + 0.5) camPos.y = baseY + 0.5;
    if (shake > 0) {
      camPos.x += (Math.random() - 0.5) * shake; camPos.y += (Math.random() - 0.5) * shake;
      shake = Math.max(0, shake - dt * 2);
    }
    camera.position.copy(camPos);
    camera.lookAt(camTarget);

    // Тень от солнца следует за игроком
    sun.position.set(target.x - 120, 180, target.z + 90);
    sun.target.position.set(target.x, 0, target.z);

    renderer.render(scene, camera);

    // HUD
    if (!paused || dialog.isOpen) {
      mapRenderer.drawMinimap(mini, target.x, target.z, camYaw);
      if (toastTimer > 0) toastTimer -= dt;
      hudTimer -= dt;
      if (hudTimer <= 0) {
        hudTimer = 0.2;
        const road = index.nearestRoad(target.x, target.z, 30);
        $('street').textContent = road ? road.name : '';
        $('district').textContent = `${index.nearestPlace(target.x, target.z) ?? ''}${map.places.length ? ', ' : ''}${map.name}`;

        $('hp-bar').style.width = `${player.hp}%`;
        $('hp-bar').style.background = player.hp > 50 ? '#43a047' : player.hp > 25 ? '#fb8c00' : '#e53935';
        $('hp-text').textContent = `${player.hp} HP`;
        $('money').textContent = `${player.money} BYN`;
        $('wanted').textContent = wanted > 0 ? '★'.repeat(wanted) : '';

        const hint = $('hint');
        const npcNear = !currentCar ? nearestNPC(3.8) : null;
        if (toastTimer > 0) { hint.textContent = toastText; hint.classList.remove('hidden'); }
        else if (npcNear && !dialog.isOpen) { hint.textContent = `E — поговорить с ${npcNear.name}`; hint.classList.remove('hidden'); }
        else if (!currentCar && nearestCar(4)) { hint.textContent = 'Нажми F, чтобы угнать тачку'; hint.classList.remove('hidden'); }
        else if (currentCar && Math.abs(currentCar.speed) <= 3 && performance.now() % 8000 < 2500) { hint.textContent = 'F — выйти из машины'; hint.classList.remove('hidden'); }
        else hint.classList.add('hidden');
      }
      $('speed').classList.toggle('hidden', !currentCar);
      if (currentCar) $('speed-value').textContent = Math.round(Math.abs(currentCar.speed) * 3.6);
    }
  }
  frame();
}

main().catch((err) => {
  console.error(err);
  $('loading-text').textContent = 'Ошибка: ' + err.message;
});
