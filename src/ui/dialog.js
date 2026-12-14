// Система живого общения с NPC (жители, милиция, врачи, пожарные МЧС)

const ROLE_LABEL = {
  police: 'Милиция / ГАИ',
  medic: 'Скорая помощь (103)',
  fire: 'МЧС / Пожарная (101)',
  civil: 'Житель Барановичей',
};

function getDialogTree(npc, state) {
  const { player, wanted } = state;

  if (npc.role === 'police') {
    if (wanted > 0) {
      return {
        greeting: `Гражданин Данил Мельник! Вы в розыске (${wanted} ★)! Руки за голову!`,
        options: [
          {
            label: `Оплатить штраф (${wanted * 30} BYN) и разойтись`,
            reply: player.money >= wanted * 30
              ? 'Ладно, квитанция выписана. Больше не гоняй по Барановичам!'
              : 'Денег не хватает, парень! Беги или работай!',
            effect: () => {
              if (player.money >= wanted * 30) {
                player.money -= wanted * 30;
                state.setWanted(0);
              }
            },
          },
          {
            label: 'Дать на лапу 50 BYN, чтобы забыли',
            reply: player.money >= 50
              ? 'Хм... Ладно, я тебя сегодня не видел. Но аккуратнее.'
              : 'Пустые карманы? Попытка взятки! Получай ещё звезду!',
            effect: () => {
              if (player.money >= 50) {
                player.money -= 50;
                state.setWanted(0);
              } else {
                state.addWanted(1);
              }
            },
          },
          {
            label: '«Ничего не докажете, начальник!» (Дерзить)',
            reply: 'Ах ты ж! Всем постам, задерживаем нарушителя!',
            effect: () => state.addWanted(1),
          },
          { label: 'Молча отойти', reply: 'Стой, кому говорю!', close: true },
        ],
      };
    }
    return {
      greeting: 'Стоять. Патруль Барановичей. Чё такой нервный, Мельник? Пил или просто по жизни такой?',
      options: [
        { label: '«Всё ровно, командир. Чё там по городу сегодня?»', reply: 'Да пиздец: кто-то на «Жиге» по Советской 140 летит, кто-то на Полесских буянит. Не попадайся.' },
        { label: '«Да в сортире чуть башку не пробил, пол как каток!»', reply: 'А-а, так это ты в толчок нырнул? Весь отдел ржал, видео по чатам гуляет.' },
        { label: '«Слышь, легавый, иди нахуй отсюда!» (Нагрубить)', reply: 'Ах ты ж гнида! Всё, приплыл — пакуем в ГОВД!', effect: () => state.addWanted(1) },
        { label: '«Бывай, начальник.»', reply: 'Смотри мне, на карандаше.', close: true },
      ],
    };
  }

  if (npc.role === 'medic') {
    return {
      greeting: `Ебать, Данил, чё с тобой? Опять в унитаз упал или под тачку залетел?`,
      options: [
        {
          label: '«Доктор, зашей и вколи чё-нить, всё болит пиздец!» (Вылечить до 100% HP)',
          reply: player.hp < 100
            ? 'Ща сделаем всё по красоте. Держи укол — и больше не бухай перед туалетом!'
            : 'Да ты целый, симулянт! Вали давай, там реальных жмуров хватает.',
          effect: () => { player.hp = 100; },
        },
        { label: '«Много сегодня жмуров по Барановичам?»', reply: 'Хватает. То ОПГ чё-то не поделит, то на мосту кто-то улетит в речку.' },
        { label: '«Где тут больничка ближайшая?»', reply: 'На севере центральная, но если чё — жми 2 на трубе, прилетим с мигалкой.' },
        { label: '«От души, док, погнал!»', reply: 'Не сдохни там!', close: true },
      ],
    };
  }

  if (npc.role === 'fire') {
    return {
      greeting: `Здарова! ${npc.name}, МЧС. Если тачку спалишь — зови (3), зальём к хуям.`,
      options: [
        { label: '«Как дежурство, много горит чего?»', reply: 'Тачки ваши дымят постоянно, как вмажетесь в столб — потом взрыв на полквартала.' },
        { label: '«Дай на пожарке прокатиться, чисто вокруг площади!»', reply: 'Ага, щас! Угонишь — сам будешь с мусорами на Чкалова тереть.' },
        { label: '«Ясно, не сгори там!»', reply: 'Давай, не гони!', close: true },
      ],
    };
  }

  // Обычный житель Барановичей (18+)
  return {
    greeting: npc.inOPG
      ? `Босс, я в твоей ОПГ «Барановичи»! Кого прессуем?`
      : `Чё надо, земляк? Я ${npc.name}. Вид у тебя, как будто с утра уже в дерьме побывал.`,
    options: [
      { label: '«Да в сортире грохнулся... Чё нового на районе творится?»', reply: 'Да чё: ГАИ лютует за скорость, на Чкалова в ГОВД полгорода уже перетаскали, а так живём.' },
      {
        label: npc.inOPG ? '«Держи червонец, братан, работаем»' : '«Го в мою ОПГ „Барановичи“! Будем бабки мутить!»',
        reply: npc.inOPG
          ? 'От души, босс! На связи!'
          : 'Ебать, погнали! Я за любой кипиш, буду тащить долю в общак!',
        effect: () => {
          if (!npc.inOPG) {
            npc.inOPG = true;
            npc.say('Я в ОПГ!', 3);
          }
        },
        close: true,
      },
      {
        label: '«Скинь 20 рублей на бенз, по-братски!»',
        reply: Math.random() > 0.45
          ? 'На, держи 20 BYN, только не просади на хуйню.'
          : 'Иди нахуй, у самого в кармане ветер свистит.',
        effect: function () {
          if (this.reply.includes('На, держи')) player.money += 20;
        },
      },
      { label: '«Бывай, мужик!»', reply: 'Давай, не встрянь!', close: true },
    ],
  };
}

