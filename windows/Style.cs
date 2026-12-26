using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;

// Member names match the Mac app's styles.json, so styles can be shared between the two.
// The shaders also read the numeric species code. Keep existing ordinals stable.
enum Animal {
    cat, fox, bunny, bear, dog, picture, panda, redpanda, trex, triceratops, stegosaurus, pinkdino, fish, rooster, goose, shark, seal, capybara, corgi, penguin, dolphin, turtle, owl, crab, frog, squirrel, pig, hedgehog, giraffe,
    cow, sheep, horse, goat, sheepdog, donkey, llama, camel, deer, elephant,
    hippo, rhino, lion, tiger, leopard, wolf, raccoon, kangaroo, koala, sloth,
    crocodile, lizard, snake, armadillo, mouse, hamster, jerboa, mole, rabbit, duck,
    swan, peacock, parrot, flamingo, crow, eagle, toucan, ostrich, kiwi, koi,
    piranha, seahorse, anglerfish, octopus, jellyfish, spider, scorpion, butterfly, ant, lobster
}
enum Pattern { solid, tabby, tuxedo, patches, points, spots, panda, redpanda, belly, scales, feather, giraffe, suit, hood }
enum Accessory { none, collar, bow, santa, cape }
enum TailKind { auto, classic, puff, ringed, dino }
enum Crest { auto, none, spikes, plates, frill }
enum Power { none, lightning, fire, ice, quake, shadow, stars }

static class Species
{
    public static bool isDino(this Animal a) => a == Animal.trex || a == Animal.triceratops || a == Animal.stegosaurus || a == Animal.pinkdino;
    public static bool isPanda(this Animal a) => a == Animal.panda || a == Animal.redpanda;
    public static bool isFish(this Animal a) => a == Animal.fish;
    public static bool isShark(this Animal a) => a == Animal.shark;
    public static bool isSeal(this Animal a) => a == Animal.seal;
    public static bool isOcean(this Animal a) => a == Animal.fish || a == Animal.shark || a == Animal.seal || a == Animal.dolphin || a == Animal.turtle;
    public static bool isOceanOrPolar(this Animal a) => a.isOcean() || a == Animal.penguin;
    public static bool isSwimmer(this Animal a) => a == Animal.fish || a == Animal.shark || a == Animal.dolphin;
    public static bool isBird(this Animal a) => a == Animal.rooster || a == Animal.goose || a == Animal.penguin || a == Animal.owl;
    public static bool isCrab(this Animal a) => a == Animal.crab;
    public static bool isFrog(this Animal a) => a == Animal.frog;
    public static bool isSquirrel(this Animal a) => a == Animal.squirrel;
    public static bool isGiraffe(this Animal a) => a == Animal.giraffe;
    public static TailKind defaultTail(this Animal a) => a switch
    {
        Animal.bunny or Animal.bear or Animal.panda or Animal.capybara or Animal.corgi => TailKind.puff,
        Animal.redpanda => TailKind.ringed,
        Animal.squirrel => TailKind.ringed,
        Animal.hedgehog => TailKind.puff,
        Animal.trex or Animal.triceratops or Animal.stegosaurus or Animal.pinkdino => TailKind.dino,
        _ => a.Profile()?.tail ?? TailKind.classic,
    };
    public static Crest defaultCrest(this Animal a) => a switch
    {
        Animal.trex or Animal.pinkdino => Crest.spikes,
        Animal.stegosaurus => Crest.plates,
        Animal.triceratops => Crest.frill,
        Animal.hedgehog => Crest.spikes,
        _ => Crest.none,
    };
}

/// Everything that makes one character look different from another. Colours are "RRGGBB".
sealed class Style
{
    public string id = Guid.NewGuid().ToString().ToUpperInvariant(), name = "Midnight";
    public Animal animal = Animal.cat;
    public Pattern pattern = Pattern.solid;
    public string fur = "050505", fur2 = "2A2A2A", eye = "E5B437", pupil = "050505";
    public float pupilSize = 0.68f, eyeSize = 1;
    public string outline = "FAFAF7";
    public float outlineWidth = 1;
    public string inner = "161616";
    public bool nose = false;
    public string accent = "E5B437";
    public Accessory accessory = Accessory.none;
    public string accessoryColor = "D8392F";
    public float chub = 1, head = 1, ears = 1, tail = 1, fluff = 1;
    public string word = "MEOW!", emoji = "\U0001F438", imageFile = null;

    public TailKind tailKind = TailKind.auto;
    public Crest crest = Crest.auto;
    public Power hero = Power.none;
    public TailKind resolvedTail => tailKind == TailKind.auto ? animal.defaultTail() : tailKind;
    public Crest resolvedCrest => crest == Crest.auto ? animal.defaultCrest() : crest;
    public string ShortName => Names.TryGetValue(id, out var value) ? value : name;

