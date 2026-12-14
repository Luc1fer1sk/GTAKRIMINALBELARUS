// Очень драматичная 3D кат-сцена: Данил Мельник падает в туалете
import * as THREE from 'three';
import { buildDanilMesh } from '../entities/player.js';

function makeTileTexture(colorA, colorB, lines = 8) {
  const c = document.createElement('canvas');
  c.width = 256; c.height = 256;
  const g = c.getContext('2d');
  g.fillStyle = colorA;
  g.fillRect(0, 0, 256, 256);
  const step = 256 / lines;
  g.strokeStyle = colorB;
  g.lineWidth = 3;
  for (let i = 0; i <= lines; i++) {
    g.beginPath(); g.moveTo(i * step, 0); g.lineTo(i * step, 256); g.stroke();
    g.beginPath(); g.moveTo(0, i * step); g.lineTo(256, i * step); g.stroke();
  }
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(3, 3);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

// Простой синтезатор драматичных звуков через Web Audio API
function createAudio() {
  try {
    const ctx = new (window.AudioContext || window.webkitAudioContext)();
    return {
      ctx,
      bassDrop() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'sine';
        o.frequency.setValueAtTime(110, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(32, ctx.currentTime + 2.2);
        g.gain.setValueAtTime(0.45, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 2.4);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 2.5);
      },
      thud() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'triangle';
        o.frequency.setValueAtTime(140, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(28, ctx.currentTime + 0.35);
        g.gain.setValueAtTime(0.75, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.45);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 0.5);
      },
      slip() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'sawtooth';
        o.frequency.setValueAtTime(260, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(780, ctx.currentTime + 0.25);
        g.gain.setValueAtTime(0.14, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.3);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 0.32);
      },
      close() { ctx.close().catch(() => {}); },
    };
  } catch {
    return { bassDrop() {}, thud() {}, slip() {}, close() {} };
  }
}

