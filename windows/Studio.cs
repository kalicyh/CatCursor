using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using Skin = global::Style;

/// The window where you pick, change and make characters.
sealed partial class Studio : Window
{
    static readonly Brush Gold = B("E5B437"), Page = B("E8E8E8"), Card = B("F5F5F3"), Soft = B("6B6B6B");
    static Brush B(string hex) { var c = Skin.Rgb(hex); var b = new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)); b.Freeze(); return b; }
    static readonly ResourceDictionary Look = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='focus'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Border Margin='-2' CornerRadius='15' BorderThickness='2' BorderBrush='#1D1D1F'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='pill' TargetType='Button'>
    <Setter Property='Background' Value='#F5F5F3'/><Setter Property='Foreground' Value='#111111'/><Setter Property='FontSize' Value='12.5'/><Setter Property='FocusVisualStyle' Value='{StaticResource focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
      <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='14' Height='28' Padding='13,0'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.82'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='.6'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='tile' TargetType='Button'>
    <Setter Property='Background' Value='#F5F5F3'/><Setter Property='FocusVisualStyle' Value='{StaticResource focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border Background='{TemplateBinding Background}' CornerRadius='12' Padding='4,6'><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='switch' TargetType='CheckBox'>
    <Setter Property='FontWeight' Value='SemiBold'/><Setter Property='FontSize' Value='13'/><Setter Property='FocusVisualStyle' Value='{StaticResource focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
      <StackPanel Orientation='Horizontal' Background='Transparent'><ContentPresenter VerticalAlignment='Center' Margin='0,0,9,0'/>
        <Border x:Name='t' Width='46' Height='26' CornerRadius='13' Background='#B9B9B9'><Ellipse x:Name='k' Width='22' Height='22' Fill='White' HorizontalAlignment='Left' Margin='2,0'/></Border></StackPanel>
      <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='t' Property='Background' Value='#E5B437'/><Setter TargetName='k' Property='HorizontalAlignment' Value='Right'/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='part' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='IsTabStop' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent' Height='22'><Border Background='{TemplateBinding Background}' Height='4' CornerRadius='2'/></Border></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='Slider'>
    <Setter Property='Height' Value='22'/><Setter Property='IsMoveToPointEnabled' Value='True'/><Setter Property='FocusVisualStyle' Value='{StaticResource focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'><Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Background='#E5B437' Style='{StaticResource part}'/></Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Background='#D5D5D3' Style='{StaticResource part}'/></Track.IncreaseRepeatButton>
      <Track.Thumb><Thumb Width='18' Height='18'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='White' Stroke='#BDBDBB' StrokeThickness='1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
    </Track><ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
