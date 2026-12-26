using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

/// A picture in memory that both the GPU copy and GDI+ can write to. Premultiplied, top row first.
sealed class Surface : IDisposable
{
    public readonly int w, h; public readonly IntPtr bits, dc; public readonly Bitmap bmp;
    readonly IntPtr dib, old;
    public Surface(int w, int h)
    {
        this.w = w; this.h = h; dc = Native.CreateCompatibleDC(IntPtr.Zero);
        var bi = new Native.BITMAPINFO { size = 40, w = w, h = -h, planes = 1, bpp = 32 };
        dib = Native.CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0);
        if (dib == IntPtr.Zero) throw new InvalidOperationException("Windows could not make a picture of " + w + " x " + h);
        old = Native.SelectObject(dc, dib); bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
    }
    public unsafe void Clear() { var p = (uint*)bits; for (int i = 0; i < w * h; i++) p[i] = 0; }
    public void Dispose() { bmp.Dispose(); Native.SelectObject(dc, old); Native.DeleteObject(dib); Native.DeleteDC(dc); }
}

/// Both backends use the same HLSL, projection, and premultiplied BGRA surfaces.
sealed unsafe partial class Renderer
{
    static Renderer shared; static readonly object gate = new object();
    public static Renderer Shared { get { lock (gate) return shared ?? (shared = new Renderer()); } }
    public bool Software { get; private set; }

    IntPtr dev, ctx, vs, ps, cbU, cbP, sparkVS, sparkPS, blend, cbS;
    const int Batch = 1024;
    D3D12 modern;
    readonly bool strict;
    public string Backend => (modern != null ? "Direct3D 12" : "Direct3D 11") + (Software ? " (WARP)" : "");
    public string FallbackReason { get; private set; }
    sealed class Target { public int w, h; public IntPtr tex, rtv, staging; public long used; }
    readonly List<Target> targets = new List<Target>(); long clock;

