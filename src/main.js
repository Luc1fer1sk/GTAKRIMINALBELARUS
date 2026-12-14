import * as THREE from 'three';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';
import { buildCity, GOVD_STATIONS, MILITARY_BASES } from './world/cityBuilder.js';
import { CityIndex } from './world/cityIndex.js';
import { Car, preloadCarModels } from './entities/car.js';
import { Player } from './entities/player.js';
import { spawnCityNPCs, updateNPCSocialAndCrowd, NPC } from './entities/npc.js';
import { spawnSpecialVehicles, dispatchService, updateTrafficAI, resolveCollisions } from './world/traffic.js';
import { TrafficLights } from './world/trafficLights.js';
import { EffectsSystem } from './world/effects.js';
import { TaxiJob } from './world/jobs.js';
import { TrainSystem } from './world/trains.js';
import { CityPlaces } from './world/places.js';
import { BusSystem } from './world/buses.js';
import { CityFeed } from './world/cityFeed.js';
import { MapRenderer, findRoadRoute } from './ui/map.js';
import { DialogUI } from './ui/dialog.js';
import { PhoneUI } from './ui/phone.js';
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
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.25));
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.shadowMap.enabled = false;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.08;

  const scene = new THREE.Scene();
  const SKY = 0xc9d7eb;
  scene.background = new THREE.Color(SKY);
  scene.fog = new THREE.Fog(SKY, 500, 2300);

  // Сочное градиентное небо (GTA VI Vice / золотой час) + карта отражений (PMREM)
  const skyGeo = new THREE.SphereGeometry(2200, 24, 16);
  const skyMat = new THREE.ShaderMaterial({
    side: THREE.BackSide,
    depthWrite: false,
    uniforms: {
      topColor: { value: new THREE.Color(0x2860b8) },
      bottomColor: { value: new THREE.Color(0xf7c5a8) },
    },
    vertexShader: 'varying vec3 vW; void main(){ vW = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }',
    fragmentShader: 'uniform vec3 topColor; uniform vec3 bottomColor; varying vec3 vW; void main(){ float h = normalize(vW).y; gl_FragColor = vec4(mix(bottomColor, topColor, pow(max(h,0.0), 0.52)), 1.0); }',
  });
  scene.add(new THREE.Mesh(skyGeo, skyMat));

  // Процедурный envMap неба, чтобы кузова машин и стёкла блестели как в реальности
  const pmrem = new THREE.PMREMGenerator(renderer);
  const envScene = new THREE.Scene();
  envScene.background = new THREE.Color(0x9bc4e6);
  envScene.add(new THREE.HemisphereLight(0xffffff, 0x555b48, 2.2));
  scene.environment = pmrem.fromScene(envScene, 0.04).texture;
  pmrem.dispose();

  const camera = new THREE.PerspectiveCamera(65, window.innerWidth / window.innerHeight, 0.3, 2500);
  const hemi = new THREE.HemisphereLight(0xffe6cc, 0x454952, 1.35);
  scene.add(hemi);
  const sun = new THREE.DirectionalLight(0xffdfb8, 2.25);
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

  // Постобработка (Bloom на половинном разрешении для 60 FPS + ACES OutputPass)
  const composer = new EffectComposer(renderer);
  composer.addPass(new RenderPass(scene, camera));
  const bloom = new UnrealBloomPass(
    new THREE.Vector2(Math.floor(window.innerWidth / 2), Math.floor(window.innerHeight / 2)),
    0.26, 0.50, 0.90
  );
  composer.addPass(bloom);
  composer.addPass(new OutputPass());

  window.addEventListener('resize', () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
    composer.setSize(window.innerWidth, window.innerHeight);
  });

  // ---------- Город и .glb модели машин ----------
  $('loading-text').textContent = 'Загрузка карты и 3D-моделей (.glb) Барановичей...';
  const [map] = await Promise.all([loadMap(MAP_URL), preloadCarModels()]);
  $('loading-text').textContent = `Строим город: ${map.buildings.length} зданий, ${map.roads.length} улиц...`;
  $('loading-bar').style.width = '75%';
  await nextFrame();
  const index = new CityIndex(map);
  const cityGroup = buildCity(map, index);
  scene.add(cityGroup);
  $('loading-bar').style.width = '90%';
  await nextFrame();
  const trafficLights = new TrafficLights(scene, index);
  const effects = new EffectsSystem(scene);
  const taxi = new TaxiJob(scene, index);
  const trains = new TrainSystem(scene, map);
  const places = new CityPlaces(scene);
  const buses = new BusSystem(scene, index);
  const cityFeed = new CityFeed();
  const mapRenderer = new MapRenderer(map);
  $('loading-bar').style.width = '100%';

  // ---------- Игрок, машины и NPC ----------
  const [sx, sz, sh] = map.spawn;
  const player = new Player(scene, sx, sz);
  const cars = [];
  const sfx = Math.sin(sh), sfz = Math.cos(sh);
  cars.push(new Car(scene, sx - sfz * 2.5, sz + sfx * 2.5, sh, 0xf5f5f5, 'civil', false));
  // Электросамокат и велосипед прямо рядом со спавном + на Площади Ленина и в районах!
  cars.push(new Car(scene, sx + sfz * 7.5, sz - sfx * 7.5, sh, 0x10c96c, 'scooter', false));
  cars.push(new Car(scene, sx + sfz * 9.5, sz - sfx * 9.5, sh, 0x2674d1, 'bike', false));
  cars.push(new Car(scene, 162, 12, 0, 0x10c96c, 'scooter', false));
  cars.push(new Car(scene, 164, 12, 0, 0x10c96c, 'scooter', false));
  cars.push(new Car(scene, -1010, -1700, 0, 0x2674d1, 'bike', false));
  cars.push(new Car(scene, 1755, -1580, 0, 0x10c96c, 'scooter', false));
  player.x = sx + sfz * 5; player.z = sz - sfx * 5; player.heading = sh;
  for (const p of index.parkingSpots(360, 42)) {
    const r = Math.random();
    const tp = r < 0.08 ? 'scooter' : r < 0.16 ? 'bike' : r < 0.36 ? 'suv' : 'civil';
    cars.push(new Car(scene, p.x, p.z, p.heading, undefined, tp, false));
  }
  cars.push(...spawnSpecialVehicles(scene, index, sx, sz));
  const npcs = spawnCityNPCs(scene, index, sx, sz);
  // Дежурные машины и сотрудники у всех 3 отделений ГОВД
  for (const st of GOVD_STATIONS) {
    cars.push(new Car(scene, st.x + 8, st.z + 6, 0, undefined, 'police', false));
    npcs.push(new NPC(scene, st.x, st.z - 6, 'police'));
  }
  // Воинские части: армейские УРАЛы и часовые
  for (const mb of MILITARY_BASES) {
    cars.push(new Car(scene, mb.x + 8, mb.z - 4, 0, undefined, 'military', false));
    cars.push(new Car(scene, mb.x - 8, mb.z + 6, Math.PI / 2, undefined, 'military', false));
    npcs.push(new NPC(scene, mb.x + 4, mb.z + 22, 'military'));
    npcs.push(new NPC(scene, mb.x - 4, mb.z, 'military'));
    npcs.push(new NPC(scene, mb.x + 12, mb.z - 10, 'military'));
  }

  // ---------- Розыск, диалоги, задержание в ближайшем ГОВД и вызов служб ----------
  let wanted = 0;
  let wantedEscapeTimer = 0;
  let arrestCooldown = 0;
  let militaryCooldown = 0;
  let opgTimer = 25;
  let gpsPin = null;
  let gpsRoute = null;
  let gpsTimer = 0;
  let lastDistrict = '';
  let bannerTimer = 0;
  let toastText = '';
  let toastTimer = 0;
  const showToast = (msg, sec = 3.0) => { toastText = msg; toastTimer = sec; };

  function handleCarExplosion(car) {
    const p = activePos();
    const d = Math.hypot(p.x - car.x, p.z - car.z);
    if (d < 35) shake = Math.max(shake, Math.min(1, (35 - d) / 25));
    if (d < 10) {
      player.hp = Math.max(0, player.hp - Math.round((10 - d) * 8));
    }
    const wasPlayerCar = (car === currentCar);
    if (wasPlayerCar) {
      player.x = car.x + 2.2;
      player.z = car.z + 2.2;
      currentCar = null;
      player.setVisible(true);
    }
    for (const n of npcs) {
      const dn = Math.hypot(n.x - car.x, n.z - car.z);
      if (dn < 10) n.knockDown((n.x - car.x) * 2, (n.z - car.z) * 2);
    }
    // Звезда даётся только если взорвалась машина игрока или прямо рядом с ним
    if (wasPlayerCar || d < 16) {
      gameState.addWanted(1);
      cityFeed.reportEvent('explosion', index.nearestPlace(car.x, car.z) || 'Центр');
      showToast('ВЗРЫВ ДВИГАТЕЛЯ! Вызывайте МЧС (3)!', 4);
    }
  }

  function sendToGOVD(fine) {
    const p = activePos();
    let nearestSt = GOVD_STATIONS[0], bestD = Infinity;
    for (const st of GOVD_STATIONS) {
      const d = Math.hypot(st.x - p.x, st.z - p.z);
      if (d < bestD) { bestD = d; nearestSt = st; }
    }
    player.money = Math.max(0, player.money - fine);
    wanted = 0;
    currentCar = null;
    player.setVisible(true);
    player.x = nearestSt.x;
    player.y = 0;
    player.z = nearestSt.z + 5;
    player.vx = 0; player.vz = 0;
    arrestCooldown = 8;
    showToast(`Доставлен в ${nearestSt.name}. Штраф: ${fine} BYN`, 4.5);
  }

  const gameState = {
    player,
    cityFeed,
    get wanted() { return wanted; },
    setWanted(v) { wanted = Math.max(0, Math.min(5, v)); },
    addWanted(dv) {
      const prev = wanted;
      wanted = Math.max(0, Math.min(5, wanted + dv));
      if (prev === 0 && wanted > 0) cityFeed.reportEvent('wanted', lastDistrict || 'Центр');
    },
  };
  const dialog = new DialogUI(gameState);

  // Режимы времени суток (Закат GTA VI / День / Ночь)
  let timeMode = 0; // 0=Закат, 1=День, 2=Ночь
  const TIME_PRESETS = [
    { name: 'Закат', sky: 0xc9d7eb, top: 0x2860b8, bot: 0xf7c5a8, sunCol: 0xffdfb8, sunInt: 2.25, hemiInt: 1.35 },
    { name: 'День', sky: 0x9ec8f0, top: 0x2979ff, bot: 0xd7ebff, sunCol: 0xfff8eb, sunInt: 2.4, hemiInt: 1.55 },
    { name: 'Ночь', sky: 0x0a101d, top: 0x050811, bot: 0x162238, sunCol: 0x5c7aa8, sunInt: 0.45, hemiInt: 0.48 },
  ];

  // Ночное освещение: пул 8 реальных уличных фонарей + реальные фары (SpotLight) машины игрока
  const streetLights = Array.from({ length: 8 }, () => {
    const l = new THREE.PointLight(0xffb74d, 26, 34, 1.5);
    l.visible = false;
    scene.add(l);
    return l;
  });
  const headSpot = new THREE.SpotLight(0xfff6dd, 55, 55, 0.48, 0.55, 1.3);
  headSpot.visible = false;
  scene.add(headSpot, headSpot.target);

  function applyNightLighting(isNight) {
    if (cityGroup.userData.bulbMat) {
      cityGroup.userData.bulbMat.color.setHex(isNight ? 0xffd570 : 0x9ea5ad);
    }
    for (const c of cars) c.setNightMode(isNight);
    for (const b of buses.buses) b.setNightMode(isNight);
    if (!isNight) {
      for (const l of streetLights) l.visible = false;
      headSpot.visible = false;
    }
  }

  const phone = new PhoneUI({
    cityFeed,
    getInfo: () => ({
      money: player.money,
      hp: player.hp,
      wanted,
      district: lastDistrict || 'Центр',
      opg: npcs.filter((n) => n.inOPG).length,
      timeName: TIME_PRESETS[timeMode].name,
    }),
    deliverCar: (opts = {}) => {
      const cost = opts.cost ?? 35;
      if (player.money < cost) return `Нужно ${cost} BYN!`;
      player.money -= cost;
      const p = activePos();
      const res = index.resolveCircle(p.x + 5, p.z + 5, 2.2);
      const car = new Car(
        scene,
        res.x,
        res.z,
        player.heading,
        opts.color ?? 0x141619,
        opts.type ?? 'civil',
        false,
        opts.modelName ?? 'BMW E39 525i'
      );
      if (opts.stage) {
        car.engineLevel = opts.stage;
        car.addSpoiler();
      }
      cars.push(car);
      cityFeed.reportEvent('buy_car', lastDistrict || 'Центр');
      showToast(`Доставлен: ${car.modelName} [${car.plate}]`, 3.5);
      return `${car.modelName} доставлен!`;
    },
    buyMedkit: () => {
      if (player.hp >= 100) return 'Здоровье уже 100 HP!';
      if (player.money < 18) return 'Нужно 18 BYN!';
      player.money -= 18;
      player.hp = Math.min(100, player.hp + 50);
      return `Аптечка использована (HP: ${player.hp})`;
    },
    callOPG: () => {
      if (player.money < 120) return 'Нужно 120 BYN!';
      player.money -= 120;
      const p = activePos();
      for (const ox of [-3.5, 3.5]) {
        const res = index.resolveCircle(p.x + ox, p.z - 3.5, 0.8);
        const boy = new NPC(scene, res.x, res.z, 'civil');
        boy.inOPG = true;
        boy.say('На связи, босс!', 2.8);
        npcs.push(boy);
      }
      return '2 бойца ОПГ прибыли!';
    },
    clearWantedByPhone: () => {
      if (wanted === 0) return 'У тебя и так нет розыска!';
      const cost = wanted * 150;
      if (player.money < cost) return `Нужно ${cost} BYN!`;
      player.money -= cost;
      wanted = 0;
      return `Дело замято (-${cost} BYN)!`;
    },
    toggleTaxi: () => {
      if (!currentCar) return 'Сначала сядь в машину (F)!';
      if (taxi.active) { taxi.cancel(); return 'Заказ отменён'; }
      if (taxi.start(currentCar.x, currentCar.z)) return `Едь на ${taxi.targetName} (+${taxi.reward} BYN)`;
      return 'Нет доступных заказов';
    },
    dispatch: (tp) => {
      const p = activePos();
      dispatchService(scene, index, cars, npcs, p.x, p.z, tp);
      cityFeed.reportEvent(`dispatch_${tp}`, lastDistrict || 'Центр');
      return tp === 'police' ? '102: наряд выехал' : tp === 'ambulance' ? '103: скорая в пути' : '101: МЧС выехали';
    },
    cycleTime: () => {
      timeMode = (timeMode + 1) % TIME_PRESETS.length;
      const pr = TIME_PRESETS[timeMode];
      scene.background.setHex(pr.sky);
      scene.fog.color.setHex(pr.sky);
      skyMat.uniforms.topColor.value.setHex(pr.top);
      skyMat.uniforms.bottomColor.value.setHex(pr.bot);
      sun.color.setHex(pr.sunCol);
      sun.intensity = pr.sunInt;
      hemi.intensity = pr.hemiInt;
      applyNightLighting(timeMode === 2);
      return `Время: ${pr.name}`;
    },
  });

  // ---------- Управление ----------
  const keys = new Set();
  let paused = true;
  let showBigMap = false;
  window.addEventListener('keydown', (e) => {
    if (dialog.isOpen) {
      if (e.code === 'Escape' || e.code === 'KeyE') {
        dialog.close();
        enterGame();
      } else if (e.code === 'Digit1') dialog.choose(0);
      else if (e.code === 'Digit2') dialog.choose(1);
      else if (e.code === 'Digit3') dialog.choose(2);
      else if (e.code === 'Digit4') dialog.choose(3);
      return;
    }
    if (document.activeElement?.tagName === 'INPUT') {
      if (e.code === 'Escape') document.activeElement.blur();
      return;
    }
    if (e.code === 'KeyP' || e.code === 'Tab') {
      e.preventDefault();
      if (!paused && !dialog.isOpen && !inCutscene) phone.toggle();
      return;
    }
    if (e.code === 'Escape' && phone.isOpen) {
      phone.close();
      return;
    }
    if (e.code === 'Escape' && !inCutscene && cutscenePlayed) {
      paused = !paused;
      $('start').classList.toggle('hidden', !paused);
      $('hud').classList.toggle('hidden', paused);
      return;
    }

    keys.add(e.code);
    if (e.code === 'KeyF' && !paused) toggleCar();
    if (e.code === 'KeyC' && !paused && (currentCar || passengerBus)) {
      cockpitCam = !cockpitCam;
      showToast(cockpitCam ? 'Вид из салона (C — вернуть)' : 'Камера снаружи', 2);
    }
    if (e.code === 'KeyH' && !paused) {
      if (player.hp >= 100) showToast('Здоровье и так 100 HP!');
      else if (player.money < 18) showToast('На аптечку нужно 18 BYN!');
      else {
        player.money -= 18;
        player.hp = Math.min(100, player.hp + 45);
        showToast('Использована аптечка (+45 HP, -18 BYN)');
      }
    }
    if (e.code === 'KeyT' && !paused && currentCar) {
      if (taxi.active) {
        taxi.cancel();
        showToast('Заказ такси отменён');
      } else if (taxi.start(currentCar.x, currentCar.z)) {
        showToast(`Такси: отвези пассажира на ${taxi.targetName} (+${taxi.reward} BYN)`, 4.5);
      }
    }
    if (e.code === 'KeyV' && !paused && !currentCar) doMeleeAttack();
    if (e.code === 'KeyE' && !paused) {
      const p = activePos();
      const pl = places.nearest(p.x, p.z, 7.5);
      if (pl && pl.kind === 'shop' && !currentCar) {
        dialog.openShop(pl, player);
        return;
      }
      if (pl && pl.kind === 'sto' && currentCar) {
        dialog.openSTO(pl, currentCar, player);
        return;
      }
      if (pl && pl.kind === 'azs') {
        dialog.openAZS(pl, currentCar, player);
        return;
      }
      const stopNear = !currentCar && !passengerBus ? buses.nearestStop(p.x, p.z, 8.5) : null;
      if (stopNear) {
        dialog.openBusStop(stopNear, buses.stops, player, (dest) => {
          player.x = dest.x;
          player.z = dest.z;
          player.y = 0;
          showToast(`Вы приехали на остановку «${dest.name}» (-1 BYN)`, 3.5);
        });
        return;
      }
      if (!currentCar && !passengerBus) {
        const npc = nearestNPC(3.8);
        if (npc) dialog.open(npc);
      }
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
        if (document.pointerLockElement) document.exitPointerLock();
        const p = activePos();
        mapRenderer.drawBigMap($('bigmap'), p.x, p.z, map.places, gpsPin, gpsRoute);
      }
    }
  });
  $('bigmap').addEventListener('click', (e) => {
    const pos = mapRenderer.worldFromCanvas(e.clientX, e.clientY, $('bigmap'));
    const p = activePos();
    if (gpsPin && Math.hypot(pos.x - gpsPin.x, pos.z - gpsPin.z) < 110) {
      gpsPin = null;
      gpsRoute = null;
      mapRenderer.drawBigMap($('bigmap'), p.x, p.z, map.places, null, null);
      showToast('GPS-метка снята', 2);
      return;
    }
    gpsPin = pos;
    gpsRoute = findRoadRoute(index, p.x, p.z, pos.x, pos.z);
    gpsTimer = 0.7;
    mapRenderer.drawBigMap($('bigmap'), p.x, p.z, map.places, gpsPin, gpsRoute);
    showToast(`GPS-метка поставлена (${Math.round(Math.hypot(pos.x - p.x, pos.z - p.z))} м)`, 3);
  });
  window.addEventListener('keyup', (e) => keys.delete(e.code));
  window.addEventListener('blur', () => keys.clear());

  function doMeleeAttack() {
    if (!player.punch()) return;
    const dmg = player.hasBat ? 55 : 28;
    const fx = Math.sin(player.heading), fz = Math.cos(player.heading);
    for (const n of npcs) {
      if (n.knockedTimer > 0) continue;
      const dx = n.x - player.x, dz = n.z - player.z;
      const d = Math.hypot(dx, dz);
      if (d < 2.3 && (dx * fx + dz * fz) / (d || 1) > 0.15) {
        const ko = n.takeHit(dmg, fx * 7, fz * 7);
        if (n.role === 'police') gameState.addWanted(1);
        if (ko) {
          const drop = 10 + Math.floor(Math.random() * 16);
          player.money += drop;
          showToast(`Нокаут! Подобрано ${drop} BYN`, 2.5);
        }
        break;
      }
    }
  }

  let mouseDown = false;
  window.addEventListener('mousedown', (e) => {
    mouseDown = true;
    if (e.button === 0 && document.pointerLockElement === canvas && !paused && !currentCar && !dialog.isOpen && !phone.isOpen && !inCutscene) {
      doMeleeAttack();
    }
  });
  window.addEventListener('mouseup', () => { mouseDown = false; });

  let camYaw = sh, camPitch = 0.25, lastMouse = 0;
  window.addEventListener('mousemove', (e) => {
    if (document.pointerLockElement !== canvas && (!mouseDown || paused || dialog.isOpen || phone.isOpen || inCutscene)) return;
    camYaw -= e.movementX * 0.0025;
    camPitch = Math.max(-0.3, Math.min(1.2, camPitch + e.movementY * 0.0025));
    lastMouse = performance.now();
  });

  function enterGame() {
    paused = false;
    $('start').classList.add('hidden');
    $('hud').classList.remove('hidden');
    $('play').textContent = 'ПРОДОЛЖИТЬ';
    try {
      const p = canvas.requestPointerLock?.();
      if (p && typeof p.catch === 'function') p.catch(() => {});
    } catch { /* fallback: управление камерой зажатой мышью */ }
  }

  let cutscenePlayed = false;
  let inCutscene = false;

  function startCutscene() {
    if (inCutscene) return;
    inCutscene = true;
    paused = true;
    $('start').classList.add('hidden');
    $('hud').classList.add('hidden');
    playToiletCutscene(renderer, () => {
      inCutscene = false;
      cutscenePlayed = true;
      $('replay-cutscene').classList.remove('hidden');
      enterGame();
    });
  }

  $('loading').classList.add('hidden');
  $('start').classList.remove('hidden');
  $('play').addEventListener('click', () => {
    if (!cutscenePlayed) startCutscene();
    else enterGame();
  });
  $('replay-cutscene').addEventListener('click', () => startCutscene());
  canvas.addEventListener('click', () => {
    if (!inCutscene && !dialog.isOpen && !phone.isOpen && $('start').classList.contains('hidden')) {
      try {
        const p = canvas.requestPointerLock?.();
        if (p && typeof p.catch === 'function') p.catch(() => {});
      } catch {}
    }
  });
  document.addEventListener('pointerlockchange', () => {
    // Если pointerLock выключили (Esc), ставим на паузу, только если игра уже была в pointerLock
    if (document.pointerLockElement !== canvas && !inCutscene && !dialog.isOpen && cutscenePlayed && !mouseDown) {
      // Esc нажат пользователем — оставляем возможность паузы по Esc в keydown
    }
  });

  let currentCar = null;
  let passengerBus = null;
  let cockpitCam = false;
  function activePos() { return currentCar ?? passengerBus ?? player; }

  function nearestBus(maxD) {
    let best = null, bd = maxD;
    for (const b of buses.buses) {
      const d = Math.hypot(b.x - player.x, b.z - player.z);
      if (d < bd) { bd = d; best = b; }
    }
    return best;
  }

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
    if (passengerBus) {
      const b = passengerBus;
      player.x = b.x - Math.cos(b.heading) * 2.6;
      player.z = b.z + Math.sin(b.heading) * 2.6;
      player.y = b.y;
      passengerBus = null;
      cockpitCam = false;
      player.setVisible(true);
      showToast('Вы вышли из автобуса', 2);
      return;
    }
    if (currentCar) {
      if (Math.abs(currentCar.speed) > 4) return;
      const c = currentCar;
      player.x = c.x + Math.cos(c.heading) * 1.9;
      player.z = c.z - Math.sin(c.heading) * 1.9;
      player.y = c.y;
      player.heading = c.heading;
      c.setDriverVisible(false);
      // Высаживаем бойцов ОПГ рядом с машиной
      let slot = 1;
      for (const n of npcs) {
        if (n.ridingWithPlayer) {
          n.ridingWithPlayer = false;
          n.x = c.x - Math.cos(c.heading) * (1.8 + slot * 0.7);
          n.z = c.z + Math.sin(c.heading) * (1.8 + slot * 0.7);
          n.y = c.y;
          slot++;
        }
      }
      currentCar = null;
      cockpitCam = false;
      player.setVisible(true);
    } else {
      const b = nearestBus(6.2);
      if (b && !b.exploded) {
        if (player.money < 1) { showToast('Нужен 1 BYN на проезд в автобусе!'); return; }
        player.money -= 1;
        passengerBus = b;
        player.setVisible(false);
        camYaw = b.heading;
        showToast(`Вы сели в ${b.modelName} (-1 BYN) • C — салон, F — выйти`, 3.5);
        return;
      }
      const c = nearestCar(4.2);
      if (c && !c.exploded) {
        if (c.isTraffic) {
          c.isTraffic = false;
          c.dispatchTarget = null;
          npcs.push(new NPC(scene, c.x + Math.cos(c.heading) * 2.1, c.z - Math.sin(c.heading) * 2.1, c.type === 'police' ? 'police' : 'civil'));
          if (c.type === 'police') gameState.addWanted(1);
        }
        c.setDriverVisible(true);
        currentCar = c;
        player.setVisible(c.isTwoWheeler);
        camYaw = c.heading;
        showToast(`${c.modelName}${c.isTwoWheeler ? '' : ` [${c.plate}]`}`, 2.5);
        // Если машина не двухколёсная — до 3 бойцов ОПГ садятся с тобой!
        if (!c.isTwoWheeler) {
          let seats = 3;
          for (const n of npcs) {
            if (n.inOPG && n.knockedTimer <= 0 && Math.hypot(n.x - c.x, n.z - c.z) < 24 && seats > 0) {
              n.ridingWithPlayer = true;
              seats--;
            }
          }
        }
      }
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
      if (cityGroup.userData.waterMaterial) {
        cityGroup.userData.waterMaterial.uniforms.uTime.value = clock.elapsedTime;
      }
      const pNow = activePos();
      trafficLights.update(clock.elapsedTime, pNow.x, pNow.z);
      trains.update(dt, currentCar, player);
      buses.update(dt, index, effects, passengerBus, (st) => {
        showToast(`Остановка: ${st.name} (F — выйти)`, 3.5);
      });
      if (passengerBus) {
        player.x = passengerBus.x;
        player.y = passengerBus.y + 0.5;
        player.z = passengerBus.z;
        player.heading = passengerBus.heading;
      }
      effects.update(dt);
      if (arrestCooldown > 0) arrestCooldown -= dt;
      if (militaryCooldown > 0) militaryCooldown -= dt;

      if (currentCar) {
        currentCar.update(dt, input, index, effects, handleCarExplosion);
        if (currentCar.isTwoWheeler) {
          // Данил стоит на самокате или сидит на велосипеде!
          player.x = currentCar.x;
          player.y = currentCar.y + (currentCar.type === 'scooter' ? 0.18 : 0.22);
          player.z = currentCar.z;
          player.heading = currentCar.heading;
          player.sync(dt, 0);
        }
      } else {
        player.update(dt, input, camYaw, index);
      }

      // Прочие машины: трафик, дым/огонь и физика столкновений
      for (const c of cars) {
        if (c !== currentCar && !c.isTraffic && (Math.abs(c.vx) + Math.abs(c.vz) > 0.01 || c.y > 0.1 || c.damage >= 55)) {
          c.update(dt, null, index, effects, handleCarExplosion);
        }
      }
      const targetPos = activePos();
      cityFeed.update(dt, npcs, (x, z) => index.nearestPlace(x, z));
      updateTrafficAI(dt, cars, currentCar, targetPos, index, scene, npcs, wanted, trafficLights, effects, handleCarExplosion);
      updateNPCSocialAndCrowd(npcs, index, targetPos.x, targetPos.z, cars, wanted, player.hp, cityFeed);
      for (const n of npcs) {
        n.update(dt, index, targetPos, wanted, trafficLights);
        if (n.hitCooldown > 0) n.hitCooldown -= dt;
        if (n.hostile && !currentCar && n.knockedTimer <= 0 && n.hitCooldown <= 0 && Math.hypot(n.x - player.x, n.z - player.z) < 1.7) {
          n.hitCooldown = 1.2;
          player.hp = Math.max(0, player.hp - 8);
          shake = 0.35;
        }
        if (n.inOPG && n.hitCooldown <= 0) {
          for (const enemy of npcs) {
            if ((enemy.hostile || (enemy.role === 'police' && wanted > 0)) && enemy.knockedTimer <= 0 && Math.hypot(enemy.x - n.x, enemy.z - n.z) < 2.2) {
              n.hitCooldown = 1.0;
              enemy.takeHit(35, (enemy.x - n.x) * 3, (enemy.z - n.z) * 3);
              break;
            }
          }
        }
      }
      resolveCollisions(cars, currentCar, npcs, player, (dv) => gameState.addWanted(dv), effects);

      // Свободная езда в стиле GTA: без штрафов ГАИ за скорость и красный свет!

      // Сброс розыска (если 18 сек рядом в 95м нет милиции и патрульных машин)
      if (wanted > 0) {
        const copNear = npcs.some((n) => (n.role === 'police' || (n.role === 'military' && wanted >= 3)) && n.knockedTimer <= 0 && Math.hypot(n.x - targetPos.x, n.z - targetPos.z) < 95)
          || cars.some((c) => c.type === 'police' && !c.exploded && Math.hypot(c.x - targetPos.x, c.z - targetPos.z) < 95);
        if (copNear) {
          wantedEscapeTimer = 0;
        } else {
          wantedEscapeTimer += dt;
          if (wantedEscapeTimer >= 18) {
            wanted = 0;
            wantedEscapeTimer = 0;
            showToast('Вы оторвались от погони ГОВД!', 3.5);
            cityFeed.addPost('Сводка ГОВД 102', 'Данил Мельник скрылся во дворах, перехват снят.', lastDistrict || 'Центр', false);
          }
        }
      } else {
        wantedEscapeTimer = 0;
      }

      // Проверка проникновения на территорию воинской части (тревога + 4★!)
      if (militaryCooldown <= 0) {
        for (const mb of MILITARY_BASES) {
          if (Math.hypot(targetPos.x - mb.x, targetPos.z - mb.z) < mb.radius - 8) {
            militaryCooldown = 14;
            if (wanted < 4) wanted = 4;
            showToast(`ТРЕВОГА! Проникновение в ${mb.name}! (4 ★)`, 4.5);
            break;
          }
        }
      }

      // Динамический пересчёт маршрута GPS от текущей позиции игрока (как в GTA!)
      if (gpsPin) {
        const distToPin = Math.hypot(targetPos.x - gpsPin.x, targetPos.z - gpsPin.z);
        if (distToPin < 14) {
          gpsPin = null;
          gpsRoute = null;
          showToast('Вы прибыли к метке GPS!', 3);
        } else {
          gpsTimer -= dt;
          if (gpsTimer <= 0) {
            gpsTimer = 0.75;
            gpsRoute = findRoadRoute(index, targetPos.x, targetPos.z, gpsPin.x, gpsPin.z);
          } else if (gpsRoute && gpsRoute.length > 0) {
            gpsRoute[0] = [targetPos.x, targetPos.z];
          }
        }
      }

      // Такси и доход от ОПГ
      taxi.update(dt, currentCar, player, (rew, nm) => {
        showToast(`Пассажир доставлен на ${nm}! +${rew} BYN`, 4);
      });
      opgTimer -= dt;
      if (opgTimer <= 0) {
        opgTimer = 25;
        const opgCount = npcs.filter((n) => n.inOPG).length;
        if (opgCount > 0) {
          const share = opgCount * 50;
          player.money += share;
          showToast(`ОПГ «Барановичи» (${opgCount} чел.) принесла долю: +${share} BYN`, 3.5);
        }
      }

      // Проверка задержания милицией (когда мент рядом, а игрок не гонит быстро)
      if (wanted > 0 && arrestCooldown <= 0 && (!currentCar || Math.abs(currentCar.speed) < 3.5)) {
        for (const n of npcs) {
          if (n.role === 'police' && n.knockedTimer <= 0 && Math.hypot(n.x - targetPos.x, n.z - targetPos.z) < 2.6) {
            dialog.openArrest(n, sendToGOVD, () => { arrestCooldown = 10; });
            break;
          }
        }
      }

      // Если у игрока закончилось HP — в больницу и на точку спавна
      if (player.hp <= 0) {
        player.hp = 100;
        player.x = sx; player.y = 0; player.z = sz;
        currentCar = null; player.setVisible(true);
        wanted = 0;
        showToast('Данил очнулся в Барановичах (100 HP)', 4);
      }

      if (currentCar && currentCar.crash > 6) {
        shake = Math.min(1, currentCar.crash / 25);
        if (currentCar.crash > 11) player.hp = Math.max(0, player.hp - Math.round((currentCar.crash - 9) * 1.4));
      }
    }

    // камера и позиция игрока/машины (учитывая высоту на мосту)
    const target = activePos();
    const baseY = target.y || 0;
    const veh = currentCar || passengerBus;
    if (veh && cockpitCam && !veh.isTwoWheeler) {
      const fx = Math.sin(veh.heading), fz = Math.cos(veh.heading);
      const rx = fz, rz = -fx;
      const seatOffX = passengerBus ? -0.45 : 0.36;
      const seatOffZ = passengerBus ? 1.4 : 0.12;
      const eyeY = baseY + (passengerBus ? 1.75 : 1.18);
      camPos.set(veh.x + rx * seatOffX + fx * seatOffZ, eyeY, veh.z + rz * seatOffX + fz * seatOffZ);
      camTarget.set(camPos.x + fx * 12, eyeY - 0.18, camPos.z + fz * 12);
    } else {
      let dist, height;
      if (veh) {
        dist = (passengerBus ? 13.5 : 8.5) + Math.abs(veh.speed) * 0.06;
        height = baseY + (passengerBus ? 2.4 : 1.6);
        if (performance.now() - lastMouse > 1500 && Math.abs(veh.speed) > 1) {
          let diff = veh.heading - camYaw;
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
    }
    if (shake > 0) {
      camPos.x += (Math.random() - 0.5) * shake; camPos.y += (Math.random() - 0.5) * shake;
      shake = Math.max(0, shake - dt * 2);
    }
    camera.position.copy(camPos);
    camera.lookAt(camTarget);

    // Тень от солнца следует за игроком
    sun.position.set(target.x - 120, 180, target.z + 90);
    sun.target.position.set(target.x, 0, target.z);

    // Ночная жизнь: реальный свет от ближайших 8 уличных фонарей и фар машины игрока
    if (timeMode === 2) {
      const lamps = cityGroup.userData.lampPositions;
      if (lamps && lamps.length) {
        const nearest = [];
        for (let i = 0; i < lamps.length; i++) {
          const lx = lamps[i][0], lz = lamps[i][1];
          const d2 = (lx - target.x) ** 2 + (lz - target.z) ** 2;
          if (d2 < 95 * 95) nearest.push({ x: lx, z: lz, d2 });
        }
        nearest.sort((a, b) => a.d2 - b.d2);
        for (let i = 0; i < streetLights.length; i++) {
          if (i < nearest.length) {
            streetLights[i].position.set(nearest[i].x, 6.8, nearest[i].z);
            streetLights[i].visible = true;
          } else {
            streetLights[i].visible = false;
          }
        }
      }
      if (veh && !veh.isTwoWheeler && !veh.exploded) {
        const fx = Math.sin(veh.heading), fz = Math.cos(veh.heading);
        headSpot.position.set(veh.x + fx * 2.1, (veh.y || 0) + 0.85, veh.z + fz * 2.1);
        headSpot.target.position.set(veh.x + fx * 22, (veh.y || 0) + 0.1, veh.z + fz * 22);
        headSpot.visible = true;
      } else {
        headSpot.visible = false;
      }
    }

    composer.render();

    // HUD
    if (!paused || dialog.isOpen) {
      const miniTarget = taxi.active
        ? { x: taxi.targetX, z: taxi.targetZ, color: '#00e676' }
        : gpsPin ? { x: gpsPin.x, z: gpsPin.z, color: '#e040fb' } : null;
      mapRenderer.drawMinimap(mini, target.x, target.z, camYaw, 1.4, miniTarget, gpsRoute);
      if (toastTimer > 0) toastTimer -= dt;
      if (bannerTimer > 0) {
        bannerTimer -= dt;
        if (bannerTimer <= 0) $('district-banner').classList.add('hidden');
      }
      hudTimer -= dt;
      if (hudTimer <= 0) {
        hudTimer = 0.2;
        const road = index.nearestRoad(target.x, target.z, 30);
        const distName = index.nearestPlace(target.x, target.z) ?? 'Центр';
        if (distName && distName !== lastDistrict) {
          lastDistrict = distName;
          $('district-banner').textContent = distName;
          $('district-banner').classList.remove('hidden');
          bannerTimer = 3.0;
        }
        $('street').textContent = road ? road.name : '';
        $('district').textContent = `${distName}, ${map.name}`;

        $('hp-bar').style.width = `${player.hp}%`;
        $('hp-bar').style.background = player.hp > 50 ? '#43a047' : player.hp > 25 ? '#fb8c00' : '#e53935';
        $('hp-text').textContent = `${player.hp} HP`;
        $('money').textContent = `${player.money} BYN`;
        $('wanted').textContent = wanted > 0 ? '★'.repeat(wanted) : '';

        const hint = $('hint');
        const pCur = activePos();
        const placeNear = places.nearest(pCur.x, pCur.z, 7.5);
        const stopNear = !currentCar && !passengerBus ? buses.nearestStop(pCur.x, pCur.z, 8.5) : null;
        const busNear = !currentCar && !passengerBus ? nearestBus(6.2) : null;
        const npcNear = !currentCar && !passengerBus ? nearestNPC(3.8) : null;
        if (toastTimer > 0) { hint.textContent = toastText; hint.classList.remove('hidden'); }
        else if (passengerBus) { hint.textContent = `${passengerBus.modelName} • C — салон • F — выйти`; hint.classList.remove('hidden'); }
        else if (currentCar && currentCar.inWater) { hint.textContent = 'Машина тонет! Жми F, чтобы выплыть!'; hint.classList.remove('hidden'); }
        else if (currentCar && !currentCar.isTwoWheeler && currentCar.fuel <= 0) { hint.textContent = 'Кончился бензин! Ищи АЗС или жми F!'; hint.classList.remove('hidden'); }
        else if (stopNear) { hint.textContent = `Остановка «${stopNear.name}» • E — автобус (1 BYN)`; hint.classList.remove('hidden'); }
        else if (busNear) { hint.textContent = `F — сесть в ${busNear.modelName} (1 BYN)`; hint.classList.remove('hidden'); }
        else if (placeNear && placeNear.kind === 'shop' && !currentCar) { hint.textContent = `E — зайти в ${placeNear.name}`; hint.classList.remove('hidden'); }
        else if (placeNear && placeNear.kind === 'sto' && currentCar) { hint.textContent = `E — заехать в ${placeNear.name}`; hint.classList.remove('hidden'); }
        else if (placeNear && placeNear.kind === 'azs') { hint.textContent = `E — заправиться на ${placeNear.name}`; hint.classList.remove('hidden'); }
        else if (npcNear && !dialog.isOpen) { hint.textContent = `E — поговорить с ${npcNear.name}`; hint.classList.remove('hidden'); }
        else if (!currentCar && nearestCar(4)) { hint.textContent = 'Нажми F, чтобы сесть'; hint.classList.remove('hidden'); }
        else if (currentCar && Math.abs(currentCar.speed) <= 3 && performance.now() % 8000 < 2500) { hint.textContent = 'F — выйти / слезть'; hint.classList.remove('hidden'); }
        else hint.classList.add('hidden');
      }
      $('speed').classList.toggle('hidden', !currentCar);
      if (currentCar) {
        $('speed-value').textContent = Math.round(Math.abs(currentCar.speed) * 3.6);
        $('gear-badge').textContent = currentCar.isTwoWheeler ? 'E' : currentCar.gear;
        $('fuel-text').textContent = currentCar.isTwoWheeler
          ? `${currentCar.modelName} • Электро / Педали`
          : `${currentCar.modelName} [${currentCar.plate}] • Бензин: ${Math.round(currentCar.fuel)}%`;
        const rpmPct = Math.min(100, Math.max(10, Math.round((currentCar.rpm / 7000) * 100)));
        $('rpm-bar').style.width = `${rpmPct}%`;
        $('rpm-bar').style.background = rpmPct > 85 ? '#ff1744' : rpmPct > 65 ? '#ffd600' : '#8bc34a';
      }
    }
  }
  frame();
}

main().catch((err) => {
  console.error(err);
  $('loading-text').textContent = 'Ошибка: ' + err.message;
});
