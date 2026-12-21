using SoulsFormats;
using System.Globalization;
using System.Text;
using static System.Console;
partial class Program
{
    // Price is in runes per item. Rank 1-24 corresponds to three unlocks per arena.
    record Offer(int Rank, int Type, int Id, int Price, bool BossWeapon = false)
    {
        public int Vendor => BossWeapon ? 2 : Type switch
        {
            0 when Id >= 50000000 => 5,
            0 when Id >= 33000000 && Id < 40000000 => 3,
            0 or 1 => 0,
            2 => 4,
            3 when Id >= 200000 => 1,
            3 when Id >= 4000 && Id < 10000 => 3,
            3 => 5,
            4 => 1,
            _ => throw new ArgumentException()
        };
        public int Tier => (Rank - 1) / 3;
        public int Step => (Rank - 1) % 3;
        public int Wave => BossWeapon ? (Step + 1) * 5 : Step == 0 ? (Tier == 0 ? 1 : 0) : Step * 5;
        public int Release => Wave == 15 ? (Tier == lastStage ? won : Top(Tier + 1)) : StockFlag(Tier, Wave / 5);
    }
    const int vendorCount = 6, shopRange = 300, bonusOdds = 10, stockBase = 11100500;
    static readonly string[] vendors = ["Оружейник", "Хранитель праха", "Коллекционер", "Наставник", "Ювелир", "Интендант"];
    static readonly string[] equipTables = ["EquipParamWeapon","EquipParamProtector","EquipParamAccessory","EquipParamGoods","EquipParamGem"];
    static readonly int[] income = [200, 400, 800, 1600, 2500, 5000, 7500, 10000];
    static readonly int[] dropOdds = [20, 30, 50];
    static readonly int[][] rareWeapons = [
        [2240000, 8530000, 13040000], // Коготь боевого ястреба · Большой скимитар · Звеньевой цеп
        [22020000, 8060000, 8030000], // Когти ищеек · Тесак знамения · Клык ищейки
        [18080000, 3060000, 23070000], // Золотая алебарда · Двуручный меч Ордовиса · Посох воплощения
        [15020000, 1010000, 3150000], // Большой тесак убийцы знамений · Чёрный нож · Меч палача Марэ
        [16040000, 23140000, 9020000], // Копьё чистой гнили · Гнилой посох · Длань Малении
        [3080000, 23040000, 23080000], // Двуручник рыцаря-изгнанника · Секира дуэлянта · Челюсть зверя Падающей звезды
        [3200000, 7100000, 4020000], // Жезл смерти · Шотель затмения · Чёрный клинок Маликета
        [13030000, 16090000, 3100000], // Звёзды Бастарда · Болт Грансакса · Меч священной реликвии
    ];
    static readonly int[][] bonusWeapons = [
        [2230000, 5030000, 7150000], // Тонкий клинок вельможи · Рапира Рожера · Гросс-мессер
        [1110000, 13000000, 4100000], // Чинкуэда · Цеп ночной конницы · Двуручник с гибридным клинком
        [21130000, 19060000, 3170000], // Пата с тайнописью · Крылатая коса · Двуручник Золотого порядка
        [11060000, 20050000, 10050000], // Букет Варрэ · Кнут-лепесток Хослоу · Нагината Элеоноры
        [9080000, 9070000, 14140000], // Змеевидная костяная катана · Меч из драконьей чешуи · Секира штормовых ястребов
        [23100000, 18040000, 42000000], // Колесо Гизы · Штандарт командующего · Львиный большой лук
        [17020000, 3130000, 16120000], // Дерево Силурии · Шпиль Хелфена · Копьё смертельного ритуала
        [2140000, 4080000, 7070000], // Меч ночи и пламени · Двуручник руин · Крыло Астеля
    ];
    static int Bonus(int t, int wave) => bonusWeapons[t][wave / 5 - 1];
    static int StockFlag(int tier, int step) => tier == 0
        ? new[] { gear, smith, spiritsOpen }[step]
        : step == 0 ? Top(tier) : tier >= 6 ? 11100530 + (tier - 6) * 2 + step - 1 : stockBase + (tier - 1) * 2 + step - 1;
    static int VendorFlag(int j) => j switch { 1 or 4 or 6 => gear, 2 or 5 => spiritsOpen, 3 => smith, _ => throw new ArgumentException() };
    static int Rare(int tier, int w) => rareWeapons[tier][w / 5 - 1];
    static int Chance(int w) => dropOdds[w / 5 - 1];
    static string OddsText(int w) => w % 5 == 0 ? $"{Chance(w) / 10}%" : "";
    static string RareName(int tier, int w) => w % 5 == 0 ? titles[0][Rare(tier,w)] : "";
    // Reuse the permanent boss clear flags. Keep weapon prices independent of the rune payout.
    static IEnumerable<Offer> BossOffers()
    {
        for (int t = 0; t < rareWeapons.Length; t++)
        for (int step = 0; step < 3; step++)
        {
            int price = income[t] * 9 * (4 + step);
            yield return new Offer(t * 3 + step + 1, 0, rareWeapons[t][step], price, true);
            yield return new Offer(t * 3 + step + 1, 0, bonusWeapons[t][step], price + income[t] * 9, true);
        }
    }
    static readonly Offer[] stockList = [
        // Rank, equip type, ID, price.
        // Arena 1
        new(1, 0, 50000000, 20), // Стрела
        new(1, 0, 1000000, 150), // Кинжал
        new(1, 0, 2010000, 190), // Короткий меч
        new(1, 0, 16000000, 200), // Короткое копьё
        new(1, 0, 33000000, 200), // Посох блестящих камней
        new(1, 0, 34000000, 200), // Печать Пальца
        new(1, 3, 4000, 200), // Снаряды блестящих камней
        new(1, 3, 6000, 200), // Поджог
        new(1, 0, 30000000, 220), // Баклер
        new(1, 0, 40000000, 280), // Короткий лук
        new(1, 0, 2000000, 290), // Длинный меч
        new(1, 0, 14000000, 300), // Секира
        new(2, 3, 10100, 240), // Кузнечный камень [1]
        new(2, 1, 670200, 200), // Наручи воина
        new(2, 1, 670000, 250), // Синий тканый капюшон
        new(2, 0, 11000000, 330), // Булава
        new(2, 3, 10160, 540), // Кузнечный камень мрака [1]
        new(2, 0, 31330000, 370), // Экю
        new(3, 1, 670300, 310), // Поножи воина
        new(3, 4, 11500, 340), // Пепел Войны: Расплата
        new(3, 3, 6010, 360), // Огненный бросок
        new(3, 2, 1010, 370), // Медальон с лазурным янтарём
        new(3, 3, 4070, 400), // Блестящая дуга
        new(3, 2, 1000, 460), // Медальон с багровым янтарём
        new(3, 3, 236000, 470), // Прах призрачной медузы
        new(3, 4, 11000, 520), // Пепел Войны: Дикие удары
        new(3, 1, 670100, 530), // Синее тканое одеяние
        new(3, 0, 3030000, 600), // Армейский двуручник
        new(3, 0, 18000000, 640), // Алебарда
        new(3, 3, 232000, 790), // Прах волков-одиночек
        // Arena 2
        new(4, 0, 50010000, 32), // Огненная стрела
        new(4, 3, 10101, 480), // Кузнечный камень [2]
        new(4, 1, 1500200, 400), // Перчатки рыцаря
        new(4, 1, 1500000, 500), // Шлем рыцаря
        new(4, 4, 10100, 640), // Пепел Войны: Пронзающий выпад
        new(4, 0, 5000000, 720), // Эсток
        new(4, 3, 10161, 1080), // Кузнечный камень мрака [2]
        new(4, 0, 16010000, 760), // Копьё
        new(4, 3, 4001, 760), // Великий осколок блестящего камня
        new(4, 0, 3000000, 820), // Полуторный меч
        new(4, 0, 41000000, 840), // Длинный лук
        new(4, 3, 6421, 880), // Лечение
        new(4, 0, 12010000, 940), // Большой молот
        new(4, 4, 20100, 960), // Пепел Войны: Священный клинок
        new(5, 1, 1500300, 620), // Поножи рыцаря
        new(5, 2, 1030, 1050), // Оружейный талисман
        new(5, 2, 1020, 1050), // Медальон с зелёным янтарём
        new(5, 1, 1500100, 1100), // Доспех рыцаря
        new(5, 0, 22000000, 1200), // Крюки-когти
        new(5, 0, 10000000, 1250), // Парный клинок
        new(5, 3, 212000, 1250), // Прах скелетов-ополченцев
        new(5, 0, 31130000, 1400), // Латунный щит
        new(5, 0, 15000000, 1500), // Большой топор
        new(5, 3, 209000, 1700), // Прах почитателя предков
        new(6, 3, 4440, 1600), // Карианский резак
        new(6, 0, 11050000, 1650), // Моргенштерн
        new(7, 3, 6900, 1750), // Громовое копьё
        new(6, 0, 3180000, 1950), // Клеймор
        new(7, 0, 33250000, 2100), // Метеоритный посох
        new(6, 0, 9000000, 2150), // Утигатана
        // Arena 3
        new(7, 0, 52000000, 32), // Болт
        new(7, 3, 10102, 960), // Кузнечный камень [3]
        new(7, 1, 660200, 800), // Перчатки рыцаря-бродяги
        new(7, 1, 660000, 1000), // Шлем рыцаря-бродяги
        new(7, 3, 10162, 2175), // Кузнечный камень мрака [3]
        new(7, 0, 43020000, 1500), // Легкий арбалет
        new(7, 0, 2020000, 1500), // Палаш
        new(7, 3, 6040, 1600), // Пламя, очисти меня от скверны
        new(7, 4, 21000, 1650), // Пепел Войны: Грозовой клинок
        new(7, 0, 16050000, 1800), // Протазан
        new(7, 3, 4300, 1800), // Фаланга сияющего меча
        new(7, 0, 3040000, 1900), // Двуручник рыцаря
        new(7, 4, 20000, 2000), // Пепел Войны: Фаланга сияющего меча
        new(7, 0, 32000000, 2550), // Драконий башенный щит
        new(8, 1, 660300, 1250), // Поножи рыцаря-бродяги
        new(8, 1, 660100, 2150), // Доспех рыцаря-бродяги
        new(8, 0, 1030000, 2500), // Мизерикорд
        new(8, 2, 4000, 2550), // Талисман: щит с гербом дракона
        new(8, 0, 41020000, 2600), // Роговой лук
        new(8, 0, 31190000, 2900), // Щит карианского рыцаря
        new(8, 3, 204000, 3250), // Латенна, альбинорка
        new(8, 0, 4040000, 3250), // Цвайхендер
        new(8, 2, 1150, 3500), // Талисман с зелёной черепахой
        new(8, 3, 248000, 4250), // Прах солдат с большими щитами
        new(9, 0, 19000000, 3400), // Коса
        new(9, 0, 34030000, 3600), // Каменная печать
        new(9, 3, 4380, 3700), // Большой лук Лоретты
        new(9, 3, 6050, 3850), // Пламя, даруй мне силу
        new(9, 0, 2180000, 3900), // Меч карианского рыцаря
        new(9, 0, 3050000, 4100), // Фламберг
        // Arena 4
        new(10, 0, 50020000, 32), // Змеевидная стрела
        new(10, 3, 10103, 1950), // Кузнечный камень [4]
        new(10, 1, 340200, 1600), // Перчатки чистой гнили
        new(10, 1, 340000, 2000), // Шлем чистой гнили
        new(10, 3, 10163, 4350), // Кузнечный камень мрака [4]
        new(10, 0, 1090000, 3950), // Большой нож
        new(10, 3, 6300, 4250), // Когти кровавого пламени
        new(10, 0, 18070000, 4400), // Пила плебея-ополченца
        new(10, 0, 20020000, 5100), // Шипастый кнут
        new(10, 4, 20400, 5200), // Пепел Войны: Кровавый удар
        new(10, 0, 15060000, 5300), // Ржавый якорь
        new(10, 4, 21400, 5600), // Пепел Войны: Пламенный удар
        new(10, 3, 6210, 5900), // Чёрное пламя
        new(11, 1, 340300, 2500), // Поножи чистой гнили
        new(11, 1, 340100, 4250), // Доспех чистой гнили
        new(11, 0, 21010000, 6100), // Шипастый цестус
        new(11, 0, 1040000, 6800), // Редувия
        new(11, 0, 34080000, 6800), // Печать драконьего причастия
        new(11, 2, 2180, 7000), // Талисман когтя
        new(11, 0, 16110000, 7400), // Крестовая нагината
        new(11, 2, 2080, 7400), // Эмблема с крылатым мечом
        new(11, 3, 239000, 7900), // Рыцарь-ищейка Флоу
        new(11, 3, 247000, 8500), // Убийца знамений Ролло
        new(11, 0, 4000000, 8700), // Двуручник
        new(12, 3, 6320, 7600), // Клинок кровавого пламени
        new(12, 0, 41040000, 8000), // Змеиный лук
        new(12, 0, 6010000, 8800), // Сшиватель божественной кожи
        new(12, 0, 9010000, 10000), // Длинный клык
        new(12, 3, 4620, 10100), // Комета ночи
        new(12, 0, 12180000, 10900), // Большая звезда
        // Arena 5
        new(13, 0, 52040000, 50), // Шипастый болт
        new(13, 3, 10104, 3000), // Кузнечный камень [5]
        new(13, 1, 570200, 2500), // Перчатки Горнила
        new(13, 1, 570000, 3150), // Шлем топора Горнила
        new(13, 3, 10164, 6750), // Кузнечный камень мрака [5]
        new(13, 0, 22010000, 7500), // Змеиный клык
        new(13, 3, 4420, 8400), // Ледяной туман
        new(13, 0, 5010000, 9400), // Меч рыцаря чистой гнили
        new(13, 4, 22700, 9400), // Пепел Войны: Льдистый туман
        new(13, 3, 6260, 10400), // Защита чёрного пламени
        new(13, 0, 18050000, 10400), // Глефа ночной конницы
        new(13, 4, 60700, 10800), // Пепел Войны: Каменный меч
        new(13, 0, 32280000, 11200), // Большой щит Святого Древа
        new(14, 1, 570300, 3900), // Поножи Горнила
        new(14, 1, 570100, 6700), // Доспех топора Горнила
        new(14, 0, 32120000, 10900), // Медузий щит
        new(14, 0, 16160000, 11500), // Гнилое кристальное копьё
        new(14, 0, 33200000, 11700), // Блестящий посох академии
        new(14, 0, 5040000, 12300), // Рапира с муравьиными шипами
        new(14, 2, 2170, 12800), // Торжество родича гнили
        new(14, 2, 1041, 14200), // Милость Древа Эрд +1
        new(14, 0, 10010000, 15500), // Свежеватель божественной кожи
        new(14, 3, 201000, 16700), // Олег, рыцарь-изгнанник
        new(14, 3, 223000, 17400), // Финли, рыцарь чистой гнили
        new(15, 0, 34070000, 14300), // Печать Древа Эрд
        new(15, 3, 4431, 15300), // Лунный клинок Адула
        new(15, 0, 18100000, 16300), // Боевой серп Лоретты
        new(15, 0, 23000000, 17900), // Адский посох прелата
        new(15, 3, 6600, 18300), // Золотой обет
        new(15, 0, 9060000, 19800), // Лунная вуаль
        // Arena 6
        new(16, 0, 51000000, 100), // Большая стрела
        new(16, 3, 10105, 6000), // Кузнечный камень [6]
        new(16, 1, 470200, 5000), // Перчатки Радана
        new(16, 1, 470000, 6300), // Рыжая Грива Радана
        new(16, 3, 10165, 13500), // Кузнечный камень мрака [6]
        new(16, 0, 42040000, 20500), // Большой лук
        new(16, 3, 6100, 24500), // Великанское пламя поглотит тебя
        new(16, 3, 4021, 26300), // Комета
        new(16, 4, 10000, 28500), // Пепел Войны: Коготь льва
        new(16, 0, 33090000, 29500), // Карианский королевский скипетр
        new(16, 4, 80100, 31000), // Пепел Войны: Поступь ищейки
        new(16, 0, 23110000, 33000), // Гроза великанов
        new(16, 0, 32130000, 38000), // Каменный щит с отпечатками
        new(17, 1, 470300, 7800), // Поножи Радана
        new(17, 1, 470100, 13300), // Львиный доспех Радана
        new(17, 0, 32260000, 31000), // Большой золотой щит
        new(17, 0, 19010000, 32300), // Могильная коса
        new(17, 3, 257000, 33000), // Ога, рыцарь Рыжей Гривы
        new(17, 0, 21080000, 33800), // Звёздная сфера
        new(17, 0, 33240000, 36000), // Блестящий посох Лусата
        new(17, 3, 258000, 36300), // Лутель Безголовая
        new(17, 2, 4003, 38300), // Талисман: великий щит с гербом дракона
        new(17, 2, 1231, 40300), // Осколок Александра
        new(17, 0, 4050000, 47500), // Двуручник Бича Звёзд
        new(18, 3, 4200, 48500), // Комета Азура
        new(18, 0, 9040000, 52500), // Реки крови
        new(18, 0, 17010000, 52500), // Священное копьё Могвина
        new(18, 0, 3090000, 54500), // Двуручник тёмной луны
        new(18, 3, 207000, 60000), // Прах Ложной Слезы
        new(18, 0, 3140000, 60000), // Богохульный клинок
        new(1, 3, 1710, 40), // Bone Dart
        new(1, 3, 1700, 60), // Throwing Dagger
        new(2, 3, 900, 150), // Neutralizing Boluses
        new(3, 3, 1730, 180), // Kukri
        new(4, 3, 830, 350), // Boiled Prawn
        new(7, 3, 820, 700), // Boiled Crab
        .. ExtendedStock(),
        .. BossOffers(),
        new(1, 0, 11010000, 150) // Дубина
    ];

