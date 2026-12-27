using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

/// Draws one live character, or a still picture of one: gallery, icons, test sheets.
static class Still
{
    public static readonly RectangleF Whole = new RectangleF(0, 0, 240, 220);

    /// Draws the character as it is right now. (ox, oy) is the canvas point at the bottom left corner of the picture.
    public static void Live(Surface to, Animator a, Style s, float scale, float ox = 0, float oy = 0, bool bones = false)
    {
        bool pic = s.animal == Animal.picture;
        var f = Rig.Build(a.pose, s, a.heading + a.spin, a.eyes, a.act == Act.loading ? M.frac(a.time * 1.1f) : -1, a.time, bones: bones && !pic, wind: a.wind, speed: a.speed, gait: a.gait, phase: a.phase);
        if (pic) to.Clear(); else Renderer.Shared.Draw(f, to, scale, ox, oy);
        if (!pic && !bones && !Effects.Active(a)) return;
        using (var g = Graphics.FromImage(to.bmp)) { Effects.Setup(g, to.h, scale, ox, oy); if (pic) Sticker.Draw(g, a, s); Effects.Draw(g, a, f, s, bones && !pic); }
    }

    public static Bitmap Image(Style s, Act act = Act.idle, float t = 0, float heading = -2.3f, float scale = 2, RectangleF? crop = null, float shadow = 1, bool bones = false, Func<Pose, Pose> tweak = null, List<Spark> sparks = null)
    {
        var r = crop ?? Whole; int w = Math.Max(1, (int)(r.Width * scale)), h = Math.Max(1, (int)(r.Height * scale));
        var a = new Animator { heading = heading, animal = s.animal }; if (act == Act.walk) a.gait = 1.6f; else if (act == Act.run) a.gait = 2.6f;
        a.play(act); a.seek(t);
        using (var to = new Surface(w, h))
        {
            if (s.animal == Animal.picture)
            {
                to.Clear();
                using (var g = Graphics.FromImage(to.bmp)) { Effects.Setup(g, h, scale, r.X, r.Y); Sticker.Put(g, s, 60, 46, 120, 120); }
            }
            else
            {
                var f = Rig.Build(tweak == null ? a.pose : tweak(a.pose), s, heading + a.spin, a.eyes, act == Act.loading ? M.frac(t) : -1, t, shadow, bones, a.wind, speed: a.speed, gait: a.gait, phase: a.phase);
                Renderer.Shared.Draw(f, to, scale, r.X, r.Y);
                using (var g = Graphics.FromImage(to.bmp)) { Effects.Setup(g, h, scale, r.X, r.Y); Effects.Draw(g, a, f, s, bones); }
            }
            if (sparks != null && sparks.Count != 0)
            {
                using (var bg = new Surface(w, h))
                {
                    Renderer.Shared.DrawSparks(sparks, bg, scale, r.X, r.Y);
                    using (var g = Graphics.FromImage(bg.bmp)) g.DrawImageUnscaled(to.bmp, 0, 0);
                    return new Bitmap(bg.bmp);
                }
            }
            return new Bitmap(to.bmp);      // a copy that owns its memory
        }
    }

    /// Fit the head, ears, headwear, neck accessories and outline with 10% padding per side.
    static (RigFrame frame, RectangleF crop) Portrait(Style s)
    {
        var p = Pose.Rest; p.headPitch = 0.3f; p.headRoll = 0.1f;
        var f = Rig.Build(p, s, -1.75f, EyeMode.open, -1, 0, shadow: 0, portrait: true);
        return (f, SquareCrop(f));
    }