    public static readonly string[] AnimalLabels = {
        "猫咪 · Cat", "赤狐 · Fox", "雪兔 · Bunny", "棕熊 · Bear", "小狗 · Dog", "表情/图片 · Emoji",
        "大熊猫 · Giant Panda", "小熊猫 · Red Panda", "霸王龙 · T-Rex", "三角龙 · Triceratops", "剑龙 · Stegosaurus", "糖果粉恐龙 · Pink Dino",
        "游鱼 · Fish", "公鸡 · Rooster", "鹅 · Goose", "鲨鱼 · Shark", "海豹 · Seal", "水豚 · Capybara",
        "柯基 · Corgi", "帝企鹅 · Penguin", "海豚 · Dolphin", "海龟 · Sea Turtle", "猫头鹰 · Owl", "螃蟹 · Crab",
        "绿蛙 · Frog", "松鼠 · Squirrel", "小猪 · Pig", "刺猬 · Hedgehog", "长颈鹿 · Giraffe", "奶牛 · Cow",
        "绵羊 · Sheep", "白马 · Horse", "山羊 · Goat", "牧羊犬 · Sheepdog", "毛驴 · Donkey", "羊驼 · Llama",
        "骆驼 · Camel", "小鹿 · Deer", "大象 · Elephant", "河马 · Hippo", "犀牛 · Rhino", "狮子 · Lion",
        "老虎 · Tiger", "豹子 · Leopard", "灰狼 · Wolf", "浣熊 · Raccoon", "袋鼠 · Kangaroo", "考拉 · Koala",
        "树懒 · Sloth", "鳄鱼 · Crocodile", "蜥蜴 · Lizard", "小蛇 · Snake", "犰狳 · Armadillo", "小老鼠 · Mouse",
        "仓鼠 · Hamster", "跳鼠 · Jerboa", "鼹鼠 · Mole", "野兔 · Rabbit", "鸭子 · Duck", "天鹅 · Swan",
        "孔雀 · Peacock", "鹦鹉 · Parrot", "火烈鸟 · Flamingo", "乌鸦 · Crow", "雄鹰 · Eagle", "巨嘴鸟 · Toucan",
        "鸵鸟 · Ostrich", "几维鸟 · Kiwi", "锦鲤 · Koi", "食人鱼 · Piranha", "海马 · Seahorse", "鮟鱇鱼 · Anglerfish",
        "章鱼 · Octopus", "水母 · Jellyfish", "蜘蛛 · Spider", "蝎子 · Scorpion", "蝴蝶 · Butterfly", "蚂蚁 · Ant",
        "龙虾 · Lobster"
    };
    public static readonly string[] PatternLabels = { "纯色 · Solid", "虎斑 · Tabby", "燕尾 · Tuxedo", "三花斑块 · Patches", "重点色 · Points", "波点 · Spots", "熊猫黑白 · Panda", "小熊猫面纹 · Red Panda", "恐龙肚皮 · Dino belly", "鱼鳞 · Scales", "羽毛 · Feathers", "长颈鹿斑纹 · Giraffe patches", "战衣与面罩 · Hero mask", "战衣与头套 · Hero hood" };
    public static readonly string[] AccessoryLabels = { "无 · None", "铃铛项圈 · Collar", "蝴蝶结 · Bow", "圣诞帽 · Santa Hat", "披风 · Cape" };
    public static readonly string[] TailKindLabels = { "跟随物种 · Auto", "经典长尾 · Classic", "圆球短尾 · Round puff", "环纹蓬松尾 · Ringed bushy", "恐龙粗尾 · Dino tail" };
    public static readonly string[] CrestLabels = { "跟随物种 · Auto", "无 · None", "锯齿背刺 · Dino spikes", "剑龙背板 · Stego plates", "三角龙颈盾与角 · Frill & horns" };
    public static readonly string[] PowerLabels = { "无 · None", "闪电 · Lightning", "火焰 · Fire", "冰雪 · Ice", "地震 · Earthquake", "暗影 · Shadow", "星尘 · Stardust" };
    public static readonly string[] Words = {
        "MEOW!", "YIP!", "SQUEAK!", "ROAR!", "WOOF!", "HEY!",
        "MUNCH!", "CHIRP!", "RAWR!", "STOMP!", "GROWL!", "MEEP!",
        "BLUB!", "COCK-A-DOODLE!", "HONK!", "CHOMP!", "ARF!", "CHILL~",
        "BORK!", "NOOT!", "CLICK!", "BLOOP!", "HOOT!", "CLICK!",
        "RIBBIT!", "CHIRP!", "OINK!", "HISS!", "MOO!", "MOO!",
        "BAA!", "NEIGH!", "BAA!", "WOOF!", "BRAY!", "BAA!",
        "GRR!", "BARK!", "PAW!", "WHEE!", "SNORT!", "ROAR!",
        "ROAR!", "ROAR!", "HOWL!", "CHIRP!", "HOP!", "MEOW!",
        "SIGH~", "GRR!", "TICK!", "HISS!", "CLATTER!", "SQUEAK!",
        "SQUEAK!", "TRILL!", "SQUEAK!", "THUMP!", "QUACK!", "HISS!",
        "SCREECH!", "SQUAWK!", "HONK!", "CAW!", "SCREECH!", "CLATTER!",
        "BOOM!", "SHRIEK!", "PLOP!", "CHOMP!", "SNICK!", "LURE!",
        "BLUB!", "PULSE!", "TICK!", "CHITTER!", "FLUTTER!", "SCRATCH!",
        "CLICK!"
    };
    public static string Word(Animal a) => Words[(int)a];
    static readonly Dictionary<string, string> Names = new Dictionary<string, string> {
        ["midnight"] = "午夜黑猫",
        ["marmalade"] = "橘子虎斑",
        ["tuxedo"] = "燕尾绅士",
        ["calico"] = "三花团子",
        ["siamese"] = "暹罗奶茶",
        ["smoke"] = "烟灰胖喵",
        ["fox"] = "绒尾赤狐",
        ["bunny"] = "垂耳雪兔",
        ["bear"] = "蜂蜜棕熊",
        ["puppy"] = "奶斑小狗",
        ["santa"] = "圣诞黑喵",
        ["frog"] = "萌蛙表情",
        ["panda"] = "大熊猫",
        ["redpanda"] = "小熊猫",
        ["trex"] = "霸王龙",
        ["triceratops"] = "三角龙",
        ["stegosaurus"] = "剑龙",
        ["pinkdino"] = "糖果粉恐龙",
        ["goldfish"] = "金鱼",
        ["tangfish"] = "蓝吊鱼",
        ["rooster"] = "公鸡",
        ["goose"] = "鹅",
        ["shark"] = "大白鲨",
        ["seal"] = "小海豹",
        ["capybara"] = "水豚卡皮巴拉",
        ["corgi"] = "柯基犬",
        ["penguin"] = "帝企鹅",
        ["dolphin"] = "小海豚",
        ["turtle"] = "小海龟",
        ["owl"] = "猫头鹰",
        ["crab"] = "花蟹",
        ["treefrog"] = "绿皮蛙",
        ["squirrel"] = "小松鼠",
        ["pig"] = "小粉猪",
        ["hedgehog"] = "小刺猬",
        ["giraffe"] = "长颈鹿",
        ["voltpaw"] = "闪电猫",
        ["emberfox"] = "烈焰狐",
        ["frostbun"] = "冰霜兔",
        ["bouldor"] = "撼地熊",
        ["duskclaw"] = "暗影猫",
        ["novahound"] = "星尘犬",
        ["cow"] = "奶牛",
        ["sheep"] = "绵羊",
        ["horse"] = "白马",
        ["goat"] = "山羊",
        ["sheepdog"] = "牧羊犬",
        ["donkey"] = "毛驴",
        ["llama"] = "羊驼",
        ["camel"] = "骆驼",
        ["deer"] = "小鹿",
        ["elephant"] = "大象",
        ["hippo"] = "河马",
        ["rhino"] = "犀牛",
        ["lion"] = "狮子",
        ["tiger"] = "老虎",
        ["leopard"] = "豹子",
        ["wolf"] = "灰狼",
        ["raccoon"] = "浣熊",
        ["kangaroo"] = "袋鼠",
        ["koala"] = "考拉",
        ["sloth"] = "树懒",
        ["crocodile"] = "鳄鱼",
        ["lizard"] = "蜥蜴",
        ["snake"] = "小蛇",
        ["armadillo"] = "犰狳",
        ["mouse"] = "小老鼠",
        ["hamster"] = "仓鼠",
        ["jerboa"] = "跳鼠",
        ["mole"] = "鼹鼠",
        ["rabbit"] = "野兔",
        ["duck"] = "鸭子",
        ["swan"] = "天鹅",
        ["peacock"] = "孔雀",
        ["parrot"] = "鹦鹉",
        ["flamingo"] = "火烈鸟",
        ["crow"] = "乌鸦",
        ["eagle"] = "雄鹰",
        ["toucan"] = "巨嘴鸟",
        ["ostrich"] = "鸵鸟",
        ["kiwi"] = "几维鸟",
        ["koi"] = "锦鲤",
        ["piranha"] = "食人鱼",
        ["seahorse"] = "海马",
        ["anglerfish"] = "鮟鱇鱼",
        ["octopus"] = "章鱼",
        ["jellyfish"] = "水母",
        ["spider"] = "蜘蛛",
        ["scorpion"] = "蝎子",
        ["butterfly"] = "蝴蝶",
        ["ant"] = "蚂蚁",
        ["lobster"] = "龙虾",
    };
    public static readonly Style[] Builtins = {
        new Style { id = "midnight" },
        new Style { id = "marmalade", name = "Marmalade", pattern = Pattern.tabby, fur = "F08C2E", fur2 = "B9531A", eye = "FFFFFF", pupil = "1A1210", pupilSize = 0.84f, inner = "F6B07A", nose = false },
        new Style { id = "tuxedo", name = "Tuxedo", pattern = Pattern.tuxedo, fur = "17181C", fur2 = "FBFAF6", eye = "8CCB5E", pupil = "0B0B0B", pupilSize = 0.7f, outline = "D9DCE3", inner = "E9A7A7", nose = true, accessory = Accessory.bow },
        new Style { id = "calico", name = "Calico", pattern = Pattern.patches, fur = "FBF5EA", fur2 = "E58A3A", eye = "5B9E6B", pupil = "171310", pupilSize = 0.74f, outline = "C9BBA6", inner = "F2B6AC", nose = true },
        new Style { id = "siamese", name = "Siamese", pattern = Pattern.points, fur = "EFE2CC", fur2 = "4A382F", eye = "6FB6E8", pupil = "14202B", pupilSize = 0.62f, inner = "6B5145", nose = false },
        new Style { id = "smoke", name = "Smoke", pattern = Pattern.tabby, fur = "8E97A3", fur2 = "59626F", eye = "F2D24B", pupil = "15181C", pupilSize = 0.66f, inner = "C8A3A6", nose = true, accessory = Accessory.collar, chub = 1.1f },
        new Style { id = "fox", name = "Fox", animal = Animal.fox, pattern = Pattern.tuxedo, fur = "E2642B", fur2 = "FFF6EA", eye = "2A1712", pupil = "1A0E0A", pupilSize = 0.9f, eyeSize = 0.85f, inner = "3A2019", nose = true, ears = 1.05f, tail = 1.05f, fluff = 2.6f, word = "YIP!" },
        new Style { id = "bunny", name = "Bunny", animal = Animal.bunny, pattern = Pattern.solid, fur = "FFF9F3", fur2 = "F3DCD3", eye = "3A2B2B", pupil = "241919", pupilSize = 0.9f, outline = "D9C6BF", inner = "F6B8BE", nose = true, accent = "F08CA0", word = "SQUEAK!" },
        new Style { id = "bear", name = "Bear", animal = Animal.bear, pattern = Pattern.solid, fur = "8A5A3A", fur2 = "D9B48C", eye = "20130C", pupil = "160C07", pupilSize = 0.9f, eyeSize = 0.8f, inner = "D9B48C", nose = true, chub = 1.18f, word = "ROAR!" },
        new Style { id = "puppy", name = "Puppy", animal = Animal.dog, pattern = Pattern.patches, fur = "FFF4E2", fur2 = "A86A3D", eye = "2A1B12", pupil = "1B110B", pupilSize = 0.9f, outline = "CDB79C", inner = "A86A3D", nose = true, accessory = Accessory.collar, accessoryColor = "3E8EDE", word = "WOOF!" },
        new Style { id = "santa", name = "Santa Paws", fur = "050505", accessory = Accessory.santa },
        new Style { id = "frog", name = "Emoji", animal = Animal.picture, word = "RIBBIT!", emoji = "🐸" },
        new Style { id = "panda", name = "Giant Panda", animal = Animal.panda, pattern = Pattern.panda, fur = "F8F6F1", fur2 = "1B1B1D", eye = "F6F1E4", pupil = "0A0A0A", pupilSize = 0.62f, eyeSize = 0.92f, outline = "D6D3CC", inner = "2A2A2C", nose = true, accent = "7BC67E", accessoryColor = "1B1B1D", chub = 1.3f, head = 1.1f, ears = 1.0f, tail = 0.9f, word = "MUNCH!" },
        new Style { id = "redpanda", name = "Red Panda", animal = Animal.redpanda, pattern = Pattern.redpanda, fur = "C8552A", fur2 = "4A2418", eye = "3A2218", pupil = "140A06", pupilSize = 0.88f, eyeSize = 1.0f, outline = "F4E6D4", inner = "F8EBDD", nose = true, accent = "F2B35E", accessoryColor = "4A2418", chub = 0.96f, head = 1.04f, ears = 1.08f, tail = 1.2f, fluff = 2.3f, word = "CHIRP!" },
        new Style { id = "trex", name = "T-Rex", animal = Animal.trex, pattern = Pattern.belly, fur = "3F9A4E", fur2 = "F1DE7A", eye = "F6C945", pupil = "141414", pupilSize = 0.8f, outline = "EAF5E4", inner = "2E7A3C", nose = true, accent = "F1DE7A", accessoryColor = "2C6E3A", chub = 1.14f, head = 1.1f, tail = 1.15f, word = "RAWR!" },
        new Style { id = "triceratops", name = "Triceratops", animal = Animal.triceratops, pattern = Pattern.belly, fur = "6E8C9E", fur2 = "F2E6CC", eye = "2B2B30", pupil = "101014", pupilSize = 0.86f, eyeSize = 0.9f, outline = "E8EEF1", inner = "D9C7A4", nose = true, accent = "F2E6CC", accessoryColor = "E9D7B0", chub = 1.24f, head = 1.06f, tail = 0.85f, word = "STOMP!" },
        new Style { id = "stegosaurus", name = "Stegosaurus", animal = Animal.stegosaurus, pattern = Pattern.belly, fur = "E39A3B", fur2 = "F8E3B0", eye = "3A2414", pupil = "160C06", pupilSize = 0.86f, eyeSize = 0.92f, outline = "FBF0DC", inner = "C9702A", nose = true, accent = "C9702A", accessoryColor = "B5532A", chub = 1.18f, head = 0.98f, tail = 1.1f, word = "GROWL!" },
        new Style { id = "pinkdino", name = "Pink Dino", animal = Animal.pinkdino, pattern = Pattern.belly, fur = "F5A9C6", fur2 = "FFF1E6", eye = "4A2A3A", pupil = "1E0E18", pupilSize = 0.9f, eyeSize = 1.12f, outline = "FFF6FA", inner = "F7C6DA", nose = true, accent = "C9B3F0", accessoryColor = "C3AAEE", chub = 1.08f, head = 1.12f, tail = 0.95f, word = "MEEP!" },
        new Style { id = "goldfish", name = "Goldfish", animal = Animal.fish, pattern = Pattern.scales, fur = "F08A3C", fur2 = "FFE2B0", eye = "2A1A10", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.1f, outline = "FFF3DC", inner = "FFD08A", nose = false, accent = "FFC24D", accessoryColor = "E2571F", chub = 1.16f, head = 1.05f, ears = 1.0f, tail = 1.2f, fluff = 1.4f, word = "BLUB!" },
        new Style { id = "tangfish", name = "Blue Tang", animal = Animal.fish, pattern = Pattern.scales, fur = "3F7BD6", fur2 = "F5D64A", eye = "101820", pupil = "000000", pupilSize = 0.8f, eyeSize = 1.05f, outline = "EAF4FF", inner = "FFD166", nose = false, accent = "F5D64A", accessoryColor = "FFC24D", chub = 1.22f, head = 1.02f, tail = 1.05f, fluff = 1.1f, word = "BLUB!" },
        new Style { id = "rooster", name = "Rooster", animal = Animal.rooster, pattern = Pattern.feather, fur = "C33A1E", fur2 = "F2C14E", eye = "F2A516", pupil = "1A1008", pupilSize = 0.74f, eyeSize = 1.02f, outline = "FFF6E8", inner = "F5A516", nose = false, accent = "E8452F", accessoryColor = "E8452F", chub = 1.06f, head = 0.98f, ears = 1.0f, tail = 1.35f, fluff = 1.9f, word = "COCK-A-DOODLE!" },
        new Style { id = "goose", name = "Goose", animal = Animal.goose, pattern = Pattern.feather, fur = "FBFAF6", fur2 = "E4E2DA", eye = "2A2018", pupil = "120C08", pupilSize = 0.8f, eyeSize = 1.0f, outline = "FFFFFF", inner = "F5C542", nose = false, accent = "F5A516", accessoryColor = "F5761A", chub = 1.14f, head = 0.95f, ears = 1.0f, tail = 1.05f, fluff = 1.2f, word = "HONK!" },
        new Style { id = "shark", name = "Great White Shark", animal = Animal.shark, pattern = Pattern.belly, fur = "4A6D8C", fur2 = "F4F7FA", eye = "1A2430", pupil = "05080C", pupilSize = 0.84f, eyeSize = 1.02f, outline = "EBF3FA", inner = "3B5A75", nose = false, accent = "6E95B8", accessoryColor = "3A5770", chub = 1.08f, head = 1.02f, ears = 1.15f, tail = 1.25f, fluff = 1.0f, word = "CHOMP!" },
        new Style { id = "seal", name = "Harbor Seal", animal = Animal.seal, pattern = Pattern.spots, fur = "ECEEEB", fur2 = "B4BBC2", eye = "1A1816", pupil = "080808", pupilSize = 0.88f, eyeSize = 1.18f, outline = "FFFFFF", inner = "C5CBD0", nose = true, accent = "8EA2B2", accessoryColor = "9AA6B2", chub = 1.26f, head = 1.04f, ears = 1.0f, tail = 1.05f, fluff = 1.0f, word = "ARF!" },
        new Style { id = "capybara", name = "Capybara", animal = Animal.capybara, pattern = Pattern.solid, fur = "9C6B43", fur2 = "6B4428", eye = "2B1D12", pupil = "120B06", pupilSize = 0.78f, eyeSize = 0.82f, outline = "F5EADF", inner = "7D5132", nose = true, accent = "F58A1F", accessoryColor = "F58A1F", chub = 1.28f, head = 1.08f, ears = 0.75f, tail = 0.4f, fluff = 1.0f, word = "CHILL~" },
        new Style { id = "corgi", name = "Corgi", animal = Animal.corgi, pattern = Pattern.tuxedo, fur = "D98A36", fur2 = "FFFBF5", eye = "28180E", pupil = "120A05", pupilSize = 0.86f, eyeSize = 1.02f, outline = "FFF5E6", inner = "F2B5A7", nose = true, accent = "E8A148", accessoryColor = "E0583E", chub = 1.16f, head = 1.06f, ears = 1.12f, tail = 0.45f, fluff = 1.3f, word = "BORK!" },
        new Style { id = "penguin", name = "Emperor Penguin", animal = Animal.penguin, pattern = Pattern.tuxedo, fur = "1C222B", fur2 = "FBFCFE", eye = "1A1C20", pupil = "080A0C", pupilSize = 0.86f, eyeSize = 1.02f, outline = "EBF0F7", inner = "F29B2E", nose = false, accent = "F7C844", accessoryColor = "F29B2E", chub = 1.22f, head = 1.02f, ears = 1.0f, tail = 0.7f, fluff = 1.0f, word = "NOOT!" },
        new Style { id = "dolphin", name = "Bottlenose Dolphin", animal = Animal.dolphin, pattern = Pattern.belly, fur = "5D9EC9", fur2 = "F7F3F5", eye = "1A2633", pupil = "060A10", pupilSize = 0.84f, eyeSize = 1.06f, outline = "ECF5FC", inner = "4B8AB5", nose = false, accent = "8DC4E6", accessoryColor = "4A86B0", chub = 1.06f, head = 1.02f, ears = 1.05f, tail = 1.22f, fluff = 1.0f, word = "CLICK!" },
        new Style { id = "turtle", name = "Sea Turtle", animal = Animal.turtle, pattern = Pattern.belly, fur = "5EA85C", fur2 = "F2E8B6", eye = "1E2418", pupil = "080C06", pupilSize = 0.86f, eyeSize = 1.14f, outline = "F0F8EC", inner = "478A47", nose = false, accent = "2E7D4A", accessoryColor = "2E7D4A", chub = 1.18f, head = 0.96f, ears = 1.08f, tail = 0.8f, fluff = 1.0f, word = "BLOOP!" },
        new Style { id = "owl", name = "Owl", animal = Animal.owl, pattern = Pattern.spots, fur = "8E6242", fur2 = "F5E6CE", eye = "F4B928", pupil = "140C06", pupilSize = 0.72f, eyeSize = 1.32f, outline = "FAF2E6", inner = "F2B632", nose = false, accent = "6B462C", accessoryColor = "6B462C", chub = 1.24f, head = 1.12f, ears = 1.0f, tail = 0.75f, fluff = 1.4f, word = "HOOT!" },
        new Style { id = "crab", name = "Flower Crab", animal = Animal.crab, pattern = Pattern.solid, fur = "C25B3A", fur2 = "F4E3C6", eye = "1A1210", pupil = "0A0605", pupilSize = 0.8f, eyeSize = 1.1f, outline = "FFF1E0", inner = "E8794A", nose = false, accent = "E8794A", accessoryColor = "E8794A", chub = 1.14f, head = 0.9f, ears = 1.0f, tail = 0.5f, fluff = 1.0f, word = "CLICK!" },
        new Style { id = "treefrog", name = "Tree Frog", animal = Animal.frog, pattern = Pattern.belly, fur = "6BB04E", fur2 = "EFE8C8", eye = "E8B23A", pupil = "1A1408", pupilSize = 0.74f, eyeSize = 1.2f, outline = "EAF7D8", inner = "E8B23A", nose = false, accent = "E8B23A", accessoryColor = "E8B23A", chub = 1.22f, head = 1.16f, ears = 1.0f, tail = 0.3f, fluff = 1.0f, word = "RIBBIT!" },
        new Style { id = "squirrel", name = "Squirrel", animal = Animal.squirrel, pattern = Pattern.solid, fur = "B4723A", fur2 = "F0DDC0", eye = "2A1A10", pupil = "120B06", pupilSize = 0.9f, eyeSize = 1.04f, outline = "FFF3E0", inner = "E8B49A", nose = true, accent = "F0DDC0", accessoryColor = "8A5426", chub = 1.02f, head = 1.1f, ears = 1.25f, tail = 1.2f, fluff = 2.6f, word = "CHIRP!" },
        new Style { id = "pig", name = "Pink Pig", animal = Animal.pig, pattern = Pattern.patches, fur = "F2A7B5", fur2 = "F7DDE2", eye = "3A2028", pupil = "1A0E12", pupilSize = 0.84f, eyeSize = 0.98f, outline = "FFEFF2", inner = "F27C90", nose = true, accent = "F27C90", accessoryColor = "F27C90", chub = 1.26f, head = 1.06f, ears = 1.0f, tail = 0.55f, fluff = 1.0f, word = "OINK!" },
        new Style { id = "hedgehog", name = "Hedgehog", animal = Animal.hedgehog, pattern = Pattern.solid, fur = "9A7856", fur2 = "E8DAC4", eye = "1A1210", pupil = "080605", pupilSize = 0.86f, eyeSize = 1.06f, outline = "FBF3E6", inner = "D8C4A8", nose = true, accent = "6B4A2E", accessoryColor = "6B4A2E", chub = 1.18f, head = 0.96f, ears = 0.7f, tail = 0.4f, fluff = 1.0f, word = "HISS!" },
        new Style { id = "giraffe", name = "Giraffe", animal = Animal.giraffe, pattern = Pattern.giraffe, fur = "F0C264", fur2 = "8A5A22", eye = "2A1C10", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.08f, outline = "FFF6DE", inner = "C08A4A", nose = false, accent = "6B4A2E", accessoryColor = "6B4A2E", chub = 1.06f, head = 0.96f, ears = 0.95f, tail = 0.8f, fluff = 1.0f, word = "MOO!" },
        new Style { id = "voltpaw", name = "Voltpaw", animal = Animal.cat, pattern = Pattern.hood, fur = "FFD9A0", fur2 = "4B2A9B", eye = "FFFFFF", pupil = "1B1036", pupilSize = 0.72f, inner = "FFC83D", nose = true, accent = "27C4F5", accessory = Accessory.cape, accessoryColor = "FFC21F", word = "ZAP!", hero = Power.lightning },
        new Style { id = "emberfox", name = "Emberfox", animal = Animal.fox, pattern = Pattern.suit, fur = "E2642B", fur2 = "2C2A33", eye = "FFFFFF", pupil = "1A0E0A", pupilSize = 0.75f, eyeSize = 0.95f, inner = "3A2019", nose = true, accent = "FF7A1A", accessory = Accessory.cape, accessoryColor = "E8352B", ears = 1.05f, tail = 1.05f, fluff = 2.6f, word = "FWOOSH!", hero = Power.fire },
        new Style { id = "frostbun", name = "Frostbun", animal = Animal.bunny, pattern = Pattern.suit, fur = "FFFFFF", fur2 = "3D8FD1", eye = "FFFFFF", pupil = "123A5E", pupilSize = 0.78f, outline = "D3E6F2", inner = "A9DCF5", nose = true, accent = "5BC4F0", accessory = Accessory.cape, accessoryColor = "BFEAFB", word = "BRRR!", hero = Power.ice },
        new Style { id = "bouldor", name = "Bouldor", animal = Animal.bear, pattern = Pattern.suit, fur = "A8704A", fur2 = "1F8A63", eye = "FFFFFF", pupil = "160C07", pupilSize = 0.75f, eyeSize = 0.9f, inner = "D9B48C", nose = true, accent = "E0A03A", accessory = Accessory.cape, accessoryColor = "E8702A", chub = 1.24f, word = "BOOM!", hero = Power.quake },
        new Style { id = "duskclaw", name = "Duskclaw", animal = Animal.cat, pattern = Pattern.hood, fur = "8D8797", fur2 = "1E1B2B", eye = "7CF0B4", pupil = "10131A", pupilSize = 0.5f, inner = "4A3F6B", accent = "7A4FE0", accessory = Accessory.cape, accessoryColor = "5038B0", word = "POOF!", hero = Power.shadow },
        new Style { id = "novahound", name = "Novahound", animal = Animal.dog, pattern = Pattern.suit, fur = "FFF4E2", fur2 = "0F8B8D", eye = "FFFFFF", pupil = "1B110B", pupilSize = 0.78f, outline = "CDB79C", inner = "A86A3D", nose = true, accent = "FFC933", accessory = Accessory.cape, accessoryColor = "F0569A", word = "TA-DA!", hero = Power.stars },
        new Style { id = "cow", name = "Cow", animal = Animal.cow, pattern = Pattern.patches, fur = "F5EFE6", fur2 = "2A2018", eye = "2A1C10", pupil = "120C06", pupilSize = 0.82f, eyeSize = 1.02f, outline = "FFFFFF", inner = "E8A8A0", nose = false, accent = "E05A4A", accessoryColor = "E05A4A", chub = 1.24f, head = 1.05f, ears = 0.95f, tail = 1.0f, fluff = 1.0f, word = "MOO!" },
        new Style { id = "sheep", name = "Sheep", animal = Animal.sheep, pattern = Pattern.solid, fur = "F2EDE2", fur2 = "3A3228", eye = "2A2018", pupil = "120C06", pupilSize = 0.86f, eyeSize = 1.0f, outline = "FFFFFF", inner = "E8C0C8", nose = false, accent = "C8A46A", accessoryColor = "C8A46A", chub = 1.26f, head = 0.92f, ears = 0.7f, tail = 0.4f, fluff = 1.4f, word = "BAA!" },
        new Style { id = "horse", name = "Horse", animal = Animal.horse, pattern = Pattern.solid, fur = "F2EDE4", fur2 = "5A4A3A", eye = "3A2A18", pupil = "1A1008", pupilSize = 0.84f, eyeSize = 1.04f, outline = "FFFFFF", inner = "E8B0A0", nose = false, accent = "8A5A2E", accessoryColor = "8A5A2E", chub = 1.14f, head = 1.06f, ears = 1.0f, tail = 1.2f, fluff = 1.0f, word = "NEIGH!" },
        new Style { id = "goat", name = "Goat", animal = Animal.goat, pattern = Pattern.solid, fur = "E8E2D6", fur2 = "4A3E30", eye = "2A2018", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "FFFFFF", inner = "D8C8B8", nose = false, accent = "9A7A5A", accessoryColor = "9A7A5A", chub = 1.06f, head = 0.94f, ears = 1.1f, tail = 0.5f, fluff = 1.0f, word = "BAA!" },
        new Style { id = "sheepdog", name = "Sheepdog", animal = Animal.sheepdog, pattern = Pattern.patches, fur = "FAF5EC", fur2 = "2E2A24", eye = "3A2418", pupil = "1A0E06", pupilSize = 0.86f, eyeSize = 1.0f, outline = "FFFFFF", inner = "E8B8A8", nose = false, accent = "4A4238", accessoryColor = "4A4238", chub = 1.1f, head = 1.0f, ears = 1.1f, tail = 0.9f, fluff = 1.0f, word = "WOOF!" },
        new Style { id = "donkey", name = "Donkey", animal = Animal.donkey, pattern = Pattern.solid, fur = "B8AC98", fur2 = "6A5C48", eye = "2A1C10", pupil = "120C06", pupilSize = 0.84f, eyeSize = 1.0f, outline = "FFF8EE", inner = "D8C0A8", nose = false, accent = "7A6A52", accessoryColor = "7A6A52", chub = 1.1f, head = 1.06f, ears = 1.35f, tail = 0.9f, fluff = 1.0f, word = "BRAY!" },
        new Style { id = "llama", name = "Llama", animal = Animal.llama, pattern = Pattern.solid, fur = "E8D8C0", fur2 = "A08864", eye = "2A1C10", pupil = "120C06", pupilSize = 0.84f, eyeSize = 1.0f, outline = "FFFAF0", inner = "E0B0A0", nose = false, accent = "8A6A4A", accessoryColor = "8A6A4A", chub = 1.12f, head = 0.96f, ears = 1.2f, tail = 0.5f, fluff = 1.0f, word = "BAA!" },
        new Style { id = "camel", name = "Camel", animal = Animal.camel, pattern = Pattern.solid, fur = "D9A86A", fur2 = "8A5A2E", eye = "2A1C10", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "FFF2DC", inner = "E8C090", nose = false, accent = "A8642E", accessoryColor = "A8642E", chub = 1.1f, head = 1.06f, ears = 0.95f, tail = 0.8f, fluff = 1.0f, word = "GRR!" },
        new Style { id = "deer", name = "Deer", animal = Animal.deer, pattern = Pattern.spots, fur = "C8925A", fur2 = "6A4224", eye = "2A1C10", pupil = "120C06", pupilSize = 0.84f, eyeSize = 1.06f, outline = "FFF4E2", inner = "E0B48A", nose = false, accent = "7A5228", accessoryColor = "7A5228", chub = 1.08f, head = 0.98f, ears = 1.15f, tail = 0.4f, fluff = 1.0f, word = "BARK!" },
        new Style { id = "elephant", name = "Elephant", animal = Animal.elephant, pattern = Pattern.solid, fur = "A8A4A0", fur2 = "7A7672", eye = "2A1C10", pupil = "120C06", pupilSize = 0.78f, eyeSize = 1.0f, outline = "FFFFFF", inner = "C8B0A8", nose = false, accent = "8A8682", accessoryColor = "8A8682", chub = 1.36f, head = 1.14f, ears = 1.5f, tail = 0.4f, fluff = 1.0f, word = "PAW!" },
        new Style { id = "hippo", name = "Hippo", animal = Animal.hippo, pattern = Pattern.solid, fur = "9A8C84", fur2 = "6A5C54", eye = "2A1C10", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.04f, outline = "F5EDE8", inner = "D0A0A0", nose = false, accent = "8A6A62", accessoryColor = "8A6A62", chub = 1.4f, head = 1.18f, ears = 0.7f, tail = 0.3f, fluff = 1.0f, word = "WHEE!" },
        new Style { id = "rhino", name = "Rhino", animal = Animal.rhino, pattern = Pattern.solid, fur = "8E8880", fur2 = "5A544E", eye = "2A1C10", pupil = "120C06", pupilSize = 0.78f, eyeSize = 1.0f, outline = "F0EBE4", inner = "C8B0A0", nose = false, accent = "6A645C", accessoryColor = "6A645C", chub = 1.3f, head = 1.08f, ears = 0.7f, tail = 0.35f, fluff = 1.0f, word = "SNORT!" },
        new Style { id = "lion", name = "Lion", animal = Animal.lion, pattern = Pattern.solid, fur = "D9A855", fur2 = "8A5A22", eye = "E8B23A", pupil = "2A1408", pupilSize = 0.78f, eyeSize = 1.06f, outline = "FFF2D8", inner = "E8B87A", nose = false, accent = "8A4A1E", accessoryColor = "8A4A1E", chub = 1.18f, head = 1.14f, ears = 0.95f, tail = 1.35f, fluff = 1.0f, word = "ROAR!" },
        new Style { id = "tiger", name = "Tiger", animal = Animal.tiger, pattern = Pattern.tabby, fur = "E8942A", fur2 = "2A1C10", eye = "E8C84A", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.04f, outline = "FFF4DC", inner = "F0C88A", nose = false, accent = "2A1C10", accessoryColor = "2A1C10", chub = 1.18f, head = 1.1f, ears = 0.95f, tail = 1.35f, fluff = 1.0f, word = "ROAR!" },
        new Style { id = "leopard", name = "Leopard", animal = Animal.leopard, pattern = Pattern.spots, fur = "E8C070", fur2 = "2A2018", eye = "E8C040", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.04f, outline = "FFF6E2", inner = "F0D49A", nose = false, accent = "2A2018", accessoryColor = "2A2018", chub = 1.12f, head = 1.06f, ears = 0.95f, tail = 1.25f, fluff = 1.0f, word = "ROAR!" },
        new Style { id = "wolf", name = "Wolf", animal = Animal.wolf, pattern = Pattern.solid, fur = "8A8C90", fur2 = "3E4044", eye = "C8A83A", pupil = "140C06", pupilSize = 0.8f, eyeSize = 1.04f, outline = "F0F2F4", inner = "D0C0B0", nose = false, accent = "4A4C50", accessoryColor = "4A4C50", chub = 1.14f, head = 1.1f, ears = 1.15f, tail = 1.2f, fluff = 1.0f, word = "HOWL!" },
        new Style { id = "raccoon", name = "Raccoon", animal = Animal.raccoon, pattern = Pattern.tuxedo, fur = "8A8A8E", fur2 = "2E2E32", eye = "E8D06A", pupil = "140C06", pupilSize = 0.82f, eyeSize = 1.02f, outline = "F0F0F2", inner = "E0E0E4", nose = false, accent = "3A3A40", accessoryColor = "3A3A40", chub = 1.1f, head = 1.02f, ears = 0.95f, tail = 1.0f, fluff = 1.0f, word = "CHIRP!" },
        new Style { id = "kangaroo", name = "Kangaroo", animal = Animal.kangaroo, pattern = Pattern.solid, fur = "C08A54", fur2 = "7A5230", eye = "2A1C10", pupil = "120C06", pupilSize = 0.82f, eyeSize = 1.04f, outline = "FFF0DC", inner = "E0B48A", nose = false, accent = "8A5A30", accessoryColor = "8A5A30", chub = 1.06f, head = 0.98f, ears = 1.2f, tail = 1.5f, fluff = 1.0f, word = "HOP!" },
        new Style { id = "koala", name = "Koala", animal = Animal.koala, pattern = Pattern.solid, fur = "A8A8A4", fur2 = "6E6E6A", eye = "2A2018", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.02f, outline = "F4F4F0", inner = "C0B8B0", nose = false, accent = "5A5A56", accessoryColor = "5A5A56", chub = 1.22f, head = 1.16f, ears = 1.45f, tail = 0.35f, fluff = 1.0f, word = "MEOW!" },
        new Style { id = "sloth", name = "Sloth", animal = Animal.sloth, pattern = Pattern.solid, fur = "B09A72", fur2 = "7A6848", eye = "2A2018", pupil = "120C06", pupilSize = 0.84f, eyeSize = 1.0f, outline = "F8F0E0", inner = "D0C0A0", nose = false, accent = "8A7450", accessoryColor = "8A7450", chub = 1.16f, head = 0.96f, ears = 0.75f, tail = 0.3f, fluff = 1.0f, word = "SIGH~" },
        new Style { id = "crocodile", name = "Crocodile", animal = Animal.crocodile, pattern = Pattern.belly, fur = "5E7A44", fur2 = "C8C088", eye = "D8B830", pupil = "140C06", pupilSize = 0.76f, eyeSize = 1.02f, outline = "F0F4E4", inner = "D8D0A0", nose = false, accent = "3E5228", accessoryColor = "3E5228", chub = 1.06f, head = 1.05f, ears = 0.6f, tail = 1.7f, fluff = 1.0f, word = "GRR!" },
        new Style { id = "lizard", name = "Lizard", animal = Animal.lizard, pattern = Pattern.spots, fur = "6E9A4E", fur2 = "D8C878", eye = "E8D048", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.06f, outline = "F4FAE8", inner = "D8E0A8", nose = false, accent = "4A6E32", accessoryColor = "4A6E32", chub = 0.98f, head = 0.98f, ears = 0.55f, tail = 1.5f, fluff = 1.0f, word = "TICK!" },
        new Style { id = "snake", name = "Snake", animal = Animal.snake, pattern = Pattern.spots, fur = "5E8A46", fur2 = "D0C46A", eye = "E8C838", pupil = "140C06", pupilSize = 0.76f, eyeSize = 1.04f, outline = "EFF6E2", inner = "D8DCA0", nose = false, accent = "3A5A28", accessoryColor = "3A5A28", chub = 0.92f, head = 0.95f, ears = 0.55f, tail = 1.9f, fluff = 1.0f, word = "HISS!" },
        new Style { id = "armadillo", name = "Armadillo", animal = Animal.armadillo, pattern = Pattern.belly, fur = "A89880", fur2 = "5E5244", eye = "2A2018", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "F4EEE2", inner = "D0C4AC", nose = false, accent = "6A5A46", accessoryColor = "6A5A46", chub = 1.22f, head = 0.94f, ears = 0.7f, tail = 1.1f, fluff = 1.0f, word = "CLATTER!" },
        new Style { id = "mouse", name = "Mouse", animal = Animal.mouse, pattern = Pattern.solid, fur = "A8A0A0", fur2 = "6E6666", eye = "1A1414", pupil = "0A0808", pupilSize = 0.9f, eyeSize = 1.1f, outline = "F4F0F4", inner = "E8B8C0", nose = false, accent = "6A5E62", accessoryColor = "6A5E62", chub = 0.88f, head = 1.04f, ears = 1.5f, tail = 1.2f, fluff = 1.0f, word = "SQUEAK!" },
        new Style { id = "hamster", name = "Hamster", animal = Animal.hamster, pattern = Pattern.solid, fur = "E8C878", fur2 = "8A6A3A", eye = "1A1414", pupil = "0A0808", pupilSize = 0.9f, eyeSize = 1.12f, outline = "FFF8E8", inner = "E8B8C0", nose = false, accent = "8A6A3A", accessoryColor = "8A6A3A", chub = 1.06f, head = 1.08f, ears = 0.95f, tail = 0.3f, fluff = 1.0f, word = "SQUEAK!" },
        new Style { id = "jerboa", name = "Jerboa", animal = Animal.jerboa, pattern = Pattern.solid, fur = "E0C898", fur2 = "A08050", eye = "1A1414", pupil = "0A0808", pupilSize = 0.9f, eyeSize = 1.1f, outline = "FFF6E4", inner = "E8C0B8", nose = false, accent = "9A7A4A", accessoryColor = "9A7A4A", chub = 0.88f, head = 1.0f, ears = 1.45f, tail = 1.15f, fluff = 1.0f, word = "TRILL!" },
        new Style { id = "mole", name = "Mole", animal = Animal.mole, pattern = Pattern.solid, fur = "6E6258", fur2 = "3E362E", eye = "1A1414", pupil = "0A0808", pupilSize = 0.86f, eyeSize = 0.96f, outline = "E8E0D4", inner = "C0A8A0", nose = false, accent = "4A423A", accessoryColor = "4A423A", chub = 1.06f, head = 0.88f, ears = 0.4f, tail = 0.5f, fluff = 1.0f, word = "SQUEAK!" },
        new Style { id = "rabbit", name = "Rabbit", animal = Animal.rabbit, pattern = Pattern.solid, fur = "C8B0A0", fur2 = "8A7060", eye = "2A1C10", pupil = "120C06", pupilSize = 0.86f, eyeSize = 1.06f, outline = "FAF2EA", inner = "E8B8B8", nose = false, accent = "9A6A5A", accessoryColor = "9A6A5A", chub = 1.0f, head = 1.02f, ears = 1.3f, tail = 0.35f, fluff = 1.0f, word = "THUMP!" },
        new Style { id = "duck", name = "Duck", animal = Animal.duck, pattern = Pattern.solid, fur = "E8C84A", fur2 = "8A5A1E", eye = "1A1414", pupil = "0A0808", pupilSize = 0.82f, eyeSize = 1.04f, outline = "FFF8E4", inner = "F0A02E", nose = false, accent = "E8942A", accessoryColor = "E8942A", chub = 1.12f, head = 1.02f, ears = 0.6f, tail = 0.8f, fluff = 1.0f, word = "QUACK!" },
        new Style { id = "swan", name = "Swan", animal = Animal.swan, pattern = Pattern.solid, fur = "FAF8F4", fur2 = "E8E4DC", eye = "2A2018", pupil = "120C06", pupilSize = 0.78f, eyeSize = 1.0f, outline = "FFFFFF", inner = "E8402E", nose = false, accent = "D8382E", accessoryColor = "D8382E", chub = 1.08f, head = 0.94f, ears = 0.6f, tail = 1.0f, fluff = 1.0f, word = "HISS!" },
        new Style { id = "peacock", name = "Peacock", animal = Animal.peacock, pattern = Pattern.spots, fur = "2A5A6E", fur2 = "8A3A2A", eye = "E8C84A", pupil = "140C06", pupilSize = 0.8f, eyeSize = 1.04f, outline = "FFF8E8", inner = "D8A040", nose = false, accent = "1E7A8A", accessoryColor = "1E7A8A", chub = 1.1f, head = 0.96f, ears = 0.6f, tail = 1.9f, fluff = 1.0f, word = "SCREECH!" },
        new Style { id = "parrot", name = "Parrot", animal = Animal.parrot, pattern = Pattern.spots, fur = "E85A2A", fur2 = "2A7A4E", eye = "F2E23A", pupil = "140C06", pupilSize = 0.8f, eyeSize = 1.06f, outline = "FFF8E8", inner = "E8C84A", nose = false, accent = "2A7A4E", accessoryColor = "2A7A4E", chub = 1.02f, head = 1.04f, ears = 0.6f, tail = 1.5f, fluff = 1.0f, word = "SQUAWK!" },
        new Style { id = "flamingo", name = "Flamingo", animal = Animal.flamingo, pattern = Pattern.solid, fur = "F2A8B4", fur2 = "D8687C", eye = "2A2018", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "FFF0F4", inner = "1A1414", nose = false, accent = "1A1414", accessoryColor = "1A1414", chub = 1.04f, head = 0.9f, ears = 0.55f, tail = 1.0f, fluff = 1.0f, word = "HONK!" },
        new Style { id = "crow", name = "Crow", animal = Animal.crow, pattern = Pattern.tuxedo, fur = "2E2E32", fur2 = "141416", eye = "E8C84A", pupil = "140C06", pupilSize = 0.78f, eyeSize = 1.06f, outline = "E8EAEE", inner = "4A4A52", nose = false, accent = "141416", accessoryColor = "141416", chub = 1.06f, head = 1.04f, ears = 0.6f, tail = 1.0f, fluff = 1.0f, word = "CAW!" },
        new Style { id = "eagle", name = "Eagle", animal = Animal.eagle, pattern = Pattern.solid, fur = "6E4A2E", fur2 = "3A2818", eye = "F2C83A", pupil = "140C06", pupilSize = 0.76f, eyeSize = 1.08f, outline = "FFF4E0", inner = "E8B840", nose = false, accent = "2A1C10", accessoryColor = "2A1C10", chub = 1.08f, head = 1.06f, ears = 0.6f, tail = 1.05f, fluff = 1.0f, word = "SCREECH!" },
        new Style { id = "toucan", name = "Toucan", animal = Animal.toucan, pattern = Pattern.solid, fur = "2A2A30", fur2 = "E8942A", eye = "2A1C10", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "F0F0F4", inner = "E85A2A", nose = false, accent = "E8942A", accessoryColor = "E8942A", chub = 1.04f, head = 1.02f, ears = 0.6f, tail = 1.0f, fluff = 1.0f, word = "CLATTER!" },
        new Style { id = "ostrich", name = "Ostrich", animal = Animal.ostrich, pattern = Pattern.solid, fur = "E0D8CC", fur2 = "2A2420", eye = "2A1C10", pupil = "120C06", pupilSize = 0.8f, eyeSize = 1.0f, outline = "FFF8F0", inner = "E8944A", nose = false, accent = "E8944A", accessoryColor = "E8944A", chub = 1.14f, head = 0.9f, ears = 0.55f, tail = 0.95f, fluff = 1.0f, word = "BOOM!" },
        new Style { id = "kiwi", name = "Kiwi", animal = Animal.kiwi, pattern = Pattern.solid, fur = "8A7460", fur2 = "5A4A3A", eye = "1A1414", pupil = "0A0808", pupilSize = 0.84f, eyeSize = 1.02f, outline = "F4EDE2", inner = "D0B8A8", nose = false, accent = "3E3428", accessoryColor = "3E3428", chub = 1.14f, head = 0.9f, ears = 0.5f, tail = 0.6f, fluff = 1.0f, word = "SHRIEK!" },
        new Style { id = "koi", name = "Koi", animal = Animal.koi, pattern = Pattern.spots, fur = "F5EFE2", fur2 = "D8482E", eye = "1A1414", pupil = "0A0808", pupilSize = 0.8f, eyeSize = 1.08f, outline = "FFFFFF", inner = "E8583A", nose = false, accent = "D8482E", accessoryColor = "D8482E", chub = 1.18f, head = 1.0f, ears = 0.55f, tail = 1.35f, fluff = 1.0f, word = "PLOP!" },
        new Style { id = "piranha", name = "Piranha", animal = Animal.piranha, pattern = Pattern.belly, fur = "8A94A0", fur2 = "C04838", eye = "1A1414", pupil = "0A0808", pupilSize = 0.78f, eyeSize = 1.08f, outline = "F0F4F8", inner = "C04838", nose = false, accent = "A03028", accessoryColor = "A03028", chub = 1.18f, head = 1.06f, ears = 0.55f, tail = 1.05f, fluff = 1.0f, word = "CHOMP!" },
        new Style { id = "seahorse", name = "Seahorse", animal = Animal.seahorse, pattern = Pattern.solid, fur = "E8A84A", fur2 = "C08A2E", eye = "1A1414", pupil = "0A0808", pupilSize = 0.8f, eyeSize = 1.06f, outline = "FFF4DC", inner = "E8C060", nose = false, accent = "B07A2A", accessoryColor = "B07A2A", chub = 0.94f, head = 0.9f, ears = 0.5f, tail = 1.25f, fluff = 1.0f, word = "SNICK!" },
        new Style { id = "anglerfish", name = "Anglerfish", animal = Animal.anglerfish, pattern = Pattern.belly, fur = "3A4A56", fur2 = "1E2A32", eye = "D8E058", pupil = "0A0E12", pupilSize = 0.82f, eyeSize = 1.12f, outline = "E8F0F4", inner = "6A7A84", nose = false, accent = "C8D848", accessoryColor = "C8D848", chub = 1.26f, head = 1.2f, ears = 0.55f, tail = 1.05f, fluff = 1.0f, word = "LURE!" },
        new Style { id = "octopus", name = "Octopus", animal = Animal.octopus, pattern = Pattern.spots, fur = "D06A8A", fur2 = "8A3A56", eye = "1A1414", pupil = "0A0808", pupilSize = 0.84f, eyeSize = 1.14f, outline = "FFF0F6", inner = "E8A0B8", nose = false, accent = "C04060", accessoryColor = "C04060", chub = 1.22f, head = 1.12f, ears = 0.5f, tail = 0.9f, fluff = 1.0f, word = "BLUB!" },
        new Style { id = "jellyfish", name = "Jellyfish", animal = Animal.jellyfish, pattern = Pattern.solid, fur = "E8A8D8", fur2 = "C078C0", eye = "2A1C28", pupil = "120C14", pupilSize = 0.84f, eyeSize = 1.06f, outline = "FFF4FC", inner = "F0C0E8", nose = false, accent = "C078C0", accessoryColor = "C078C0", chub = 1.2f, head = 1.08f, ears = 0.5f, tail = 1.0f, fluff = 1.0f, word = "PULSE!" },
        new Style { id = "spider", name = "Spider", animal = Animal.spider, pattern = Pattern.spots, fur = "4A3A32", fur2 = "221A16", eye = "1A1414", pupil = "0A0808", pupilSize = 0.84f, eyeSize = 1.08f, outline = "E8E0D8", inner = "B04848", nose = false, accent = "7A2A2A", accessoryColor = "7A2A2A", chub = 1.08f, head = 1.0f, ears = 0.5f, tail = 0.9f, fluff = 1.0f, word = "TICK!" },
        new Style { id = "scorpion", name = "Scorpion", animal = Animal.scorpion, pattern = Pattern.solid, fur = "C8A048", fur2 = "7A5220", eye = "1A1414", pupil = "0A0808", pupilSize = 0.82f, eyeSize = 1.04f, outline = "FFF2D8", inner = "E0B840", nose = false, accent = "4A3A1E", accessoryColor = "4A3A1E", chub = 1.04f, head = 0.98f, ears = 0.5f, tail = 1.65f, fluff = 1.0f, word = "CHITTER!" },
        new Style { id = "butterfly", name = "Butterfly", animal = Animal.butterfly, pattern = Pattern.spots, fur = "E85A8A", fur2 = "E8A83A", eye = "1A1414", pupil = "0A0808", pupilSize = 0.84f, eyeSize = 1.12f, outline = "FFF8F0", inner = "F0D060", nose = false, accent = "3A2A6A", accessoryColor = "3A2A6A", chub = 0.9f, head = 1.0f, ears = 0.5f, tail = 1.0f, fluff = 1.0f, word = "FLUTTER!" },
        new Style { id = "ant", name = "Ant", animal = Animal.ant, pattern = Pattern.solid, fur = "5A4038", fur2 = "2E201C", eye = "1A1414", pupil = "0A0808", pupilSize = 0.86f, eyeSize = 1.08f, outline = "F0E8E0", inner = "C06048", nose = false, accent = "8A3A2A", accessoryColor = "8A3A2A", chub = 0.82f, head = 0.96f, ears = 0.5f, tail = 0.85f, fluff = 1.0f, word = "SCRATCH!" },
        new Style { id = "lobster", name = "Lobster", animal = Animal.lobster, pattern = Pattern.solid, fur = "D8502E", fur2 = "8A2418", eye = "1A1414", pupil = "0A0808", pupilSize = 0.82f, eyeSize = 1.06f, outline = "FFF0E4", inner = "E86A3A", nose = false, accent = "B03A20", accessoryColor = "B03A20", chub = 1.1f, head = 1.02f, ears = 0.5f, tail = 1.05f, fluff = 1.0f, word = "CLICK!" },
    };
    static readonly HashSet<string> builtinIDs = new HashSet<string>(Builtins.Select(s => s.id));
    public bool IsBuiltin => builtinIDs.Contains(id);
    public AnimalGroup Group => !IsBuiltin ? AnimalGroup.custom : hero != Power.none ? AnimalGroup.heroes : animal.Group();

