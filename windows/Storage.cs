using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using Row = System.Collections.Generic.Dictionary<string, object>;

static class Store
{
    // Program sets CATCURSOR_DIR before the first access for isolated test runs.
    static Store() { }
    static readonly string Support = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static readonly string Override = Environment.GetEnvironmentVariable("CATCURSOR_DIR");
    public static readonly string Folder = Override ?? Path.Combine(Support, "CatCursor Studio");
    public static readonly string Legacy = Override == null ? Path.Combine(Support, "Cat Cursor") : null;
    static readonly string[] Images = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic" };

    public static string Sticker(string folder, string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 255 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || !Images.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase)) return null;
        string path = Path.Combine(folder, name);
        if (!File.Exists(path)) return null;
        var attrs = File.GetAttributes(path);
        return (attrs & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0 ? path : null;
    }
}

sealed class Settings
{
    public string selected = "midnight", language = "", look = "yarn", toy = "yarn";
    public bool enabled = true, hidePointer = true, showDot = true, hideTyping = true, naps = true, sounds = true;
    public bool showBones = false, windowPerching = true;
    public double size = 72, opacity = 1, soundVolume = 0.5;
}

/// Each file migrates independently. An unreadable file stays untouched, including on exit.
sealed class ConfigFile
{
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly string folder, legacy, name, file;
    readonly List<(int index, object row)> unknown = new List<(int, object)>();
    readonly Dictionary<string, Row> extra = new Dictionary<string, Row>();
    byte[] snapshot;
    string last;
    public bool Loaded { get; private set; }
    public string Warning => unknown.Count == 0 ? null : Lang.L("error.unknown", "count", unknown.Count.ToString());

    public ConfigFile(string folder, string legacy, string name)
    {
        this.folder = folder; this.legacy = legacy; this.name = name;
        file = Path.Combine(folder, name);
    }
    static byte[] Read(string path)
    {
        try { return File.ReadAllBytes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }
    object Load(string fallback)
    {
        Directory.CreateDirectory(folder);
        snapshot = Read(file);
        var bytes = snapshot ?? (legacy == null ? null : Read(Path.Combine(legacy, name)));
        var text = bytes == null ? fallback : new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
        return json.DeserializeObject(text);
    }
    void Begin(string text)
    {
        // Write the destination last so a failed import can be retried.
        if (snapshot == null && legacy != null) Write(text);
        last = text; Loaded = true;
    }
    void Write(string text)
    {
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var bytes = Encoding.UTF8.GetBytes(text);
        try
        {
            File.WriteAllBytes(temp, bytes);
            var current = Read(file);
            if (current == null ? snapshot != null : snapshot == null || !current.SequenceEqual(snapshot))
                throw new IOException(name + " " + Lang.L("error.changed"));
            if (current == null) File.Move(temp, file); else File.Replace(temp, file, null);
            snapshot = bytes; last = text;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public Settings LoadSettings()
    {
        if (!(Load("{}") is Row row)) throw new InvalidDataException(Lang.L("error.invalid", "name", "settings.json"));
        var settings = new Settings();
        foreach (var f in typeof(Settings).GetFields())
        {
            if (!row.TryGetValue(f.Name, out var v)) continue;
            if (f.FieldType == typeof(double) && (v is int || v is decimal || v is double || v is long))
            {
                double d = Convert.ToDouble(v);
                if (double.IsInfinity(d) || double.IsNaN(d)) throw new InvalidDataException(f.Name);
                f.SetValue(settings, d);
            }
            else if (f.FieldType.IsInstanceOfType(v)) f.SetValue(settings, v);
            else throw new InvalidDataException(f.Name);
            row.Remove(f.Name);
        }
        if (settings.look != "parts") settings.look = "yarn";
        settings.toy = Toys.Read(settings.toy).ToString();
        settings.size = Math.Max(36, Math.Min(150, settings.size));
        settings.opacity = Math.Max(0.3, Math.Min(1, settings.opacity));
        settings.soundVolume = Math.Max(0, Math.Min(1, settings.soundVolume));
        extra["settings"] = row;
        Begin(Encode(settings));
        return settings;
    }
    string Encode(Settings settings)
    {
        var row = new Row(extra["settings"]);
        foreach (var f in typeof(Settings).GetFields()) row[f.Name] = f.GetValue(settings);
        return json.Serialize(row);
    }
    public List<Style> LoadStyles()
    {
        if (!(Load("[]") is object[] rows)) throw new InvalidDataException(Lang.L("error.invalid", "name", "styles.json"));
        var ids = new HashSet<string>(Style.Builtins.Select(s => s.id));
        var result = new List<Style>();
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i] is Row row)
            {
                if (snapshot == null && legacy != null && row.TryGetValue("imageFile", out var image) &&
                    Store.Sticker(legacy, image as string) is string source)
                {
                    var destination = Path.Combine(folder, Path.GetFileName(source));
                    if (!File.Exists(destination)) File.Copy(source, destination);
                }
                if (row.ContainsKey("id") || row.ContainsKey("name") || row.ContainsKey("animal"))
                {
                    try
                    {
                        var s = Style.FromJson(row);
                        if (!string.IsNullOrWhiteSpace(s.id) && ids.Add(s.id))
                        {
                            result.Add(s);
                            extra[s.id] = row.Where(kv => !Style.Known(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
                            continue;
                        }
                    }
                    catch (Exception e) when (e is FormatException || e is ArgumentException || e is InvalidCastException || e is OverflowException) { }
                }
            }
            unknown.Add((i, rows[i]));
        }
        Begin(Encode(result));
        return result;
    }
    string Encode(List<Style> styles)
    {
        var rows = new List<object>();
        foreach (var s in styles)
        {
            var row = s.ToJson();
            if (extra.TryGetValue(s.id, out var fields)) foreach (var kv in fields) row[kv.Key] = kv.Value;
            rows.Add(row);
        }
        foreach (var lost in unknown) rows.Insert(Math.Min(lost.index, rows.Count), lost.row);
        return json.Serialize(rows);
    }
    public void Save(Settings settings) { if (Loaded) Save(Encode(settings)); }
    public void Save(List<Style> styles) { if (Loaded) Save(Encode(styles)); }
    void Save(string text) { if (last != text) Write(text); }
}
