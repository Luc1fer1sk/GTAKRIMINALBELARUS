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
      greeting: 'Здравия желаю! Патруль Барановичей на связи. Документы в порядке?',
      options: [
        { label: '«Всё чётко, товарищ лейтенант. Как обстановка в городе?»', reply: 'Спокойно пока. Только в центре пробки у площади, да пацаны на «Жигах» дрифтят по ночам.' },
        { label: '«Меня тут в туалете чуть не убило, пол скользкий!»', reply: 'О, так это ты тот самый Мельник? В следующий раз смотри под ноги, ха-ха.' },
        { label: '«А ты сам-то откуда такой борзый?» (Нагрубить)', reply: 'Гражданин, это оскорбление при исполнении! Оформляем!', effect: () => state.addWanted(1) },
        { label: '«Всего доброго!»', reply: 'Счастливого пути. Не нарушай ПДД.', close: true },
      ],
    };
  }

  if (npc.role === 'medic') {
    return {
      greeting: `Здравствуйте, я ${npc.name}. Вижу, вы немного потрёпаны. Помочь?`,
      options: [
        {
          label: '«Доктор, спина и голова после падения в туалете болят!» (Вылечить до 100% HP)',
          reply: player.hp < 100
            ? 'Ушиб мягких тканей и сотрясение лёгкое. Вот укол и бинт — как новенький!'
            : 'Да ты здоров как бык! Но на всякий случай — береги голову.',
          effect: () => { player.hp = 100; },
        },
        { label: '«Много сегодня вызовов по Барановичам?»', reply: 'Хватает: кто на мосту газанул, кто на скользком полу упал. Работаем!' },
        { label: '«Где тут ближайшая больница?»', reply: 'Центральная больница в северной части, но наши бригады дежурят по всему городу.' },
        { label: '«Спасибо, доктор, я побежал!»', reply: 'Береги себя, Данил!', close: true },
      ],
    };
  }

  if (npc.role === 'fire') {
    return {
      greeting: `Привет! ${npc.name}, МЧС Беларуси. ЧП нет, всё под контролем?`,
      options: [
        { label: '«Как служба в Барановичах?»', reply: 'Нормально! Сегодня тихо — ни одного пожара. Только кота с дерева у Тексера снимали.' },
        { label: '«Можно на вашей пожарной машине прокатиться?»', reply: 'С ума сошёл? Это спецтехника! Хотя... если ключи не оставили в замке, то нельзя (нажми F у машины, если рискнёшь).' },
        { label: '«Понял, удачного дежурства!»', reply: 'И тебе не хворать!', close: true },
      ],
    };
  }

  // Обычный житель Барановичей
  return {
    greeting: npc.inOPG
      ? `Данил, я в твоей ОПГ «Барановичи»! Готов к движу.`
      : `Здарова, земляк! Я ${npc.name}. Ты чё такой помятый, Данил?`,
    options: [
      { label: '«Да в туалете грохнулся... Что нового на районе?»', reply: 'Говорят, по городу менты активно катаются, да и мосты над ж/д наконец-то нормальные стоят — можно с ветерком пролететь!' },
      {
        label: npc.inOPG ? '«Держи 10 BYN на общак, брат»' : '«Го в мою ОПГ „Барановичи“! Будем вместе район держать!»',
        reply: npc.inOPG
          ? 'Красава, босс! Работаем!'
          : 'Базара ноль, Данил! Теперь я с тобой — буду прикрывать и тащить долю в общак!',
        effect: () => {
          if (!npc.inOPG) {
            npc.inOPG = true;
            npc.say('Я в ОПГ!', 3);
          }
        },
        close: true,
      },
      {
        label: '«Выручи 20 рублями на бензин, брат!»',
        reply: Math.random() > 0.45
          ? 'Ладно, держи 20 BYN, только не просади всё сразу.'
          : 'Сам на мели, братан, до зарплаты три дня.',
        effect: function () {
          if (this.reply.includes('держи')) player.money += 20;
        },
      },
      { label: '«Ладно, бывай!»', reply: 'Давай, удачи на дорогах!', close: true },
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
