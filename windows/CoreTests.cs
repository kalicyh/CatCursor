using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

static partial class SelfTest
{
    static void StudioLogic()
    {
        if (IntPtr.Size == 8)
        {
            Renderer.CheckD3D12Layout();
            Check("64-bit graphics layouts", true);
        }
        Check("catalog", Style.Builtins.Length == 92 && Style.Builtins.Select(s => s.id).Distinct().Count() == 92 &&
            Acts.Featured.Distinct().Count() == 20 && Acts.QuickBar.Distinct().Count() == 12 && Sounds.Names.Length == 84);
        Check("built-ins round trip", Style.Builtins.All(s => Style.FromJson(s.ToJson()).Key == s.Key));
        var profiles = Style.Builtins.Where(x => x.animal.Profile() != null).ToList();
        Check("catalogue profiles and voices", profiles.Count == 50 && profiles.Select(x => x.animal).Distinct().Count() == 50 &&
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
        c.enabled = false; prefs.Save(c);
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
