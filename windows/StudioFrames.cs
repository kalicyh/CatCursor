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
    public bool SheetReady => sheet != null;
    public bool AtFrame(int i) => tab == 2 && index == i && !playing && mechAction == sheetAction && mechAngle == sheetAngle && mechBones == sheetBones;

    void MechanismForm()
    {
        Head("动作状态");
        var buttons = new UniformGrid { Columns = 3 };
        actions.Clear();
        foreach (var a in Acts.Featured)
        {
            var b = Pill(Acts.ShortLabels[(int)a], () => {
                mechAction = a; progress = 0; SetFrame(0); model.Sound(a);
            });
            b.ToolTip = Acts.Labels[(int)a]; actions.Add(a, b); buttons.Children.Add(b);
        }
        side.Children.Add(buttons);
        Head("朝向");
        var directions = new UniformGrid { Columns = 3, Width = 180 };
        compass.Clear();
        foreach (var (name, angle) in new[] { ("↖", 2.35f), ("↑", 1.57f), ("↗", 0.78f), ("←", 3.14f), ("●", -2.3f), ("→", 0f), ("↙", -2.35f), ("↓", -1.57f), ("↘", -0.78f) })
        {
            var b = Pill(name, () => Turn(angle)); b.FontSize = 15;
            compass.Add(angle, b); directions.Children.Add(b);
        }
        side.Children.Add(directions);
        Check("显示骨骼", () => mechBones, v => { mechBones = v; SetFrame(index); });
        Note("红色为脊柱，蓝色为四肢，黄色为末梢。");
        tools.Children.Add(Pill("上一帧", () => Seek(index - 1)));
        play = Pill("", () => Pause(playing));
        tools.Children.Add(play); Pause(!playing);
        tools.Children.Add(Pill("下一帧", () => Seek(index + 1)));
        var rates = new Dictionary<double, Button>();
        foreach (var rate in new[] { 0.25, 0.5, 1.0 })
        {
            var b = Pill(rate + "×", () => {
                speed = rate;
                foreach (var pair in rates) pair.Value.Background = pair.Key == speed ? Gold : Card;
            });
            b.Background = rate == speed ? Gold : Card;
            tools.Children.Add(b); rates.Add(rate, b);
        }
        scrub.ValueChanged -= Scrub;
        scrub.ValueChanged += Scrub;
    }
    void Scrub(object sender, RoutedPropertyChangedEventArgs<double> e) { if (!seeking && tab == 2) Seek((int)Math.Round(e.NewValue)); }
    void Pause(bool pause) { playing = !pause; play.Content = playing ? "暂停" : "播放"; play.Background = playing ? Gold : Card; }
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
        hint.Text = $"{Acts.Labels[(int)mechAction]}   ·   第 {index + 1} / {Still.Frames} 帧   ·   拖动预览旋转";
        foreach (var pair in actions) pair.Value.Background = pair.Key == mechAction ? Gold : Card;
        var closest = compass.Keys.OrderBy(x => Math.Abs(M.wrapAngle(mechAngle - x))).First();
        foreach (var pair in compass) pair.Value.Background = pair.Key == closest ? Gold : Card;
        var s = model.Current;
        float t = mechAction.Cycle() * index / Still.Frames;
        stage.Source = Source(Still.Image(s, mechAction, t, mechAngle, 1.5f, bones: mechBones, sparks: frames.Sample(s, mechAction, mechAngle, t)));
    }

    void SheetForm()
    {
        Head("精灵图设置");
        var actions = new ComboBox { ItemsSource = Acts.Featured.Select(a => Acts.Labels[(int)a]).ToList(), SelectedIndex = Array.IndexOf(Acts.Featured, sheetAction) };
        actions.SelectionChanged += (o, e) => {
            if (actions.SelectedIndex < 0) return;
            sheetAction = Acts.Featured[actions.SelectedIndex]; GenerateSheet();
        };
        Row("动作", actions, 52);
        var angles = new[] { -2.3f, 0, -1.57f, 3.14f, 1.57f };
        var headings = new ComboBox { ItemsSource = new[] { "默认左前 (-132°)", "正右 (0°)", "正前 (-90°)", "正左 (180°)", "正后 (90°)" }, SelectedIndex = Array.IndexOf(angles, sheetAngle) };
        headings.SelectionChanged += (o, e) => {
            if (headings.SelectedIndex < 0) return;
            sheetAngle = angles[headings.SelectedIndex]; GenerateSheet();
        };
        Row("朝向", headings, 52);
        Check("包含骨骼层", () => sheetBones, v => { sheetBones = v; GenerateSheet(); });
        save = Pill("导出 24 帧透明 PNG 精灵图", Export); save.Background = Gold; side.Children.Add(save);
        Note("每帧 240 × 220 像素，从左到右排成 6 列 4 行。点击格子可在「骨骼与机制」中查看该帧。");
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
    async void GenerateSheet()
    {
        CancelSheet();
        var job = rendering = new CancellationTokenSource();
        var token = job.Token;
        var s = model.Current; var a = sheetAction; var heading = sheetAngle; var bones = sheetBones;
        stage.Source = null; save.IsEnabled = false; hint.Text = "正在生成 24 帧…";
        try
        {
            // Only publish a frozen image of the latest selection. The encoder uses the same pixels.
            var result = await Task.Run(() => Source(Still.SpriteSheet(s, a, heading, bones, token)), token);
            if (token.IsCancellationRequested) return;
            stage.Source = sheet = result; save.IsEnabled = true; hint.Text = "选择任意一帧查看动作细节";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception e) { if (!token.IsCancellationRequested) hint.Text = "精灵图生成失败。" + e.Message; }
        finally { if (rendering == job) rendering = null; job.Dispose(); }
    }
    public void SaveSheet(string path)
    {
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(sheet));
        using (var f = File.Create(path)) png.Save(f);
    }
    void Export()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "PNG 图片|*.png", FileName = "CatCursor-" + sheetAction + ".png" };
        if (dialog.ShowDialog(this) != true) return;
        try { SaveSheet(dialog.FileName); hint.Text = "已导出 " + Path.GetFileName(dialog.FileName); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        { MessageBox.Show(this, "导出失败。\n" + e.Message, "喵趣光标"); }
    }
}