export function playToiletCutscene(renderer, onFinish) {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x0b100d);
  scene.fog = new THREE.Fog(0x0b100d, 3, 12);

  const camera = new THREE.PerspectiveCamera(52, window.innerWidth / window.innerHeight, 0.1, 30);

  // Свет: мигающая лампа сверху + тусклый зелёный отсвет
  scene.add(new THREE.AmbientLight(0x88998e, 0.55));
  const lamp = new THREE.PointLight(0xd9f5e5, 4.5, 14, 1.4);
  lamp.position.set(0, 3.05, 0.2);
  lamp.castShadow = true;
  scene.add(lamp);

  // Комната туалета (4.4 x 3.3 x 6.0 м)
  const floorTex = makeTileTexture('#8a9690', '#55605b', 6);
  const wallTex = makeTileTexture('#3b6e52', '#264a36', 6);
  const floor = new THREE.Mesh(
    new THREE.PlaneGeometry(4.6, 6.2),
    new THREE.MeshStandardMaterial({ map: floorTex, roughness: 0.25, metalness: 0.1 })
  );
  floor.rotation.x = -Math.PI / 2;
  floor.receiveShadow = true;
  scene.add(floor);

  const wallMat = new THREE.MeshStandardMaterial({ map: wallTex, roughness: 0.55 });
  const addWall = (w, h, x, y, z, ry) => {
    const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), wallMat);
    m.position.set(x, y, z);
    m.rotation.y = ry;
    m.receiveShadow = true;
    scene.add(m);
  };
  addWall(4.6, 3.3, 0, 1.65, -3.1, 0);
  addWall(4.6, 3.3, 0, 1.65, 3.1, Math.PI);
  addWall(6.2, 3.3, -2.3, 1.65, 0, Math.PI / 2);
  addWall(6.2, 3.3, 2.3, 1.65, 0, -Math.PI / 2);

  // Потолок и лампа
  const ceil = new THREE.Mesh(new THREE.PlaneGeometry(4.6, 6.2), new THREE.MeshLambertMaterial({ color: 0x626864 }));
  ceil.rotation.x = Math.PI / 2; ceil.position.y = 3.3;
  scene.add(ceil);
  const lampTube = new THREE.Mesh(new THREE.BoxGeometry(1.4, 0.08, 0.16), new THREE.MeshBasicMaterial({ color: 0xe6fff0 }));
  lampTube.position.set(0, 3.24, 0.2);
  scene.add(lampTube);

  // Унитаз и кабинка в глубине (-z)
  const porc = new THREE.MeshStandardMaterial({ color: 0xf4f6f8, roughness: 0.2 });
  const toilet = new THREE.Group();
  const bowl = new THREE.Mesh(new THREE.CylinderGeometry(0.24, 0.17, 0.44, 14), porc);
  bowl.position.set(0, 0.22, 0); bowl.castShadow = true;
  const seat = new THREE.Mesh(new THREE.TorusGeometry(0.20, 0.045, 8, 16), porc);
  seat.rotation.x = Math.PI / 2; seat.position.set(0, 0.45, 0.02);
  const tank = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.48, 0.22), porc);
  tank.position.set(0, 0.68, -0.22); tank.castShadow = true;
  toilet.add(bowl, seat, tank);
  toilet.position.set(0, 0, -2.45);
  scene.add(toilet);

  // Перегородки кабинки
  const stallMat = new THREE.MeshLambertMaterial({ color: 0x9aa39e });
  const pL = new THREE.Mesh(new THREE.BoxGeometry(0.07, 2.1, 1.5), stallMat);
  pL.position.set(-0.95, 1.05, -2.25);
  const pR = new THREE.Mesh(new THREE.BoxGeometry(0.07, 2.1, 1.5), stallMat);
  pR.position.set(0.95, 1.05, -2.25);
  const door = new THREE.Mesh(new THREE.BoxGeometry(0.9, 2.0, 0.06), stallMat);
  door.position.set(-0.55, 1.05, -1.15);
  door.rotation.y = 0.75; // приоткрыта
  scene.add(pL, pR, door);

  // Раковина слева
  const sink = new THREE.Mesh(new THREE.BoxGeometry(0.5, 0.22, 0.65), porc);
  sink.position.set(-2.0, 0.9, 0.4);
  const mirror = new THREE.Mesh(new THREE.BoxGeometry(0.04, 0.9, 0.7), new THREE.MeshStandardMaterial({ color: 0x9eb8c7, metalness: 0.85, roughness: 0.15 }));
  mirror.position.set(-2.27, 1.6, 0.4);
  scene.add(sink, mirror);

  // Коварная большая лужа на полу!
  const puddle = new THREE.Mesh(
    new THREE.CircleGeometry(0.85, 24),
    new THREE.MeshStandardMaterial({ color: 0x73a9b8, roughness: 0.05, metalness: 0.75, transparent: true, opacity: 0.78 })
  );
  puddle.rotation.x = -Math.PI / 2;
  puddle.scale.set(1.25, 0.9, 1);
  puddle.position.set(0.05, 0.015, -0.35);
  scene.add(puddle);

  // Данил Мельник!
  const danil = buildDanilMesh();
  danil.rotation.y = Math.PI; // идёт вглубь комнаты (к -z)
  danil.position.set(0, 0, 1.6);
  scene.add(danil);

  // Элементы UI
  const overlay = document.getElementById('cutscene');
  const sub = document.getElementById('cutscene-sub');
  const title = document.getElementById('cutscene-title');
  const titleSub = document.getElementById('cutscene-titlesub');
  const fade = document.getElementById('cutscene-fade');
  overlay.classList.remove('hidden');
  title.classList.add('hidden');
  titleSub.classList.add('hidden');
  fade.style.opacity = '0';

  const audio = createAudio();
  let t = 0;
  let slipped = false;
  let thudded = false;
  let finished = false;
  let rafId = 0;
  const clock = new THREE.Clock();

  const onResize = () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
  };
  window.addEventListener('resize', onResize);

  function cleanup() {
    if (finished) return;
    finished = true;
    cancelAnimationFrame(rafId);
    window.removeEventListener('keydown', onKey);
    window.removeEventListener('resize', onResize);
    overlay.classList.add('hidden');
    audio.close();
    onFinish();
  }

  const onKey = (e) => {
    if (e.code === 'Space' || e.code === 'Enter' || e.code === 'Escape') {
      e.preventDefault();
      cleanup();
    }
  };
  window.addEventListener('keydown', onKey);

  function animate() {
    if (finished) return;
    rafId = requestAnimationFrame(animate);
    const dt = Math.min(clock.getDelta(), 0.05);
    t += dt;

    // Мигание лампы
    const flicker = (t > 2.3 && t < 3.6 && Math.sin(t * 55) > 0.2) ? 0.8 : 4.5;
    lamp.intensity = flicker;
    lampTube.material.color.setHex(flicker < 1.5 ? 0x33443a : 0xe6fff0);

    const { legL, legR, armL, armR, head } = danil.userData;

    if (t < 2.6) {
      // Фаза 1: Данил уверенно идёт по туалету
      sub.textContent = t < 1.4
        ? 'Барановичи. 10:47 утра...'
        : 'Данил Мельник зашёл в туалет. Пол ещё не высох...';
      const p = t / 2.6;
      danil.position.z = 1.6 - p * 1.65;
      const walk = Math.sin(t * 7.5) * 0.55;
      legL.rotation.x = walk; legR.rotation.x = -walk;
      armL.rotation.x = -walk; armR.rotation.x = walk;

      camera.position.set(1.15 - p * 0.35, 1.55, 2.3 - p * 1.1);
      camera.lookAt(0, 1.25, danil.position.z);
    } else if (t < 3.8) {
      // Фаза 2: Нога наступает на лужу!
      if (!slipped) {
        slipped = true;
        audio.slip();
        audio.bassDrop();
      }
      sub.textContent = 'ТВОЮ Ж МАТЬ!..';
      const p = (t - 2.6) / 1.2;
      danil.position.z = -0.05 - p * 0.2;
      danil.position.y = p * 0.18;
      danil.rotation.x = p * 0.32; // начинает валиться назад!
      legR.rotation.x = -p * 1.1; // правая нога улетает вперёд
      armL.rotation.z = p * 1.3;
      armR.rotation.z = -p * 1.3;

      camera.position.set(1.25, 0.55 + p * 0.4, -0.9);
      camera.lookAt(0, 0.65, danil.position.z);
    } else if (t < 7.6) {
      // Фаза 3: ДРАМАТИЧЕСКИЙ SLOW-MOTION ОБЛЁТ!
      sub.textContent = 'В этот момент жизнь пронеслась перед глазами...';
      const p = (t - 3.8) / 3.8;
      const ease = 1 - Math.pow(1 - p, 2);
      danil.position.y = 0.18 + Math.sin(p * Math.PI) * 0.55 - p * 0.05;
      danil.position.z = -0.25 - p * 0.15;
      danil.rotation.x = 0.32 + ease * (Math.PI / 2 - 0.18); // падает на спину (вперёд по локальной оси, назад по миру)
      legL.rotation.x = -0.5 - Math.sin(p * 3) * 0.2;
      legR.rotation.x = -1.1 + p * 0.4;
      armL.rotation.z = 1.3 + Math.sin(p * 4) * 0.25;
      armR.rotation.z = -1.3 - Math.sin(p * 4) * 0.25;
      head.rotation.x = -0.35;

      // Камера драматично облетает падающего Данила
      const ang = -0.8 + p * 2.5;
      camera.position.set(Math.sin(ang) * 1.9, 1.35 - p * 0.55, danil.position.z + Math.cos(ang) * 1.9);
      camera.lookAt(0, 0.75 - p * 0.35, danil.position.z);
    } else if (t < 11.2) {
      // Фаза 4: Глухой удар и «ПОДСКОЛЬЗНУЛСЯ»
      if (!thudded) {
        thudded = true;
        audio.thud();
        title.classList.remove('hidden');
        titleSub.classList.remove('hidden');
      }
      sub.textContent = '';
      danil.position.set(0, 0.16, -0.4);
      danil.rotation.x = Math.PI / 2 + 0.04;
      legL.rotation.x = -0.15; legR.rotation.x = -0.25;
      armL.rotation.z = 0.9; armR.rotation.z = -1.0;

      // Лёгкая тряска камеры сразу после удара
      const shake = Math.max(0, 1 - (t - 7.6) * 2.5) * 0.08;
      camera.position.set(
        0.9 + (Math.random() - 0.5) * shake,
        1.9 + (t - 7.6) * 0.25 + (Math.random() - 0.5) * shake,
        -1.2
      );
      camera.lookAt(0, 0.2, -0.4);

      if (t > 10.1) {
        fade.style.opacity = String(Math.min(1, (t - 10.1) / 1.0));
      }
    } else {
      cleanup();
      return;
    }

    renderer.render(scene, camera);
  }

  animate();
}