    [StructLayout(LayoutKind.Sequential)] struct Tex2D { public int w, h, mips, array, format, sampleCount, sampleQuality, usage, bind, cpu, misc; }
    [StructLayout(LayoutKind.Sequential)] struct Buf { public int size, usage, bind, cpu, misc, stride; }
    [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr data; public int row, depth; }
    [StructLayout(LayoutKind.Sequential)] struct Viewport { public float x, y, w, h, min, max; }

    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr sw, uint flags, IntPtr levels, uint nLevels, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
    [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] src, IntPtr n, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);

    static void* Fn(IntPtr o, int i) => (*(void***)o)[i];
    static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " failed (0x" + hr.ToString("X8") + ")"); }
    static void Release(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }

    Renderer()
    {
        string requested = Environment.GetEnvironmentVariable("CATCURSOR_RENDERER")?.ToLowerInvariant();
        strict = requested == "d3d12" || requested == "warp12";
        if (requested != "d3d11")
        {
            try { Software = requested == "warp12"; modern = new D3D12(Software); return; }
            catch (Exception e) when (!strict && CanFallback(e)) { FallbackReason = e.Message; }
        }
        Create();
    }
    static bool CanFallback(Exception e) => e is DllNotFoundException || e is EntryPointNotFoundException ||
        e is InvalidOperationException || e is NotSupportedException || e is COMException;
    static void Shaders(IntPtr dev, string file, out IntPtr vertex, out IntPtr pixel)
    {
        IntPtr a = IntPtr.Zero, b = IntPtr.Zero, s;
        try
        {
            a = Compile(file, "vs", "vs_4_0"); b = Compile(file, "fs", "ps_4_0");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 12))(dev, Ptr(a), Size(a), IntPtr.Zero, &s), "Vertex shader"); vertex = s;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 15))(dev, Ptr(b), Size(b), IntPtr.Zero, &s), "Pixel shader"); pixel = s;
        }
        finally { Release(ref a); Release(ref b); }
    }
    [StructLayout(LayoutKind.Sequential, Size = 264)]
    struct Blend11 { public int alphaToCoverage, independent, enabled, src, dst, op, srcA, dstA, opA, mask; }
    void Create()
    {
        // 1 = graphics card, 5 = WARP, Windows' own software renderer
        int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx);
        Software = hr < 0;
        if (hr < 0) Ok(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out _, out ctx), "Starting Direct3D 11");
        Shaders(dev, "cat.hlsl", out vs, out ps);
        Shaders(dev, "sparks.hlsl", out sparkVS, out sparkPS);
        var desc = new Blend11 { enabled = 1, src = 2, dst = 6, op = 1, srcA = 2, dstA = 6, opA = 1, mask = 15 };
        IntPtr state;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, Blend11*, IntPtr*, int>)Fn(dev, 20))(dev, &desc, &state), "Particle blend state");
        blend = state;
        cbU = Buffer(sizeof(Uniforms)); cbP = Buffer(sizeof(Prim) * MaxPrims); cbS = Buffer(sizeof(Spark) * Batch);
    }
    void Reset()        // the graphics driver was updated or crashed: start over
    {
        foreach (var t in targets) Free(t);
        targets.Clear(); Release(ref sparkVS); Release(ref sparkPS); Release(ref blend); Release(ref cbS); Release(ref cbU); Release(ref cbP); Release(ref vs); Release(ref ps); Release(ref ctx); Release(ref dev); Create();
    }
    static IntPtr Ptr(IntPtr blob) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(blob, 3))(blob);
    static IntPtr Size(IntPtr blob) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(blob, 4))(blob);
    static IntPtr Compile(string file, string entry, string target)
    {
        byte[] src; using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream(file)) using (var m = new MemoryStream()) { r.CopyTo(m); src = m.ToArray(); }
        int hr = D3DCompile(src, (IntPtr)src.Length, file, IntPtr.Zero, IntPtr.Zero, entry, target, 1 << 15, 0, out var code, out var err);
        if (hr < 0) { var message = err == IntPtr.Zero ? hr.ToString("X8") : Marshal.PtrToStringAnsi(Ptr(err)); Release(ref err); throw new InvalidOperationException(file + " " + target + ": " + message); }
        Release(ref err); return code;
    }
    IntPtr Buffer(int size)
    {
        var d = new Buf { size = (size + 15) / 16 * 16, bind = 4 }; IntPtr p;
        Ok(((delegate* unmanaged[Stdcall]<IntPtr, Buf*, IntPtr, IntPtr*, int>)Fn(dev, 3))(dev, &d, IntPtr.Zero, &p), "Buffer"); return p;
    }
    static void Free(Target t) { Release(ref t.rtv); Release(ref t.tex); Release(ref t.staging); }
    Target For(int w, int h)
    {
        var t = targets.Find(x => x.w == w && x.h == h);
        if (t == null)
        {
            if (targets.Count >= 6) { targets.Sort((a, b) => a.used.CompareTo(b.used)); Free(targets[0]); targets.RemoveAt(0); }
            t = new Target { w = w, h = h }; IntPtr p;
            var make = (delegate* unmanaged[Stdcall]<IntPtr, Tex2D*, IntPtr, IntPtr*, int>)Fn(dev, 5);
            var d = new Tex2D { w = w, h = h, mips = 1, array = 1, format = 87, sampleCount = 1, bind = 0x20 };       // BGRA, render target
            Ok(make(dev, &d, IntPtr.Zero, &p), "Texture"); t.tex = p;
            d.usage = 3; d.bind = 0; d.cpu = 0x20000;                                                                  // staging, readable
            Ok(make(dev, &d, IntPtr.Zero, &p), "Readback texture"); t.staging = p;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(dev, 9))(dev, t.tex, IntPtr.Zero, &p), "Render target"); t.rtv = p;
            targets.Add(t);
        }
        t.used = ++clock; return t;
    }

    /// Fills the surface with one frame. `ox`, `oy` is the canvas point at the bottom left corner.
    public void Draw(RigFrame f, Surface to, float scale, float ox = 0, float oy = 0)
    {
        var u = f.u; int n = f.prims.Count;
        if (n > MaxPrims) throw new InvalidOperationException(Lang.L("error.prims"));
        u.viewport = new V4(to.w / scale, to.h / scale, 0, 0);
        u.bbox.x -= ox; u.bbox.y -= oy; u.bbox.z -= ox; u.bbox.w -= oy;
        u.view.x = scale; u.view.y = to.h; u.view.z = n; u.headC.x -= ox; u.headC.y -= oy;
        Prim* pr = stackalloc Prim[MaxPrims];
        for (int i = 0; i < n; i++)
        {
            var q = f.prims[i];
            q.a.x -= ox; q.a.y -= oy; q.b.x -= ox; q.b.y -= oy; q.sh.x -= ox; q.sh.y -= oy; q.sh.z -= ox; q.sh.w -= oy;
            q.bb.x -= ox; q.bb.y -= oy; q.bb.z -= ox; q.bb.w -= oy; pr[i] = q;
        }
        Render(to, u, pr, n, false);
    }
    internal const int MaxPrims = 256;
    public void DrawSparks(List<Spark> particles, Surface to, float scale, float ox = 0, float oy = 0)
    {
        if (particles == null || particles.Count == 0) { to.Clear(); return; }
        var u = new Uniforms { view = new V4(ox, oy, to.w/scale, to.h/scale) };
        fixed (Spark* data = particles.ToArray()) Render(to, u, data, particles.Count, true);
    }
    void Render(Surface to, Uniforms u, void* data, int count, bool particles)
    {
        lock (this)
        {
            if (modern != null)
            {
                try { modern.Render(to, u, data, count, particles); return; }
                catch (Exception e) when (!strict && CanFallback(e))
                {
                    FallbackReason = e.Message; modern.Dispose(); modern = null; Create();
                }
            }
            if (!Try(to, u, data, count, particles))
            {
                Reset();
                if (!Try(to, u, data, count, particles)) throw new InvalidOperationException("The graphics driver stopped responding");
            }
        }
    }
    bool Try(Surface to, Uniforms u, void* data, int count, bool particles)
    {
        Target t; try { t = For(to.w, to.h); } catch (InvalidOperationException) { return false; }
        var update = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(ctx, 48);
        update(ctx, cbU, 0, IntPtr.Zero, &u, 0, 0);
        IntPtr rtv = t.rtv; IntPtr* cbs = stackalloc IntPtr[2]; cbs[0] = cbU; cbs[1] = particles ? cbS : cbP;
        var v = new Viewport { w = to.w, h = to.h, max = 1 };
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(ctx, 33))(ctx, 1, &rtv, IntPtr.Zero);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 35))(ctx, particles ? blend : IntPtr.Zero, IntPtr.Zero, uint.MaxValue);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, Viewport*, void>)Fn(ctx, 44))(ctx, 1, &v);
        ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(ctx, 24))(ctx, particles ? 5 : 4);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 11))(ctx, particles ? sparkVS : vs, IntPtr.Zero, 0);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, uint, void>)Fn(ctx, 9))(ctx, particles ? sparkPS : ps, IntPtr.Zero, 0);
        ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(ctx, particles ? 7 : 16))(ctx, 0, 2, cbs);
        if (particles)
        {
            var clear = new V4();
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, V4*, void>)Fn(ctx, 50))(ctx, rtv, &clear);
            // UpdateSubresource always reads a full constant buffer, even on the last partial batch.
            Spark* chunk = stackalloc Spark[Batch];
            for (int i = 0; i < count; i += Batch)
            {
                int n = Math.Min(Batch, count - i);
                System.Buffer.MemoryCopy((Spark*)data + i, chunk, sizeof(Spark)*Batch, sizeof(Spark)*n);
                update(ctx, cbS, 0, IntPtr.Zero, chunk, 0, 0);
                ((delegate* unmanaged[Stdcall]<IntPtr, int, int, int, int, void>)Fn(ctx, 21))(ctx, 4, n, 0, 0);
            }
        }
        else
        {
            update(ctx, cbP, 0, IntPtr.Zero, data, 0, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Fn(ctx, 13))(ctx, 3, 0);
        }
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, void>)Fn(ctx, 47))(ctx, t.staging, t.tex);
        Mapped m;
        if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Fn(ctx, 14))(ctx, t.staging, 0, 1, 0, &m) < 0) return false;
        for (int y = 0; y < to.h; y++) System.Buffer.MemoryCopy((byte*)m.data + y * m.row, (byte*)to.bits + y * to.w * 4, to.w * 4, to.w * 4);
        ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(ctx, 15))(ctx, t.staging, 0);
        return true;
    }
}
