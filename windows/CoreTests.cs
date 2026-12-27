using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

static partial class SelfTest
{
    static void TestLanguages()
    {
        var en = Lang.English.texts; var ids = Lang.All.Where(l => l.file == null).Select(l => l.id).ToArray(); Check("ships five languages", new[] { "en", "zh-Hans", "fr", "ja", "es" }.All(ids.Contains), string.Join(" ", ids));
        foreach (var l in Lang.All.Where(l => l.file == null && l.id != "en")) { var gone = en.Keys.Where(k => Language.Base(k) == k && !l.texts.ContainsKey(k)).ToArray(); Check(l.code + " is complete", gone.Length == 0, string.Join(" ", gone)); }
        var need = Enum.GetNames(typeof(Act)).Select(x => "move." + x).Concat(Enum.GetNames(typeof(Plaything)).Select(x => "toy." + x)).Concat(Enum.GetNames(typeof(Animal)).Select(x => "animal." + x)).Concat(Enum.GetNames(typeof(Pattern)).Select(x => "pattern." + x)).Concat(Enum.GetNames(typeof(Accessory)).Select(x => "wear." + x)).Concat(Style.Builtins.Select(x => "style." + x.id)).Where(k => !en.ContainsKey(k)).ToArray(); Check("every move and style has a text", need.Length == 0, string.Join(" ", need));
        Lang.Use("en"); Check("English stays as it was", Style.Builtins.All(x => x.ShortName == x.name && x.Says == x.word) && Lang.L("menu.off") == "Turn off" && Lang.L("cursor.login") == "Open when I sign in");
        string Finds(params string[] w) => Lang.Match(w)?.id;
        Check("follows the computer", Finds("fr-CA") == "fr" && Finds("zh-CN") == "zh-Hans" && Finds("es-MX") == "es" && Finds("ja") == "ja" && Finds("xx", "ja-JP") == "ja" && Finds("en-GB", "fr") == "en" && Finds("") == null); Check("Traditional Chinese readers don't get Simplified", Finds("zh-Hant-TW") == null && Finds("zh-HK") == null);
        Lang.Use("fr"); var own = Style.Builtins.First(x => x.id == "bear").Copy(); string was = own.ShortName; own.id = "X"; own.word = "Hello"; Check("built-in styles are translated, own names and words are not", was == "Ours" && own.ShortName == "Bear" && own.Says == "Hello" && Style.Builtins.First(x => x.id == "bear").Says == "GROAR !");
        Check("a copy of a copy keeps its name", Model.CopyName("Ours") == "Ours à moi" && Model.CopyName("Ours à moi") == "Ours à moi"); Check("fills in words", Lang.L("delete.ask", "name", "{name} $1") == "Supprimer « {name} $1 » ?");
        Language Read(string t) { try { return new Language(t, "t", null, en); } catch (Language.Problem) { return null; } }
        var bits = Read("{\"language\":\"Test\",\"code\":\"xx\",\"texts\":{\"tab.style\":\"Look\",\"delete.ask\":\"Gone?\",\"nonsense\":\"x\",\"tab.cursor\":5,\"edit.nose\":\" \"}}"); Check("keeps only the good lines of a file", bits != null && bits.texts.Count == 1 && bits.texts["tab.style"] == "Look");
        Check("refuses broken files", Read("{") == null && Read("[]") == null && Read("{\"texts\":{\"tab.style\":\"x\"}}") == null && Read("{\"language\":\"A\",\"texts\":{}}") == null); Check("the file to translate opens again", Read(Lang.Template())?.texts.Count == en.Count && Lang.Template().Contains("My language"));
        Lang.Use("");
    }

