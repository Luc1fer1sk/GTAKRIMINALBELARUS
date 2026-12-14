// Магазины «Евроопт», СТО «Гараж 18+» и реальные АЗС «Белоруснефть» по всему городу Барановичи
import * as THREE from 'three';

export const PLACES_LIST = [
  // Магазины «Евроопт» (реальные точки + Центр/Северный/Текстильный/Боровки)
  { kind: 'shop', name: 'ЕВРООПТ (Центр)', x: -45, z: -15 },
  { kind: 'shop', name: 'ЕВРООПТ (Северный)', x: -980, z: -1620 },
  { kind: 'shop', name: 'ЕВРООПТ (Текстильный)', x: 1650, z: -1520 },
  { kind: 'shop', name: 'ЕВРООПТ Super (Боровки, Скорины 17А)', x: 3102.5, z: 1734.9 },
  { kind: 'shop', name: 'ЕВРООПТ Market (Боровки, Андреева 1А)', x: 2957.5, z: 2580.4 },

  // СТО & Тюнинг
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Центр)', x: 210, z: 85 },
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Северный)', x: -920, z: -1580 },
  { kind: 'sto', name: 'СТО & ТЮНИНГ (Текстильный)', x: 1710, z: -1510 },
  { kind: 'sto', name: 'СТО (Южный, 50 лет ВЛКСМ 15А)', x: -820, z: 2350 },

  // Реальные АЗС «Белоруснефть»
  { kind: 'azs', name: 'АЗС №18 Белоруснефть (Ленина, 81)', x: 1525.4, z: 20.4 },
  { kind: 'azs', name: 'АЗС №30 Белоруснефть (Доменикана, 4)', x: -1502.7, z: -2517.9 },
  { kind: 'azs', name: 'АЗС №23 Белоруснефть (Марфицкого, 1)', x: -952.5, z: 2781.2 },
  { kind: 'azs', name: 'АЗС №22 Белоруснефть (Фроленкова, 2Д)', x: 3104.7, z: 1964.1 },
  { kind: 'azs', name: 'АЗС №34 Белоруснефть (Машерова, 3)', x: 3738.2, z: -1930.2 },
];

export class CityPlaces {
  constructor(scene) {
    this.places = PLACES_LIST;
    for (const p of this.places) {
      const isSto = p.kind === 'sto';
      const isAzs = p.kind === 'azs';
      const col = isSto ? 0xff9800 : isAzs ? 0x2979ff : 0x00e676;

      const ring = new THREE.Mesh(
        new THREE.RingGeometry(2.6, 3.2, 24),
        new THREE.MeshBasicMaterial({ color: col, side: THREE.DoubleSide })
      );
      ring.rotation.x = -Math.PI / 2;
      ring.position.set(p.x, 0.18, p.z);
      scene.add(ring);

      const c = document.createElement('canvas');
      c.width = 512; c.height = 128;
      const g = c.getContext('2d');
      g.fillStyle = isSto ? '#2a1800' : isAzs ? '#071d3a' : '#082614';
      g.fillRect(0, 0, 512, 128);
      g.strokeStyle = isSto ? '#ff9800' : isAzs ? '#2979ff' : '#00e676';
      g.lineWidth = 6;
      g.strokeRect(4, 4, 504, 120);
      g.fillStyle = '#ffffff';
      g.font = 'bold 26px Segoe UI, Arial';
      g.textAlign = 'center';
      g.fillText(p.name, 256, 54);
      g.fillStyle = isSto ? '#ffd54f' : isAzs ? '#82b1ff' : '#a5d6a7';
      g.font = 'bold 20px Segoe UI, Arial';
      g.fillText(
        isSto ? 'Заезжай на тачке • Нажми E' : isAzs ? 'Бензин (95) + Хот-дог • Нажми E' : 'Еда / Аптечка / Бита • Нажми E',
        256, 96
      );

      const tex = new THREE.CanvasTexture(c);
      tex.colorSpace = THREE.SRGBColorSpace;
      const sign = new THREE.Mesh(new THREE.BoxGeometry(6.8, 1.7, 0.2), new THREE.MeshBasicMaterial({ map: tex }));
      sign.position.set(p.x, 4.4, p.z - 3.8);
      scene.add(sign);
    }
  }

  nearest(x, z, maxD = 7.5) {
    let best = null, bd = maxD;
    for (const p of this.places) {
      const d = Math.hypot(p.x - x, p.z - z);
      if (d < bd) { bd = d; best = p; }
    }
    return best;
  }
}
