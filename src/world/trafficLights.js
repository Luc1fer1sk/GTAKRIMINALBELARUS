// 3D-светофоры, дорожные знаки (Пешеходный переход / Главная / 60) и зебры, выровненные строго по дорогам
import * as THREE from 'three';

function makeSignTexture(kind) {
  const c = document.createElement('canvas');
  c.width = 128; c.height = 128;
  const g = c.getContext('2d');
  if (kind === 'ped') {
    g.fillStyle = '#0d47a1';
    g.fillRect(0, 0, 128, 128);
    g.strokeStyle = '#ffffff';
    g.lineWidth = 5;
    g.strokeRect(4, 4, 120, 120);
    g.fillStyle = '#ffffff';
    g.beginPath(); g.moveTo(64, 18); g.lineTo(112, 108); g.lineTo(16, 108); g.closePath(); g.fill();
    g.fillStyle = '#111';
    g.fillRect(58, 42, 12, 34); // силуэт пешехода
    g.beginPath(); g.arc(64, 34, 7, 0, Math.PI * 2); g.fill();
    for (let x = 28; x <= 90; x += 16) g.fillRect(x, 86, 10, 16);
  } else if (kind === 'main') {
    g.fillStyle = '#ffffff';
    g.fillRect(0, 0, 128, 128);
    g.fillStyle = '#fbc02d';
    g.fillRect(18, 18, 92, 92);
    g.strokeStyle = '#111111';
    g.lineWidth = 4;
    g.strokeRect(2, 2, 124, 124);
  } else {
    g.fillStyle = '#ffffff';
    g.beginPath(); g.arc(64, 64, 60, 0, Math.PI * 2); g.fill();
    g.strokeStyle = '#d32f2f';
    g.lineWidth = 12;
    g.beginPath(); g.arc(64, 64, 54, 0, Math.PI * 2); g.stroke();
    g.fillStyle = '#111111';
    g.font = 'bold 48px Segoe UI, Arial';
    g.textAlign = 'center';
    g.textBaseline = 'middle';
    g.fillText('60', 64, 66);
  }
  const t = new THREE.CanvasTexture(c);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export class TrafficLights {
  constructor(scene, index) {
    this.intersections = [];

    const nodeRoads = new Map();
    for (const s of index.segs) {
      if (s.code > 2 || s.bridge) continue;
      for (const isEnd of [false, true]) {
        const x = isEnd ? s.x1 : s.x0;
        const z = isEnd ? s.z1 : s.z0;
        if (Math.hypot(x, z) > 1350) continue;
        const ox = isEnd ? s.x0 : s.x1;
        const oz = isEnd ? s.z0 : s.z1;
        const dx = ox - x, dz = oz - z;
        const len = Math.hypot(dx, dz);
        if (len < 6) continue;
        const k = `${Math.round(x / 3) * 3}_${Math.round(z / 3) * 3}`;
        let set = nodeRoads.get(k);
        if (!set) { set = { x, z, arms: [] }; nodeRoads.set(k, set); }
        set.arms.push({ ux: dx / len, uz: dz / len, width: s.width });
      }
    }

    const poleGeo = new THREE.CylinderGeometry(0.08, 0.11, 5.4, 8);
    poleGeo.translate(0, 2.7, 0);
    const armGeo = new THREE.CylinderGeometry(0.05, 0.06, 2.4, 6);
    armGeo.rotateZ(Math.PI / 2);
    armGeo.translate(-1.2, 5.1, 0);
    const poleMat = new THREE.MeshStandardMaterial({ color: 0x373c42, metalness: 0.6, roughness: 0.4 });
    const boxGeo = new THREE.BoxGeometry(0.32, 0.92, 0.28);
    const boxMat = new THREE.MeshLambertMaterial({ color: 0x1a1c20 });
    const lensGeo = new THREE.SphereGeometry(0.09, 8, 8);
    const zebraMat = new THREE.MeshBasicMaterial({ color: 0xf0f0f0 });

    const signPoleGeo = new THREE.CylinderGeometry(0.035, 0.04, 2.7, 6);
    signPoleGeo.translate(0, 1.35, 0);
    const signBoardGeo = new THREE.BoxGeometry(0.68, 0.68, 0.04);
    const pedMat = new THREE.MeshBasicMaterial({ map: makeSignTexture('ped') });
    const mainMat = new THREE.MeshBasicMaterial({ map: makeSignTexture('main') });
    const limMat = new THREE.MeshBasicMaterial({ map: makeSignTexture('60') });

    for (const node of nodeRoads.values()) {
      if (node.arms.length < 3) continue;
      if (this.intersections.some((it) => Math.hypot(it.x - node.x, it.z - node.z) < 95)) continue;

      const phaseOffset = (this.intersections.length * 4.3) % 24;
      // Отдельные материалы для оси Север-Юг (NS) и Восток-Запад (EW)!
      const redMatNS = new THREE.MeshBasicMaterial({ color: 0xff1744 });
      const yelMatNS = new THREE.MeshBasicMaterial({ color: 0x332900 });
      const grnMatNS = new THREE.MeshBasicMaterial({ color: 0x003311 });

      const redMatEW = new THREE.MeshBasicMaterial({ color: 0xff1744 });
      const yelMatEW = new THREE.MeshBasicMaterial({ color: 0x332900 });
      const grnMatEW = new THREE.MeshBasicMaterial({ color: 0x003311 });

      const placedAngles = [];
      for (const arm of node.arms) {
        const ang = Math.atan2(arm.ux, arm.uz);
        if (placedAngles.some((a) => Math.abs(Math.atan2(Math.sin(a - ang), Math.cos(a - ang))) < 1.1)) continue;
        placedAngles.push(ang);

        const isNS = Math.abs(arm.uz) >= Math.abs(arm.ux);
        const rMat = isNS ? redMatNS : redMatEW;
        const yMat = isNS ? yelMatNS : yelMatEW;
        const gMat = isNS ? grnMatNS : grnMatEW;

        const backDist = arm.width / 2 + 4.8;
        const sideDist = arm.width / 2 + 1.4;
        const px = node.x + arm.ux * backDist + (-arm.uz) * sideDist;
        const pz = node.z + arm.uz * backDist + (arm.ux) * sideDist;

        if (!index.isOnRoadOrRail(px, pz, 0.6)) {
          const g = new THREE.Group();
          g.position.set(px, 0, pz);
          g.rotation.y = ang;
          g.add(new THREE.Mesh(poleGeo, poleMat));
          g.add(new THREE.Mesh(armGeo, poleMat));

          const head = new THREE.Mesh(boxGeo, boxMat);
          head.position.set(-2.1, 4.9, 0);
          g.add(head);

          const r = new THREE.Mesh(lensGeo, rMat); r.position.set(-2.1, 5.18, 0.15);
          const y = new THREE.Mesh(lensGeo, yMat); y.position.set(-2.1, 4.90, 0.15);
          const gr = new THREE.Mesh(lensGeo, gMat); gr.position.set(-2.1, 4.62, 0.15);
          const r2 = r.clone(); r2.position.z = -0.15;
          const y2 = y.clone(); y2.position.z = -0.15;
          const gr2 = gr.clone(); gr2.position.z = -0.15;
          g.add(r, y, gr, r2, y2, gr2);
          scene.add(g);
          index.addPropCollider(px, pz, 0.3);
        }

        const zx = node.x + arm.ux * (arm.width / 2 + 2.8);
        const zz = node.z + arm.uz * (arm.width / 2 + 2.8);
        const zGroup = new THREE.Group();
        zGroup.position.set(zx, 0.165, zz);
        zGroup.rotation.y = ang;
        const halfW = Math.max(1.8, arm.width / 2 - 0.6);
        const stripeGeo = new THREE.PlaneGeometry(0.55, 2.6);
        for (let s = -halfW; s <= halfW; s += 1.25) {
          const st = new THREE.Mesh(stripeGeo, zebraMat);
          st.rotation.x = -Math.PI / 2;
          st.position.x = s;
          zGroup.add(st);
        }
        scene.add(zGroup);

        // Дорожный знак «Пешеходный переход» / «60» / «Главная» на обочине у зебры
        const sx = node.x + arm.ux * (arm.width / 2 + 2.8) + (arm.uz) * (arm.width / 2 + 1.3);
        const sz = node.z + arm.uz * (arm.width / 2 + 2.8) + (-arm.ux) * (arm.width / 2 + 1.3);
        if (!index.isOnRoadOrRail(sx, sz, 0.5)) {
          const sg = new THREE.Group();
          sg.position.set(sx, 0, sz);
          sg.rotation.y = ang;
          sg.add(new THREE.Mesh(signPoleGeo, poleMat));
          const sm = placedAngles.length === 1 ? pedMat : (this.intersections.length % 2 === 0 ? mainMat : limMat);
          const board = new THREE.Mesh(signBoardGeo, sm);
          board.position.y = 2.55;
          if (placedAngles.length > 1 && this.intersections.length % 2 === 0) board.rotation.z = Math.PI / 4; // ромб «Главная дорога»
          sg.add(board);
          scene.add(sg);
        }

        if (placedAngles.length >= 2) break;
      }

      if (placedAngles.length > 0) {
        this.intersections.push({
          x: node.x,
          z: node.z,
          phaseOffset,
          nsState: 'green',
          ewState: 'red',
          redMatNS, yelMatNS, grnMatNS,
          redMatEW, yelMatEW, grnMatEW,
        });
      }
      if (this.intersections.length >= 28) break;
    }
  }

  update(timeSec, px = 0, pz = 0) {
    for (const it of this.intersections) {
      if (Math.abs(it.x - px) > 450 || Math.abs(it.z - pz) > 450) continue;
      const cyc = (timeSec + it.phaseOffset) % 24;
      if (cyc < 10) {
        it.nsState = 'green'; it.ewState = 'red';
      } else if (cyc < 12) {
        it.nsState = 'yellow'; it.ewState = 'red';
      } else if (cyc < 22) {
        it.nsState = 'red'; it.ewState = 'green';
      } else {
        it.nsState = 'red'; it.ewState = 'yellow';
      }

      it.redMatNS.color.setHex(it.nsState === 'red' ? 0xff1744 : 0x33050a);
      it.yelMatNS.color.setHex(it.nsState === 'yellow' ? 0xffd600 : 0x332600);
      it.grnMatNS.color.setHex(it.nsState === 'green' ? 0x00e676 : 0x003314);

      it.redMatEW.color.setHex(it.ewState === 'red' ? 0xff1744 : 0x33050a);
      it.yelMatEW.color.setHex(it.ewState === 'yellow' ? 0xffd600 : 0x332600);
      it.grnMatEW.color.setHex(it.ewState === 'green' ? 0x00e676 : 0x003314);
    }
  }

  shouldStop(x, z, heading) {
    const fx = Math.sin(heading), fz = Math.cos(heading);
    const isNS = Math.abs(fz) >= Math.abs(fx);
    for (const it of this.intersections) {
      const dx = it.x - x, dz = it.z - z;
      const distSq = dx * dx + dz * dz;
      if (distSq > 24 * 24 || distSq < 5 * 5) continue;
      const dot = dx * fx + dz * fz;
      if (dot < 4 || dot > 20) continue;
      const st = isNS ? it.nsState : it.ewState;
      if (st !== 'green') return true;
    }
    return false;
  }
}
