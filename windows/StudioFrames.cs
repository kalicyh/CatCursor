using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed partial class Studio
{
    readonly PowerFrames frames = new PowerFrames();
    readonly Slider scrub = new Slider { Minimum = 0, Maximum = Still.Frames - 1, IsSnapToTickEnabled = true, TickFrequency = 1 };
    readonly Dictionary<Act, Button> actions = new Dictionary<Act, Button>();
    readonly Dictionary<float, Button> compass = new Dictionary<float, Button>();
    Act mechAction = Act.walk, sheetAction = Act.walk;
    float mechAngle = -2.3f, sheetAngle = -2.3f;
    bool mechBones = true, sheetBones, playing = true, seeking;
    int index;
    double progress, speed = 1;
    Button play, save;
    CancellationTokenSource rendering;
    BitmapSource sheet;
    public bool SheetReady => sheet != null && stage.Source == sheet && save.IsEnabled;
    public bool AtFrame(int i) => tab == 2 && index == i && !playing && mechAction == sheetAction && mechAngle == sheetAngle && mechBones == sheetBones;

    void MechanismForm()
    {
        Head(Lang.L("frame.moves"));
        var buttons = new UniformGrid { Columns = 3 };
        actions.Clear();
        foreach (var a in Acts.Featured)
        {
            var b = Pill(a.Label(), () => {
                mechAction = a; progress = 0; SetFrame(0); model.Sound(a);
            });
            b.ToolTip = a.Label(); actions.Add(a, b); buttons.Children.Add(b);
        }
        side.Children.Add(buttons);
        Head(Lang.L("sheet.heading"));
        var directions = new UniformGrid { Columns = 3, Width = 180 };
        compass.Clear();
        foreach (var (name, angle) in new[] { ("↖", 2.35f), ("↑", 1.57f), ("↗", 0.78f), ("←", 3.14f), ("●", -2.3f), ("→", 0f), ("↙", -2.35f), ("↓", -1.57f), ("↘", -0.78f) })
        {
            var b = Pill(name, () => Turn(angle)); b.FontSize = 15;
            compass.Add(angle, b); directions.Children.Add(b);
        }
        side.Children.Add(directions);
        Check(Lang.L("stage.bones"), () => mechBones, v => { mechBones = v; SetFrame(index); });
        Note(Lang.L("frame.legend"));
        tools.Children.Add(Pill(Lang.L("frame.prev"), () => Seek(index - 1)));
        play = Pill("", () => Pause(playing));
        tools.Children.Add(play); Pause(!playing);
        tools.Children.Add(Pill(Lang.L("frame.next"), () => Seek(index + 1)));
        var rates = new Dictionary<double, Button>();
        foreach (var rate in new[] { 0.25, 0.5, 1.0 })
        {
            var b = Pill(rate + "×", () => {
                speed = rate;
                foreach (var pair in rates) Highlight(pair.Value, pair.Key == speed);
            });
            Highlight(b, rate == speed);
            tools.Children.Add(b); rates.Add(rate, b);
        }
        scrub.ValueChanged -= Scrub;
        scrub.ValueChanged += Scrub;
    }
    void Scrub(object sender, RoutedPropertyChangedEventArgs<double> e) { if (!seeking && tab == 2) Seek((int)Math.Round(e.NewValue)); }
    void Pause(bool pause) { playing = !pause; play.Content = playing ? Lang.L("frame.pause") : Lang.L("frame.play"); Highlight(play, playing); }
    void Seek(int i) { Pause(true); progress = 0; SetFrame(i); }
    void Turn(float a) { mechAngle = M.wrapAngle(a); SetFrame(index); }
    void AnimateFrame(double dt)
    {
        if (!playing) return;
        progress += dt * speed * Still.Frames / mechAction.Cycle();
        if (progress < 1) return;
        SetFrame(index + (int)progress); progress %= 1;
    }
    void SetFrame(int i)
    {
        index = (i + Still.Frames) % Still.Frames;
        seeking = true; scrub.Value = index; seeking = false;
        hint.Text = mechAction.Label() + " · " + Lang.L("frame.number", "frame", (index + 1).ToString()) + " · " + Lang.L("stage.turn");
        foreach (var pair in actions) Highlight(pair.Value, pair.Key == mechAction);
        var closest = compass.Keys.OrderBy(x => Math.Abs(M.wrapAngle(mechAngle - x))).First();
        foreach (var pair in compass) Highlight(pair.Value, pair.Key == closest);
        var s = model.Current;
        float t = mechAction.Cycle() * index / Still.Frames;
        stage.Source = Source(Still.Image(s, mechAction, t, mechAngle, 1.5f, bones: mechBones, sparks: frames.Sample(s, mechAction, mechAngle, t)));
    }

    void SheetForm()
    {
        Head(Lang.L("sheet.settings"));
        var actions = new ComboBox { ItemsSource = Acts.Featured.Select(a => a.Label()).ToList(), SelectedIndex = Array.IndexOf(Acts.Featured, sheetAction) };
        actions.SelectionChanged += (o, e) => {
            if (actions.SelectedIndex < 0) return;
            sheetAction = Acts.Featured[actions.SelectedIndex]; GenerateSheet();
        };
        Row(Lang.L("sheet.action"), actions, 52);
        var angles = new[] { -2.3f, 0, -1.57f, 3.14f, 1.57f };
        var headings = new ComboBox { ItemsSource = new[] { Lang.L("frame.default"), Lang.L("frame.right"), Lang.L("frame.front"), Lang.L("frame.left"), Lang.L("frame.back") }, SelectedIndex = Array.IndexOf(angles, sheetAngle) };
        headings.SelectionChanged += (o, e) => {
            if (headings.SelectedIndex < 0) return;
            sheetAngle = angles[headings.SelectedIndex]; GenerateSheet();
        };
        Row(Lang.L("sheet.heading"), headings, 52);
        Check(Lang.L("sheet.bones"), () => sheetBones, v => { sheetBones = v; GenerateSheet(); });
        save = Pill(Lang.L("sheet.export"), Export); Highlight(save, true); side.Children.Add(save);
        Note(Lang.L("sheet.hint"));
        stage.MouseLeftButtonDown -= PickFrame;
        stage.MouseLeftButtonDown += PickFrame;
    }
    void PickFrame(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (tab != 3 || sheet == null) return;
        var p = e.GetPosition(stage);
        if (p.X < 0 || p.Y < 0 || p.X >= stage.ActualWidth || p.Y >= stage.ActualHeight) return;
        int col = (int)(p.X / stage.ActualWidth * Still.Columns);
        int row = (int)(p.Y / stage.ActualHeight * (Still.Frames / Still.Columns));
        if (col >= Still.Columns || row >= Still.Frames / Still.Columns) return;
        Jump(row * Still.Columns + col); e.Handled = true;
    }
    void Jump(int i)
    {
        mechAction = sheetAction; mechAngle = sheetAngle; mechBones = sheetBones;
        index = i; progress = 0; playing = false; Tab(2);
    }
    void CancelSheet()
    {
        rendering?.Cancel(); rendering = null; sheet = null;
    }
    void GenerateSheet()
    {
        CancelSheet();
        var job = rendering = new CancellationTokenSource();
        var token = job.Token;
        var s = model.Current; var a = sheetAction; var heading = sheetAngle; var bones = sheetBones;
        stage.Source = null; save.IsEnabled = false; hint.Text = Lang.L("sheet.busy");
        Task.Run(() =>
        {
            BitmapSource result = null;
            string error = null;
            try { result = Source(Still.SpriteSheet(s, a, heading, bones, token)); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { error = e.Message; }

            // A command can be raised without a WPF synchronization context. Publish the
            // frozen bitmap on this window's dispatcher only if the selection is still current.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                job.Dispose();
                if (rendering != job) return;
                rendering = null;
                if (error != null) { hint.Text = Lang.L("sheet.failed") + error; return; }
                stage.Source = sheet = result; save.IsEnabled = true; hint.Text = Lang.L("sheet.inspect");
            }));
        });
    }
    public void SaveSheet(string path)
    {
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(sheet));
        using (var f = File.Create(path)) png.Save(f);
    }
    void Export()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png", FileName = "CatCursor-" + sheetAction + ".png" };
        if (dialog.ShowDialog(this) != true) return;
        try { SaveSheet(dialog.FileName); hint.Text = Lang.L("sheet.done", "name", Path.GetFileName(dialog.FileName)); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        { MessageBox.Show(this, Lang.L("sheet.error") + "\n" + e.Message, Lang.L("studio.app")); }
    }
}
