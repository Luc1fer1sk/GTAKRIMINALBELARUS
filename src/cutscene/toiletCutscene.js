// Кинематографичная 3D кат-сцена: Данил Мельник падает головой в унитаз (PBR, реальные тени, пропсы, брызги)
import * as THREE from 'three';
import { buildDanilMesh } from '../entities/player.js';

function makeTileTextures(colorA, colorB, lines = 8, grunge = true) {
  const c = document.createElement('canvas');
  c.width = 512; c.height = 512;
  const g = c.getContext('2d');
  g.fillStyle = colorA;
  g.fillRect(0, 0, 512, 512);

  if (grunge) {
    for (let i = 0; i < 2400; i++) {
      g.fillStyle = i % 2 === 0 ? 'rgba(0,0,0,0.035)' : 'rgba(255,255,255,0.03)';
      g.fillRect((i * 73) % 512, (i * 41) % 512, 4, 4);
    }
  }

  const step = 512 / lines;
  g.strokeStyle = colorB;
  g.lineWidth = 4;
  for (let i = 0; i <= lines; i++) {
    g.beginPath(); g.moveTo(i * step, 0); g.lineTo(i * step, 512); g.stroke();
    g.beginPath(); g.moveTo(0, i * step); g.lineTo(512, i * step); g.stroke();
  }

  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.repeat.set(3, 3);
  t.colorSpace = THREE.SRGBColorSpace;
  t.anisotropy = 8;
  return t;
}

function createAudio() {
  try {
    const ctx = new (window.AudioContext || window.webkitAudioContext)();
    return {
      ctx,
      hum() {
        // Гул люминесцентной лампы
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'sawtooth';
        o.frequency.setValueAtTime(100, ctx.currentTime);
        g.gain.setValueAtTime(0.015, ctx.currentTime);
        o.connect(g).connect(ctx.destination);
        o.start();
        return o;
      },
      bassDrop() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'sine';
        o.frequency.setValueAtTime(120, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(28, ctx.currentTime + 2.5);
        g.gain.setValueAtTime(0.5, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 2.7);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 2.8);
      },
      thud() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'triangle';
        o.frequency.setValueAtTime(150, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(26, ctx.currentTime + 0.4);
        g.gain.setValueAtTime(0.8, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.45);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 0.5);
      },
      splash() {
        const buf = ctx.createBuffer(1, ctx.sampleRate * 0.55, ctx.sampleRate);
        const data = buf.getChannelData(0);
        for (let i = 0; i < data.length; i++) {
          data[i] = (Math.random() * 2 - 1) * Math.exp(-i / (ctx.sampleRate * 0.16));
        }
        const src = ctx.createBufferSource();
        src.buffer = buf;
        const filt = ctx.createBiquadFilter();
        filt.type = 'bandpass';
        filt.frequency.setValueAtTime(720, ctx.currentTime);
        const g = ctx.createGain();
        g.gain.value = 0.75;
        src.connect(filt).connect(g).connect(ctx.destination);
        src.start();
      },
      slip() {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = 'sawtooth';
        o.frequency.setValueAtTime(280, ctx.currentTime);
        o.frequency.exponentialRampToValueAtTime(840, ctx.currentTime + 0.25);
        g.gain.setValueAtTime(0.14, ctx.currentTime);
        g.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.3);
        o.connect(g).connect(ctx.destination);
        o.start();
        o.stop(ctx.currentTime + 0.32);
      },
      close() { ctx.close().catch(() => {}); },
    };
  } catch {
    return { hum() { return null; }, bassDrop() {}, thud() {}, splash() {}, slip() {}, close() {} };
  }
}

