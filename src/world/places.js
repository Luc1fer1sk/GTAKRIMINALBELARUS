// Магазины «Евроопт» и СТО «Гараж 18+» (ремонт и тюнинг машин) по районам Барановичей
import * as THREE from 'three';

export const PLACES_LIST = [
  { kind: 'shop', name: 'ЕВРООПТ (Центр)', x: -45, z: -15 },
  { kind: 'shop', name: 'ЕВРООПТ (Северный)', x: -980, z: -1620 },
  { kind: 'shop', name: 'ЕВРООПТ (Текстильный)', x: 1650, z: -1520 },
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Центр)', x: 210, z: 85 },
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Северный)', x: -920, z: -1580 },
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Текстильный)', x: 1710, z: -1510 },
];

export class CityPlaces {
  constructor(scene) {
    this.places = PLACES_LIST;
    for (const p of this.places) {
      const isSto = p.kind === 'sto';
      const col = isSto ? 0xff9800 : 0x00e676;
      // Световое кольцо-маркер
      const ring = new THREE.Mesh(
        new THREE.RingGeometry(2.6, 3.2, 24),
        new THREE.MeshBasicMaterial({ color: col, side: THREE.DoubleSide })
      );
      ring.rotation.x = -Math.PI / 2;
      ring.position.set(p.x, 0.18, p.z);
      scene.add(ring);

      // Вывеска на опоре
      const c = document.createElement('canvas');
      c.width = 512; c.height = 128;
      const g = c.getContext('2d');
      g.fillStyle = isSto ? '#2a1800' : '#082614';
      g.fillRect(0, 0, 512, 128);
      g.strokeStyle = isSto ? '#ff9800' : '#00e676';
      g.lineWidth = 6;
      g.strokeRect(4, 4, 504, 120);
      g.fillStyle = '#ffffff';
      g.font = 'bold 34px Segoe UI, Arial';
      g.textAlign = 'center';
      g.fillText(p.name, 256, 56);
      g.fillStyle = isSto ? '#ffd54f' : '#a5d6a7';
      g.font = 'bold 22px Segoe UI, Arial';
      g.fillText(isSto ? 'Заезжай на тачке • Нажми E' : 'Покупки / Бита / HP • Нажми E', 256, 98);

      const tex = new THREE.CanvasTexture(c);
      tex.colorSpace = THREE.SRGBColorSpace;
      const sign = new THREE.Mesh(new THREE.BoxGeometry(6.4, 1.7, 0.2), new THREE.MeshBasicMaterial({ map: tex }));
      sign.position.set(p.x, 4.4, p.z - 3.8);
      scene.add(sign);
    }
  }

  nearest(x, z, maxD = 6.5) {
    let best = null, bd = maxD;
    for (const p of this.places) {
      const d = Math.hypot(p.x - x, p.z - z);
      if (d < bd) { bd = d; best = p; }
    }
    return best;
  }
}
