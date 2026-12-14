// Подработка в Барановичах: Такси / Бомбила (кнопка T в машине) со световым маркером на карте
import * as THREE from 'three';

export class TaxiJob {
  constructor(scene, index) {
    this.scene = scene;
    this.index = index;
    this.active = false;
    this.targetX = 0;
    this.targetZ = 0;
    this.targetName = '';
    this.reward = 0;

    // Светящийся зелёный столб-чекпоинт
    const geo = new THREE.CylinderGeometry(3.2, 3.2, 22, 18, 1, true);
    geo.translate(0, 11, 0);
    const mat = new THREE.MeshBasicMaterial({
      color: 0x00e676,
      transparent: true,
      opacity: 0.35,
      side: THREE.DoubleSide,
      depthWrite: false,
    });
    this.beacon = new THREE.Mesh(geo, mat);
    this.beacon.visible = false;
    scene.add(this.beacon);
  }

  start(px, pz) {
    // Выбираем улицу в 220..850м от игрока
    const candidates = this.index.segs.filter((s) => {
      if (s.code > 3 || s.nameId < 0) return false;
      const d = Math.hypot((s.x0 + s.x1) / 2 - px, (s.z0 + s.z1) / 2 - pz);
      return d > 220 && d < 850;
    });
    if (!candidates.length) return false;
    const s = candidates[Math.floor(Math.random() * candidates.length)];
    this.targetX = (s.x0 + s.x1) / 2;
    this.targetZ = (s.z0 + s.z1) / 2;
    this.targetName = this.index.map.names[s.nameId] || 'Центр';
    const dist = Math.hypot(this.targetX - px, this.targetZ - pz);
    this.reward = Math.round(35 + dist * 0.11);
    this.active = true;
    this.beacon.position.set(this.targetX, 0, this.targetZ);
    this.beacon.visible = true;
    return true;
  }

  cancel() {
    this.active = false;
    this.beacon.visible = false;
  }

  update(dt, currentCar, player, onComplete) {
    if (!this.active) return;
    this.beacon.rotation.y += dt * 1.5;
    if (!currentCar) return;
    const d = Math.hypot(currentCar.x - this.targetX, currentCar.z - this.targetZ);
    if (d < 8 && Math.abs(currentCar.speed) < 6) {
      player.money += this.reward;
      const rew = this.reward;
      const nm = this.targetName;
      this.cancel();
      if (onComplete) onComplete(rew, nm);
    }
  }
}
