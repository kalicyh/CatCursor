using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using Microsoft.Win32;

sealed class Model
{
    public Settings set = new Settings();
    public readonly List<Style> custom = new List<Style>();
    volatile Style now = Style.Builtins[0];
    public Style Current => now;                    // the cat's thread reads this, so a style is replaced, never changed in place
    public event Action Changed;                    // the style, or the list of styles
    public static volatile bool Red = true;
    public static string Accent => Red ? "C23A54" : "E5B437";
    public void Dress(string look) { set.look = look; Red = look != "parts"; SaveSoon(); AppearanceChanged?.Invoke(); }
    public event Action Toggled, AppearanceChanged;
    readonly DispatcherTimer saving = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
    readonly ConfigFile styles = new ConfigFile(Store.Folder, Store.Legacy, "styles.json");
    readonly ConfigFile settings = new ConfigFile(Store.Folder, Store.Legacy, "settings.json");
    string styleError, settingsError;
    public bool CanEdit => styles.Loaded;
    public string Warning => string.Join("\n", new[] { styleError ?? styles.Warning, settingsError }.Where(x => x != null));
    public event Action Status;

    public Model()
    {
        saving.Tick += (sender, e) => Save();
        try { set = settings.LoadSettings(); }
        catch (Exception e) { settingsError = Lang.L("error.config") + e.Message; }
        Lang.Use(set.language); Red = set.look != "parts";
        try { custom.AddRange(styles.LoadStyles()); }
        catch (Exception e) { styleError = Lang.L("error.read") + e.Message; }
        now = Find();
    }
    Style Find() => custom.Concat(Style.Builtins).FirstOrDefault(x => x.id == set.selected) ?? Style.Builtins[0];
    public IEnumerable<Style> All => Style.Builtins.Concat(custom);
    void Touch() { now = Find(); SaveSoon(); Changed?.Invoke(); }
    public void Select(string id) { set.selected = id; Touch(); }

    /// Changing a built-in style makes a copy first, so the originals always stay.
    public void Edit(Action<Style> change)
    {
        if (!CanEdit) return;
        var old = now; var s = old.Copy(); change(s);
        if (s.Key == old.Key) return;
        if (s.IsBuiltin) { s.id = NewId(); if (s.name == old.name) s.name = CopyName(old.ShortName); custom.Add(s); set.selected = s.id; }
        else { int i = custom.FindIndex(x => x.id == s.id); if (i < 0) return; custom[i] = s; }
        Touch();
    }
    static string NewId() => Guid.NewGuid().ToString().ToUpperInvariant();
    public void Add(Style s) { if (!CanEdit) return; custom.Add(s); Select(s.id); }
    public void Duplicate() { var s = now.Copy(); s.name = CopyName(now.ShortName); s.id = NewId(); Add(s); }
    /// "My Fox", and not "My My Fox" for a copy of a copy.
    public static string CopyName(string n)
    {
        var around = Lang.L("edit.copyName").Split(new[] { "{name}" }, StringSplitOptions.None); string a = around[0], b = around[around.Length - 1];
        return (a + b) != "" && n.StartsWith(a, StringComparison.Ordinal) && n.EndsWith(b, StringComparison.Ordinal) && n.Length > a.Length + b.Length ? n : Lang.L("edit.copyName", "name", n);
    }
    public void Speak(string id) { set.language = id; Lang.Use(id); SaveSoon(); AppearanceChanged?.Invoke(); }
    public void Remove(Style s) { if (!CanEdit) return; custom.RemoveAll(x => x.id == s.id); if (set.selected == s.id) set.selected = "midnight"; Touch(); }
    public void UsePicture(string file) { if (!CanEdit) return; string n = NewId() + Path.GetExtension(file); File.Copy(file, Path.Combine(Store.Folder, n)); Edit(s => { s.animal = Animal.picture; s.imageFile = n; }); }

    public void Toggle(bool on) { if (set.enabled == on) return; set.enabled = on; SaveSoon(); Toggled?.Invoke(); }
    public void Sound(Act a) { if (set.sounds && set.soundVolume > 0.001) Sounds.Play(a, now.animal, set.soundVolume); }

    public void SaveSoon() { saving.Stop(); saving.Start(); Status?.Invoke(); }
    public void Save()
    {
        saving.Stop();
        string before = Warning;
        if (styles.Loaded) try { styles.Save(custom); styleError = null; }
            catch (Exception e) { styleError = Lang.L("error.style") + e.Message; }
        if (settings.Loaded) try { settings.Save(set); settingsError = null; }
            catch (Exception e) { settingsError = Lang.L("error.save") + e.Message; }
        if (before != Warning) Status?.Invoke();
    }

    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string StartupName = "CatCursor Studio";
    string StartupCommand => "\"" + Program.Exe + "\" --background";
    public bool AtLogin
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Run))
                return string.Equals(k?.GetValue(StartupName) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Run))
            {
                if (value) k.SetValue(StartupName, StartupCommand);
                else if (AtLogin) k.DeleteValue(StartupName, false);
            }
        }
    }
}