    static RectangleF SquareCrop(RigFrame f)
    {
        float left = float.MaxValue, bottom = float.MaxValue, right = float.MinValue, top = float.MinValue;
        void Include(V4 v, float sx, float sy)
        {
            left = Math.Min(left, v.x - v.w); right = Math.Max(right, v.x + v.w);
            bottom = Math.Min(bottom, v.y - v.w); top = Math.Max(top, v.y + v.w);
            if (f.u.p3.x > 0)
            {
                // Match the ground projection in cat.hlsl.
                float rx = v.w * 0.85f, ry = rx / 2.1f;
                left = Math.Min(left, sx - rx); right = Math.Max(right, sx + rx);
                bottom = Math.Min(bottom, sy - ry); top = Math.Max(top, sy + ry);
            }
        }
        foreach (var prim in f.prims)
        {
            Include(prim.a, prim.sh.x, prim.sh.y);
            Include(prim.b, prim.sh.z, prim.sh.w);
        }
        // Leave space for the shader's soft edge even with the outline disabled.
        float rim = Math.Max(1, f.u.p1.y);
        float side = (Math.Max(right - left, top - bottom) + 2 * rim) / 0.8f;
        return new RectangleF((left + right - side) / 2, (bottom + top - side) / 2, side, side);
    }

    internal static (RigFrame frame, RectangleF crop) GalleryFrame(Style s)
    {
        var a = new Animator { heading = -2.2f, animal = s.animal };
        a.seek(0);
        var f = Rig.Build(a.pose, s, a.heading, a.eyes, -1, 0, wind: a.wind, speed: a.speed, gait: a.gait, phase: a.phase);
        return (f, SquareCrop(f));
    }

    public static Bitmap Thumbnail(Style s, int px = 144)
    {
        if (s.animal == Animal.picture)
            return Image(s, scale: px / 136f + 0.0001f, crop: new RectangleF(52, 40, 136, 136));
        var (f, crop) = GalleryFrame(s);
        return SquareImage(f, crop, px);
    }

    public static Bitmap Head(Style s, int px)
    {
        if (s.animal == Animal.picture) { var b = new Bitmap(px, px, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; Sticker.Use(s, img => g.DrawImage(img, 0, 0, px, px), centered: true); } return b; }
        var (f, crop) = Portrait(s);
        return SquareImage(f, crop, px);
    }

    static Bitmap SquareImage(RigFrame f, RectangleF crop, int px)
    {
        using (var to = new Surface(px, px))
        {
            Renderer.Shared.Draw(f, to, px / crop.Width, crop.X, crop.Y);
            return new Bitmap(to.bmp);
        }
    }