export function playToiletCutscene(renderer, onFinish) {
  const prevShadows = renderer.shadowMap.enabled;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x060a08);
  scene.fog = new THREE.Fog(0x060a08, 3.5, 11);

  const camera = new THREE.PerspectiveCamera(44, window.innerWidth / window.innerHeight, 0.1, 30);

  // Кинематографичное освещение с реальными тенями
  scene.add(new THREE.HemisphereLight(0xb2d8c8, 0x1a221d, 0.48));
  const lamp = new THREE.PointLight(0xd9fff0, 7.5, 14, 1.3);
  lamp.position.set(0, 3.02, -0.4);
  lamp.castShadow = true;
  lamp.shadow.mapSize.set(1024, 1024);
  lamp.shadow.bias = -0.001;
  scene.add(lamp);

  // Контровой драматичный свет из кабинки
  const rimLight = new THREE.SpotLight(0x80deea, 4.0, 9, Math.PI / 4, 0.6);
  rimLight.position.set(0, 2.8, -2.6);
  rimLight.target.position.set(0, 0.6, -1.6);
  scene.add(rimLight, rimLight.target);

  // Объёмный конус света под лампой
  const coneGeo = new THREE.ConeGeometry(2.3, 3.1, 24, 1, true);
  const coneMat = new THREE.MeshBasicMaterial({
    color: 0xc8ffe8, transparent: true, opacity: 0.045, side: THREE.DoubleSide, depthWrite: false,
  });
  const lightCone = new THREE.Mesh(coneGeo, coneMat);
  lightCone.position.set(0, 1.55, -0.4);
  scene.add(lightCone);

  // Пол: мокрая глянцевая плитка с clearcoat
  const floorTex = makeTileTextures('#7c8882', '#3d4742', 8);
  const floor = new THREE.Mesh(
    new THREE.PlaneGeometry(5.2, 6.8),
    new THREE.MeshPhysicalMaterial({
      map: floorTex, roughness: 0.18, metalness: 0.08, clearcoat: 0.9, clearcoatRoughness: 0.15,
    })
  );
  floor.rotation.x = -Math.PI / 2;
  floor.receiveShadow = true;
  scene.add(floor);

  // Стены: зелёная масляная краска снизу, белая плитка сверху, плинтус
  const wallTopTex = makeTileTextures('#cfd6d1', '#8b948e', 8);
  const wallTopMat = new THREE.MeshStandardMaterial({ map: wallTopTex, roughness: 0.45 });
  const wallBotMat = new THREE.MeshStandardMaterial({ color: 0x2f5c43, roughness: 0.55 });
  const addWall = (w, h, x, z, ry) => {
    const g = new THREE.Group();
    const bot = new THREE.Mesh(new THREE.PlaneGeometry(w, 1.45), wallBotMat);
    bot.position.y = 0.725;
    bot.receiveShadow = true;
    const top = new THREE.Mesh(new THREE.PlaneGeometry(w, h - 1.45), wallTopMat);
    top.position.y = 1.45 + (h - 1.45) / 2;
    top.receiveShadow = true;
    g.add(bot, top);
    g.position.set(x, 0, z);
    g.rotation.y = ry;
    scene.add(g);
  };
  addWall(5.2, 3.4, 0, -3.2, 0);
  addWall(5.2, 3.4, 0, 3.4, Math.PI);
  addWall(6.8, 3.4, -2.5, 0.1, Math.PI / 2);
  addWall(6.8, 3.4, 2.5, 0.1, -Math.PI / 2);

  const ceil = new THREE.Mesh(new THREE.PlaneGeometry(5.2, 6.8), new THREE.MeshStandardMaterial({ color: 0x454a47, roughness: 0.9 }));
  ceil.rotation.x = Math.PI / 2; ceil.position.y = 3.4;
  scene.add(ceil);

  // Плафон люминесцентной лампы
  const lampHousing = new THREE.Mesh(new THREE.BoxGeometry(1.5, 0.07, 0.22), new THREE.MeshLambertMaterial({ color: 0x909492 }));
  lampHousing.position.set(0, 3.36, -0.4);
  const lampTube = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.035, 1.38, 10), new THREE.MeshBasicMaterial({ color: 0xe6fff5 }));
  lampTube.rotation.z = Math.PI / 2;
  lampTube.position.set(0, 3.30, -0.4);
  scene.add(lampHousing, lampTube);

  // Детализированный унитаз с бачком, кнопкой смыва, трубой и водой
  const porc = new THREE.MeshPhysicalMaterial({ color: 0xf7f9fb, roughness: 0.12, clearcoat: 1.0 });
  const chrome = new THREE.MeshStandardMaterial({ color: 0xdce2e8, metalness: 0.9, roughness: 0.15 });
  const toilet = new THREE.Group();
  const base = new THREE.Mesh(new THREE.CylinderGeometry(0.19, 0.23, 0.20, 18), porc);
  base.position.set(0, 0.10, 0.15);
  const bowl = new THREE.Mesh(new THREE.CylinderGeometry(0.33, 0.20, 0.30, 20), porc);
  bowl.position.set(0, 0.32, 0.15); bowl.castShadow = true; bowl.receiveShadow = true;
  const bowlWater = new THREE.Mesh(new THREE.CircleGeometry(0.24, 18), new THREE.MeshPhysicalMaterial({ color: 0x4fc3f7, roughness: 0.05, clearcoat: 1.0 }));
  bowlWater.rotation.x = -Math.PI / 2; bowlWater.position.set(0, 0.43, 0.15);
  const seat = new THREE.Mesh(new THREE.TorusGeometry(0.27, 0.048, 10, 22), porc);
  seat.rotation.x = Math.PI / 2; seat.position.set(0, 0.48, 0.15);
  const tank = new THREE.Mesh(new THREE.BoxGeometry(0.46, 0.56, 0.22), porc);
  tank.position.set(0, 0.72, -0.25); tank.castShadow = true;
  const flushBtn = new THREE.Mesh(new THREE.CylinderGeometry(0.035, 0.035, 0.03, 12), chrome);
  flushBtn.position.set(0, 1.01, -0.25);
  const pipe = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 1.2, 10), new THREE.MeshStandardMaterial({ color: 0x5c6266, roughness: 0.6 }));
  pipe.position.set(0.38, 0.6, -0.35);
  toilet.add(base, bowl, bowlWater, seat, tank, flushBtn, pipe);
  toilet.position.set(0, 0, -2.35);
  scene.add(toilet);

  // Кабинка с дверью, ручкой и рулоном туалетной бумаги
  const stallMat = new THREE.MeshStandardMaterial({ color: 0x8f9893, roughness: 0.6 });
  const pL = new THREE.Mesh(new THREE.BoxGeometry(0.06, 2.15, 1.8), stallMat);
  pL.position.set(-1.55, 1.08, -2.15); pL.castShadow = true;
  const pR = new THREE.Mesh(new THREE.BoxGeometry(0.06, 2.15, 1.8), stallMat);
  pR.position.set(1.55, 1.08, -2.15); pR.castShadow = true;
  const door = new THREE.Mesh(new THREE.BoxGeometry(0.95, 2.02, 0.05), stallMat);
  door.position.set(-1.12, 1.05, -0.85); door.rotation.y = 1.25; door.castShadow = true;
  const tpRoll = new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.07, 0.12, 14), new THREE.MeshLambertMaterial({ color: 0xffffff }));
  tpRoll.rotation.z = Math.PI / 2;
  tpRoll.position.set(1.46, 0.78, -2.0);
  scene.add(pL, pR, door, tpRoll);

  // Раковина, кран, сифон, зеркало и капающая вода
  const sink = new THREE.Mesh(new THREE.BoxGeometry(0.54, 0.20, 0.68), porc);
  sink.position.set(-2.18, 0.90, 0.35); sink.castShadow = true;
  const tap = new THREE.Mesh(new THREE.CylinderGeometry(0.02, 0.025, 0.22, 8), chrome);
  tap.position.set(-2.36, 1.08, 0.35);
  const siphon = new THREE.Mesh(new THREE.CylinderGeometry(0.03, 0.03, 0.78, 8), chrome);
  siphon.position.set(-2.22, 0.42, 0.35);
  const mirror = new THREE.Mesh(new THREE.BoxGeometry(0.04, 1.05, 0.75), new THREE.MeshStandardMaterial({ color: 0xa7c4d6, metalness: 0.92, roughness: 0.06 }));
  mirror.position.set(-2.47, 1.62, 0.35);
  const sinkDrop = new THREE.Mesh(new THREE.SphereGeometry(0.018, 6, 6), new THREE.MeshBasicMaterial({ color: 0x81d4fa }));
  sinkDrop.position.set(-2.28, 1.04, 0.35);
  scene.add(sink, tap, siphon, mirror, sinkDrop);

  // Блестящая лужа перед унитазом + жёлтая табличка «ОСТОРОЖНО, МОКРЫЙ ПОЛ»
  const puddle = new THREE.Mesh(
    new THREE.CircleGeometry(0.92, 28),
    new THREE.MeshPhysicalMaterial({ color: 0x5c9fb5, roughness: 0.03, metalness: 0.1, clearcoat: 1.0, transparent: true, opacity: 0.74 })
  );
  puddle.rotation.x = -Math.PI / 2;
  puddle.scale.set(1.25, 0.92, 1);
  puddle.position.set(0.0, 0.016, -1.42);
  scene.add(puddle);

  const wetSign = new THREE.Mesh(new THREE.BoxGeometry(0.32, 0.55, 0.04), new THREE.MeshStandardMaterial({ color: 0xfbc02d, roughness: 0.5 }));
  wetSign.position.set(1.15, 0.27, -0.75);
  wetSign.rotation.set(-0.2, -0.5, 0);
  wetSign.castShadow = true;
  scene.add(wetSign);

  // Пылинки в луче лампы
  const dustPts = [];
  for (let i = 0; i < 90; i++) {
    dustPts.push((Math.random() - 0.5) * 4, 0.3 + Math.random() * 2.8, -2.5 + Math.random() * 5);
  }
  const dustGeo = new THREE.BufferGeometry();
  dustGeo.setAttribute('position', new THREE.Float32BufferAttribute(dustPts, 3));
  const dust = new THREE.Points(dustGeo, new THREE.PointsMaterial({ color: 0xd9fff0, size: 0.025, transparent: true, opacity: 0.45 }));
  scene.add(dust);

  // 3D-брызги воды из унитаза (36 капель)
  const drops = [];
  const dropGeo = new THREE.SphereGeometry(0.038, 8, 8);
  const dropMat = new THREE.MeshPhysicalMaterial({ color: 0x81d4fa, roughness: 0.1, clearcoat: 1.0 });
  for (let i = 0; i < 36; i++) {
    const m = new THREE.Mesh(dropGeo, dropMat);
    m.visible = false;
    scene.add(m);
    drops.push({ m, vx: 0, vy: 0, vz: 0 });
  }

  // Данил Мельник (включаем тени для всех частей тела)
  const danil = buildDanilMesh();
  danil.traverse((obj) => { if (obj.isMesh) { obj.castShadow = true; obj.receiveShadow = true; } });
  danil.rotation.y = Math.PI;
  danil.position.set(0, 0, 1.35);
  scene.add(danil);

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
  const humOsc = audio.hum();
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
    if (humOsc) try { humOsc.stop(); } catch {}
    audio.close();
    renderer.shadowMap.enabled = prevShadows;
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

    // Капающая вода из крана
    const dropCycle = (t * 1.1) % 1;
    sinkDrop.position.y = 1.04 - dropCycle * dropCycle * 0.14;
    dust.rotation.y += dt * 0.04;

    // Мигание лампы
    const flicker = (t > 2.3 && t < 3.8 && Math.sin(t * 60) > 0.25) ? 1.2 : 7.5;
    lamp.intensity = flicker;
    lampTube.material.color.setHex(flicker < 2 ? 0x33443a : 0xe6fff5);

    const { legL, legR, armL, armR, head } = danil.userData;

    if (t < 2.6) {
      // Фаза 1: Кинематографичный проход с ручной камерой
      sub.textContent = t < 1.3
        ? 'Барановичи. 10:47 утра...'
        : 'Данил Мельник зашёл в туалет. Пол ещё не высох...';
      const p = t / 2.6;
      danil.position.z = 1.35 - p * 2.65;
      const walk = Math.sin(t * 7.5) * 0.55;
      legL.rotation.x = walk; legR.rotation.x = -walk;
      armL.rotation.x = -walk; armR.rotation.x = walk;

      const bob = Math.sin(t * 7.5) * 0.025;
      camera.fov = 44;
      camera.updateProjectionMatrix();
      camera.position.set(0.95 - p * 0.25, 1.52 + bob, 2.05 - p * 2.15);
      camera.lookAt(0, 1.15, danil.position.z - 0.5);
    } else if (t < 3.8) {
      // Фаза 2: Резкий крупный план — нога едет по луже!
      if (!slipped) {
        slipped = true;
        audio.slip();
        audio.bassDrop();
      }
      sub.textContent = 'ТВОЮ Ж МАТЬ!.. ТОЛЬКО НЕ ТУДА!..';
      const p = (t - 2.6) / 1.2;
      danil.position.z = -1.3 - p * 0.35;
      danil.position.y = p * 0.25;
      danil.rotation.x = -p * 0.45;
      legR.rotation.x = p * 0.9;
      armL.rotation.x = -p * 1.4;
      armR.rotation.x = -p * 1.4;
      head.rotation.x = 0.25;

      camera.fov = 38;
      camera.updateProjectionMatrix();
      camera.position.set(0.85, 0.72, -2.05);
      camera.lookAt(0, 0.85, danil.position.z);
    } else if (t < 7.4) {
      // Фаза 3: ДРАМАТИЧЕСКИЙ SLOW-MOTION ПОЛЁТ ГОЛОВОЙ В УНИТАЗ
      sub.textContent = 'В этот момент жизнь пронеслась перед глазами...';
      const p = (t - 3.8) / 3.6;
      const ease = 1 - Math.pow(1 - p, 2);
      danil.position.y = 0.25 + Math.sin(p * Math.PI * 0.85) * 0.65 + p * 0.85;
      danil.position.z = -1.65 - ease * 0.45;
      danil.rotation.x = -0.45 - ease * 2.15;
      legL.rotation.x = 0.25;
      legR.rotation.x = -0.25;
      armL.rotation.x = -1.6;
      armR.rotation.x = -1.6;

      camera.fov = 48;
      camera.updateProjectionMatrix();
      const ang = 0.75 - p * 1.65;
      camera.position.set(Math.sin(ang) * 1.18, 1.05 + p * 0.4, -1.85 + Math.cos(ang) * 1.25);
      camera.lookAt(0, 0.85, -2.15);
    } else if (t < 11.2) {
      // Фаза 4: ВСПЛЕСК! Голова в унитазе, ноги болтаются в воздухе!
      if (!thudded) {
        thudded = true;
        audio.thud();
        audio.splash();
        title.textContent = 'ПОТРАЧЕНО В УНИТАЗЕ';
        title.classList.remove('hidden');
        titleSub.classList.remove('hidden');
        for (const d of drops) {
          d.m.visible = true;
          d.m.position.set(0, 0.55, -2.20);
          d.vx = (Math.random() - 0.5) * 2.8;
          d.vy = 2.2 + Math.random() * 2.6;
          d.vz = (Math.random() - 0.5) * 2.8;
        }
      }
      sub.textContent = '';
      danil.position.set(0, 2.12, -2.02);
      danil.rotation.x = -Math.PI + 0.18;
      legL.rotation.x = -0.12 + Math.sin(t * 14) * 0.14;
      legR.rotation.x = 0.12 - Math.sin(t * 14) * 0.14;

      for (const d of drops) {
        d.vy -= 9.8 * dt;
        d.m.position.x += d.vx * dt;
        d.m.position.y = Math.max(0.02, d.m.position.y + d.vy * dt);
        d.m.position.z += d.vz * dt;
      }

      const shake = Math.max(0, 1 - (t - 7.4) * 2.5) * 0.09;
      camera.fov = 46;
      camera.updateProjectionMatrix();
      camera.position.set(
        1.05 + (Math.random() - 0.5) * shake,
        1.45 + (t - 7.4) * 0.12 + (Math.random() - 0.5) * shake,
        -0.85
      );
      camera.lookAt(0, 0.95, -2.18);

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
