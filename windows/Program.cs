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
            a == "--thumb" || a == "--views" || a == "--snappet" || a == "--layoutcheck" || a == "--framingcheck" ||
            a == "--toys" || a == "--sheet" || a == "--heroes" || a == "--char" || a == "--chars" || a == "--icon");
        string temporary = null;
        if (testing)
        {
            temporary = Path.Combine(Environment.GetEnvironmentVariable("CATCURSOR_DIR") ?? Path.GetTempPath(), "CatCursorTest-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("CATCURSOR_DIR", temporary);
        }
        try
        {
            if (args.Contains("--layoutcheck") || args.Contains("--framingcheck"))
            {
                bool framing = args.Contains("--framingcheck");
                var log = After(framing ? "--framingcheck" : "--layoutcheck");
                if (log == null) AttachConsole(-1);
                return SelfTest.GraphicsCheck(framing, log) ? 0 : 1;
            }
            var flag = args.FirstOrDefault(a => a == "--thumb" || a == "--views" || a == "--snappet");
            if (flag != null)
            {
                bool snap = flag == "--snappet";
                var key = After(flag, snap ? 2 : 1);
                var output = After(flag, snap ? 1 : 2);
                if (key == null || output == null) return 1;
                var pet = Style.Builtins.FirstOrDefault(s => s.id == key) ?? Style.Builtins.FirstOrDefault(s =>
                    s.name == key || s.ShortName == key || Lang.Chinese.texts["style." + s.id] == key);
                if (pet == null) return 1;
                if (snap)
                {
                    var action = After(flag, 3) ?? "idle";
                    if (!Enum.GetNames(typeof(Act)).Contains(action)) return 1;
                    var a = new Animator { heading = -2.3f, animal = pet.animal };
                    a.play((Act)Enum.Parse(typeof(Act), action)); a.seek(0.5f);
                    // Use the overlay surface directly, without taking over the pointer.
                    using (var canvas = new Surface(174, 160))
                    {
                        Still.Live(canvas, a, pet, 0.72f);
                        canvas.bmp.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                else if (flag == "--views") Still.Characters(output, pet);
                else using (var image = Still.Thumbnail(pet)) image.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                return 0;
            }
            if (After("--toys") is string toys) { Toys.Sheet(toys); return 0; }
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
            MessageBox.Show(Lang.L("error.stopped", "reason", e.Message) + "\n\n" + Lang.L("error.details", "file", Path.Combine(Store.Folder, "errors.txt")), Lang.L("studio.app"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}

/// The icon in the corner of the taskbar, its menu, and the shortcut.
sealed class Tray : NativeWindow, IDisposable
{
    readonly System.Windows.Threading.DispatcherTimer iconTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
    readonly Model model; readonly Overlay overlay; readonly System.Windows.Application app; readonly NotifyIcon icon; Studio studio; string drawn; IntPtr handle;

    public Tray(Model m, Overlay o, System.Windows.Application a)
    {
        model = m; overlay = o; app = a; CreateHandle(new CreateParams());
        Native.RegisterHotKey(Handle, 1, 0x4000 | 1 | 2 | 4, 'C');       // Ctrl + Alt + Shift + C
        icon = new NotifyIcon { Text = "CatCursor", ContextMenuStrip = new ContextMenuStrip { ImageScalingSize = new Size(28, 28) } };
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenStudio(); };
        icon.ContextMenuStrip.Opening += (s, e) => { Fill(icon.ContextMenuStrip.Items); e.Cancel = false; };
        iconTimer.Tick += (o, e) => { iconTimer.Stop(); Draw(); };
        Draw(); icon.Visible = true; model.Changed += ScheduleIcon;
    }
    protected override void WndProc(ref Message m) { if (m.Msg == 0x312) model.Toggle(!model.set.enabled); base.WndProc(ref m); }

    /// The icon follows the chosen style.
    void ScheduleIcon() { iconTimer.Stop(); iconTimer.Start(); }
    void Draw()
    {
        var s = model.Current; if (drawn == s.Key) return; drawn = s.Key;
        using (var b = Still.Head(s, Math.Max(16, SystemInformation.SmallIconSize.Width))) { var h = b.GetHicon(); icon.Icon = Icon.FromHandle(h); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); handle = h; }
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
        Add(Lang.L("studio.open"), OpenStudio);
        Add(c.enabled ? Lang.L("studio.stop") : Lang.L("studio.start"), () => model.Toggle(!c.enabled), false, "Ctrl+Alt+Shift+C");
        l.Add(new ToolStripSeparator());
        var styles = new ToolStripMenuItem(Lang.L("studio.styles", "count", Style.Builtins.Length.ToString()));
        var groups = Catalogue.GroupLabels;
        foreach (var group in model.All.GroupBy(s => s.Group).OrderBy(g => g.Key))
        {
            var menu = new ToolStripMenuItem(groups[(int)group.Key]);
            ((ToolStripDropDownMenu)menu.DropDown).ImageScalingSize = new Size(28, 28);
            foreach (var s in group)
            {
                var item = new ToolStripMenuItem(s.ShortName.Replace("&", "&&"), null, (o, e) => model.Select(s.id)) { Checked = s.id == model.Current.id };
                menu.DropDownOpening += (o, e) => {
                    if (item.Image != null) return;
                    var b = Still.Thumbnail(s, 56);
                    thumbnails.Add(b); item.Image = b;
                };
                menu.DropDownItems.Add(item);
                if (s.id == model.Current.id) menu.Checked = true;
            }
            styles.DropDownItems.Add(menu);
        }
        l.Add(styles);
        var sizes = new ToolStripMenuItem(Lang.L("cursor.size"));
        foreach (var (label, size) in new[] { (Lang.L("studio.small"), 52), (Lang.L("studio.medium"), 72), (Lang.L("studio.large"), 108) })
            sizes.DropDownItems.Add(new ToolStripMenuItem($"{label} ({size})", null, (o, e) => {
                c.size = size; model.SaveSoon();
            }) { Checked = Math.Abs(c.size - size) < 8 });
        l.Add(sizes); l.Add(new ToolStripSeparator());
        Add(overlay.HasYarn ? Lang.L("menu.yarnAway") : Lang.L("menu.yarnThrow"), overlay.ToggleYarn, ok: c.enabled);
        Add(Lang.L("stage.perch"), () => { c.windowPerching = !c.windowPerching; model.SaveSoon(); }, c.windowPerching);
        Add(Lang.L("stage.bones"), () => { c.showBones = !c.showBones; model.SaveSoon(); }, c.showBones);
        Add(c.sounds ? Lang.L("studio.sound", "volume", ((int)(c.soundVolume*100)).ToString()) : Lang.L("studio.muted"),
            () => { c.sounds = !c.sounds; model.SaveSoon(); model.Sound(Act.meow); }, c.sounds);
        l.Add(new ToolStripSeparator());
        Add(Lang.L("menu.quit"), app.Shutdown);
    }
    public void OpenStudio()
    {
        if (studio == null) { studio = new Studio(model, overlay); studio.Closed += (o, e) => studio = null; System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(studio); }
        if (studio.WindowState == System.Windows.WindowState.Minimized) studio.WindowState = System.Windows.WindowState.Normal;
        studio.Show(); studio.Activate();
    }
    public void Dispose() { model.Changed -= ScheduleIcon; iconTimer.Stop(); Native.UnregisterHotKey(Handle, 1); icon.Visible = false; ClearMenu(); icon.ContextMenuStrip.Dispose(); icon.Dispose(); if (handle != IntPtr.Zero) Native.DestroyIcon(handle); DestroyHandle(); }
}