    static string Kind(int type,int id) => type switch
    {
        0 when id >= 50000000 => "Боеприпасы",
        0 when id >= 40000000 => "Стрелковое",
        0 when id >= 33000000 => "Посохи и печати",
        0 when id >= 30000000 => "Щиты",
        0 => "Оружие", 1 => "Доспехи", 2 => "Талисманы",
        3 when id >= 200000 => "Прах духов",
        3 when id >= 10100 => "Улучшения",
        3 when id < 4000 => "Расходники",
        3 when id < 6000 => "Чары",
        3 => "Молитвы", 4 => "Пепел Войны", _ => throw new ArgumentException()
    };
    static string Requirements(PARAM.Row row, params string[] keys)
    {
        string[] names = ["Сил", "Лов", "Мдр", "Вер", "Кол"];
        var parts = new List<string>();
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] == "") continue;
            int v = Convert.ToInt32(row[keys[i]].Value);
            if (v > 0) parts.Add(names[i] + " " + v);
        }
        return string.Join(" · ",parts);
    }
    static void BuildMarket()
    {
        var stats = equipTables.Select(n => Table(n,reg).Rows.ToDictionary(r => r.ID)).ToArray();
        var spells = Table("Magic",reg).Rows.ToDictionary(r => r.ID);
        var records = new List<(Offer Item, string Line)>();
        string header = "Ранг силы;Арена;Локация;После волны;Источник;Категория;Предмет;Цена в рунах;Шанс;Требования;Параметры базы;ID;Тип игры;Флаг открытия";
        string Format(int type,int id,int tier,int wave,int rank,string source,string price,string odds,string flag)
        {
            var row = stats[type][id];
            var name = titles[type][id].Replace('\u00a0',' ').Replace(';',',').Trim();
            Check(name.Length>0 && !name.Contains("[ERROR]"),"Unknown item " + id);
            string attrs="",info="";
            int V(string key) => Convert.ToInt32(row[key].Value);
            if (type == 0)
            {
                attrs=Requirements(row,"properStrength","properAgility","properMagic","properFaith","properLuck");
                if (id is >=30000000 and <33000000) info = $"Блок физ. {V("physGuardCutRate")}%";
                else if (id < 33000000 || id >= 40000000)
                {
                    string[] element=["физ.","магия","огонь","молния","святость"];
                    int[] attack=[V("attackBasePhysics"),V("attackBaseMagic"),V("attackBaseFire"),V("attackBaseThunder"),V("attackBaseDark")];
                    info=string.Join(" + ",attack.Select((a,i)=>a>0?$"{a} {element[i]}":"").Where(x=>x!=""));
                }
            }
            else if (type == 1)
            {
                double defense=100*(1-Convert.ToDouble(row["neutralDamageCutRate"].Value));
                info=FormattableString.Invariant($"Физ. защита {defense:0.0}% · вес {row["weight"].Value:0.0}");
            }
            else if (type == 3 && id >= 4000 && id < 10000)
            {
                var spell=spells[id];
                attrs=Requirements(spell,"","","requirementIntellect","requirementFaith","requirementLuck");
                info=$"{spell["mp"].Value} ОК · ячеек {spell["slotLength"].Value}";
            }
            else if (type == 3 && id >= 200000)
                info=V("consumeMP")>0 ? $"{V("consumeMP")} ОК" : V("consumeHP")>0 ? $"{V("consumeHP")} ОЗ" : "";
            return string.Join(';',rank,tier+1,stages[tier].Ru,wave,source,Kind(type,id),name,price,odds,attrs,info,id,type,flag);
        }
        for (int t = 0; t < stageCount; t++)
            Check(Convert.ToInt32(stats[3][runes[t]]["sellValue"].Value) == income[t], "Rune income");
        foreach (var item in stockList)
        {
            Check(item.Price > Convert.ToInt32(stats[item.Type][item.Id]["sellValue"].Value), "Resale exploit " + item.Id);
            Sell(item);
            string odds = !item.BossWeapon ? "" : item.Id == Bonus(item.Tier, item.Wave)
                ? $"{bonusOdds / 10}%" : OddsText(item.Wave);
            records.Add((item, Format(item.Type, item.Id, item.Tier, item.Wave, item.Rank,
                vendors[item.Vendor], item.Price.ToString(), odds, item.Release.ToString())));
        }
        var ordered = records.OrderBy(r => r.Item.Rank).ThenBy(r => r.Item.Price).ToArray();
        void Export(string file, Func<Offer, bool> include) =>
            File.WriteAllLines(target + "../" + file + ".csv",
                ordered.Where(r => include(r.Item)).Select(r => r.Line).Prepend(header), new UTF8Encoding(true));
        Export("Market", _ => true);
        Export("Shop", _ => true);
        Export("RareWeapons", item => item.BossWeapon);
    }
    static void Sell(Offer item)
    {
        int slot = counters[item.Vendor]++;
        Check(slot < shopRange, "Shop capacity");
        var r = CopyRow("ShopLineupParam", 100000, merchant + item.Vendor * shopRange + slot);
        Set(r,"equipId",item.Id);
        Set(r,"value",item.Price);
        Set(r,"equipType",item.Type);
        Set(r,"sellQuantity",-1);
        Set(r,"eventFlag_forStock",0);
        Set(r,"eventFlag_forRelease",item.Release);
        Set(r,"setNum",1);
        Set(r,"costType",0);
    }
}