    // Check actual field offsets against the shader embedded in this executable.
    static void Layout()
    {
        string shader;
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("cat.hlsl")))
            shader = reader.ReadToEnd();
        void Compare(Type type, string name, int bytes)
        {
            var body = Regex.Match(shader, @"struct\s+" + name + @"\s*\{([^}]*)\}").Groups[1].Value;
            var gpu = new List<string>();
            foreach (var declaration in body.Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                var fields = Regex.Match(declaration, @"^float4\s+(.+)$", RegexOptions.Singleline);
                if (!fields.Success) { Check("HLSL " + name, false, declaration); return; }
                gpu.AddRange(fields.Groups[1].Value.Split(',').Select(x => x.Trim()));
            }
            var cpu = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            bool matches = Marshal.SizeOf(type) == bytes && gpu.Count * 16 == bytes && cpu.Length == gpu.Count
                && cpu.All(f => f.FieldType == typeof(V4) &&
                    Marshal.OffsetOf(type, f.Name).ToInt32() == 16 * gpu.IndexOf(f.Name == "line" ? "lineC" : f.Name));
            Check("HLSL " + type.Name, matches, $"{Marshal.SizeOf(type)} bytes, {string.Join(", ", gpu)}");
        }
        Compare(typeof(Prim), "Prim", 96);
        Compare(typeof(Uniforms), "U", 304);
        if (IntPtr.Size == 8)
        {
            Renderer.CheckD3D12Layout();
            Check("64-bit graphics layouts", true);
        }
    }

    static void StudioLogic()
    {
        TestLanguages();
        Layout();
        Check("stable shader species indices", (int)Animal.koi == 68 && (int)Animal.lobster == 78 && (int)Animal.swallow == 79);
        var swallow = Still.GalleryFrame(Style.Builtins.Single(s => s.id == "swallow")).frame;
        Check("swallow forked tail and pointed wings", swallow.u.p3.z == 79
            && swallow.prims.Count(p => p.info.x == (int)Part.tail) == 3
            && swallow.prims.Count(p => p.info.x == (int)Part.body && p.b.w == 0.9f) == 2);
        Check("catalog", Style.Builtins.Length == 93 && Style.Builtins.Select(s => s.id).Distinct().Count() == 93 &&
            Acts.Featured.Distinct().Count() == 20 && Acts.QuickBar.Distinct().Count() == 12 && Sounds.Names.Length == 85);
        Check("built-ins round trip", Style.Builtins.All(s => Style.FromJson(s.ToJson()).Key == s.Key));
        var profiles = Style.Builtins.Where(x => x.animal.Profile() != null).ToList();
        Check("catalogue profiles and voices", profiles.Count == 51 && profiles.Select(x => x.animal).Distinct().Count() == 51 &&
            profiles.All(x => x.animal >= Animal.cow && x.word == Style.Word(x.animal) && Sounds.Names.Contains("voice-" + x.animal)));
        var cow = profiles.Single(x => x.animal == Animal.cow);
        Check("gallery groups and bilingual search", cow.Matches("奶牛", AnimalGroup.farm) && cow.Matches("CoW", null) &&
            !cow.Matches("", AnimalGroup.heroes) && Style.Builtins.Count(x => x.Matches("", AnimalGroup.heroes)) == 6);
        var edited = new Style(); edited.ChangeAnimal(Animal.cow);
        Check("catalogue species defaults", edited.Matches("奶牛", AnimalGroup.custom) && edited.word == cow.word &&
            edited.pattern == cow.pattern && edited.nose == cow.nose);
        edited.pattern = Pattern.hood; edited.word = "OK"; edited.ChangeAnimal(Animal.panda);
        Check("hero pattern and custom voice text survive species change", edited.pattern == Pattern.hood && edited.word == "OK");
        var runner = new Follower(); runner.jump(new P2(0, 0));
        runner.step(1.0 / 60, At(3000, 1000));
        Check("follower speed cap and gait", Math.Abs(M.hypot(runner.pos.x, runner.pos.y) * 60 - Follower.MaxTravelSpeed) < 0.01 &&
            runner.anim.speed == Follower.MaxTravelSpeed && runner.anim.gait == 12);
        var walker = new Animator { animal = Animal.cat, speed = 75, gait = 1.1f };
        walker.play(Act.walk);
        for (int i = 0; i < 5; i++) walker.step(1f / 60);
        float paw = walker.pose.fl.x;
        walker.step(1f / 60);
        Check("planted paw cancels body travel", Math.Abs(walker.pose.fl.x - paw + walker.speed / 60) < 0.1f);
        TestRigs();
        var f = new Follower(); f.jump(new P2(300, 200));
        var m = new MouseSample { p = f.pos, ledge = new WindowLedge(250, 350, 200) };
        Go(0.6, f, (t, i) => m); Check("perch waits for idle", !f.perched);
        var acts = Go(7, f, (t, i) => m);
        Check("patrol and rest", f.perched && acts.Contains(Act.walk) && acts.Contains(Act.lieDown) && f.pos.x >= 250 && f.pos.x <= 350);
        m.leftClicks = 1; f.step(1.0/60, m);
        Check("click leaves ledge", !f.perched && f.anim.act == Act.leftPaw);
        m.leftClicks = 0; Go(1.5, f, (t, i) => m); m.ledge = null; f.step(1.0/60, m);
        Check("window closed", !f.perched);
        var heroes = Style.Builtins.Where(s => s.hero != Power.none).ToArray();
        Check("six powers", heroes.Select(s => s.hero).Distinct().Count() == 6);
        foreach (var s in heroes)
        {
            var frames = new PowerFrames();
            var first = frames.Sample(s, Act.run, -1, 0.2f);
            frames.Sample(s, Act.run, -1, 0.4f);
            Check("repeatable run " + s.hero, first.Count > 0 && first.SequenceEqual(frames.Sample(s, Act.run, -1, 0.2f)));
            var p = new Powers(1);
            p.Step(1.0/60, s, f.pos, 1, Act.leftPaw, 0, Act.leftPaw);
            Check("paw burst " + s.hero, p.Sparks(1).Count > 0);
            p.Step(1.0/60, Style.Builtins[0], f.pos, 1, Act.idle, 0, null);
            Check("clears particles " + s.hero, p.Sparks(1).Count == 0);
        }
        var folder = Path.Combine(Store.Folder, Guid.NewGuid().ToString("N"));
        try { TestStorage(folder); }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    static unsafe void TestRigs()
    {
        bool Finite(float* values, int size)
        {
            for (int i = 0; i < size/sizeof(float); i++)
                if (float.IsNaN(values[i]) || float.IsInfinity(values[i])) return false;
            return true;
        }
        int count = 0, max = 0;
        var s = new Style();
        foreach (Animal animal in Enum.GetValues(typeof(Animal)))
        foreach (Act act in Enum.GetValues(typeof(Act)))
        {
            s.animal = animal;
            var animator = new Animator { animal = animal };
            animator.play(act); animator.seek(act.Cycle() * 0.37f);
            foreach (Accessory acc in Enum.GetValues(typeof(Accessory)))
            foreach (TailKind tail in Enum.GetValues(typeof(TailKind)))
            foreach (Crest crest in Enum.GetValues(typeof(Crest)))
            {
                s.accessory = acc; s.tailKind = tail; s.crest = crest;
                var r = Rig.Build(animator.pose, s, -2.3f + animator.spin, animator.eyes, -1, animator.time, bones: true, wind: animator.wind);
                count++; max = Math.Max(max, r.prims.Count);
                var u = r.u;
                bool valid = Finite((float*)&u, sizeof(Uniforms));
                foreach (var prim in r.prims) valid &= Finite((float*)&prim, sizeof(Prim));
                if (!valid || r.prims.Count > Renderer.MaxPrims)
                {
                    Check("finite geometry within shader capacity", false, $"{animal} {act} {acc} {tail} {crest} {r.prims.Count}");
                    return;
                }
            }
        }
        var crab = new Style { animal = Animal.crab };
        var rest = Rig.Build(Pose.Rest, crab, 0, EyeMode.open, -1, 0, bones: true);
        var step = Rig.Build(Pose.Rest, crab, 0, EyeMode.open, -1, 0, bones: true, speed: 80, gait: 2, phase: 0.25f);
        Check("crab foot counters sideways travel", Math.Abs(rest.bones[0][2].y - step.bones[0][2].y - Rig.ProjectGround(0, 10).y) < 0.001f);
        Check("finite geometry within shader capacity", true, $"{count} combinations, peak {max}");
    }

    static void TestStorage(string folder)
    {
        string old = Path.Combine(folder, "old"), current = Path.Combine(folder, "new");
        Directory.CreateDirectory(old);
        const string original = @"[{""id"":""mask"",""pattern"":6,""hero"":""fire"",""next"":42},{""id"":""hood"",""pattern"":7},
            {""id"":""new"",""pattern"":6,""tailKind"":""auto""},{""id"":""red"",""animal"":""redpanda"",""pattern"":7},
            {""id"":""pic"",""animal"":""picture"",""imageFile"":""pet.png""},{""id"":""mask"",""name"":""duplicate""},
            {""id"":""unsupported"",""animal"":""unknown""},false,{""id"":""midnight""}]";
        const string settings = @"{""selected"":""mask"",""size"":500,""soundVolume"":0,""showBones"":true,""windowPerching"":false,""future"":33}";
        File.WriteAllText(Path.Combine(old, "styles.json"), original);
        File.WriteAllText(Path.Combine(old, "settings.json"), settings);
        File.WriteAllText(Path.Combine(old, "pet.png"), "sticker");
        var styles = new ConfigFile(current, old, "styles.json");
        var list = styles.LoadStyles();
        Check("old mask and hood", list.Count == 5 && list[0].pattern == Pattern.suit && list[0].hero == Power.fire && list[1].pattern == Pattern.hood);
        Check("Studio pandas unchanged", list[2].pattern == Pattern.panda && list[3].pattern == Pattern.redpanda);
        Check("sticker import and path validation", File.ReadAllText(Store.Sticker(current, "pet.png")) == "sticker" &&
            Store.Sticker(current, "../old/pet.png") == null && Store.Sticker(current, @"..\old\pet.png") == null &&
            Store.Sticker(current, "styles.json") == null && Store.Sticker(current, "C:pet.png") == null);
        list[0].name = "新名字"; styles.Save(list);
        var path = Path.Combine(current, "styles.json");
        var js = new JavaScriptSerializer();
        var rows = (object[])js.DeserializeObject(File.ReadAllText(path));
        var first = (Dictionary<string, object>)rows[0];
        Check("unknown fields and invalid rows retained", styles.Warning != null && rows.Length == 9 &&
            (int)first["next"] == 42 && (int)first["pattern"] == 12 && (string)first["name"] == "新名字" &&
            (string)((Dictionary<string, object>)rows[5])["name"] == "duplicate" && !(bool)rows[7]);
        Check("migration only once", new ConfigFile(current, old, "styles.json").LoadStyles()[0].name == "新名字");
        var prefs = new ConfigFile(current, old, "settings.json");
        var c = prefs.LoadSettings();
        Check("migrate settings independently", c.selected == "mask" && c.size == 150 && c.soundVolume == 0 && c.showBones && !c.windowPerching);
        Check("legacy defaults for language, theme and toy", c.language == "" && c.look == "yarn" && c.toy == "yarn");
        c.enabled = false; c.language = "ja"; c.look = "parts"; c.toy = "feather"; prefs.Save(c);
        var saved = new ConfigFile(current, old, "settings.json").LoadSettings();
        Check("language, theme and toy survive restart", saved.language == "ja" && saved.look == "parts" && saved.toy == "feather");
        Check("unknown setting retained", (int)js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(current, "settings.json")))["future"] == 33);
        Check("old files intact", File.ReadAllText(Path.Combine(old, "styles.json")) == original && File.ReadAllText(Path.Combine(old, "settings.json")) == settings);
        File.WriteAllText(path, "[]"); list.Clear(); bool conflict = false;
        try { styles.Save(list); } catch (IOException) { conflict = true; }
        Check("external edit protected", conflict && File.ReadAllText(path) == "[]");
        File.WriteAllText(path, "{bad");
        styles = new ConfigFile(current, old, "styles.json");
        try { styles.LoadStyles(); } catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is InvalidOperationException) { }
        styles.Save(list);
        Check("unreadable file protected", !styles.Loaded && File.ReadAllText(path) == "{bad");
    }
}