    public static Bitmap AppIcon(Style s, int px)
    {
        var b = new Bitmap(px, px, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(b)) using (var path = new GraphicsPath())
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
            float m = px * 0.02f, w = px - 2 * m, r = w * 0.45f;
            path.AddArc(m, m, r, r, 180, 90); path.AddArc(m + w - r, m, r, r, 270, 90); path.AddArc(m + w - r, m + w - r, r, r, 0, 90); path.AddArc(m, m + w - r, r, r, 90, 90); path.CloseFigure();
            using (var q = new LinearGradientBrush(new PointF(0, 0), new PointF(0, px), Style.Rgb(Model.Red ? "DE5F76" : "F3CB57"), Style.Rgb(Model.Red ? "A92C46" : "DDA526"))) g.FillPath(q, path);
            if (s.animal == Animal.picture) { Sticker.Use(s, img => g.DrawImage(img, px * 0.13f, px * 0.13f, px * 0.74f, px * 0.74f)); return b; }
            float side = s.animal == Animal.bunny ? 132 : 95;
            using (var i = Image(s, Act.sit, 0, -1.85f, px / side + 0.0001f, new RectangleF(120 - side / 2, 80, side, side), 0, false, p => { p.headRoll = 0.1f; p.headPitch = 0.3f; p.tailSide = 0; p.tailUp = 0; p.eyeOpen = 1; p.earBack = 0; return p; }))
            using (var q = new TextureBrush(i)) g.FillPath(q, path);
        }
        return b;
    }

    /// Writes an .ico with the usual sizes.
    public static void Ico(Style s, string path)
    {
        var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }; var parts = new List<byte[]>();
        foreach (int n in sizes) using (var big = AppIcon(s, n * 4)) using (var b = new Bitmap(n, n, PixelFormat.Format32bppArgb)) using (var g = Graphics.FromImage(b)) using (var m = new MemoryStream())
                { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(big, new Rectangle(0, 0, n, n)); g.Flush(); b.Save(m, ImageFormat.Png); parts.Add(m.ToArray()); }
        using (var o = new BinaryWriter(File.Create(path)))
        {
            o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { o.Write((byte)sizes[i]); o.Write((byte)sizes[i]); o.Write((short)0); o.Write((short)1); o.Write((short)32); o.Write(parts[i].Length); o.Write(at); at += parts[i].Length; }
            foreach (var p in parts) o.Write(p);
        }
    }

    public const int Frames = 24, Columns = 6, CellW = 240, CellH = 220;
    public static Bitmap SpriteSheet(Style s, Act act, float heading, bool bones, System.Threading.CancellationToken cancel = default)
    {
        var sheet = new Bitmap(Columns*CellW, Frames/Columns*CellH, PixelFormat.Format32bppPArgb);
        var powers = new PowerFrames();
        try
        {
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                for (int i = 0; i < Frames; i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    float t = act.Cycle()*i/Frames;
                    using (var frame = Image(s, act, t, heading, 1.5f, bones: bones, sparks: powers.Sample(s, act, heading, t)))
                        g.DrawImage(frame, new Rectangle(i%Columns*CellW, i/Columns*CellH, CellW, CellH));
                }
            }
            return sheet;
        }
        catch { sheet.Dispose(); throw; }
    }

    public static void Characters(string path, Style only = null)
    {
        var list = only == null ? Style.Builtins.Where(s => s.animal != Animal.picture).ToArray() : new[] { only };
        var views = new[] { (Act.idle, 0.3f, -2.3f), (Act.sit, 0.5f, -1.2f), (Act.walk, 0.2f, 3f), (Act.idle, 0.3f, -0.2f) };
        using (var sheet = new Bitmap(CellW * views.Length, CellH * list.Length))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Style.Rgb("E8E8E8"));
            for (int r = 0; r < list.Length; r++)
            for (int c = 0; c < views.Length; c++)
            {
                var (act, t, heading) = views[c];
                using (var frame = Image(list[r], act, t, heading, 1))
                    g.DrawImageUnscaled(frame, c * CellW, r * CellH);
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }

    // Reuse the desktop follower and the same mouse paths as Still.heroes on macOS.
    public static void Heroes(string path)
    {
        const int w = 520, h = 260;
        const float k = 0.9f;
        const double dt = 1.0 / 60;
        var list = Style.Builtins.Where(s => s.hero != Power.none).ToArray();
        using (var sheet = new Bitmap(w * 3, h * list.Length))
        using (var g = Graphics.FromImage(sheet))
        using (var fx = new Surface(w, h))
        using (var pet = new Surface((int)(CellW * k), (int)(CellH * k)))
        using (var dark = new SolidBrush(Style.Rgb("23252B")))
        {
            g.Clear(Style.Rgb("F4F4F2"));
            g.FillRectangle(dark, w * 2, 0, w, sheet.Height);
            for (int r = 0; r < list.Length; r++)
            for (int c = 0; c < 3; c++)
            {
                var s = list[r];
                var f = new Follower { size = k };
                f.anim.animal = s.animal;
                f.jump(new P2(c == 1 ? 230 : 60, 90));
                var p = new Powers();
                for (int i = 0; i < (c == 1 ? 70 : 34); i++)
                {
                    var m = new MouseSample {
                        p = c == 1 ? new P2(260, 90) : new P2(60 + i * 12.5, 95 + 45 * Math.Sin(i * 0.12)),
                        leftClicks = i == 60 ? 1 : 0
                    };
                    f.step(dt, m);
                    p.Step(dt, s, f.pos, k, f.anim.act, f.anim.heading, f.cue);
                }
                Renderer.Shared.DrawSparks(p.Sparks(k), fx, 1);
                Still.Live(pet, f.anim, s, k);
                g.SetClip(new Rectangle(c * w, r * h, w, h));
                g.DrawImageUnscaled(fx.bmp, c * w, r * h);
                g.DrawImageUnscaled(pet.bmp, c * w + (int)Math.Round(f.pos.x - Rig.OriginX * k),
                    (r + 1) * h - pet.h - (int)Math.Round(f.pos.y - Rig.OriginY * k));
                g.ResetClip();
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }

    public static void Sheet(string path)
    {
        var styles = Style.Builtins;
        var acts = Acts.Featured;
        const int w = 200, h = 184, cols = 8;
        int rows = (styles.Length + cols - 1)/cols + acts.Length/2;
        using (var sheet = new Bitmap(w*cols, h*rows, PixelFormat.Format32bppPArgb))
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Style.Rgb("E8E8E8"));
            for (int j = 0; j < styles.Length + acts.Length*4; j++)
            {
                bool preset = j >= acts.Length*4;
                var s = preset ? styles[j - acts.Length*4] : styles[0];
                var a = preset ? (s.hero == Power.none ? Act.idle : Act.run) : acts[j/4];
                float t = a.Cycle()*(j%4)/4;
                using (var frame = Image(s, a, t, scale: 1, bones: !preset && j%4 == 3, sparks: new PowerFrames().Sample(s, a, -2.3f, t)))
                    g.DrawImage(frame, new Rectangle(j%cols*w, j/cols*h, w, h));
            }
            sheet.Save(path, ImageFormat.Png);
        }
    }
}