    public bool Matches(string query, AnimalGroup? group)
    {
        if (group.HasValue && group.Value != Group) return false;
        bool Contains(string text) => text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        return query.Length == 0 || Contains(ShortName) || Contains(name) || Contains(AnimalLabels[(int)animal]) || Contains(animal.ToString());
    }
    public void ChangeAnimal(Animal next)
    {
        var old = animal;
        if (word == Word(old)) word = Word(next);
        animal = next;
        if (next == Animal.fox) fluff = 2.4f; else if (old == Animal.fox) fluff = 1;
        tailKind = TailKind.auto; crest = Crest.auto;
        var preset = Builtins.FirstOrDefault(s => s.animal == next && s.hero == Power.none);
        if (preset == null) return;
        nose = preset.nose;
        bool HasPattern(Animal a) => a.Profile() != null || a.isPanda() || a.isDino() ||
            a.isOceanOrPolar() || a.isBird() || a.Group() == AnimalGroup.friends;
        if (pattern != Pattern.suit && pattern != Pattern.hood && (HasPattern(next) || HasPattern(old)))
            pattern = preset.pattern;
    }

    public Style Copy() => (Style)MemberwiseClone();

    static readonly FieldInfo[] Fields = typeof(Style).GetFields(BindingFlags.Public | BindingFlags.Instance);
    /// Every setting in one string: used to compare styles and to name cached pictures.
    public string Key => string.Join("|", Fields.Select(f => Convert.ToString(f.GetValue(this), System.Globalization.CultureInfo.InvariantCulture)));

