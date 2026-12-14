// 3D-светофоры на перекрёстках Барановичей + логика сигналов для трафика
import * as THREE from 'three';

export class TrafficLights {
  constructor(scene, index) {
    this.intersections = [];
    this.lights = [];

    // Ищем перекрёстки главных дорог (code <= 2) в центре города
    const nodeRoads = new Map();
    for (const s of index.segs) {
      if (s.code > 2 || s.bridge) continue;
      for (const [x, z] of [[s.x0, s.z0], [s.x1, s.z1]]) {
        if (Math.hypot(x, z) > 1300) continue;
        const k = `${Math.round(x / 3) * 3}_${Math.round(z / 3) * 3}`;
        let set = nodeRoads.get(k);
        if (!set) { set = { x, z, segs: [] }; nodeRoads.set(k, set); }
        set.segs.push(s);
      }
    }

    const poleGeo = new THREE.CylinderGeometry(0.08, 0.11, 5.4, 8);
    poleGeo.translate(0, 2.7, 0);
    const poleMat = new THREE.MeshStandardMaterial({ color: 0x373c42, metalness: 0.6, roughness: 0.4 });
    const boxGeo = new THREE.BoxGeometry(0.32, 0.92, 0.28);
    const boxMat = new THREE.MeshLambertMaterial({ color: 0x1a1c20 });
    const lensGeo = new THREE.SphereGeometry(0.09, 8, 8);

    for (const node of nodeRoads.values()) {
      if (node.segs.length < 3) continue;
      // Проверяем, чтобы светофоры не стояли ближе 90м друг к другу
      if (this.intersections.some((it) => Math.hypot(it.x - node.x, it.z - node.z) < 90)) continue;

      const phaseOffset = (this.intersections.length * 4.3) % 24;
      const redMatNS = new THREE.MeshBasicMaterial({ color: 0xff1744 });
      const yelMatNS = new THREE.MeshBasicMaterial({ color: 0x332900 });
      const grnMatNS = new THREE.MeshBasicMaterial({ color: 0x003311 });

      // Ставим 2 светофорные стойки по диагонали перекрёстка
      for (const [ox, oz] of [[7.5, 7.5], [-7.5, -7.5]]) {
        const g = new THREE.Group();
        g.position.set(node.x + ox, 0, node.z + oz);
        g.add(new THREE.Mesh(poleGeo, poleMat));
        const head = new THREE.Mesh(boxGeo, boxMat);
        head.position.set(0, 4.9, 0);
        g.add(head);

        const r = new THREE.Mesh(lensGeo, redMatNS); r.position.set(0, 5.18, 0.14);
        const y = new THREE.Mesh(lensGeo, yelMatNS); y.position.set(0, 4.90, 0.14);
        const gr = new THREE.Mesh(lensGeo, grnMatNS); gr.position.set(0, 4.62, 0.14);
        // Дубль с обратной стороны
        const r2 = r.clone(); r2.position.z = -0.14;
        const y2 = y.clone(); y2.position.z = -0.14;
        const gr2 = gr.clone(); gr2.position.z = -0.14;
        g.add(r, y, gr, r2, y2, gr2);
        scene.add(g);
      }

      // Пешеходная «зебра» на перекрёстке
      const zebraMat = new THREE.MeshBasicMaterial({ color: 0xf0f0f0 });
      const stripeGeo = new THREE.PlaneGeometry(0.6, 2.8);
      for (let s = -4.2; s <= 4.2; s += 1.4) {
        const z1 = new THREE.Mesh(stripeGeo, zebraMat);
        z1.rotation.x = -Math.PI / 2;
        z1.position.set(node.x + s, 0.165, node.z + 8.5);
        const z2 = z1.clone();
        z2.position.set(node.x + s, 0.165, node.z - 8.5);
        scene.add(z1, z2);
      }

      this.intersections.push({
        x: node.x,
        z: node.z,
        phaseOffset,
        nsState: 'green', // 'green' | 'yellow' | 'red'
        ewState: 'red',
        redMatNS,
        yelMatNS,
        grnMatNS,
      });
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

  /** Должна ли машина с позицией (x,z) и курсом heading остановиться перед светофором */
  shouldStop(x, z, heading) {
    const fx = Math.sin(heading), fz = Math.cos(heading);
    const isNS = Math.abs(fz) > Math.abs(fx);
    for (const it of this.intersections) {
      const dx = it.x - x, dz = it.z - z;
      const distSq = dx * dx + dz * dz;
      if (distSq > 26 * 26 || distSq < 6 * 6) continue;
      // Впереди ли перекрёсток?
      const dot = dx * fx + dz * fz;
      if (dot < 5 || dot > 22) continue;
      const st = isNS ? it.nsState : it.ewState;
      if (st !== 'green') return true;
    }
    return false;
  }
}