/// "Picture" characters: an emoji or the user's own image with a sticker edge.
static class Sticker
{
    static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
    const int N = 360;

    // GDI+ requires exclusive access even for reading a cached bitmap.
    internal static void Use(Style s, Action<Bitmap> draw, bool centered = false)
    {
        string key = $"{centered}|{s.emoji}|{s.imageFile}|{s.outline}|{s.outlineWidth}";
        lock (cache)
        {
            if (!cache.TryGetValue(key, out var hit))
            {
                if (cache.Count > 30) { foreach (var old in cache.Values) old.Dispose(); cache.Clear(); }
                cache[key] = hit = Make(s, centered);
            }
            draw(hit);
        }
    }
    // Windows Imaging Component also handles WebP and HEIC when their codecs are installed.
    public static Bitmap Read(string path)
    {
        using (var stream = File.OpenRead(path))
        {
            var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile, System.Windows.Media.Imaging.BitmapCacheOption.OnDemand);
            var src = decoder.Frames[0];
            double scale = Math.Min(1, 600.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            var image = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                new System.Windows.Media.Imaging.TransformedBitmap(src, new System.Windows.Media.ScaleTransform(scale, scale)),
                System.Windows.Media.PixelFormats.Pbgra32, null, 0);
            var b = new Bitmap(image.PixelWidth, image.PixelHeight, PixelFormat.Format32bppPArgb);
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { image.CopyPixels(System.Windows.Int32Rect.Empty, d.Scan0, d.Stride*d.Height, d.Stride); }
            finally { b.UnlockBits(d); }
            return b;
        }
    }
    public static bool BadImage(Exception e) => e is IOException || e is UnauthorizedAccessException || e is NotSupportedException ||
        e is OutOfMemoryException || e is ArgumentException || e is System.Runtime.InteropServices.COMException || e is FileFormatException;
    static Bitmap Make(Style s, bool centered)
    {
        var o = new Bitmap(N, N, PixelFormat.Format32bppPArgb);
        using (var art = new Surface(N, N)) using (var g = Graphics.FromImage(o))
        {
            art.Clear(); bool done = false;
            if (s.imageFile != null) try
                {
                    if (Store.Sticker(Store.Folder, s.imageFile) is string path)
                    using (var i = Read(path)) using (var q = Graphics.FromImage(art.bmp))
                    { float k = Math.Min(300f / i.Width, 300f / i.Height), w = i.Width * k, h = i.Height * k; q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.DrawImage(i, 180 - w / 2, centered ? 180 - h / 2 : 330 - h, w, h); done = true; }
                }
                catch (Exception e) when (BadImage(e)) { }     // the picture was removed or is damaged
            if (!done) ColorText.Draw(art, string.IsNullOrEmpty(s.emoji) ? "\U0001F43E" : s.emoji, 230);
            var edge = Style.Rgb(s.outline); float width = 10 * s.outlineWidth;
            var tint = new ColorMatrix(new[] { new float[5], new float[5], new float[5], new float[] { 0, 0, 0, 1, 0 }, new[] { edge.R / 255f, edge.G / 255f, edge.B / 255f, 0, 1 } });
            using (var at = new ImageAttributes())
            {
                at.SetColorMatrix(tint);
                for (int i = 0; i < 32; i++)
                {
                    double q = i / 32.0 * 2 * Math.PI; float x = (float)Math.Cos(q) * width, y = (float)Math.Sin(q) * width;
                    g.DrawImage(art.bmp, new[] { new PointF(x, y), new PointF(x + N, y), new PointF(x, y + N) }, new RectangleF(0, 0, N, N), GraphicsUnit.Pixel, at);
                }
            }
            g.DrawImage(art.bmp, new Rectangle(0, 0, N, N));
        }
        return o;
    }
    /// Draws into y-up canvas units.
    public static void Put(Graphics g, Style s, float x, float y, float w, float h) => Use(s, img => g.DrawImage(img, new[] { new PointF(x, y + h), new PointF(x + w, y + h), new PointF(x, y) }));

    public static void Draw(Graphics g, Animator a, Style s)
    {
        double t = a.t, T = a.time, w = a.phase * 2 * Math.PI, left = Math.Cos(a.heading) <= 0 ? 1 : -1, x = 0, y = 0, rot = 0, sx = 1, sy = 1;
        switch (a.act)
        {
            case Act.walk: case Act.drag: y = Math.Abs(Math.Sin(w)) * 9; rot = Math.Sin(w) * 0.12; sy = 1 + Math.Sin(w * 2) * 0.05; sx = 2 - sy; break;
            case Act.run: y = Math.Abs(Math.Sin(w)) * 16; rot = left * 0.2 + Math.Sin(w) * 0.08; sy = 1 + Math.Abs(Math.Sin(w)) * 0.1; sx = 2 - sy; break;
            case Act.leftPaw: case Act.rightPaw: case Act.bothPaws: { double k = t < 0.07 ? t / 0.07 : Math.Max(0, 1 - (t - 0.07) / 0.3); sy = 1 - 0.25 * k; sx = 1 + 0.2 * k; rot = left * 0.18 * k; break; }
            case Act.fall: rot = t < 0.8 ? t / 0.8 * 4 * Math.PI : Math.PI * 0.5 * left * Math.Min(1, Math.Max(0, (2.6 - t) * 3)); y = t < 0.8 ? 8 : 0; break;
            case Act.purr: rot = Math.Sin(T * 12) * 0.12; x = Math.Sin(T * 40) * 0.8; break;
            case Act.roll: rot = a.rollAngle * left; break;
            case Act.sleep: { double k = Math.Min(1, t * 2); sy = 1 - 0.28 * k + Math.Sin(T * 1.6) * 0.03; sx = 1 + 0.14 * k; break; }
            case Act.meow: sy = 1 + Math.Sin(Math.Min(1, t) * Math.PI) * 0.14; sx = 2 - sy; break;
            case Act.stretch: case Act.wake: sx = 1 + Math.Sin(Math.Min(1, t) * Math.PI) * 0.22; sy = 2 - sx; break;
            case Act.play: rot = left * 0.08 + Math.Sin(T * 8) * 0.1; y = Math.Abs(Math.Sin(T * 4)) * 7; sy = 1 + Math.Sin(T * 8) * 0.05; sx = 2 - sy; break;
            case Act.loading: rot = Math.Sin(T * 3) * 0.15; break;
            default: sy = 1 + Math.Sin(T * 2.4) * 0.025; sx = 2 - sy; break;
        }
        const float D = 78; bool spin = a.act == Act.roll || a.act == Act.fall; float foot = spin ? 0.5f : s.imageFile == null ? 0.2f : 0.08f;
        using (var b = new SolidBrush(Color.FromArgb(33, 0, 0, 0))) g.FillEllipse(b, 122 - 28 * (float)sx, 50, 60 * (float)sx, 16);
        var st = g.Save();
        g.TranslateTransform(120 + (float)x, 58 + (float)y + (spin ? D * 0.42f : 0)); g.RotateTransform((float)(rot * 57.29578)); g.ScaleTransform((float)sx, (float)sy);
        Put(g, s, -D / 2, -D * foot, D, D); g.Restore(st);
    }
}

