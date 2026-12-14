// Внутриигровой смартфон Данила Мельника (P / Tab) в стиле GTA 5/6:
// не ставит игру на паузу, есть браузер с сайтами (av.by, baranovichi24.by, belarusbank.by, darknet),
// соцсеть «Барановичи Live», службы 101/102/103, ОПГ, такси и Радио Барановичи FM.

class PhoneRadio {
  constructor() {
    this.ctx = null;
    this.timer = null;
    this.playing = false;
    this.station = 0;
    this.step = 0;
    this.stations = ['Барановичи FM (Synth)', 'Пацанский Фонк', 'Ночной Проспект'];
  }

  toggle() {
    if (this.playing) this.stop();
    else this.start();
    return this.playing;
  }

  nextStation() {
    this.station = (this.station + 1) % this.stations.length;
    return this.stations[this.station];
  }

  start() {
    if (this.playing) return;
    try {
      this.ctx = this.ctx || new (window.AudioContext || window.webkitAudioContext)();
      if (this.ctx.state === 'suspended') this.ctx.resume();
      this.playing = true;
      const notes0 = [110, 110, 130.8, 146.8, 164.8, 146.8, 130.8, 98];
      const notes1 = [55, 55, 65.4, 55, 73.4, 55, 61.7, 49];
      const notes2 = [82.4, 98, 123.5, 146.8, 123.5, 98, 82.4, 73.4];
      const seqs = [notes0, notes1, notes2];
      this.timer = setInterval(() => {
        if (!this.playing || !this.ctx) return;
        const now = this.ctx.currentTime;
        const seq = seqs[this.station] || notes0;
        const freq = seq[this.step % seq.length];
        const o = this.ctx.createOscillator();
        const g = this.ctx.createGain();
        o.type = this.station === 0 ? 'sawtooth' : this.station === 1 ? 'triangle' : 'sine';
        o.frequency.setValueAtTime(freq, now);
        g.gain.setValueAtTime(0.055, now);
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
    this.app = 'home'; // home | browser | social | calls | radio
    this.site = 'av'; // av | news | bank | darknet
    this.posts = actions.cityFeed ? actions.cityFeed.posts : [
      { id: 1, author: 'Димон (Южный)', time: '3 мин назад', text: 'На Ленина опять пробка, пацаны на Пассатах не поделили полосу 😅', likes: 14, liked: false },
    ];

    this.el = document.getElementById('phone');
    this.screenEl = document.getElementById('phone-screen');
    this.statusEl = document.getElementById('phone-status');
    this.clockEl = document.getElementById('phone-clock');
    this.msgEl = document.getElementById('phone-msg');

    document.getElementById('ph-back')?.addEventListener('click', () => {
      this.app = 'home';
      this.render();
    });
    document.getElementById('ph-home')?.addEventListener('click', () => {
      this.app = 'home';
      this.render();
    });
    document.getElementById('ph-close')?.addEventListener('click', () => this.close());
  }

  setMsg(txt) {
    if (this.msgEl) this.msgEl.textContent = txt || 'Данил Мельник • На связи';
  }

  runAction(fn) {
    const res = fn();
    if (res) this.setMsg(res);
    this.refresh();
    this.render();
  }

  toggle() {
    if (this.isOpen) this.close();
    else this.open();
  }

  open() {
    this.isOpen = true;
    this.refresh();
    this.render();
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
    this.statusEl.textContent = `${info.money} BYN • HP: ${info.hp} • ОПГ: ${info.opg} • ${info.timeName}`;
    if (this.clockEl) {
      const d = new Date();
      this.clockEl.textContent = `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
    }
  }

  render() {
    if (!this.screenEl) return;
    const info = this.actions.getInfo();
    if (this.app === 'home') {
      this.screenEl.innerHTML = `
        <div class="phone-apps">
          <button class="phone-app-btn" data-app="browser" data-site="av"><span class="ico">🚗</span><span>av.by</span></button>
          <button class="phone-app-btn" data-app="social"><span class="ico">📱</span><span>Соцсеть</span></button>
          <button class="phone-app-btn" data-app="browser" data-site="news"><span class="ico">📰</span><span>Новости</span></button>
          <button class="phone-app-btn" data-app="browser" data-site="bank"><span class="ico">💳</span><span>Банк</span></button>
          <button class="phone-app-btn" data-app="browser" data-site="darknet"><span class="ico">🕶️</span><span>DarkNet</span></button>
          <button class="phone-app-btn" data-app="calls"><span class="ico">📞</span><span>Службы</span></button>
          <button class="phone-app-btn" data-act="taxi"><span class="ico">🚕</span><span>Такси</span></button>
          <button class="phone-app-btn" data-app="radio"><span class="ico">📻</span><span>Радио FM</span></button>
          <button class="phone-app-btn" data-act="time"><span class="ico">🌗</span><span>Время</span></button>
        </div>
        <div class="ph-card">
          <div class="ph-card-head"><span>📍 Барановичи</span><span>${info.district || 'Центр'}</span></div>
          <div>Розыск: ${info.wanted > 0 ? '★'.repeat(info.wanted) : 'Чисто'} • На счету: <b>${info.money} BYN</b></div>
        </div>`;
      this.screenEl.querySelectorAll('[data-app]').forEach((b) => {
        b.onclick = () => {
          this.app = b.dataset.app;
          if (b.dataset.site) this.site = b.dataset.site;
          this.render();
        };
      });
      this.screenEl.querySelector('[data-act="taxi"]')?.addEventListener('click', () => this.runAction(() => this.actions.toggleTaxi()));
      this.screenEl.querySelector('[data-act="time"]')?.addEventListener('click', () => this.runAction(() => this.actions.cycleTime()));
      return;
    }

    if (this.app === 'browser') {
      const urls = {
        av: 'https://av.by/baranovichi',
        news: 'https://baranovichi24.by',
        bank: 'https://ibank.belarusbank.by',
        darknet: 'http://baranovichi.onion',
      };
      let body = '';
      if (this.site === 'av') {
        body = `
          <div class="ph-card">
            <div class="ph-card-head"><span>Аренда VW Passat B5 (Каршеринг)</span><span>45 BYN</span></div>
            <div>Быстрая подача авто по Барановичам на время поездки.</div>
            <button class="ph-btn alt" data-buy="civil|VW Passat B5|45|0x263238">Арендовать (45 BYN)</button>
          </div>
          <div class="ph-card">
            <div class="ph-card-head"><span>VW Passat B5 (1.9 TDI)</span><span>12 500 BYN</span></div>
            <div>Легенда Барановичей, номера 1-й регион.</div>
            <button class="ph-btn" data-buy="civil|VW Passat B5|12500|0x263238">Купить (12 500 BYN)</button>
          </div>
          <div class="ph-card">
            <div class="ph-card-head"><span>BMW E39 525i (Stage 1)</span><span>18 500 BYN</span></div>
            <div>Чёрный бумер со спойлером и доработанным движком.</div>
            <button class="ph-btn" data-buy="civil|BMW E39 525i|18500|0x141619|1">Купить (18 500 BYN)</button>
          </div>
          <div class="ph-card">
            <div class="ph-card-head"><span>Маршрутка Sprinter №39</span><span>42 000 BYN</span></div>
            <div>Жёлтая маршрутка — вместит всю ОПГ.</div>
            <button class="ph-btn" data-buy="van|Маршрутка Mercedes Sprinter №39|42000|0xfbc02d">Купить (42 000 BYN)</button>
          </div>
          <div class="ph-card">
            <div class="ph-card-head"><span>Geely Atlas Pro (BelGee)</span><span>68 000 BYN</span></div>
            <div>Свежий кроссовер, полный привод, идеален для дворов.</div>
            <button class="ph-btn" data-buy="suv|Geely Atlas Pro (BelGee X70)|68000|0xf0f2f5">Купить (68 000 BYN)</button>
          </div>`;
      } else if (this.site === 'news') {
        const wantedNews = info.wanted > 0
          ? `<div class="ph-card"><div class="ph-card-head"><span>🚨 СРОЧНО: ГОВД</span><span>Сейчас</span></div><div>В районе ${info.district || 'Центр'} замечен Данил Мельник (розыск ${info.wanted}★). Наряды ППС ориентированы на перехват.</div></div>`
          : '';
        const newsList = (this.actions.cityFeed?.news || []).map((n) => `
          <div class="ph-card">
            <div class="ph-card-head"><span>${n.title}</span><span>${n.time}</span></div>
            <div>${n.text}</div>
          </div>`).join('');
        body = wantedNews + newsList;
      } else if (this.site === 'bank') {
        body = `
          <div class="ph-card">
            <div class="ph-card-head"><span>БеларусБанк Онлайн</span><span>BYN</span></div>
            <div>Текущий баланс: <b>${info.money} BYN</b><br>Здоровье: ${info.hp}/100</div>
            <button class="ph-btn" data-heal="1">🏥 Купить аптечку (+50 HP) — 18 BYN</button>
            <button class="ph-btn alt" data-bribe="1">🕵️ Оплатить «штраф» решале (снять розыск)</button>
          </div>`;
      } else {
        body = `
          <div class="ph-card">
            <div class="ph-card-head"><span>🕶️ ТёмныйРынок BY</span><span>ONION</span></div>
            <div>Подкрепление ОПГ: 2 бойца прибудут на место за минуту.</div>
            <button class="ph-btn red" data-opg="1">Вызвать ОПГ +2 (120 BYN)</button>
            <button class="ph-btn alt" data-bribe="1">Замять дело в ГОВД (${Math.max(150, info.wanted * 150)} BYN)</button>
          </div>`;
      }

      this.screenEl.innerHTML = `
        <div class="ph-urlbar">${urls[this.site]}</div>
        <div class="ph-tabs">
          <button class="ph-tab ${this.site === 'av' ? 'active' : ''}" data-site="av">av.by</button>
          <button class="ph-tab ${this.site === 'news' ? 'active' : ''}" data-site="news">Новости</button>
          <button class="ph-tab ${this.site === 'bank' ? 'active' : ''}" data-site="bank">Банк</button>
          <button class="ph-tab ${this.site === 'darknet' ? 'active' : ''}" data-site="darknet">DarkNet</button>
        </div>
        ${body}`;

      this.screenEl.querySelectorAll('[data-site]').forEach((t) => {
        t.onclick = () => { this.site = t.dataset.site; this.render(); };
      });
      this.screenEl.querySelectorAll('[data-buy]').forEach((b) => {
        b.onclick = () => {
          const [type, name, costStr, colStr, stageStr] = b.dataset.buy.split('|');
          this.runAction(() => this.actions.deliverCar({
            type,
            modelName: name,
            cost: Number(costStr),
            color: Number(colStr),
            stage: Number(stageStr || 0),
          }));
        };
      });
      this.screenEl.querySelector('[data-heal]')?.addEventListener('click', () => this.runAction(() => this.actions.buyMedkit()));
      this.screenEl.querySelector('[data-bribe]')?.addEventListener('click', () => this.runAction(() => this.actions.clearWantedByPhone()));
      this.screenEl.querySelector('[data-opg]')?.addEventListener('click', () => this.runAction(() => this.actions.callOPG()));
      return;
    }

    if (this.app === 'social') {
      const postsHtml = this.posts.map((p) => `
        <div class="ph-card">
          <div class="ph-card-head"><span>${p.author}</span><span>${p.time}</span></div>
          <div>${p.text}</div>
          <button class="ph-btn alt" data-like="${p.id}">${p.liked ? '❤️' : '🤍'} Нравится (${p.likes})</button>
        </div>`).join('');
      this.screenEl.innerHTML = `
        <div class="ph-input-row">
          <input id="ph-post-input" type="text" maxlength="120" placeholder="Написать в Барановичи Live..." />
          <button id="ph-post-send">Пост</button>
        </div>
        ${postsHtml}`;
      this.screenEl.querySelectorAll('[data-like]').forEach((b) => {
        b.onclick = () => {
          const id = Number(b.dataset.like);
          const post = this.posts.find((p) => p.id === id);
          if (post) {
            post.liked = !post.liked;
            post.likes += post.liked ? 1 : -1;
            this.render();
          }
        };
      });
      const sendPost = () => {
        const inp = document.getElementById('ph-post-input');
        const txt = inp?.value.trim();
        if (!txt) return;
        this.posts.unshift({ id: Date.now(), author: 'Данил Мельник', time: 'Только что', text: txt, likes: 1, liked: true });
        this.setMsg('Пост опубликован в Барановичи Live!');
        this.render();
      };
      document.getElementById('ph-post-send')?.addEventListener('click', sendPost);
      document.getElementById('ph-post-input')?.addEventListener('keydown', (e) => {
        if (e.code === 'Enter') sendPost();
      });
      return;
    }

    if (this.app === 'calls') {
      this.screenEl.innerHTML = `
        <div class="ph-card">
          <div class="ph-card-head"><span>Экстренные службы и братства</span></div>
          <button class="ph-btn alt" data-call="police">🚓 102 — Вызвать наряд ГОВД</button>
          <button class="ph-btn alt" data-call="ambulance">🚑 103 — Вызвать Скорую помощь</button>
          <button class="ph-btn alt" data-call="fire">🚒 101 — Вызвать МЧС</button>
          <button class="ph-btn" data-call="opg">👊 ОПГ Барановичи (+2 бойца, 120 BYN)</button>
          <button class="ph-btn red" data-call="bribe">🕵️ Решала ГОВД (снять розыск)</button>
        </div>`;
      this.screenEl.querySelectorAll('[data-call]').forEach((b) => {
        b.onclick = () => {
          const c = b.dataset.call;
          if (c === 'opg') this.runAction(() => this.actions.callOPG());
          else if (c === 'bribe') this.runAction(() => this.actions.clearWantedByPhone());
          else this.runAction(() => this.actions.dispatch(c));
        };
      });
      return;
    }

    if (this.app === 'radio') {
      const st = this.radio.stations[this.radio.station];
      this.screenEl.innerHTML = `
        <div class="ph-card">
          <div class="ph-card-head"><span>📻 Радио Барановичи FM</span><span>${this.radio.playing ? 'ON' : 'OFF'}</span></div>
          <div>Текущая волна: <b>${st}</b></div>
          <button class="ph-btn" id="ph-r-toggle">${this.radio.playing ? '⏸ Выключить радио' : '▶ Включить радио'}</button>
          <button class="ph-btn alt" id="ph-r-next">⏭ Следующая волна</button>
        </div>`;
      document.getElementById('ph-r-toggle')?.addEventListener('click', () => {
        this.runAction(() => this.radio.toggle() ? 'Радио включено' : 'Радио выключено');
      });
      document.getElementById('ph-r-next')?.addEventListener('click', () => {
        this.runAction(() => `Волна: ${this.radio.nextStation()}`);
      });
    }
  }
}
