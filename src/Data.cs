using System.Numerics;
using SoulsFormats;
partial class Program
{
    record Arena(string Map, int Base, string Ru, string En, int Anchor, Vector3 Start, Vector3 Center, int Scale, string[] Waves);
    static string[] W(string s) => s.Split(" ");
    static Arena[] stages ={
new("m60_35_50_00",1035500000,"Двор Лоретты","Royal Moongazing Grounds",1035500800,new(-31.9f,431.12f,98),new(-21.5f,431.4f,94),7000,
W("n r nf s S ww nr sf nw W ss fw nnf swr P")),
new("m12_08_00_00",12080000,"Святилище Духа предка","Ancestor Spirit",12080800,new(1535,-1735.2f,1054),new(1546,-1735.3f,1053),7020,
W("ww sf if rs K mw ii wf wrs P fsw mi wwW gsw L")),
new("m11_00_00_00",11000000,"Трон Элдена","Elden Throne",11000800,new(34.66f,65.15f,-412.74f),new(41.82f,65.3f,-421.9f),7040,
W("g fm ee Ww D gs imm wwK efm B pff ssK eew gW R")),
new("m12_05_00_00",12050000,"Терраса Мога","Mohgwyn Palace",12050800,new(1579,-505.3f,1221.3f),new(1568,-505.2f,1226),7060,
W("em b ig ffK O eg pw msb Kf C gwm bb pew ssB A")),
new("m15_00_00_00",15000000,"Корни Святого Древа","Haligtree Roots",15000800,new(-22.99f,52.2f,487),new(-23,52.55f,474),7090,
W("b gm P efb H KK emg bw Wg U gei bK eeB gfP T")),
new("m60_52_38_00",1052380000,"Воющие дюны","Wailing Dunes",1052380950,new(-44.11f,34.3f,-43.94f),new(-48.8f,36.15f,-35.1f),7120,
W("Kf ge bw Pm B egK H wwO gb C eeH Dm KK fwU E"))
};
    record Unit(int Param, string Ru, string En);
    static Dictionary<char, Unit> pool = new()
    {
        ['n'] = new(43000006, "Странствующий вельможа", "Wandering Noble"),
        ['r'] = new(40800014, "Крыса", "Rat"),
        ['w'] = new(40700010, "Волк", "Wolf"),
        ['s'] = new(43111306, "Солдат Годрика", "Godrick Soldier"),
        ['f'] = new(43710010, "Пехотинец Годрика", "Godrick Foot Soldier"),
        ['i'] = new(30800007, "Бес", "Imp"),
        ['m'] = new(43002010, "Вельможа-чародей", "Noble Sorcerer"),
        ['e'] = new(30003214, "Изгнанник", "Exile Soldier"),
        ['g'] = new(36500034, "Страж Древа", "Guardian"),
        ['p'] = new(30200014, "Рослый изгнанник", "Large Exile"),
        ['b'] = new(35500068, "Кровавый аристократ", "Sanguine Noble"),
        ['S'] = new(43113906, "Солдат Годрика", "Soldier of Godrick"),
        ['W'] = new(40710010, "Белый волк", "White Wolf"),
        ['P'] = new(43401110, "Безумный Тыквоголовый", "Mad Pumpkin Head"),
        ['K'] = new(40500010, "Кайденский наёмник", "Kaiden Sellsword"),
        ['L'] = new(34600034, "Леонин-бастард", "Leonine Misbegotten"),
        ['D'] = new(34000034, "Дуэлянт, хранитель могил", "Grave Warden Duelist"),
        ['B'] = new(30102014, "Рыцарь-изгнанник", "Banished Knight"),
        ['R'] = new(31810065, "Алый волк", "Red Wolf"),
        ['O'] = new(48208034, "Убийца знамений", "Omenkiller"),
        ['C'] = new(25000014, "Рыцарь Горнила", "Crucible Knight"),
        ['A'] = new(48100034, "Воплощение Древа Эрд", "Erdtree Avatar"),
        ['H'] = new(38000056, "Рыцарь чистой гнили", "Cleanrot Knight"),
        ['U'] = new(21000034, "Убийца из Чёрных ножей", "Black Knife Assassin"),
        ['T'] = new(46400014, "Изъязвлённый древесный дух", "Ulcerated Tree Spirit"),
        ['E'] = new(31000010, "Охотник за колокольными сферами", "Bell Bearing Hunter")
    };
    static int[][] drops ={
[2010000,11000000,16010000],[2040000,11050000,14000000],[3180000,9000000,3050000],
[4040000,8030000,1040000],[12180000,4000000,9010000],[3140000,9040000,12180000]};
    static int[][] shop ={
[2000000,16010000,31330000,14000000],[11050000,18000000,3030000,31130000],
[3180000,9000000,3050000],[4040000,15000000,1040000],[12180000,4000000,8030000],[9010000,3140000,9040000]};
    static int[] ashes = { 11500, 11000, 21000, 20400, 60700, 10000 };
    static int[] spirits = { 236000, 232000, 212000, 248000, 201000, 207000 };
    static int[] prices = { 300, 900, 2300, 4800, 9500, 16500 };
    static int[] armor = { 670000, 730000, 660000 };
    const string hub = "m11_10_00_00", chapel = "m10_01_00_00", talkPath = "script/talk/m11_10_00_00.talkesdbnd.dcx";
    const int joined = 11100400, gift = 11100401, unlocked = 11100402, active = 11100410, cleared = 11100420, yes = 11100440, no = 11100441, cancel = 11100442, won = 11100443, death = 11100444;
    const int gear = 11100451, smith = 11100452, spiritsOpen = 11100453, portal = 11102497;
    const int msg = 88960000, lot = 8900000, merchant = 886000, button = 8870, herald = 11100601;
    static int[] runes = { 2900, 2901, 2902, 2904, 2906, 2909 };
    const int hubReady = 11102428;
    const int attempt = 11100454, finalClear = 11100455, firstTier = 11100460, lastTier = 11100466, lastWave = 11100472;
    const int spawnSignal = 11102400, randomSlot = 11102420;
    static int Amount(int w) => w + w / 5;
    static int Chance(int t, int w) => w == 0 ? 0 : 10 + t * 10 + w * 3 + (w / 5) * 5;
    static int PartialLot(int t, int w) => lot + t * 1000 + w * 10;
    static int PriorLot(int t) => lot + t * 1000 + 200;
    static int Rare(int t, int w) => drops[t][(w - 1) % 3];
    static string[] sourceMaps = { "m18_00_00_00", "m10_00_00_00", "m60_42_38_00", "m60_43_39_00", "m11_00_00_00", "m15_00_00_00", "m12_02_00_00", "m12_05_00_00" };
}
