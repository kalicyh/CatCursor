using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

/// The overlay thread polls Z order at 5 Hz. Split a partly covered edge so the
/// pet never patrols through a foreground window. Coordinates are monitor-local in scale, Y up.
sealed class WindowScanner
{
    delegate bool Callback(IntPtr window, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr param);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Native.RECT bounds);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int key, out Native.RECT bounds, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int key, out int value, int size);
    readonly int own = Process.GetCurrentProcess().Id;
    readonly List<WindowLedge> edges = new List<WindowLedge>();
    public void Scan(Native.POINT p, double scale, bool enabled)
    {
        edges.Clear();
        if (!enabled) return;
        var info = new Native.MONITORINFO { size = 40 };
        if (!Native.GetMonitorInfo(Native.MonitorFromPoint(p, 2), ref info)) return;
        var screen = info.all;
        var covered = new List<Native.RECT>();
        EnumWindows((w, arg) => {
            if (!IsWindowVisible(w) || IsIconic(w)) return true;
            GetWindowThreadProcessId(w, out int pid);
            if (pid == own || DwmGetWindowAttribute(w, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (DwmGetWindowAttribute(w, 9, out Native.RECT r, 16) != 0 && !GetWindowRect(w, out r)) return true;
            r.l = Math.Max(r.l, screen.l); r.r = Math.Min(r.r, screen.r);
            if (r.r <= r.l || r.b <= screen.t || r.t >= screen.b) return true;
            if (r.r - r.l >= 200*scale && r.b - r.t >= 100*scale && r.t > screen.t + 24*scale && r.t < screen.b - 60*scale)
            {
                var parts = new List<(int left, int right)> { (r.l, r.r) };
                foreach (var b in covered)
                {
                    if (b.t > r.t || b.b <= r.t) continue;
                    for (int i = parts.Count - 1; i >= 0; i--)
                    {
                        var a = parts[i];
                        if (b.r <= a.left || b.l >= a.right) continue;
                        parts.RemoveAt(i);
                        if (b.l > a.left) parts.Add((a.left, b.l));
                        if (b.r < a.right) parts.Add((b.r, a.right));
                    }
                }
                foreach (var part in parts)
                {
                    if (part.right - part.left < 100*scale) continue;
                    edges.Add(new WindowLedge(part.left/scale + 40, part.right/scale - 40, -r.t/scale));
                    if (edges.Count >= 16) return false;
                }
            }
            covered.Add(r);
            return true;
        }, IntPtr.Zero);
    }
    public WindowLedge? Nearest(P2 p)
    {
        WindowLedge? best = null;
        double distance = 42;
        foreach (var edge in edges)
        {
            double d = Math.Abs(p.y - edge.y);
            if (edge.Near(p) && d < distance) { best = edge; distance = d; }
        }
        return best;
    }
}

/// Separate click-through layer keeps a moving trail in world space behind the character.
sealed class PowerLayer : Layer
{
    readonly Powers powers = new Powers();
    public bool Visible { get; private set; }
    public PowerLayer() : base(false) { }
    public void Hide()
    {
        powers.Clear();
        if (Visible) { Show(false); Visible = false; }
    }
    public void Step(double dt, Style s, Follower f, double scale, double alpha, bool quiet, Layer pet)
    {
        if (s.hero == Power.none || s.animal == Animal.picture) { Hide(); return; }
        double k = f.size * f.shrink;
        powers.Step(dt, s, f.pos, k, f.anim.act, f.anim.heading, f.cue, quiet: quiet);
        var sparks = powers.Sparks(k);
        if (sparks.Count == 0)
        {
            if (Visible) { Show(false); Visible = false; }
            return;
        }
        double l = double.MaxValue, b = double.MaxValue, r = double.MinValue, t = double.MinValue;
        foreach (var spark in sparks)
        {
            var p = spark.ab; double pad = Math.Max(spark.shape.x, spark.shape.y)*4 + 4;
            l = Math.Min(l, Math.Min(p.x, p.z) - pad); r = Math.Max(r, Math.Max(p.x, p.z) + pad);
            b = Math.Min(b, Math.Min(p.y, p.w) - pad); t = Math.Max(t, Math.Max(p.y, p.w) + pad);
        }
        // Quantize in pixels and cap allocation even on a jump between far-apart monitors.
        int Low(double x) => (int)Math.Floor(x/128)*128;
        int High(double x) => (int)Math.Ceiling(x/128)*128;
        int x0 = Low(Math.Max(l*scale, f.pos.x*scale - 1536)), x1 = High(Math.Min(r*scale, f.pos.x*scale + 1536));
        int y0 = Low(Math.Max(b*scale, f.pos.y*scale - 1024)), y1 = High(Math.Min(t*scale, f.pos.y*scale + 1024));
        if (x1 <= x0 || y1 <= y0) { Hide(); return; }
        Renderer.Shared.DrawSparks(sparks, Canvas(x1 - x0, y1 - y0), (float)scale, (float)(x0/scale), (float)(y0/scale));
        Present(x0, -y1, alpha);
        if (!Visible) { Visible = true; Show(true); pet.Raise(); }
    }
}
