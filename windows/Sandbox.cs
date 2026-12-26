using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

/// The playground and workshop share the desktop rig, effect simulation and drawing code.
sealed class Sandbox : IDisposable
{
    const int W = 520, H = 340;
    readonly Image image = new Image { Width = W, Height = H };
    public readonly Viewbox Host = new Viewbox();
    readonly Follower follower = new Follower();
    readonly Powers powers = new Powers();
    readonly WindowLedge top = new WindowLedge(308, 456, 180);
    MouseSample mouse = new MouseSample { p = new P2(172, 130) };
    P2 ball = new P2(350, 78), velocity;
    double spin, manual;
    bool grab;
    Act? trigger;
    Surface canvas, pet;
    WriteableBitmap bitmap;

    public Sandbox()
    {
        var scene = new Canvas { Width = W, Height = H, Background = Brushes.Transparent, ClipToBounds = true };
        var window = new Border { Width = 212, Height = 134, Background = Brushes.White, CornerRadius = new CornerRadius(9),
            BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1) };
        window.Child = new TextBlock { Text = Lang.L("stage.bar"), Background = Brushes.Gainsboro, Padding = new Thickness(10, 6, 0, 6),
            VerticalAlignment = VerticalAlignment.Top, Foreground = Brushes.DimGray };
        Canvas.SetLeft(window, top.minX - 32); Canvas.SetTop(window, H - top.y);
        scene.Children.Add(window); scene.Children.Add(image); Host.Child = scene;
        follower.jump(mouse.p);
        void Point(MouseEventArgs e)
        {
            var p = e.GetPosition(scene);
            mouse.p = new P2(Math.Max(0, Math.Min(W, p.X)), Math.Max(0, Math.Min(H, H - p.Y)));
        }
        scene.MouseMove += (o, e) => Point(e);
        scene.MouseDown += (o, e) => {
            Point(e); manual = 0; scene.CaptureMouse();
            if (e.ChangedButton == MouseButton.Left)
            {
                grab = M.hypot(mouse.p.x - ball.x, mouse.p.y - ball.y) < 22;
                mouse.left = true; mouse.leftClicks++;
            }
            if (e.ChangedButton == MouseButton.Right) { mouse.right = true; mouse.rightClicks++; }
            if (e.ChangedButton == MouseButton.Middle) { mouse.other = true; mouse.otherClicks++; }
        };
        scene.MouseUp += (o, e) => {
            Point(e);
            if (e.ChangedButton == MouseButton.Left) grab = mouse.left = false;
            if (e.ChangedButton == MouseButton.Right) mouse.right = false;
            if (e.ChangedButton == MouseButton.Middle) mouse.other = false;
            if (!mouse.left && !mouse.right && !mouse.other) scene.ReleaseMouseCapture();
        };
        scene.LostMouseCapture += (o, e) => grab = mouse.left = mouse.right = mouse.other = false;
        scene.MouseWheel += (o, e) => { Point(e); manual = 0; mouse.scroll += e.Delta / 120.0; e.Handled = true; };
    }

    public void Reset() { powers.Clear(); trigger = null; manual = 0; }
    public void Trigger(Act act)
    {
        trigger = act; manual = act.Duration() ?? 2.2; follower.anim.play(act, true);
    }
    public void Toss() { ball = new P2(W/2 + 90, H/2); velocity = new P2(-260, 180); manual = 0; }

    void Ball(double dt)
    {
        if (grab)
        {
            velocity = new P2((mouse.p.x - ball.x) / dt, (mouse.p.y - ball.y) / dt);
            ball = mouse.p;
        }
        else
        {
            ball.x += velocity.x * dt; ball.y += velocity.y * dt;
            double damp = Math.Exp(-1.7 * dt);
            velocity.x *= damp; velocity.y *= damp;
            if (M.hypot(velocity.x, velocity.y) < 4) velocity = default;
        }
        spin -= velocity.x * dt / 16;
        if (ball.x < 24) { ball.x = 24; velocity.x = Math.Abs(velocity.x)*0.72; }
        if (ball.x > W-24) { ball.x = W-24; velocity.x = -Math.Abs(velocity.x)*0.72; }
        if (ball.y < 24) { ball.y = 24; velocity.y = Math.Abs(velocity.y)*0.72; }
        if (ball.y > H-24) { ball.y = H-24; velocity.y = -Math.Abs(velocity.y)*0.72; }
    }

    public void Render(double dt, Model model, Animator preview, Act? cue, bool bones, Image stage)
    {
        var s = model.Current;
        bool play = preview == null;
        var a = preview ?? follower.anim;
        float k = 1;
        var feet = new P2(Rig.OriginX, Rig.OriginY);
        bool inPlace = !play || manual > 0;
        if (play)
        {
            Ball(dt);
            a.animal = s.animal; bones = model.set.showBones;
            k = (float)Math.Max(0.55, Math.Min(1.05, model.set.size / 96));
            follower.size = k; follower.allowSleep = model.set.naps; follower.toy = Toys.Read(model.set.toy);
            if (inPlace)
            {
                cue = trigger; trigger = null; manual -= dt;
                a.speed = 0; a.gait = a.act == Act.run ? 2.6f : 1.5f; a.step((float)dt);
            }
            else
            {
                var m = mouse;
                if (grab || M.hypot(velocity.x, velocity.y) > 35) m.p = ball;
                else if (model.set.windowPerching && top.Near(m.p)) m.ledge = top;
                follower.step(dt, m); cue = follower.cue;
                if (cue.HasValue) model.Sound(cue.Value);
            }
            mouse.leftClicks = mouse.rightClicks = mouse.otherClicks = 0; mouse.scroll = 0;
            feet = follower.pos;
        }
        powers.Step(dt, s, feet, k, a.act, a.heading, cue, inPlace);
        int scale = play ? 1 : 2;
        int w = play ? W : Still.CellW * scale, h = play ? H : Still.CellH * scale;
        int pw = (int)Math.Ceiling(Still.CellW * k * scale), ph = (int)Math.Ceiling(Still.CellH * k * scale);
        if (canvas == null || canvas.w != w)
        {
            canvas?.Dispose(); canvas = new Surface(w, h);
            bitmap = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        }
        if (pet == null || pet.w != pw || pet.h != ph) { pet?.Dispose(); pet = new Surface(pw, ph); }
        Still.Live(pet, a, s, k * scale, bones: bones);
        Renderer.Shared.DrawSparks(powers.Sparks(k), canvas, scale);
        using (var g = Drawing.Graphics.FromImage(canvas.bmp))
        {
            g.DrawImageUnscaled(pet.bmp, (int)Math.Round((feet.x - Rig.OriginX*k)*scale), h - ph - (int)Math.Round((feet.y - Rig.OriginY*k)*scale));
            if (play) { Effects.Setup(g, h, 1, 32 - (float)ball.x, 32 - (float)ball.y); Yarn.Draw(g, spin); }
        }
        Native.GdiFlush();
        bitmap.WritePixels(new Int32Rect(0, 0, w, h), canvas.bits, w * h * 4, w * 4);
        var target = play ? image : stage;
        if (target.Source != bitmap) target.Source = bitmap;
    }

    public void Dispose() { canvas?.Dispose(); pet?.Dispose(); }
}