/// Draws an emoji in colour. GDI+ only knows black and white ones, Direct2D has the coloured set.
static unsafe class ColorText
{
    struct Props { public int type, format, alpha; public float dpiX, dpiY; public int usage, minLevel; }
    [System.Runtime.InteropServices.DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid iid, IntPtr options, out IntPtr factory);
    [System.Runtime.InteropServices.DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, ref Guid iid, out IntPtr factory);
    static void* Fn(IntPtr o, int i) => (*(void***)o)[i];
    static void Ok(int hr) { if (hr < 0) throw new InvalidOperationException("Direct2D 0x" + hr.ToString("X8")); }

    public static void Draw(Surface to, string s, float size)
    {
        IntPtr d2 = IntPtr.Zero, dw = IntPtr.Zero, rt = IntPtr.Zero, brush = IntPtr.Zero, fmt = IntPtr.Zero;
        try
        {
            var i2 = new Guid("06152247-6f50-465a-9245-118bfd3b6007"); var iw = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
            Ok(D2D1CreateFactory(0, ref i2, IntPtr.Zero, out d2)); Ok(DWriteCreateFactory(0, ref iw, out dw));
            var p = new Props { format = 87, alpha = 1, dpiX = 96, dpiY = 96 }; IntPtr o;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, Props*, IntPtr*, int>)Fn(d2, 16))(d2, &p, &o)); rt = o;
            int* rc = stackalloc int[4]; rc[2] = to.w; rc[3] = to.h;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, int>)Fn(rt, 57))(rt, to.dc, rc));
            fixed (char* fam = "Segoe UI Emoji", loc = "en-us")
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, char*, IntPtr, int, int, int, float, char*, IntPtr*, int>)Fn(dw, 15))(dw, fam, IntPtr.Zero, 400, 0, 5, size, loc, &o));
            fmt = o;
            ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Fn(fmt, 3))(fmt, 2); ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Fn(fmt, 4))(fmt, 2);     // centred both ways
            float* black = stackalloc float[4]; black[0] = black[1] = black[2] = 0; black[3] = 1;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, float*, IntPtr, IntPtr*, int>)Fn(rt, 8))(rt, black, IntPtr.Zero, &o)); brush = o;
            float* box = stackalloc float[4]; box[0] = -100; box[1] = 0; box[2] = to.w + 100; box[3] = to.h;
            float* none = stackalloc float[4]; none[0] = none[1] = none[2] = none[3] = 0;
            ((delegate* unmanaged[Stdcall]<IntPtr, void>)Fn(rt, 48))(rt);
            ((delegate* unmanaged[Stdcall]<IntPtr, float*, void>)Fn(rt, 47))(rt, none);
            fixed (char* c = s) ((delegate* unmanaged[Stdcall]<IntPtr, char*, int, IntPtr, float*, IntPtr, int, int, void>)Fn(rt, 27))(rt, c, s.Length, fmt, box, brush, 4, 0);     // 4 = colour fonts
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)Fn(rt, 49))(rt, IntPtr.Zero, IntPtr.Zero));
            Native.GdiFlush();
        }
        finally { foreach (var x in new[] { brush, fmt, rt, dw, d2 }) if (x != IntPtr.Zero) System.Runtime.InteropServices.Marshal.Release(x); }
    }
}
