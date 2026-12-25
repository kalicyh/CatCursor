using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Threading;

static class Program
{
    public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
    const string Id = @"Local\CatCursor.App";
    static Tray tray;

    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    [STAThread]
    static int Main(string[] args)
    {
        string After(string flag, int offset = 1) { int i = Array.IndexOf(args, flag); return i >= 0 && i + offset < args.Length ? args[i + offset] : null; }
        if (After("--guard") is string pid) return Guard(int.Parse(pid));
        bool testing = args.Any(a => a.StartsWith("--") && a.EndsWith("test") ||
            a == "--sheet" || a == "--heroes" || a == "--char" || a == "--chars" || a == "--icon");
        string temporary = null;
        if (testing)
        {
            temporary = Path.Combine(Environment.GetEnvironmentVariable("CATCURSOR_DIR") ?? Path.GetTempPath(), "CatCursorTest-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("CATCURSOR_DIR", temporary);
        }
        try
        {
            if (After("--sheet") is string sheet) { Still.Sheet(sheet); return 0; }
            if (After("--heroes") is string heroes) { Still.Heroes(heroes); return 0; }
            if (After("--chars") is string chars) { Still.Characters(chars); return 0; }
            if (After("--char") is string id && After("--char", 2) is string path)
            {
                var style = Style.Builtins.FirstOrDefault(s => s.id == id);
                if (style == null) return 1;
                using (var b = Still.Image(style, t: 0.3f, crop: new RectangleF(20, 4, 200, 212))) b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                return 0;
            }
            if (After("--icon") is string icon)
            {
                if (After("--icon", 2) is string png)
                {
                    if (!int.TryParse(icon, out int px) || px < 1 || px > 4096) return 1;
                    using (var b = Still.AppIcon(Style.Builtins[0], px)) b.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                else Still.Ico(Style.Builtins[0], icon);
                return 0;
            }
            if (args.Contains("--logictest"))
            {
                if (After("--logictest") == null) AttachConsole(-1);
                return SelfTest.Logic(After("--logictest")) ? 0 : 1;
            }
            if (After("--screentest") is string shots) return SelfTest.Screen(shots) ? 0 : 1;
            if (After("--studiotest") is string win) return SelfTest.StudioTest(win) ? 0 : 1;
            if (After("--rendertest") is string renderer) return SelfTest.RenderTest(renderer) ? 0 : 1;
            return testing ? 1 : Run(args);
        }
        catch (Exception e)
        {
            SystemPointer.Restore();
            if (testing) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "catcursor-error.txt"), e + "\n"); return 3; }
            Oops(e); return 2;
        }
        finally
        {
            if (temporary != null && Directory.Exists(temporary))
                try { Directory.Delete(temporary, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }
    }

    static int Run(string[] args)
    {
        using (var one = new Mutex(true, Id, out bool first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, Id + ".Show"))
        {
            if (!first) { show.Set(); return 0; }       // already running: just open its window
            AppDomain.CurrentDomain.UnhandledException += (o, e) => SystemPointer.Restore(true);
            AppDomain.CurrentDomain.ProcessExit += (o, e) => SystemPointer.Restore();
            Process.Start(new ProcessStartInfo(Exe, "--guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            var model = new Model(); var overlay = new Overlay(model); tray = new Tray(model, overlay, app);
            model.Toggled += () => { if (model.set.enabled) overlay.Start(); else overlay.Stop(); };
            if (model.set.enabled) overlay.Start();
            if (!args.Contains("--background")) tray.OpenStudio();
            app.SessionEnding += (o, e) => { overlay.Stop(); model.Save(); };
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(tray.OpenStudio)), null, -1, false);
            app.Run();
            wait.Unregister(null); overlay.Stop(); model.Save(); tray.Dispose(); return 0;
        }
    }

    /// A second, sleeping copy of the app that gives the arrow back if the first one is killed.
    static int Guard(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
        Thread.Sleep(150);
        if (!Mutex.TryOpenExisting(Id, out var again)) SystemPointer.Restore(true); else again.Dispose();     // unless it was started anew
        return 0;
    }

    static int told;
    public static void Oops(Exception e)
    {
        try { File.AppendAllText(Path.Combine(Store.Folder, "errors.txt"), DateTime.Now + " " + e + "\n\n"); } catch (IOException) { }
        if (Interlocked.Exchange(ref told, 1) == 0 && Environment.GetEnvironmentVariable("CATCURSOR_DIR") == null)
            MessageBox.Show("喵趣光标运行出错。" + e.Message + "\n\n日志位置  " + Path.Combine(Store.Folder, "errors.txt"), "喵趣光标", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : NativeWindow, IDisposable
{
    readonly Model model; readonly Overlay overlay; readonly System.Windows.Application app; readonly NotifyIcon icon; Studio studio; string drawn; IntPtr handle;

    public Tray(Model m, Overlay o, System.Windows.Application a)
    {
        model = m; overlay = o; app = a; CreateHandle(new CreateParams());
        Native.RegisterHotKey(Handle, 1, 0x4000 | 1 | 2 | 4, 'C');       // Ctrl + Alt + Shift + C
        icon = new NotifyIcon { Text = "喵趣光标 · CatCursor", ContextMenuStrip = new ContextMenuStrip { ImageScalingSize = new Size(28, 28) } };
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        icon.ContextMenuStrip.Opening += (s, e) => { Fill(icon.ContextMenuStrip.Items); e.Cancel = false; };
        Draw(); icon.Visible = true; model.Changed += Draw;
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) model.Toggle(!model.set.enabled); base.WndProc(ref m); }

    /// The icon follows the chosen style.
    void Draw()
    {
        var s = model.Current; if (drawn == s.Key) return; drawn = s.Key;
        using (var b = Still.Head(s, Math.Max(16, SystemInformation.SmallIconSize.Width))) { var h = b.GetHicon(); icon.Icon = Icon.FromHandle(h); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); handle = h; }
    }
    static int Group(Style s)
    {
        var a = s.animal;
        if (!s.IsBuiltin) return 7;
        if (s.hero != Power.none) return 1;
        if (a.isPanda()) return 2;
        if (a.isDino()) return 3;
        if (a.isOceanOrPolar()) return 4;
        if (a.isBird()) return 5;
        return a >= Animal.crab ? 6 : 0;
    }
    readonly List<Bitmap> thumbnails = new List<Bitmap>();
    void ClearMenu()
    {
        var items = icon.ContextMenuStrip.Items;
        var old = items.Cast<ToolStripItem>().ToArray(); items.Clear();
        foreach (var item in old) item.Dispose();
        foreach (var image in thumbnails) image.Dispose();
        thumbnails.Clear();
    }
    void Fill(ToolStripItemCollection l)
    {
        ClearMenu();
        var c = model.set;
        void Add(string t, Action a, bool on = false, string keys = null, bool ok = true) =>
            l.Add(new ToolStripMenuItem(t, null, (s, e) => a()) { Checked = on, ShortcutKeyDisplayString = keys, Enabled = ok });
        Add("打开控制中心…", OpenStudio);
        Add(c.enabled ? "暂停桌面宠物" : "恢复桌面宠物", () => model.Toggle(!c.enabled), false, "Ctrl+Alt+Shift+C");
        l.Add(new ToolStripSeparator());
        var styles = new ToolStripMenuItem($"切换角色（{Style.Builtins.Length} 预设 + 自定义）");
        var groups = new[] { "猫咪与萌宠", "超级英雄", "熊猫", "恐龙", "海洋与极地", "鸟类", "新伙伴", "自定义" };
        foreach (var group in model.All.GroupBy(Group).OrderBy(g => g.Key))
        {
            var menu = new ToolStripMenuItem(groups[group.Key]);
            ((ToolStripDropDownMenu)menu.DropDown).ImageScalingSize = new Size(28, 28);
            foreach (var s in group)
            {
                var item = new ToolStripMenuItem(s.ShortName.Replace("&", "&&"), null, (o, e) => model.Select(s.id)) { Checked = s.id == model.Current.id };
                menu.DropDownOpening += (o, e) => {
                    if (item.Image != null) return;
                    var b = Studio.ThumbPicture(s, 56);
                    thumbnails.Add(b); item.Image = b;
                };
                menu.DropDownItems.Add(item);
                if (s.id == model.Current.id) menu.Checked = true;
            }
            styles.DropDownItems.Add(menu);
        }
        l.Add(styles);
        var sizes = new ToolStripMenuItem("宠物大小");
        foreach (var (label, size) in new[] { ("小 · S", 52), ("中 · M", 72), ("大 · L", 108) })
            sizes.DropDownItems.Add(new ToolStripMenuItem($"{label} ({size})", null, (o, e) => {
                c.size = size; model.SaveSoon();
            }) { Checked = Math.Abs(c.size - size) < 8 });
        l.Add(sizes); l.Add(new ToolStripSeparator());
        Add(overlay.HasYarn ? "收起毛线球" : "抛毛线球", overlay.ToggleYarn, ok: c.enabled);
        Add("窗口顶栏攀爬", () => { c.windowPerching = !c.windowPerching; model.SaveSoon(); }, c.windowPerching);
        Add("显示骨骼", () => { c.showBones = !c.showBones; model.SaveSoon(); }, c.showBones);
        Add(c.sounds ? $"互动音效（音量 {(int)(c.soundVolume*100)}%）" : "互动音效（已静音）",
            () => { c.sounds = !c.sounds; model.SaveSoon(); model.Sound(Act.meow); }, c.sounds);
        l.Add(new ToolStripSeparator());
        Add("退出 CatCursor", app.Shutdown);
    }
    public void OpenStudio()
    {
        if (studio == null) { studio = new Studio(model, overlay); studio.Closed += (o, e) => studio = null; System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(studio); }
        if (studio.WindowState == System.Windows.WindowState.Minimized) studio.WindowState = System.Windows.WindowState.Normal;
        studio.Show(); studio.Activate();
    }
    public void Dispose() { Native.UnregisterHotKey(Handle, 1); icon.Visible = false; ClearMenu(); icon.ContextMenuStrip.Dispose(); icon.Dispose(); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); DestroyHandle(); }
}
