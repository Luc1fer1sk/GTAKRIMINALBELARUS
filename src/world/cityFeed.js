// Живая лента «Барановичи Live» и «Новости Барановичи 24»:
// NPC сами публикуют посты о событиях города, авариях, ОПГ, милиции и жизни районов.

const AMBIENT_NPC_POSTS = [
  (d, n) => ({ author: n, text: `В районе ${d} сегодня плотный движ, маршрутки летают как угорелые.` }),
  (d, n) => ({ author: n, text: `Кто в курсе, на ${d} опять ГАИ с радаром стоит или уехали уже?` }),
  (d, n) => ({ author: n, text: `Сижу на остановке (${d}), жду МАЗ-103. Хоть бы не опоздал.` }),
  (d, n) => ({ author: n, text: `Народ в ${d}, кто потерял ключи от Passat B5? Лежат у входа в Евроопт.` }),
  (d, n) => ({ author: n, text: `Вчера на Тексере пацаны мутили сходку, сегодня весь район гудит.` }),
  (d, n) => ({ author: n, text: `Говорят, Данил Мельник опять по Барановичам катает — аккуратнее на переходах!` }),
];

export class CityFeed {
  constructor() {
    this.posts = [
      { id: 1, author: 'Димон (Южный)', district: 'Южный', time: 'только что', text: 'На Ленина опять пробка, пацаны на Пассатах не поделили полосу 😅', likes: 14, liked: false, isNews: false },
      { id: 2, author: 'Барановичи 24', district: 'Центр', time: '3 мин назад', text: 'На городские маршруты вышли обновлённые автобусы МАЗ-103. Проезд 1 BYN.', likes: 31, liked: false, isNews: true },
      { id: 3, author: 'Подслушано Барановичи', district: 'Текстильный', time: '8 мин назад', text: 'Кто видел маршрутку №39? Водила валит боком на кольце как в Токио!', likes: 42, liked: false, isNews: false },
      { id: 4, author: 'Витя Текстильный', district: 'Текстильный', time: '15 мин назад', text: 'У Ледового сегодня сходка, приезжайте на бумерах и жигах.', likes: 27, liked: false, isNews: false },
    ];
    this.news = [
      { id: 101, title: 'Трафик и автобусы Барановичей', district: 'Центр', time: 'Сегодня', text: 'На улицах Ленина и Советской выросло число авто, работают автобусы №7, №14, №16 и №21.' },
      { id: 102, title: 'БелЖД: Полесский вокзал', district: 'Центр', time: 'Сегодня', text: 'Дизель-поезда курсируют по расписанию, водители — будьте внимательны на переездах.' },
    ];
    this.timer = 14;
    this.lastBreaking = '';
    this.onUpdate = null;
  }

  addPost(author, text, district = 'Центр', isNews = false) {
    const post = {
      id: Date.now() + Math.random(),
      author,
      district,
      time: 'только что',
      text,
      likes: 1 + Math.floor(Math.random() * 6),
      liked: false,
      isNews,
    };
    this.posts.unshift(post);
    if (this.posts.length > 35) this.posts.pop();
    if (isNews) {
      this.news.unshift({
        id: post.id,
        title: `Срочно • ${district}`,
        district,
        time: 'только что',
        text,
      });
      if (this.news.length > 18) this.news.pop();
      this.lastBreaking = text;
    }
    if (this.onUpdate) this.onUpdate(post);
    return post;
  }

  reportEvent(kind, district = 'Центр', actorName = 'Очевидец') {
    if (kind === 'explosion') {
      return this.addPost('Барановичи 24', `🔥 В районе ${district} взорвалась машина! Пожарные МЧС уже мчат на место.`, district, true);
    }
    if (kind === 'wanted') {
      return this.addPost('Сводка ГОВД 102', `🚨 В районе ${district} объявлен перехват Данила Мельника! Наряды ППС выехали.`, district, true);
    }
    if (kind === 'fight') {
      return this.addPost(actorName, `👊 В ${district} прямо сейчас замес на улице! Народ разбегается.`, district, false);
    }
    if (kind === 'dispatch_police') {
      return this.addPost(actorName, `🚓 Мимо ${district} пролетел наряд 102 с мигалками, кого-то жёстко принимают.`, district, false);
    }
    if (kind === 'dispatch_ambulance') {
      return this.addPost('Барановичи 24', `🚑 В ${district} вызвана скорая помощь 103.`, district, true);
    }
    if (kind === 'dispatch_fire') {
      return this.addPost('Барановичи 24', `🚒 Расчёт МЧС 101 выехал на вызов в ${district}.`, district, true);
    }
    if (kind === 'buy_car') {
      return this.addPost(actorName, `🚗 Кто-то в ${district} только что пригнал свежую тачку с av.by! Красиво жить не запретишь.`, district, false);
    }
    return null;
  }

  update(dt, npcs, nearestDistrictFn) {
    this.timer -= dt;
    if (this.timer > 0) return;
    this.timer = 16 + Math.random() * 12;
    if (!npcs || !npcs.length) return;
    const npc = npcs[Math.floor(Math.random() * npcs.length)];
    if (!npc || npc.knockedTimer > 0) return;
    const district = nearestDistrictFn ? nearestDistrictFn(npc.x, npc.z) : 'Центр';
    const maker = AMBIENT_NPC_POSTS[Math.floor(Math.random() * AMBIENT_NPC_POSTS.length)];
    const { author, text } = maker(district || 'Центр', npc.name);
    this.addPost(author, text, district || 'Центр', Math.random() < 0.25);
    npc.say('Ща в Барановичи Live запощу!', 2.6);
  }
}