    public Dictionary<string, object> ToJson()
    {
        var d = new Dictionary<string, object>();
        foreach (var f in Fields)
        {
            var v = f.GetValue(this);
            if (v == null || v is Power power && power == Power.none) continue;
            d[f.Name] = v is Pattern p ? (int)p : v is Enum ? v.ToString() : v;
        }
        return d;
    }
    public static Style FromJson(IDictionary<string, object> d)
    {
        var s = new Style();
        foreach (var f in Fields)
        {
            if (!d.TryGetValue(f.Name, out var v) || v == null) continue;
            if (f.FieldType.IsEnum)
            {
                bool valid = f.FieldType == typeof(Pattern) ? v is int : v is string value && Enum.GetNames(f.FieldType).Contains(value);
                if (!valid) throw new FormatException(f.Name);
                var e = Enum.Parse(f.FieldType, v.ToString());
                if (!Enum.IsDefined(f.FieldType, e)) throw new FormatException(f.Name);
                f.SetValue(s, e);
            }
            else if (f.FieldType == typeof(float))
            {
                if (v is bool || v is string) throw new FormatException(f.Name);
                float x = Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture);
                if (float.IsNaN(x) || float.IsInfinity(x) || x < 0 || x > 10) throw new FormatException(f.Name);
                f.SetValue(s, x);
            }
            else if (f.FieldType.IsInstanceOfType(v)) f.SetValue(s, v);
            else throw new FormatException(f.Name);
        }
        // v1.3 used 6/7 for suits before Studio added pandas and the tail/crest fields.
        if (!d.ContainsKey("tailKind") && !d.ContainsKey("crest") && s.animal <= Animal.picture) {
            if (s.pattern == Pattern.panda) s.pattern = Pattern.suit;
            if (s.pattern == Pattern.redpanda) s.pattern = Pattern.hood;
        }
        return s;
    }
    public static bool Known(string key) => Fields.Any(f => f.Name == key);

    static readonly Random R = new Random();
    static double In(double a, double b) => a + (b - a) * R.NextDouble();
    static T Pick<T>(params T[] l) => l[R.Next(l.Length)];
    public static Style Surprise()
    {
        var s = new Style { name = Pick("Biscuit", "Pixel", "Mochi", "Noodle", "Waffles", "Pickle", "Comet", "Olive", "Tofu", "Ziggy"), animal = Pick(Animal.cat, Animal.cat, Animal.cat, Animal.fox, Animal.bunny, Animal.bear, Animal.dog, Animal.panda, Animal.redpanda, Animal.trex, Animal.triceratops, Animal.stegosaurus, Animal.pinkdino, Animal.fish, Animal.rooster, Animal.goose, Animal.shark, Animal.seal, Animal.capybara, Animal.corgi, Animal.penguin, Animal.dolphin, Animal.turtle, Animal.owl, Animal.crab, Animal.frog, Animal.squirrel, Animal.pig, Animal.hedgehog, Animal.giraffe) };
        if (R.Next(2) != 0) s.animal = (Animal)R.Next((int)Animal.cow, AnimalLabels.Length);
        s.word = Word(s.animal);
        s.pattern = s.animal.Profile()?.pattern ?? (Pattern)R.Next((int)Pattern.suit);
        double h = In(0, 1); bool dark = R.Next(2) == 0;
        s.fur = Hsb(h, In(0.15, 0.7), dark ? In(0.1, 0.35) : In(0.75, 1));
        s.fur2 = Hsb(h + In(-0.08, 0.08), In(0.2, 0.7), dark ? In(0.6, 1) : In(0.3, 0.6));
        s.eye = Hsb(h + 0.5, 0.65, 0.95); s.pupil = "101010"; s.pupilSize = (float)In(0.6, 0.85);
        s.inner = Hsb(0.98, 0.3, 0.92); s.nose = R.Next(2) == 0; s.accent = s.eye;
        s.accessory = (Accessory)R.Next(AccessoryLabels.Length); s.accessoryColor = Hsb(h + 0.35, 0.75, 0.85);
        s.chub = (float)In(0.88, 1.22); s.head = (float)In(0.9, 1.15); s.ears = (float)In(0.8, 1.25); s.tail = (float)In(0.7, 1.2);
        s.fluff = s.animal == Animal.fox ? 2.4f : (float)In(0.9, 1.9);
        return s;
    }
    static string Hsb(double h, double s, double b)
    {
        h = (h - Math.Floor(h)) * 6;
        double F(double n) { double k = (n + h) % 6; return b - b * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
        return Hex((int)Math.Round(F(5) * 255), (int)Math.Round(F(3) * 255), (int)Math.Round(F(1) * 255));
    }
    public static string Hex(int r, int g, int b) => $"{r:X2}{g:X2}{b:X2}";
    public static Color Rgb(string hex, double alpha = 1)
    {
        int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v);
        return Color.FromArgb((int)(Math.Max(0, Math.Min(1, alpha)) * 255), v >> 16 & 255, v >> 8 & 255, v & 255);
    }
    public static V4 Vec(string hex) { var c = Rgb(hex); return new V4(c.R / 255f, c.G / 255f, c.B / 255f, 1); }
}
