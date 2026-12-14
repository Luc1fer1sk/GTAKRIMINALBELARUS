// Поезда БЧ (Беларуская чыгунка), реально ездящие по ж/д путям Барановичей
import * as THREE from 'three';

function pathLen(pts) {
  let l = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    l += Math.hypot(pts[i + 2] - pts[i], pts[i + 3] - pts[i + 1]);
  }
  return l;
}

function samplePath(pts, dist) {
  let acc = 0;
  for (let i = 0; i < pts.length - 2; i += 2) {
    const x0 = pts[i], z0 = pts[i + 1], x1 = pts[i + 2], z1 = pts[i + 3];
    const seg = Math.hypot(x1 - x0, z1 - z0);
    if (acc + seg >= dist) {
      const t = (dist - acc) / (seg || 1);
      return {
        x: x0 + (x1 - x0) * t,
        z: z0 + (z1 - z0) * t,
        heading: Math.atan2(x1 - x0, z1 - z0),
      };
    }
    acc += seg;
  }
  const n = pts.length;
  return { x: pts[n - 2], z: pts[n - 1], heading: 0 };
}

function makeLocomotiveMesh() {
  const g = new THREE.Group();
  const blueMat = new THREE.MeshStandardMaterial({ color: 0x154c8a, roughness: 0.35, metalness: 0.3 });
  const redMat = new THREE.MeshStandardMaterial({ color: 0xc62828, roughness: 0.4 });
  const roofMat = new THREE.MeshStandardMaterial({ color: 0x60656b, roughness: 0.6 });
  const glassMat = new THREE.MeshStandardMaterial({ color: 0x182635, roughness: 0.1, metalness: 0.7 });
  const lightMat = new THREE.MeshBasicMaterial({ color: 0xfff8d0 });
  const darkMat = new THREE.MeshLambertMaterial({ color: 0x1a1c1e });

  const body = new THREE.Mesh(new THREE.BoxGeometry(2.9, 2.9, 15.5), blueMat);
  body.position.y = 2.05;
  const stripe = new THREE.Mesh(new THREE.BoxGeometry(2.94, 0.32, 15.55), redMat);
  stripe.position.y = 1.25;
  const roof = new THREE.Mesh(new THREE.BoxGeometry(2.6, 0.4, 14.5), roofMat);
  roof.position.y = 3.65;
  const chassis = new THREE.Mesh(new THREE.BoxGeometry(2.7, 0.6, 15.8), darkMat);
  chassis.position.y = 0.55;
  // Кабины с обоих концов
  const cabF = new THREE.Mesh(new THREE.BoxGeometry(2.5, 0.85, 0.1), glassMat);
  cabF.position.set(0, 2.75, 7.75);
  const cabR = cabF.clone(); cabR.position.z = -7.75;
  const headLight = new THREE.Mesh(new THREE.CylinderGeometry(0.28, 0.28, 0.1, 10), lightMat);
  headLight.rotation.x = Math.PI / 2;
  headLight.position.set(0, 1.85, 7.80);

  g.add(body, stripe, roof, chassis, cabF, cabR, headLight);
  return g;
}

function makeCarriageMesh() {
  const g = new THREE.Group();
  const blueMat = new THREE.MeshStandardMaterial({ color: 0x1c5aa0, roughness: 0.4, metalness: 0.2 });
  const yelMat = new THREE.MeshBasicMaterial({ color: 0xfdd835 });
  const roofMat = new THREE.MeshStandardMaterial({ color: 0x757b82, roughness: 0.6 });
  const glassMat = new THREE.MeshStandardMaterial({ color: 0x203448, roughness: 0.15 });
  const darkMat = new THREE.MeshLambertMaterial({ color: 0x1a1c1e });

  const body = new THREE.Mesh(new THREE.BoxGeometry(2.85, 2.75, 16.5), blueMat);
  body.position.y = 1.98;
  const stripe = new THREE.Mesh(new THREE.BoxGeometry(2.88, 0.22, 16.55), yelMat);
  stripe.position.y = 1.45;
  const roof = new THREE.Mesh(new THREE.BoxGeometry(2.55, 0.35, 16.2), roofMat);
  roof.position.y = 3.5;
  const chassis = new THREE.Mesh(new THREE.BoxGeometry(2.65, 0.55, 16.6), darkMat);
  chassis.position.y = 0.5;
  // Полоса окон
  const win = new THREE.Mesh(new THREE.BoxGeometry(2.90, 0.72, 14.0), glassMat);
  win.position.y = 2.45;

  g.add(body, stripe, roof, chassis, win);
  return g;
}

export class TrainSystem {
  constructor(scene, map) {
    this.trains = [];
    const longRails = (map.rails || [])
      .map((pts) => ({ pts, len: pathLen(pts) }))
      .filter((r) => r.len > 450)
      .sort((a, b) => b.len - a.len);

    // Берём до 5 самых длинных магистралей (не слишком близко по центру)
    const picked = [];
    for (const r of longRails) {
      if (picked.some((p) => Math.hypot(p.pts[0] - r.pts[0], p.pts[1] - r.pts[1]) < 90)) continue;
      picked.push(r);
      if (picked.length >= 5) break;
    }

    for (let i = 0; i < picked.length; i++) {
      const r = picked[i];
      const cars = [];
      const loco = makeLocomotiveMesh();
      scene.add(loco);
      cars.push({ mesh: loco, x: 0, z: 0, heading: 0, offset: 0 });
      for (let w = 1; w <= 3; w++) {
        const wag = makeCarriageMesh();
        scene.add(wag);
        cars.push({ mesh: wag, x: 0, z: 0, heading: 0, offset: w * 17.5 });
      }
      this.trains.push({
        pts: r.pts,
        len: r.len,
        dist: (i * 120) % r.len,
        dir: i % 2 === 0 ? 1 : -1,
        speed: 19 + (i % 3) * 3,
        cars,
      });
    }
  }

  update(dt, currentCar, player) {
    for (const tr of this.trains) {
      tr.dist += tr.dir * tr.speed * dt;
      if (tr.dist >= tr.len - 10) {
        tr.dist = tr.len - 10;
        tr.dir = -1;
      } else if (tr.dist <= 65) {
        tr.dist = 65;
        tr.dir = 1;
      }

      for (const c of tr.cars) {
        const d = Math.max(0, Math.min(tr.len, tr.dist - tr.dir * c.offset));
        const pose = samplePath(tr.pts, d);
        c.x = pose.x;
        c.z = pose.z;
        c.heading = pose.heading + (tr.dir < 0 ? Math.PI : 0);
        c.mesh.position.set(c.x, 0.16, c.z);
        c.mesh.rotation.y = c.heading;

        // Столкновение поезда с машиной игрока или с самим игроком
        if (currentCar && Math.abs(currentCar.y) < 2.5) {
          const dx = currentCar.x - c.x, dz = currentCar.z - c.z;
          if (dx * dx + dz * dz < 4.5 * 4.5) {
            const l = Math.hypot(dx, dz) || 1;
            currentCar.vx = (dx / l) * 28;
            currentCar.vz = (dz / l) * 28;
            currentCar.applyDamage(35);
            player.hp = Math.max(0, player.hp - 25);
          }
        } else if (!currentCar && Math.abs(player.y) < 2.5) {
          const dx = player.x - c.x, dz = player.z - c.z;
          if (dx * dx + dz * dz < 3.2 * 3.2) {
            const l = Math.hypot(dx, dz) || 1;
            player.vx = (dx / l) * 22;
            player.vz = (dz / l) * 22;
            player.hp = Math.max(0, player.hp - 45);
          }
        }
      }
    }
  }
}