export class DialogUI {
  constructor(state) {
    this.state = state;
    this.activeNpc = null;
    this.tree = null;

    this.box = document.getElementById('dialog');
    this.nameEl = document.getElementById('dialog-name');
    this.roleEl = document.getElementById('dialog-role');
    this.textEl = document.getElementById('dialog-text');
    this.optsEl = document.getElementById('dialog-options');
  }

  get isOpen() {
    return this.activeNpc !== null;
  }

  open(npc) {
    this.activeNpc = npc;
    npc.talking = true;
    this.tree = getDialogTree(npc, this.state);

    this.nameEl.textContent = npc.name;
    this.roleEl.textContent = ROLE_LABEL[npc.role] || ROLE_LABEL.civil;
    this.textEl.textContent = this.tree.greeting;
    this._renderOptions();
    this.box.classList.remove('hidden');

    if (document.pointerLockElement) document.exitPointerLock();
  }

  /** Сцена задержания милицией: можно договориться или заберут в Барановичский ГОВД */
  openArrest(npc, onTakeToGOVD, onEscape) {
    if (this.isOpen) return;
    this.activeNpc = npc;
    if (npc) npc.talking = true;
    const { player, wanted } = this.state;
    const bribe = wanted * 60;
    const fine = Math.min(player.money, wanted * 30);

    this.tree = {
      options: [
        {
          label: `Договориться на месте (${bribe} BYN)`,
          reply: player.money >= bribe
            ? 'Ладно, Мельник, расходимся тихо. Но больше не попадайся!'
            : 'Денег не хватает! Оформляем доставку в ГОВД!',
          effect: () => {
            if (player.money >= bribe) {
              player.money -= bribe;
              this.state.setWanted(0);
            } else {
              onTakeToGOVD(fine);
            }
          },
          close: true,
        },
        {
          label: `Сдаться и поехать в Барановичский ГОВД (штраф ${fine} BYN)`,
          reply: 'Садись в бобик! Едем на Чкалова, 5 в Барановичский ГОВД.',
          effect: () => { onTakeToGOVD(fine); },
          close: true,
        },
        {
          label: 'Рвануть и убежать! (+1 ★)',
          reply: 'Стой, стрелять буду! Всем постам — уходит!',
          effect: () => {
            this.state.addWanted(1);
            if (onEscape) onEscape();
          },
          close: true,
        },
      ],
    };

    this.nameEl.textContent = npc ? npc.name : 'Патруль ГАИ / Милиция';
    this.roleEl.textContent = `ЗАДЕРЖАНИЕ • РОЗЫСК ${wanted} ★`;
    this.textEl.textContent = 'Стоять, милиция Барановичей! Вы задержаны. Будем договариваться на месте или едем в ГОВД на Чкалова, 5?';
    this._renderOptions();
    this.box.classList.remove('hidden');
    if (document.pointerLockElement) document.exitPointerLock();
  }

  _renderOptions() {
    this.optsEl.innerHTML = '';
    this.tree.options.forEach((opt, idx) => {
      const btn = document.createElement('button');
      btn.className = 'dialog-opt';
      btn.textContent = `${idx + 1}. ${opt.label}`;
      btn.onclick = () => this.choose(idx);
      this.optsEl.appendChild(btn);
    });
  }

  choose(idx) {
    if (!this.tree || !this.tree.options[idx]) return;
    const opt = this.tree.options[idx];
    if (opt.effect) opt.effect();
    this.textEl.textContent = opt.reply;
    if (opt.close) {
      setTimeout(() => this.close(), 900);
    }
  }

  close() {
    if (this.activeNpc) {
      this.activeNpc.talking = false;
      this.activeNpc = null;
    }
    this.tree = null;
    this.box.classList.add('hidden');
    const c = document.getElementById('game');
    if (c && document.pointerLockElement !== c) {
      try {
        const p = c.requestPointerLock?.();
        if (p && typeof p.catch === 'function') p.catch(() => {});
      } catch {}
    }
  }
}
