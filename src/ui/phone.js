// Внутриигровой смартфон Данила Мельника (P / Tab): службы, ОПГ, доставка тачки, решала, время суток, Радио Барановичи FM

class PhoneRadio {
  constructor() {
    this.ctx = null;
    this.timer = null;
    this.playing = false;
    this.station = 0; // 0 = Synthwave 80s, 1 = Bass Phonk
    this.step = 0;
  }

  toggle() {
    if (this.playing) this.stop();
    else this.start();
    return this.playing;
  }

  nextStation() {
    this.station = (this.station + 1) % 2;
    return this.station === 0 ? 'Барановичи FM (Synth)' : 'Пацанский Фонк';
  }

  start() {
    if (this.playing) return;
    try {
      this.ctx = this.ctx || new (window.AudioContext || window.webkitAudioContext)();
      if (this.ctx.state === 'suspended') this.ctx.resume();
      this.playing = true;
      const notes0 = [110, 110, 130.8, 146.8, 164.8, 146.8, 130.8, 98];
      const notes1 = [55, 55, 65.4, 55, 73.4, 55, 61.7, 49];
      this.timer = setInterval(() => {
        if (!this.playing || !this.ctx) return;
        const now = this.ctx.currentTime;
        const seq = this.station === 0 ? notes0 : notes1;
        const freq = seq[this.step % seq.length];
        const o = this.ctx.createOscillator();
        const g = this.ctx.createGain();
        o.type = this.station === 0 ? 'sawtooth' : 'triangle';
        o.frequency.setValueAtTime(freq, now);
        g.gain.setValueAtTime(0.06, now);
        g.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
        o.connect(g).connect(this.ctx.destination);
        o.start(now);
        o.stop(now + 0.24);
        this.step++;
      }, 240);
    } catch { this.playing = false; }
  }

  stop() {
    this.playing = false;
    if (this.timer) { clearInterval(this.timer); this.timer = null; }
  }
}

export class PhoneUI {
  constructor(actions) {
    this.actions = actions;
    this.isOpen = false;
    this.radio = new PhoneRadio();

    this.el = document.getElementById('phone');
    this.statusEl = document.getElementById('phone-status');
    this.msgEl = document.getElementById('phone-msg');
    this._bindButtons();
  }

  _bindButtons() {
    const bind = (id, fn) => {
      const btn = document.getElementById(id);
      if (btn) btn.onclick = () => {
        const res = fn();
        if (res) this.msgEl.textContent = res;
        this.refresh();
      };
    };
    bind('ph-car', () => this.actions.deliverCar());
    bind('ph-opg', () => this.actions.callOPG());
    bind('ph-bribe', () => this.actions.clearWantedByPhone());
    bind('ph-taxi', () => this.actions.toggleTaxi());
    bind('ph-102', () => this.actions.dispatch('police'));
    bind('ph-103', () => this.actions.dispatch('ambulance'));
    bind('ph-101', () => this.actions.dispatch('fire'));
    bind('ph-time', () => this.actions.cycleTime());
    bind('ph-radio', () => {
      const on = this.radio.toggle();
      return on ? 'Радио включено' : 'Радио выключено';
    });
    bind('ph-station', () => this.radio.nextStation());
    bind('ph-close', () => { this.close(); return ''; });
  }

  toggle() {
    if (this.isOpen) this.close();
    else this.open();
  }

  open() {
    this.isOpen = true;
    this.refresh();
    this.el.classList.remove('hidden');
    if (document.pointerLockElement) document.exitPointerLock();
  }

  close() {
    this.isOpen = false;
    this.el.classList.add('hidden');
    const c = document.getElementById('game');
    if (c && document.pointerLockElement !== c) {
      try {
        const p = c.requestPointerLock?.();
        if (p && typeof p.catch === 'function') p.catch(() => {});
      } catch {}
    }
  }

  refresh() {
    const info = this.actions.getInfo();
    this.statusEl.textContent = `${info.money} BYN • ОПГ: ${info.opg} чел. • ${info.timeName}`;
  }
}
