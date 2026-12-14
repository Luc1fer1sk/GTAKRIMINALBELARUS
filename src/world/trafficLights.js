// 3D-светофоры и зебры, выровненные строго по углу и ширине реальных дорог (не на проезжей части!)
import * as THREE from 'three';

export class TrafficLights {
  constructor(scene, index) {
    this.intersections = [];

    // Ищем реальные перекрёстки главных дорог (code <= 2)
    const nodeRoads = new Map();
    for (const s of index.segs) {
      if (s.code > 2 || s.bridge) continue;
      for (const isEnd of [false, true]) {
        const x = isEnd ? s.x1 : s.x0;
        const z = isEnd ? s.z1 : s.z0;
        if (Math.hypot(x, z) > 1350) continue;
        const ox = isEnd ? s.x0 : s.x1;
        const oz = isEnd ? s.z0 : s.z1;
        const dx = ox - x, dz = oz - z; // вектор от перекрёстка наружу вдоль сегмента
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
    armGeo.translate(-1.2, 5.1, 0); // консоль вынесена над дорогой
    const poleMat = new THREE.MeshStandardMaterial({ color: 0x373c42, metalness: 0.6, roughness: 0.4 });
    const boxGeo = new THREE.BoxGeometry(0.32, 0.92, 0.28);
    const boxMat = new THREE.MeshLambertMaterial({ color: 0x1a1c20 });
    const lensGeo = new THREE.SphereGeometry(0.09, 8, 8);
    const zebraMat = new THREE.MeshBasicMaterial({ color: 0xf0f0f0 });

    for (const node of nodeRoads.values()) {
      if (node.arms.length < 3) continue;
      if (this.intersections.some((it) => Math.hypot(it.x - node.x, it.z - node.z) < 95)) continue;

      const phaseOffset = (this.intersections.length * 4.3) % 24;
      const redMatNS = new THREE.MeshBasicMaterial({ color: 0xff1744 });
      const yelMatNS = new THREE.MeshBasicMaterial({ color: 0x332900 });
      const grnMatNS = new THREE.MeshBasicMaterial({ color: 0x003311 });

      // Выбираем до 2 разных лучей перекрёстка для светофоров и зебр
      const placedAngles = [];
      for (const arm of node.arms) {
        const ang = Math.atan2(arm.ux, arm.uz);
        if (placedAngles.some((a) => Math.abs(Math.atan2(Math.sin(a - ang), Math.cos(a - ang))) < 1.1)) continue;
        placedAngles.push(ang);

        // Позиция столба: назад от центра перекрёстка на (width/2 + 4.5м) и вправо на (width/2 + 1.4м) — строго на тротуаре!
        const backDist = arm.width / 2 + 4.8;
        const sideDist = arm.width / 2 + 1.4;
        // Право относительно вектора (ux, uz) от перекрёстка — это (-uz, ux) или (uz, -ux)
        const px = node.x + arm.ux * backDist + (-arm.uz) * sideDist;
        const pz = node.z + arm.uz * backDist + (arm.ux) * sideDist;

        // Если точка всё равно попала на соседний асфальт — пропускаем
        if (!index.isOnRoadOrRail(px, pz, 0.6)) {
          const g = new THREE.Group();
          g.position.set(px, 0, pz);
          g.rotation.y = ang;
          g.add(new THREE.Mesh(poleGeo, poleMat));
          g.add(new THREE.Mesh(armGeo, poleMat));

          const head = new THREE.Mesh(boxGeo, boxMat);
          head.position.set(-2.1, 4.9, 0);
          g.add(head);

          const r = new THREE.Mesh(lensGeo, redMatNS); r.position.set(-2.1, 5.18, 0.15);
          const y = new THREE.Mesh(lensGeo, yelMatNS); y.position.set(-2.1, 4.90, 0.15);
          const gr = new THREE.Mesh(lensGeo, grnMatNS); gr.position.set(-2.1, 4.62, 0.15);
          const r2 = r.clone(); r2.position.z = -0.15;
          const y2 = y.clone(); y2.position.z = -0.15;
          const gr2 = gr.clone(); gr2.position.z = -0.15;
          g.add(r, y, gr, r2, y2, gr2);
          scene.add(g);
          index.addPropCollider(px, pz, 0.3);
        }

        // Пешеходная зебра ровно поперёк луча дороги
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

        if (placedAngles.length >= 2) break;
      }

      if (placedAngles.length > 0) {
        this.intersections.push({
          x: node.x,
          z: node.z,
          phaseOffset,
          nsState: 'green',
          ewState: 'red',
          redMatNS,
          yelMatNS,
          grnMatNS,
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
        it.redMatNS.color.setHex(0x33050a);
        it.yelMatNS.color.setHex(0x332600);
        it.grnMatNS.color.setHex(0x00e676);
      } else if (cyc < 12) {
        it.nsState = 'yellow'; it.ewState = 'red';
        it.redMatNS.color.setHex(0x33050a);
        it.yelMatNS.color.setHex(0xffd600);
        it.grnMatNS.color.setHex(0x003314);
      } else if (cyc < 22) {
        it.nsState = 'red'; it.ewState = 'green';
        it.redMatNS.color.setHex(0xff1744);
        it.yelMatNS.color.setHex(0x332600);
        it.grnMatNS.color.setHex(0x003314);
      } else {
        it.nsState = 'red'; it.ewState = 'yellow';
        it.redMatNS.color.setHex(0xff1744);
        it.yelMatNS.color.setHex(0xffd600);
        it.grnMatNS.color.setHex(0x003314);
      }
    }
  }

  shouldStop(x, z, heading) {
    const fx = Math.sin(heading), fz = Math.cos(heading);
    const isNS = Math.abs(fz) > Math.abs(fx);
    for (const it of this.intersections) {
      const dx = it.x - x, dz = it.z - z;
      const distSq = dx * dx + dz * dz;
      if (distSq > 26 * 26 || distSq < 6 * 6) continue;
      const dot = dx * fx + dz * fz;
      if (dot < 5 || dot > 22) continue;
      const st = isNS ? it.nsState : it.ewState;
      if (st !== 'green') return true;
    }
    return false;
  }
}