</ResourceDictionary>");

    readonly Model model;
    readonly Overlay overlay;
    readonly Animator anim = new Animator();
    readonly Sandbox sandbox = new Sandbox();
    readonly Image stage = new Image(), badge = new Image { Width = 32, Height = 32 };
    readonly Viewbox preview = new Viewbox { Stretch = Stretch.Uniform };
    readonly StackPanel side = new StackPanel { Margin = new Thickness(14) };
    readonly UniformGrid gallery = new UniformGrid { Columns = 7 };
    readonly TextBox search = new TextBox { Width = 150, Padding = new Thickness(5, 3, 5, 3), VerticalAlignment = VerticalAlignment.Center, ToolTip = "按中英文名称或物种搜索" };
    readonly ComboBox category = new ComboBox { Width = 120, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock matchCount = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Soft };
    readonly ScrollViewer shelf = new ScrollViewer { MaxHeight = 106, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(16, 0, 16, 10) };
    readonly ScrollViewer panel = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly CheckBox power = new CheckBox { Style = (System.Windows.Style)Look["switch"], VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock warning = new TextBlock { Foreground = B("A12720"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 0, 20, 8) };
    readonly TextBlock hint = new TextBlock { Foreground = Soft, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 6) };
    readonly Grid view = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
    readonly Rows tools = new Rows();
    readonly UniformGrid subTabs = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 8) };
    readonly Button delete, bone, tabStyle, tabCursor;
    readonly List<Button> tabs = new List<Button>();
    readonly Dictionary<Act, Button> moves = new Dictionary<Act, Button>();
    Button yarn;
    TextBlock rendererLabel;
    int tab;
    bool cursor, bones, filling;
    TimeSpan last;
    string shown = "", listed = "", form = "";
    Act? cue;

    public Studio(Model m, Overlay overlay = null)
    {
        model = m; this.overlay = overlay;
        Resources = Look; Title = "喵趣光标 · CatCursor 控制中心";
        Width = 1040; Height = 810; MaxHeight = SystemParameters.WorkArea.Height; MaxWidth = SystemParameters.WorkArea.Width;
        MinWidth = Math.Min(850, MaxWidth); MinHeight = Math.Min(680, MaxHeight);
        Background = Page; FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"); FontSize = 13; UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AutomationProperties.SetName(power, "桌面宠物");
        power.Click += (o, e) => model.Toggle(power.IsChecked == true);
        var head = new DockPanel { Margin = new Thickness(20, 14, 20, 12) };
        DockPanel.SetDock(power, Dock.Right); head.Children.Add(power); head.Children.Add(badge);
        head.Children.Add(new TextBlock { Text = "喵趣光标", FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var nav = new Rows();
        foreach (string name in new[] { "游乐场", "捏脸工坊", "骨骼与机制", "精灵图" })
        {
            int i = tabs.Count;
            var button = Pill(name, () => Tab(i)); tabs.Add(button); nav.Children.Add(button);
        }
        head.Children.Add(nav);
        tabStyle = Pill("捏脸外观", () => SubTab(false)); tabCursor = Pill("光标行为", () => SubTab(true));
        subTabs.Children.Add(tabStyle); subTabs.Children.Add(tabCursor);
        bone = Pill("显示骨骼", () => { bones = !bones; bone.Background = bones ? Gold : Card; });
        preview.Child = stage;
        panel.Content = side;
        var card = new Border { Background = Card, CornerRadius = new CornerRadius(14), Child = panel, Padding = new Thickness(0, 4, 2, 4) };
        var right = new DockPanel { Width = 328, Margin = new Thickness(16, 0, 0, 0) };
        DockPanel.SetDock(subTabs, Dock.Top); right.Children.Add(subTabs); right.Children.Add(card);

        var left = new DockPanel();
        DockPanel.SetDock(tools, Dock.Bottom); left.Children.Add(tools);
        DockPanel.SetDock(hint, Dock.Bottom); left.Children.Add(hint);
        DockPanel.SetDock(scrub, Dock.Bottom); left.Children.Add(scrub);
        left.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Card, Child = view, Padding = new Thickness(8) });
        var mid = new DockPanel { Margin = new Thickness(20, 0, 20, 0) }; DockPanel.SetDock(right, Dock.Right); mid.Children.Add(right); mid.Children.Add(left);
        double grab = 0;
        view.MouseLeftButtonDown += (o, e) => {
            if (tab != 1 && tab != 2) return;
            grab = e.GetPosition(view).X; view.CaptureMouse();
        };
        view.MouseLeftButtonUp += (o, e) => { if (view.IsMouseCaptured) view.ReleaseMouseCapture(); };
        view.MouseMove += (o, e) => {
            if (!view.IsMouseCaptured) return;
            double x = e.GetPosition(view).X; float delta = (float)(x - grab) * 0.014f; grab = x;
            if (tab == 1) anim.heading = M.wrapAngle(anim.heading + delta);
            else if (tab == 2) Turn(mechAngle + delta);
        };

        delete = Pill("删除", AskDelete);
        var bar = new DockPanel { Margin = new Thickness(20, 10, 20, 6), LastChildFill = false };
        AutomationProperties.SetName(search, "搜索角色");
        AutomationProperties.SetName(category, "角色分组");
        category.ItemsSource = new[] { "全部" }.Concat(Catalogue.GroupLabels);
        category.SelectedIndex = 0;
        search.TextChanged += (o, e) => FilterGallery();
        category.SelectionChanged += (o, e) => FilterGallery();
        search.KeyDown += (o, e) => { if (e.Key == Key.Escape) { search.Clear(); e.Handled = true; } };
        bar.Children.Add(new TextBlock { Text = "搜索角色", FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        bar.Children.Add(search); bar.Children.Add(category); bar.Children.Add(matchCount);
        foreach (var b in new[] { delete, Pill("复制当前角色", model.Duplicate), Pill("随机惊喜", () => model.Add(Skin.Surprise())) })
        {
            b.IsEnabled = model.CanEdit; DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b);
        }
        shelf.Content = gallery;
        SizeChanged += (o, e) => shelf.MaxHeight = ActualHeight >= 760 ? 212 : 106;
        var foot = new StackPanel(); foot.Children.Add(bar); foot.Children.Add(shelf);
        var all = new DockPanel();
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(warning, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
        all.Children.Add(head); all.Children.Add(warning); all.Children.Add(foot); all.Children.Add(mid); Content = all;

        Tab(0); Refresh();
        model.Changed += Refresh; model.Toggled += Refresh; model.Status += Status; CompositionTarget.Rendering += Tick;
        Closed += (o, e) => {
            model.Changed -= Refresh; model.Toggled -= Refresh; model.Status -= Status; CompositionTarget.Rendering -= Tick;
            CancelSheet(); sandbox.Dispose(); model.Save();
        };
    }

    static Button Pill(string t, Action a)
    {
        var b = new Button { Content = t, Margin = new Thickness(3), Style = (System.Windows.Style)Look["pill"] };
        b.Click += (o, e) => a(); return b;
    }
    void SubTab(bool behavior)
    {
        cursor = behavior; tabStyle.Background = cursor ? Card : Gold; tabCursor.Background = cursor ? Gold : Card;
        form = ""; Fill(); panel.ScrollToTop();
    }
    void Tab(int i)
    {
        view.ReleaseMouseCapture(); CancelSheet(); tab = i; last = default;
        for (int n = 0; n < tabs.Count; n++) tabs[n].Background = n == i ? Gold : Card;
        subTabs.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
        scrub.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
        view.Children.Clear(); tools.Children.Clear(); moves.Clear(); yarn = null; sandbox.Reset();
        view.Cursor = i == 1 || i == 2 ? Cursors.SizeWE : Cursors.Arrow;
        if (i == 0) view.Children.Add(sandbox.Host);
        else view.Children.Add(preview);
        if (i < 2)
        {
            hint.Text = i == 0 ? "移动、点击或滚动鼠标，拖动毛线球。停在窗口顶栏上可触发巡逻。" : "拖动预览可旋转角色";
            foreach (var a in Acts.QuickBar)
            {
                var b = Pill(Acts.ShortLabels[(int)a], () => {
                    foreach (var move in moves) move.Value.Background = move.Key == a ? Gold : Card;
                    if (tab == 0) sandbox.Trigger(a);
                    else { anim.play(a, true); cue = a; }
                    model.Sound(a);
                });
                moves.Add(a, b); tools.Children.Add(b);
            }
            if (i == 1) { moves[anim.act].Background = Gold; tools.Children.Add(bone); }
        }
        SubTab(cursor);
        if (i == 2) SetFrame(index);
        if (i == 3) GenerateSheet();
    }
    void Tick(object o, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (!IsVisible || WindowState == WindowState.Minimized || now == last) return;
        double dt = last == default ? 1.0/60 : Math.Min(0.05, (now - last).TotalSeconds); last = now;
        if (dt <= 0 || tab == 3) return;
        if (rendererLabel != null && rendererLabel.ToolTip == null && Renderer.Shared.FallbackReason is string reason)
        {
            rendererLabel.Text = "当前渲染器  " + Renderer.Shared.Backend;
            rendererLabel.ToolTip = reason;
        }
        if (tab == 2) { AnimateFrame(dt); return; }
        if (tab == 0 && yarn != null) yarn.Content = overlay?.HasYarn == true ? "收起桌面毛线球" : "抛桌面毛线球";
        if (tab == 1)
        {
            anim.animal = model.Current.animal;
            if (anim.finished) { anim.play(anim.act, true); cue = anim.act; }
            anim.gait = anim.act == Act.run ? 2.6f : 1.5f; anim.step((float)dt);
        }
        sandbox.Render(dt, model, tab == 1 ? anim : null, cue, bones, stage);
        cue = null;
    }

    static readonly Dictionary<string, BitmapSource> thumbs = new Dictionary<string, BitmapSource>();
    static BitmapSource Source(System.Drawing.Bitmap b)
    {
        using (b)
        {
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { var s = BitmapSource.Create(b.Width, b.Height, 96, 96, PixelFormats.Pbgra32, null, d.Scan0, d.Stride * d.Height, d.Stride); s.Freeze(); return s; } finally { b.UnlockBits(d); }
        }
    }
    public static System.Drawing.Bitmap ThumbPicture(Style s, int px) => Still.Image(s, heading: -2.2f, scale: px / (s.animal == Animal.picture ? 136f : 142f) + 0.0001f, crop: s.animal == Animal.picture ? new System.Drawing.RectangleF(52, 40, 136, 136) : new System.Drawing.RectangleF(52, 38, 142, 142));
    static BitmapSource Thumb(Style s)
    {
        if (thumbs.TryGetValue(s.Key, out var hit)) return hit;
        if (thumbs.Count > 150) thumbs.Clear();
        return thumbs[s.Key] = Source(ThumbPicture(s, 144));
    }

    void Refresh()
    {
        var s = model.Current; power.IsChecked = model.set.enabled; power.Content = model.set.enabled ? "桌面宠物已开启" : "桌面宠物已暂停";
        delete.Visibility = s.IsBuiltin ? Visibility.Collapsed : Visibility.Visible; bone.IsEnabled = s.animal != Animal.picture;
        if (shown != s.Key) { shown = s.Key; badge.Source = Source(Still.Head(s, 64)); }
        FilterGallery();
        Status();
        if (tab == 2) SetFrame(index);
        if (tab == 3) GenerateSheet();
    }
    void FilterGallery()
    {
        var current = model.Current;
        string q = search.Text.Trim();
        AnimalGroup? group = category.SelectedIndex > 0 ? (AnimalGroup?)(category.SelectedIndex - 1) : null;
        var list = model.custom.AsEnumerable().Reverse().Concat(Skin.Builtins).Where(x => x.Matches(q, group)).ToList();
        string now = current.id + "\n" + string.Join("\n", list.Select(x => x.Key));
        if (listed == now) return;
        listed = now;
        matchCount.Text = list.Count == 0 ? "没有匹配的角色" : $"{list.Count} 个角色";
        gallery.Children.Clear();
        Button selected = null;
        foreach (var x in list)
        {
            bool active = x.id == current.id;
            var c = new StackPanel();
            c.Children.Add(new Image { Source = Thumb(x), Width = 66, Height = 66 });
            c.Children.Add(new TextBlock { Text = x.ShortName, FontSize = 11.5, TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = active ? FontWeights.Bold : FontWeights.Normal });
            var b = new Button { Content = c, Style = (System.Windows.Style)Look["tile"], Margin = new Thickness(4),
                Height = 98, Background = active ? B("E7D093") : Card, ToolTip = x.ShortName + " · " + x.name };
            AutomationProperties.SetName(b, x.ShortName);
            string id = x.id; b.Click += (o, e) => model.Select(id);
            gallery.Children.Add(b);
            if (active) selected = b;
        }
        if (selected == null) shelf.ScrollToTop();
        else selected.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => {
            if (selected.IsDescendantOf(shelf)) selected.BringIntoView();
        }));
    }

    void Status()
    {
        warning.Text = model.Warning;
        warning.Visibility = warning.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Fill();
    }
    void AskDelete()
    {
        var s = model.Current;
        if (System.Windows.MessageBox.Show(this, "确定删除「" + s.ShortName + "」？删除后无法恢复。", "删除自定义角色", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK) model.Remove(s);
    }

    readonly List<Action<Style>> updates = new List<Action<Style>>();
    void Fill()
    {
        var s = model.Current;
        bool edit = tab == 1 && !cursor;
        string need = edit ? $"{s.animal} {s.pattern} {s.accessory} {s.tailKind} {s.crest} {s.hero}" : tab.ToString();
        filling = true;
        try
        {
            if (need != form)
            {
                form = need; side.Children.Clear(); updates.Clear(); rendererLabel = null;
                side.IsEnabled = !edit || model.CanEdit;
                if (edit) StyleForm(s);
                else if (tab < 2) CursorForm(tab == 0);
                else if (tab == 2) MechanismForm();
                else SheetForm();
            }
            foreach (var u in updates) u(s);
        }
        finally { filling = false; }
    }
    void Head(string t) => side.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 6) });
    void Note(string t) => side.Children.Add(new TextBlock { Text = t, FontSize = 12, Foreground = Soft, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6), LineHeight = 18 });
    void Row(string t, FrameworkElement e, double label = 92)
    {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 8), MinHeight = 24 }; var l = new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center, Width = label };
        AutomationProperties.SetName(e, t); e.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(l); d.Children.Add(e); side.Children.Add(d);
    }
    void Words(string t, Func<Style, string> get, Action<Style, string> put, int max = 40)
    {
        var b = new TextBox { MaxLength = max, Padding = new Thickness(4, 3, 4, 3) }; b.TextChanged += (o, e) => { if (!filling) model.Edit(s => put(s, b.Text)); };
        updates.Add(s => { if (b.Text != get(s)) b.Text = get(s); }); Row(t, b);
    }
    void Pick(string t, string[] names, Func<Style, int> get, Action<Style, int> put)
    {
        var b = new ComboBox { ItemsSource = names, Padding = new Thickness(6, 3, 4, 3) }; b.SelectionChanged += (o, e) => { if (!filling && b.SelectedIndex >= 0) model.Edit(s => put(s, b.SelectedIndex)); };
        updates.Add(s => b.SelectedIndex = get(s)); Row(t, b);
    }
    void Slide(string t, double lo, double hi, Func<Style, double> get, Action<Style, double> put)
    {
        var b = new Slider { Minimum = lo, Maximum = hi, SmallChange = (hi - lo) / 50, LargeChange = (hi - lo) / 10 }; b.ValueChanged += (o, e) => { if (!filling) model.Edit(s => put(s, b.Value)); };
        updates.Add(s => { if (Math.Abs(b.Value - get(s)) > 1e-4) b.Value = get(s); }); Row(t, b);
    }
    void Tint(string t, Func<Style, string> get, Action<Style, string> put)
    {
        var b = new Button { Width = 46, Height = 22, HorizontalAlignment = HorizontalAlignment.Right, Style = (System.Windows.Style)Look["tile"], Cursor = System.Windows.Input.Cursors.Hand };
        var chip = new Border { Height = 20, Width = 44, CornerRadius = new CornerRadius(10), BorderBrush = B("C9C9C7"), BorderThickness = new Thickness(1), Margin = new Thickness(-4, -6, -4, -6) }; b.Content = chip;
        b.Click += (o, e) => { using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = Skin.Rgb(get(model.Current)) }) if (d.ShowDialog(new DialogOwner(this)) == System.Windows.Forms.DialogResult.OK) { string h = Skin.Hex(d.Color.R, d.Color.G, d.Color.B); model.Edit(s => put(s, h)); } };
        updates.Add(s => chip.Background = B(get(s))); Row(t, b, 170);
    }
    sealed class DialogOwner : System.Windows.Forms.IWin32Window { readonly Window w; public DialogOwner(Window w) { this.w = w; } public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(w).Handle; }
    CheckBox Check(string t, Func<bool> get, Action<bool> put)
    {
        var b = new CheckBox { Content = t, Margin = new Thickness(0, 0, 0, 10), VerticalContentAlignment = VerticalAlignment.Center }; b.Click += (o, e) => put(b.IsChecked == true);
        updates.Add(s => b.IsChecked = get()); side.Children.Add(b); return b;
    }

    void StyleForm(Style s)
    {
        Words("名称", x => x.name, (x, v) => x.name = v);
        var note = new TextBlock { Text = "修改内置预设会自动创建并应用副本。", Foreground = Soft, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
        side.Children.Add(note);
        updates.Add(x => note.Visibility = x.IsBuiltin ? Visibility.Visible : Visibility.Collapsed);
        Pick("物种", Skin.AnimalLabels, x => (int)x.animal, (x, i) => x.ChangeAnimal((Animal)i));
        if (s.animal == Animal.picture)
        {
            Words("Emoji", x => x.emoji, (x, v) => { x.emoji = Last(v); x.imageFile = null; });
            Note("按 Win + . 打开表情面板。");
            side.Children.Add(Pill("导入自定义图片…", ChoosePicture));
        }
        else
        {
            bool suit = s.pattern == Pattern.suit || s.pattern == Pattern.hood;
            Head("毛色与花纹");
            Pick("花纹", Skin.PatternLabels, x => (int)x.pattern, (x, i) => x.pattern = (Pattern)i);
            Tint("主毛色", x => x.fur, (x, v) => x.fur = v);
            if (s.pattern != Pattern.solid || s.animal == Animal.bear)
                Tint(suit ? "战衣颜色" : s.pattern == Pattern.panda ? "黑色斑块" : s.pattern == Pattern.belly ? "肚皮颜色" : "副毛色", x => x.fur2, (x, v) => x.fur2 = v);
            Tint("耳内色", x => x.inner, (x, v) => x.inner = v);
            Head("眼型与五官");
            Tint("虹膜颜色", x => x.eye, (x, v) => x.eye = v); Tint("瞳孔颜色", x => x.pupil, (x, v) => x.pupil = v);
            Slide("眼睛大小", 0.6, 1.4, x => x.eyeSize, (x, v) => x.eyeSize = (float)v);
            Slide("瞳孔大小", 0.3, 0.95, x => x.pupilSize, (x, v) => x.pupilSize = (float)v);
            if (s.animal != Animal.fox && s.animal != Animal.dog && !s.animal.isSwimmer())
                Check("显示鼻子", () => model.Current.nose, v => model.Edit(x => x.nose = v));
            Body(s);
            Head("背饰与配饰");
            Pick("背饰 / 头饰", Skin.CrestLabels, x => (int)x.crest, (x, i) => x.crest = (Crest)i);
            Pick("穿戴", Skin.AccessoryLabels, x => (int)x.accessory, (x, i) => x.accessory = (Accessory)i);
            if (s.resolvedCrest != Crest.none || s.accessory != Accessory.none || suit)
                Tint(suit ? "配饰与靴子颜色" : "配饰与背饰颜色", x => x.accessoryColor, (x, v) => x.accessoryColor = v);
            Pick("超能力", Skin.PowerLabels, x => (int)x.hero, (x, i) => x.hero = (Power)i);
        }
        Head("贴纸描边与台词");
        Tint("描边颜色", x => x.outline, (x, v) => x.outline = v);
        Slide("描边粗细", 0, 2, x => x.outlineWidth, (x, v) => x.outlineWidth = (float)v);
        Words("叫声气泡", x => x.word, (x, v) => x.word = v, 10);
        Tint(s.hero != Power.none && s.animal != Animal.picture ? "特效颜色" : "爱心与星星颜色", x => x.accent, (x, v) => x.accent = v);
    }
    void Body(Style s)
    {
        void Round(double lo, double hi, string t = "圆润体型") => Slide(t, lo, hi, x => x.chub, (x, v) => x.chub = (float)v);
        void Skull(double lo, double hi = 1.25, string t = "头部比例") => Slide(t, lo, hi, x => x.head, (x, v) => x.head = (float)v);
        void Ears(string t, double lo, double hi) => Slide(t, lo, hi, x => x.ears, (x, v) => x.ears = (float)v);
        void Tail(string t, double lo = 0.6, double hi = 1.5) => Slide(t, lo, hi, x => x.tail, (x, v) => x.tail = (float)v);
        void Fluff(double lo, double hi) => Slide("尾巴蓬松", lo, hi, x => x.fluff, (x, v) => x.fluff = (float)v);
        void ColorPart(string t) => Tint(t, x => x.accessoryColor, (x, v) => x.accessoryColor = v);
        var a = s.animal;
        Head("体型与细节");
        switch (a)
        {
            case Animal.fish: Ears("背鳍高度", 0.5, 1.6); Tail("尾鳍大小"); break;
            case Animal.shark: case Animal.dolphin:
                Round(0.85, 1.3); Ears("背鳍与胸鳍", 0.6, 1.6); Tail(a == Animal.shark ? "新月尾鳍" : "水平尾鳍", 0.7); break;
            case Animal.turtle: Round(0.9, 1.35, "龟甲饱满度"); Ears("桨状前鳍", 0.6, 1.5); ColorPart("龟甲主色"); break;
            case Animal.seal: Round(0.9, 1.4); Skull(0.85); Ears("前鳍肢大小", 0.6, 1.5); Tail("后尾鳍大小"); break;
            case Animal.crab: Round(0.85, 1.3, "蟹壳宽扁度"); Ears("螯足大小", 0.6, 1.5); ColorPart("螯足颜色"); break;
            case Animal.frog: Round(0.9, 1.35); Ears("后腿粗壮度", 0.7, 1.5); ColorPart("腹肚颜色"); break;
            case Animal.squirrel: Fluff(1.6, 3.4); Skull(0.9); Ears("耳朵比例", 0.8, 1.6); break;
            case Animal.pig: Round(0.9, 1.4); Skull(0.9); ColorPart("猪鼻颜色"); break;
            case Animal.hedgehog: Round(0.9, 1.4); Ears("背刺高度", 0.7, 1.6); ColorPart("背刺颜色"); break;
            case Animal.giraffe: Skull(0.85, 1.35, "颈部修长度"); Ears("长腿比例", 0.7, 1.5); ColorPart("斑纹与蹄色"); break;
            case Animal.penguin: case Animal.owl: case Animal.rooster: case Animal.goose:
                Round(0.9, 1.35);
                if (a != Animal.penguin) Ears(a == Animal.owl ? "耳羽簇高度" : "鸡冠高度", 0.5, 1.6);
                Tail("尾羽长度"); ColorPart(a == Animal.penguin ? "颈侧金斑颜色" : a == Animal.owl ? "翅膀与羽簇颜色" : "鸡冠与肉垂颜色"); break;
            default:
                Round(0.8, 1.35); Skull(0.8); Ears("耳朵比例", 0.5, 1.5); Tail("尾巴长度", 0.4, 1.3);
                Pick("尾型", Skin.TailKindLabels, x => (int)x.tailKind, (x, i) => x.tailKind = (TailKind)i);
                if (s.resolvedTail != TailKind.puff) Fluff(0.8, 3);
                break;
        }
    }
    static string Last(string v) { var e = System.Globalization.StringInfo.GetTextElementEnumerator(v); string l = ""; while (e.MoveNext()) { var t = e.GetTextElement(); l = l.EndsWith("\u200D") || t == "\uFE0F" || t == "\u200D" || t.StartsWith("\u200D") ? l + t : t; } return l; }
    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = "导入自定义图片", Filter = "图片|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic" };
        if (d.ShowDialog(this) != true) return;
        try { using (Sticker.Read(d.FileName)) { } model.UsePicture(d.FileName); }
        catch (Exception e) when (Sticker.BadImage(e)) { MessageBox.Show(this, "无法读取或保存图片，请尝试 PNG 或 JPEG。\n" + e.Message, "喵趣光标"); }
    }

    void CursorForm(bool playground)
    {
        var c = model.set;
        Slider Level(string t, double lo, double hi, Func<double> get, Action<double> put)
        {
            var b = new Slider { Minimum = lo, Maximum = hi, SmallChange = (hi - lo) / 50, LargeChange = (hi - lo) / 10 };
            b.ValueChanged += (o, e) => { if (!filling) { put(b.Value); model.SaveSoon(); } };
            updates.Add(s => b.Value = get()); Row(t, b, 72); return b;
        }
        if (playground)
        {
            Head("沙盒互动");
            Note("抓住毛线球甩出去，宠物会追着跑。下方快捷按钮可以让它原地演示动作。");
            side.Children.Add(Pill("抛掷沙盒毛线球", sandbox.Toss));
            Head("实时桌面控制");
        }
        Level("宠物大小", 36, 150, () => c.size, v => c.size = v);
        if (!playground)
        {
            Level("透明度", 0.3, 1, () => c.opacity, v => c.opacity = v);
            Check("隐藏系统默认箭头", () => c.hidePointer, v => { c.hidePointer = v; model.SaveSoon(); });
            var dot = Check("点击位置显示圆点", () => c.showDot, v => { c.showDot = v; model.SaveSoon(); });
            updates.Add(s => dot.IsEnabled = c.hidePointer);
            Check("打字时自动避让", () => c.hideTyping, v => { c.hideTyping = v; model.SaveSoon(); });
            Check("空闲时自动打盹睡觉", () => c.naps, v => { c.naps = v; model.SaveSoon(); });
        }
        Check("窗口顶栏攀爬", () => c.windowPerching, v => { c.windowPerching = v; model.SaveSoon(); });
        Check("显示骨骼（桌面与游乐场）", () => c.showBones, v => { c.showBones = v; model.SaveSoon(); });
        Check("启用互动音效", () => c.sounds, v => { c.sounds = v; model.SaveSoon(); model.Sound(Act.meow); });
        var vol = Level("音效音量", 0, 1, () => c.soundVolume, v => c.soundVolume = v);
        vol.PreviewMouseLeftButtonUp += (o, e) => model.Sound(Act.meow);
        updates.Add(s => vol.IsEnabled = c.sounds);
        if (playground)
        {
            yarn = Pill("抛桌面毛线球", () => overlay?.ToggleYarn()); side.Children.Add(yarn);
            updates.Add(s => yarn.IsEnabled = c.enabled && overlay != null);
        }
        else
        {
            Head("系统");
            Check("登录后自动启动", () => model.AtLogin, v => {
                try { model.AtLogin = v; }
                catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)
                { MessageBox.Show(this, "无法修改启动项。\n" + e.Message, "喵趣光标"); }
                Fill();
            });
        }
        Note("Ctrl + Alt + Shift + C 可暂停或恢复桌面宠物。");
        rendererLabel = new TextBlock { Text = "当前渲染器  " + Renderer.Shared.Backend, FontSize = 12, Foreground = Soft,
            ToolTip = Renderer.Shared.FallbackReason };
        side.Children.Add(rendererLabel);
    }

    /// For the tests: a picture of the window's contents.
    public void Snap(string path)
    {
        var root = (FrameworkElement)Content; var r = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual();
        using (var g = v.RenderOpen()) { g.DrawRectangle(Page, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); g.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, root.ActualWidth, root.ActualHeight)); }
        r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = System.IO.File.Create(path)) e.Save(f);
    }
    public IEnumerable<string> ClickEverything()
    {
        void Press(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        foreach (var m in moves) { Press(m.Value); yield return "play " + m.Key; }
        Press(tabs[1]); yield return "style tab";
        foreach (var m in moves) { Press(m.Value); yield return "move " + m.Key; }
        Press(tabCursor); yield return "cursor tab"; Press(tabStyle); yield return "style tab";
        Press(bone); yield return "bones on"; Press(bone); yield return "bones off";
        category.SelectedIndex = 1 + (int)AnimalGroup.farm;
        search.Text = "奶牛";
        if (gallery.Children.Count != 1) throw new InvalidOperationException("Category search failed");
        Press((Button)gallery.Children[0]); yield return "catalogue search";
        if (model.Current.animal != Animal.cow) throw new InvalidOperationException("Search selected the wrong animal");
        search.Clear(); category.SelectedIndex = 0;
        for (int i = 0; i < gallery.Children.Count; i++) { Press((Button)gallery.Children[i]); yield return "style " + model.Current.id; }
        model.Select(Skin.Builtins.First(s => s.hero != Power.none).id);
        Press(tabs[2]); yield return "mechanism tab";
        foreach (var action in actions) { Press(action.Value); yield return "mechanism " + action.Key; }
        Press(tabs[3]); yield return "sheet tab";
        Jump(11); yield return "frame 12";
        Press(tabs[1]); yield return "style tab";
    }
}

/// Rows that wrap, each one centred.
sealed class Rows : System.Windows.Controls.Panel
{
    Size Place(double width, bool put)
    {
        double y = 0; var row = new List<UIElement>(); double x = 0;
        void Flush() { double h = 0, at = (width - x) / 2; foreach (var c in row) { if (put) c.Arrange(new Rect(new Point(at, y), c.DesiredSize)); at += c.DesiredSize.Width; h = Math.Max(h, c.DesiredSize.Height); } y += h; row.Clear(); x = 0; }
        foreach (UIElement c in Children) { if (x + c.DesiredSize.Width > width && row.Count > 0) Flush(); row.Add(c); x += c.DesiredSize.Width; }
        Flush(); return new Size(width, y);
    }
    protected override Size MeasureOverride(Size s) { foreach (UIElement c in Children) c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return Place(double.IsInfinity(s.Width) ? 480 : s.Width, false); }
    protected override Size ArrangeOverride(Size s) { Place(s.Width, true); return s; }
}
