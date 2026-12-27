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
using static Lang;

/// The window where you pick, change and make characters.
sealed partial class Studio : Window
{
    readonly SolidColorBrush Gold = new SolidColorBrush(), Page = new SolidColorBrush(), Card = new SolidColorBrush(), Soft = new SolidColorBrush();
    Brush Ink => Toy.B(Toy.Ink(model));
    static Brush Dark => Toy.B("111111");
    readonly TextBlock petName = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly PlaySwitch power;
    readonly Popup talk = new Popup { StaysOpen = false, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, Placement = PlacementMode.Bottom };
    DateTime hushed;
    readonly Button globe;
    readonly List<Button> looks = new List<Button>();
    readonly List<Action> words = new List<Action>();
    readonly DispatcherTimer sign = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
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
  <Style x:Key='part' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='IsTabStop' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent' Height='22'><Border Background='{TemplateBinding Background}' Height='4' CornerRadius='2'/></Border></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='Slider'>
    <Setter Property='Height' Value='22'/><Setter Property='IsMoveToPointEnabled' Value='True'/><Setter Property='FocusVisualStyle' Value='{StaticResource focus}'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'><Track x:Name='PART_Track'>
      <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Background='{TemplateBinding Foreground}' Style='{StaticResource part}'/></Track.DecreaseRepeatButton>
      <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Background='#D5D5D3' Style='{StaticResource part}'/></Track.IncreaseRepeatButton>
      <Track.Thumb><Thumb Width='18' Height='18'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='White' Stroke='#BDBDBB' StrokeThickness='1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
    </Track><ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key='page' TargetType='RepeatButton'><Setter Property='Focusable' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter></Style>
  <Style x:Key='grip' TargetType='Thumb'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Thumb'><Border Background='Transparent'><Border x:Name='g' Background='#000000' Opacity='.2' CornerRadius='3' Margin='2'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='g' Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'>
      <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Style='{StaticResource page}'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Style='{StaticResource page}'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource grip}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter>
    <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Width' Value='Auto'/><Setter Property='Height' Value='10'/><Setter Property='MinHeight' Value='10'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Style='{StaticResource page}'/></Track.DecreaseRepeatButton><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Style='{StaticResource page}'/></Track.IncreaseRepeatButton><Track.Thumb><Thumb Style='{StaticResource grip}'/></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter>
    </Trigger></Style.Triggers>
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
    readonly TextBox search = new TextBox { Width = 150, Padding = new Thickness(5, 3, 5, 3), VerticalAlignment = VerticalAlignment.Center, ToolTip = Lang.L("gallery.searchHint") };
    readonly ComboBox category = new ComboBox { Width = 120, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock matchCount = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
    readonly ScrollViewer shelf = new ScrollViewer { MaxHeight = 106, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(16, 0, 16, 10) };
    readonly ScrollViewer panel = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly TextBlock warning = new TextBlock { Foreground = B("A12720"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 0, 20, 8) };
    readonly TextBlock hint = new TextBlock { TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 6) };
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
    TimeSpan last, requestedFrame;
    bool previewQueued;
    string shown = "", listed = "", form = "";
    Act? cue;

    public Studio(Model m, Overlay overlay = null)
    {
        model = m; this.overlay = overlay;
        Resources = Look; Title = Lang.L("studio.title");
        Width = 1040; Height = 810; MaxHeight = SystemParameters.WorkArea.Height; MaxWidth = SystemParameters.WorkArea.Width;
        MinWidth = Math.Min(850, MaxWidth); MinHeight = Math.Min(680, MaxHeight);
        Background = Page; FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"); FontSize = 13; UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        hint.Foreground = matchCount.Foreground = Soft;
        scrub.Foreground = Gold;
        power = new PlaySwitch(model, "", true) { VerticalAlignment = VerticalAlignment.Center };
        words.Add(() => AutomationProperties.SetName(power, Lang.L("studio.pet")));
        power.Click += (o, e) => model.Toggle(power.IsChecked == true);
        var head = new DockPanel { Margin = new Thickness(20, 14, 20, 12) };
        DockPanel.SetDock(power, Dock.Right); head.Children.Add(power);
        globe = Bare(null, Globe); globe.VerticalAlignment = VerticalAlignment.Center; globe.Margin = new Thickness(0, 0, 18, 0); DockPanel.SetDock(globe, Dock.Right); head.Children.Add(globe); talk.PlacementTarget = globe; talk.Closed += (o, e) => { talk.Child = null; hushed = DateTime.UtcNow; };
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2) };
        foreach (var k in new[] { "yarn", "parts" })
        {
            var b = Bare(new Border { Width = 36, Height = 28, CornerRadius = new CornerRadius(14), Child = k == "yarn" ? new Pic(22, 22, (g, z) => Toy.Ball(g, 11, 11, 10, "C23A54", 0)) : new Pic(24, 24, (g, z) => Toy.Bit(g, "ears", 24, 0.8, model.Current)) }, () => { model.Dress(k); });
            b.Tag = k; looks.Add(b); pair.Children.Add(b); words.Add(() => b.ToolTip = L("look.title") + ": " + L("look." + k));
        }
        var both = new Border { CornerRadius = new CornerRadius(16), Background = Toy.B("000000", 0.08), Child = pair, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }; DockPanel.SetDock(both, Dock.Right); head.Children.Add(both); head.Children.Add(badge);
        head.Children.Add(petName);
        var nav = new Rows();
        foreach (string key in new[] { "studio.play", "studio.workshop", "studio.mechanism", "studio.sheet" })
        {
            int i = tabs.Count;
            var button = Caption(key, () => Tab(i)); tabs.Add(button); nav.Children.Add(button);
        }
        DockPanel.SetDock(nav, Dock.Top);
        tabStyle = Caption("tab.style", () => SubTab(false)); tabCursor = Caption("tab.cursor", () => SubTab(true));
        subTabs.Children.Add(tabStyle); subTabs.Children.Add(tabCursor);
        bone = Caption("stage.bones", () => { bones = !bones; Highlight(bone, bones); });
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

        delete = Caption("gallery.delete", AskDelete);
        var bar = new DockPanel { Margin = new Thickness(20, 10, 20, 6), LastChildFill = false };
        words.Add(() => {
            search.ToolTip = L("gallery.searchHint");
            AutomationProperties.SetName(search, L("gallery.search"));
            AutomationProperties.SetName(category, L("gallery.group"));
            int group = Math.Max(0, category.SelectedIndex);
            category.ItemsSource = new[] { L("gallery.all") }.Concat(Catalogue.GroupLabels);
            category.SelectedIndex = group;
        });
        search.TextChanged += (o, e) => FilterGallery();
        category.SelectionChanged += (o, e) => FilterGallery();
        search.KeyDown += (o, e) => { if (e.Key == Key.Escape) { search.Clear(); e.Handled = true; } };
        bar.Children.Add(search); bar.Children.Add(category); bar.Children.Add(matchCount);
        foreach (var b in new[] { delete, Caption("gallery.copy", model.Duplicate), Caption("gallery.surprise", () => model.Add(Skin.Surprise())) })
        {
            b.IsEnabled = model.CanEdit; DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b);
        }
        shelf.Content = gallery;
        SizeChanged += (o, e) => shelf.MaxHeight = ActualHeight >= 760 ? 212 : 106;
        var foot = new StackPanel(); foot.Children.Add(bar); foot.Children.Add(shelf);
        var all = new DockPanel();
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(warning, Dock.Top); DockPanel.SetDock(foot, Dock.Bottom);
        all.Children.Add(head); all.Children.Add(nav); all.Children.Add(warning); all.Children.Add(foot); all.Children.Add(mid); Content = all;

        sign.Tick += (o, e) => { sign.Stop(); Icon = Source(Still.AppIcon(model.Current, 64)); };
        model.AppearanceChanged += Speak;
        Speak();
        model.Changed += Refresh; model.Toggled += Refresh; model.Status += Status; CompositionTarget.Rendering += Tick;
        Closed += (o, e) => {
            model.Changed -= Refresh; model.Toggled -= Refresh; model.Status -= Status; CompositionTarget.Rendering -= Tick;
            model.AppearanceChanged -= Speak; sign.Stop(); talk.IsOpen = false;
            CancelSheet(); sandbox.Dispose(); model.Save();
        };
    }

    Button Caption(string key, Action a)
    {
        var button = Pill("", a);
        words.Add(() => button.Content = L(key));
        return button;
    }
    Button Pill(string t, Action a)
    {
        var b = new Button { Content = t, Background = Card, Margin = new Thickness(3), Style = (System.Windows.Style)Look["pill"] };
        b.IsEnabledChanged += (o, e) => b.Opacity = b.IsEnabled ? 1 : 0.65;
        b.Click += (o, e) => a(); return b;
    }
    void Highlight(Button button, bool on)
    {
        button.Background = on ? Gold : Card;
        button.Foreground = on ? Ink : Dark;
    }
    // ---- languages
    void Speak()
    {
        FontFamily = new FontFamily(Lang.Font); try { Language = XmlLanguage.GetLanguage(Lang.Now.code == "" ? "en" : Lang.Now.code); } catch (ArgumentException) { }
        Title = L("studio.title");
        Gold.Color = Toy.C(Toy.Accent(model)); Page.Color = Toy.C(Toy.Page(model));
        Card.Color = Toy.C(Toy.Card(model)); Soft.Color = Toy.C(Toy.Soft(model));
        foreach (var w in words) w();
        foreach (var b in looks) {
            var active = (string)b.Tag == model.set.look;
            ((Border)b.Content).Background = active ? Brushes.White : Brushes.Transparent;
            AutomationProperties.SetName(b, (string)b.ToolTip);
            AutomationProperties.SetItemStatus(b, active ? L("state.on") : "");
        }
        Highlight(bone, bones);
        double scroll = panel.VerticalOffset;
        shown = listed = form = "";
        Tab(tab, false);
        panel.ScrollToVerticalOffset(scroll);
        globe.Content = Hello(L("word.meow"), Lang.Now.name); AutomationProperties.SetName(globe, L("language.title") + ": " + Lang.Now.name); Refresh();
    }
    static Button Bare(object content, Action a) { var b = new Button { Style = Toy.Get("bare"), Content = content }; b.Click += (o, e) => a(); return b; }
    static Grid Say(string word, double size, double h, string fill, string ink)
    {
        var g = new Grid { Height = h }; g.Children.Add(new Pic(0, 0, (d, z) => Toy.Bubble(d, z, Toy.B(fill))));
        g.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(10, 0, 10, 7), Child = new TextBlock { Text = word, FontSize = size, FontWeight = FontWeights.Black, Foreground = Toy.B(ink) } }); return g;
    }
    /// The cat says hello in the language it speaks. People who can't read the current one still find it by its name.
    static StackPanel Hello(string word, string name)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; var b = Say(word, 11.5, 30, "FFFFFF", "111111"); b.Margin = new Thickness(0, 3, 7, 0); p.Children.Add(b);
        p.Children.Add(new TextBlock { Text = name, MaxWidth = 160, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }); return p;
    }
    /// Every language shows how its cats say hello.
    public Border Languages()
    {
        var all = new StackPanel(); all.Children.Add(new TextBlock { Text = L("language.title"), FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }); var grid = new UniformGrid { Columns = 2, Margin = new Thickness(-6, 0, -6, 0) };
        void Card(string id, global::Language l, string name)
        {
            bool on = id == "" ? Lang.All.All(x => x.id != model.set.language) : id == model.set.language; string word = l.texts.TryGetValue("word.meow", out var w) ? w : Lang.English.texts["word.meow"];
            var p = new StackPanel(); p.Children.Add(Say(word, 17, 46, on ? Toy.Accent(model) : "FFFFFF", on ? Toy.Ink(model) : "111111"));
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 0) }; line.Children.Add(new Pic(22, 22, (g, z) => Toy.Face(g, 11, 12.8, 0.5, model.Current)) { Margin = new Thickness(0, 0, 5, 0) });
            line.Children.Add(new TextBlock { Text = name, FontSize = 12.5, FontWeight = on ? FontWeights.Bold : FontWeights.Medium, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }); p.Children.Add(line);
            var b = Bare(p, () => { talk.IsOpen = false; model.Speak(id); }); b.Tag = "language"; b.Margin = new Thickness(6, 0, 6, 12); AutomationProperties.SetName(b, name); if (on) AutomationProperties.SetItemStatus(b, L("state.on")); grid.Children.Add(b);
        }
        Card("", Lang.Match(System.Globalization.CultureInfo.CurrentUICulture.Name) ?? Lang.English, L("language.auto")); foreach (var l in Lang.All) Card(l.id, l, l.ToString());
        all.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void Act(string key, Action a) { var b = Bare(new Border { Height = 30, CornerRadius = new CornerRadius(9), Background = Toy.B("000000", 0.06), Padding = new Thickness(11, 0, 11, 0), Child = new TextBlock { Text = L(key), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center } }, () => { talk.IsOpen = false; Dispatcher.BeginInvoke(a); }); b.Margin = new Thickness(0, 0, 0, 6); all.Children.Add(b); }
        Act("language.add", AddLanguage); Act("language.create", CreateLanguage); if (Lang.Now.file != null) Act("language.remove", () => Try(() => { Lang.Remove(Lang.Now); model.Speak(""); }));
        var box = new Border { Width = 316, Background = Toy.B(Toy.Card(model)), CornerRadius = new CornerRadius(16), BorderBrush = Toy.B("000000", 0.14), BorderThickness = new Thickness(1), Padding = new Thickness(16, 14, 16, 10), Margin = new Thickness(0, 6, 0, 0), Child = all };
        System.Windows.Documents.TextElement.SetFontFamily(box, FontFamily); System.Windows.Documents.TextElement.SetForeground(box, Toy.B("111111")); KeyboardNavigation.SetTabNavigation(box, KeyboardNavigationMode.Cycle);
        box.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) { talk.IsOpen = false; globe.Focus(); e.Handled = true; } }; box.Loaded += (o, e) => box.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); return box;
    }
    void Globe() { if ((DateTime.UtcNow - hushed).TotalSeconds < 0.25) return; talk.Child = Languages(); talk.IsOpen = true; }
    void Tell(string s) => System.Windows.MessageBox.Show(this, s, "Cat Cursor");
    void Try(Action a) { try { a(); } catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { Tell(e.Message); } }
    void AddLanguage()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = L("language.pick"), Filter = "JSON|*.json" }; if (d.ShowDialog(this) != true) return;
        Try(() =>
        {
            try { var l = Lang.Add(d.FileName); model.Speak(l.id); Tell(L("language.added", "name", l.name, "done", l.texts.Keys.Count(k => Lang.English.texts.ContainsKey(k) && global::Language.Base(k) == k).ToString(), "total", Lang.English.texts.Keys.Count(k => global::Language.Base(k) == k).ToString())); }
            catch (global::Language.Problem e) { Tell(L("language.bad", "reason", L(e.Message))); }
        });
    }
    void CreateLanguage()
    {
        var d = new Microsoft.Win32.SaveFileDialog { FileName = "my-language.json", Filter = "JSON|*.json" }; if (d.ShowDialog(this) != true) return;
        Try(() => { System.IO.File.WriteAllText(d.FileName, Lang.Template()); System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + d.FileName + "\""); Tell(L("language.created")); });
    }

    void SubTab(bool behavior)
    {
        cursor = behavior; Highlight(tabStyle, !cursor); Highlight(tabCursor, cursor);
        form = ""; Fill(); panel.ScrollToTop();
    }
    void Tab(int i, bool render = true)
    {
        view.ReleaseMouseCapture(); CancelSheet(); tab = i; last = default;
        for (int n = 0; n < tabs.Count; n++) Highlight(tabs[n], n == i);
        subTabs.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
        scrub.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
        view.Children.Clear(); tools.Children.Clear(); moves.Clear(); yarn = null; sandbox.Reset();
        view.Cursor = i == 1 || i == 2 ? Cursors.SizeWE : Cursors.Arrow;
        if (i == 0) view.Children.Add(sandbox.Host);
        else view.Children.Add(preview);
        if (i < 2)
        {
            hint.Text = i == 0 ? Lang.L("stage.hint") : Lang.L("stage.turn");
            foreach (var a in Acts.QuickBar)
            {
                var b = Pill(a.Label(), () => {
                    foreach (var move in moves) Highlight(move.Value, move.Key == a);
                    if (tab == 0) sandbox.Trigger(a);
                    else { anim.play(a, true); cue = a; }
                    model.Sound(a);
                });
                moves.Add(a, b); tools.Children.Add(b);
            }
            if (i == 1) { if (moves.TryGetValue(anim.act, out var selected)) Highlight(selected, true); tools.Children.Add(bone); }
        }
        SubTab(cursor);
        if (render && i == 2) SetFrame(index);
        if (render && i == 3) GenerateSheet();
    }
    void Tick(object o, EventArgs e)
    {
        // A slow synchronous GPU readback at Render priority can starve input and timers.
        // Keep just the latest frame and let WPF service input before drawing it.
        requestedFrame = ((RenderingEventArgs)e).RenderingTime;
        if (previewQueued || !IsVisible || WindowState == WindowState.Minimized || tab == 3 || requestedFrame == last) return;
        previewQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DrawPreview));
    }

    void DrawPreview()
    {
        previewQueued = false;
        if (!IsVisible || WindowState == WindowState.Minimized || tab == 3) return;
        var now = requestedFrame;
        double dt = last == default ? 1.0/60 : Math.Min(0.05, (now - last).TotalSeconds); last = now;
        if (dt <= 0) return;
        if (rendererLabel != null && rendererLabel.ToolTip == null && Renderer.Shared.FallbackReason is string reason)
        {
            rendererLabel.Text = Lang.L("studio.renderer", "name", Renderer.Shared.Backend);
            rendererLabel.ToolTip = reason;
        }
        if (tab == 2) { AnimateFrame(dt); return; }
        if (tab == 0 && yarn != null) yarn.Content = overlay?.HasYarn == true ? Lang.L("stage.away") : Lang.L("stage.yarn");
        if (tab == 1)
        {
            anim.animal = model.Current.animal;
            if (anim.act == Act.play && anim.t >= 8) { anim.play(Act.idle, true); if (moves.TryGetValue(Act.idle, out var idle)) Highlight(idle, true); }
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
    static BitmapSource Thumb(Style s)
    {
        if (thumbs.TryGetValue(s.Key, out var hit)) return hit;
        if (thumbs.Count > 150) thumbs.Clear();
        return thumbs[s.Key] = Source(Still.Thumbnail(s));
    }

    void Refresh()
    {
        var s = model.Current; power.IsChecked = model.set.enabled; power.Redraw(); power.Words.Text = L(model.set.enabled ? "studio.on" : "studio.off");
        delete.Visibility = s.IsBuiltin ? Visibility.Collapsed : Visibility.Visible; bone.IsEnabled = s.animal != Animal.picture;
        if (shown != s.Key) { petName.Text = s.ShortName; shown = s.Key; badge.Source = Source(Still.Head(s, 64)); sign.Stop(); sign.Start();
            foreach (var b in looks) ((Border)b.Content).Child.InvalidateVisual(); }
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
        matchCount.Text = list.Count == 0 ? Lang.L("gallery.empty") : Lang.L("gallery.count", "count", list.Count.ToString());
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
                Height = 98, Background = active ? Gold : Card, Foreground = active ? Ink : Dark, ToolTip = x.ShortName == x.name ? x.name : x.ShortName + " · " + x.name };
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
        if (System.Windows.MessageBox.Show(this, Lang.L("delete.ask", "name", s.ShortName) + " " + Lang.L("delete.warning"), Lang.L("delete.title"), MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK) model.Remove(s);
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
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 8), MinHeight = 24 }; var l = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Width = label };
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
    PlaySlider Slide(string t, string bit, double lo, double hi, Func<Style, double> get, Action<Style, double> put) => Slide(t, bit, lo, hi, get, v => model.Edit(s => put(s, v)));
    PlaySlider Slide(string t, string bit, double lo, double hi, Func<Style, double> get, Action<double> put)
    {
        var b = new PlaySlider(model, bit, lo, hi); b.ValueChanged += (o, e) => { if (!filling) put(b.Value); };
        updates.Add(s => { if (Math.Abs(b.Value - get(s)) > 1e-4) b.Value = get(s); b.InvalidateVisual(); }); Head(t); side.Children.Add(b); AutomationProperties.SetName(b, t); return b;
    }
    /// Ready-made colours, and a dialog for any other one.
    static readonly string[] Paints = { "050505", "FFFFFF", "8A5A3C", "F08A2C", "F3CB57", "D8382E", "F2A0B5", "8E4FD0", "3E86D0" };
    void Tint(string t, Func<Style, string> get, Action<Style, string> put)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal }; var dots = new List<Tuple<Button, Pic, string>>();
        var ring = new Pic(27, 27, (g, z) => { for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12, b = a + 0.3; g.DrawGeometry(Hue(i * 15), null, Toy.Shape(new Point(13.5, 13.5), true, c => { c.LineTo(new Point(13.5 + 13.5 * Math.Sin(a), 13.5 - 13.5 * Math.Cos(a)), true, true); c.LineTo(new Point(13.5 + 13.5 * Math.Sin(b), 13.5 - 13.5 * Math.Cos(b)), true, true); })); } g.DrawEllipse(Toy.B(get(model.Current)), new Pen(Brushes.White, 1.5), new Point(13.5, 13.5), 8.5, 8.5); });
        var any = Bare(ring, () => { using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = Skin.Rgb(get(model.Current)) }) if (d.ShowDialog(new DialogOwner(this)) == System.Windows.Forms.DialogResult.OK) { string h = Skin.Hex(d.Color.R, d.Color.G, d.Color.B); model.Edit(s => put(s, h)); } });
        any.ToolTip = L("edit.anyColour"); AutomationProperties.SetName(any, t + ": " + L("edit.anyColour")); line.Children.Add(any);
        foreach (var h in Paints)
        {
            var p = new Pic(27, 27, (g, z) => { var m = new Point(13.5, 13.5); if (Toy.Yarn(model)) Toy.Ball(g, 13.5, 13.5, 11, h, 0); else g.DrawEllipse(Toy.B(h), new Pen(Toy.B("000000", 0.18), 1), m, 11, 11); if (string.Equals(get(model.Current), h, StringComparison.OrdinalIgnoreCase)) g.DrawEllipse(null, new Pen(Toy.B("111111"), 2), m, 12.5, 12.5); });
            var b = Bare(p, () => model.Edit(s => put(s, h))); b.Tag = "tile"; b.Margin = new Thickness(2.5, 0, 0, 0); AutomationProperties.SetName(b, t + " #" + h); line.Children.Add(b); dots.Add(Tuple.Create(b, p, h));
        }
        updates.Add(s => { ring.InvalidateVisual(); foreach (var d in dots) { d.Item2.InvalidateVisual(); AutomationProperties.SetItemStatus(d.Item1, string.Equals(get(s), d.Item3, StringComparison.OrdinalIgnoreCase) ? L("state.on") : ""); } }); Head(t); side.Children.Add(line);
    }
    static Brush Hue(int h) { double x = 1 - Math.Abs(h / 60.0 % 2 - 1); byte A(double v) => (byte)(255 * v); var c = h < 60 ? Color.FromRgb(255, A(x), 0) : h < 120 ? Color.FromRgb(A(x), 255, 0) : h < 180 ? Color.FromRgb(0, 255, A(x)) : h < 240 ? Color.FromRgb(0, A(x), 255) : h < 300 ? Color.FromRgb(A(x), 0, 255) : Color.FromRgb(255, 0, A(x)); return new SolidColorBrush(c); }
    sealed class DialogOwner : System.Windows.Forms.IWin32Window { readonly Window w; public DialogOwner(Window w) { this.w = w; } public IntPtr Handle => new System.Windows.Interop.WindowInteropHelper(w).Handle; }
    PlaySwitch Check(string t, Func<bool> get, Action<bool> put)
    {
        var b = new PlaySwitch(model, t) { Margin = new Thickness(0, 0, 0, 7) }; b.Click += (o, e) => put(b.IsChecked == true);
        updates.Add(s => { b.IsChecked = get(); b.Redraw(); }); side.Children.Add(b); return b;
    }


    void StyleForm(Style s)
    {
        Words(Lang.L("edit.name"), x => x.ShortName, (x, v) => x.name = v);
        var note = new TextBlock { Text = Lang.L("edit.copyNote"), TextWrapping = TextWrapping.Wrap, Foreground = Soft, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
        side.Children.Add(note);
        updates.Add(x => note.Visibility = x.IsBuiltin ? Visibility.Visible : Visibility.Collapsed);
        Pick(Lang.L("edit.character"), Skin.AnimalLabels, x => (int)x.animal, (x, i) => x.ChangeAnimal((Animal)i));
        if (s.animal == Animal.picture)
        {
            Words(L("edit.emoji"), x => x.emoji, (x, v) => { x.emoji = Last(v); x.imageFile = null; });
            Note(Lang.L("edit.emojiNote"));
            side.Children.Add(Pill(Lang.L("edit.ownPicture"), ChoosePicture));
        }
        else
        {
            bool suit = s.pattern == Pattern.suit || s.pattern == Pattern.hood;
            Head(Lang.L("edit.coat"));
            Pick(Lang.L("edit.pattern"), Skin.PatternLabels, x => (int)x.pattern, (x, i) => x.pattern = (Pattern)i);
            Tint(Lang.L("edit.mainColour"), x => x.fur, (x, v) => x.fur = v);
            if (s.pattern != Pattern.solid || s.animal == Animal.bear)
                Tint(suit ? Lang.L("edit.suit") : s.pattern == Pattern.panda ? Lang.L("edit.black") : s.pattern == Pattern.belly ? Lang.L("edit.belly") : Lang.L("edit.secondColour"), x => x.fur2, (x, v) => x.fur2 = v);
            Tint(Lang.L("edit.insideEars"), x => x.inner, (x, v) => x.inner = v);
            Head(Lang.L("edit.face"));
            Tint(Lang.L("edit.eyes"), x => x.eye, (x, v) => x.eye = v); Tint(Lang.L("edit.pupils"), x => x.pupil, (x, v) => x.pupil = v);
            Slide(Lang.L("edit.eyeSize"), "eyeSize", 0.6, 1.4, x => x.eyeSize, (x, v) => x.eyeSize = (float)v);
            Slide(Lang.L("edit.pupilSize"), "pupilSize", 0.3, 0.95, x => x.pupilSize, (x, v) => x.pupilSize = (float)v);
            if (s.animal != Animal.fox && s.animal != Animal.dog && !s.animal.isSwimmer())
                Check(Lang.L("edit.nose"), () => model.Current.nose, v => model.Edit(x => x.nose = v));
            Body(s);
            Head(Lang.L("edit.crest"));
            Pick(Lang.L("edit.crest"), Skin.CrestLabels, x => (int)x.crest, (x, i) => x.crest = (Crest)i);
            Pick(Lang.L("edit.wearing"), Skin.AccessoryLabels, x => (int)x.accessory, (x, i) => x.accessory = (Accessory)i);
            if (s.resolvedCrest != Crest.none || s.accessory != Accessory.none || suit)
                Tint(suit ? Lang.L("edit.boots") : Lang.L("edit.decor"), x => x.accessoryColor, (x, v) => x.accessoryColor = v);
            Pick(Lang.L("edit.power"), Skin.PowerLabels, x => (int)x.hero, (x, i) => x.hero = (Power)i);
        }
        Head(Lang.L("edit.sticker"));
        Tint(Lang.L("edit.edgeColour"), x => x.outline, (x, v) => x.outline = v);
        Slide(Lang.L("edit.edgeWidth"), "edge", 0, 2, x => x.outlineWidth, (x, v) => x.outlineWidth = (float)v);
        Words(Lang.L("edit.says"), x => x.Says, (x, v) => x.word = v, 10);
        Tint(s.hero != Power.none && s.animal != Animal.picture ? Lang.L("edit.powerColour") : Lang.L("edit.hearts"), x => x.accent, (x, v) => x.accent = v);
    }
    void Body(Style s)
    {
        void Round(double lo, double hi, string t = null) => Slide(t ?? Lang.L("edit.round"), "body", lo, hi, x => x.chub, (x, v) => x.chub = (float)v);
        void Skull(double lo, double hi = 1.25, string t = null) => Slide(t ?? Lang.L("edit.head"), "head", lo, hi, x => x.head, (x, v) => x.head = (float)v);
        void Ears(string t, double lo, double hi) => Slide(t, "ears", lo, hi, x => x.ears, (x, v) => x.ears = (float)v);
        void Tail(string t, double lo = 0.6, double hi = 1.5) => Slide(t, "tail", lo, hi, x => x.tail, (x, v) => x.tail = (float)v);
        void Fluff(double lo, double hi) => Slide(Lang.L("edit.fluff"), "fluff", lo, hi, x => x.fluff, (x, v) => x.fluff = (float)v);
        void ColorPart(string t) => Tint(t, x => x.accessoryColor, (x, v) => x.accessoryColor = v);
        var a = s.animal;
        Head(Lang.L("edit.details"));
        switch (a)
        {
            case Animal.fish: Ears(Lang.L("edit.dorsal"), 0.5, 1.6); Tail(Lang.L("edit.caudal")); break;
            case Animal.shark: case Animal.dolphin:
                Round(0.85, 1.3); Ears(Lang.L("edit.fins"), 0.6, 1.6); Tail(a == Animal.shark ? Lang.L("edit.crescent") : Lang.L("edit.horizontal"), 0.7); break;
            case Animal.turtle: Round(0.9, 1.35, Lang.L("edit.shell")); Ears(Lang.L("edit.paddle"), 0.6, 1.5); ColorPart(Lang.L("edit.shellColor")); break;
            case Animal.seal: Round(0.9, 1.4); Skull(0.85); Ears(Lang.L("edit.fore"), 0.6, 1.5); Tail(Lang.L("edit.rear")); break;
            case Animal.crab: Round(0.85, 1.3, Lang.L("edit.width")); Ears(Lang.L("edit.claws"), 0.6, 1.5); ColorPart(Lang.L("edit.clawColor")); break;
            case Animal.frog: Round(0.9, 1.35); Ears(Lang.L("edit.hind"), 0.7, 1.5); ColorPart(Lang.L("edit.belly")); break;
            case Animal.squirrel: Fluff(1.6, 3.4); Skull(0.9); Ears(Lang.L("edit.ears"), 0.8, 1.6); break;
            case Animal.pig: Round(0.9, 1.4); Skull(0.9); ColorPart(Lang.L("edit.snout")); break;
            case Animal.hedgehog: Round(0.9, 1.4); Ears(Lang.L("edit.spines"), 0.7, 1.6); ColorPart(Lang.L("edit.spineColor")); break;
            case Animal.giraffe: Skull(0.85, 1.35, Lang.L("edit.neck")); Ears(Lang.L("edit.legs"), 0.7, 1.5); ColorPart(Lang.L("edit.hoof")); break;
            case Animal.penguin: case Animal.owl: case Animal.rooster: case Animal.goose:
                Round(0.9, 1.35);
                if (a != Animal.penguin) Ears(a == Animal.owl ? Lang.L("edit.tuft") : Lang.L("edit.comb"), 0.5, 1.6);
                Tail(Lang.L("edit.tailFeather")); ColorPart(a == Animal.penguin ? Lang.L("edit.gold") : a == Animal.owl ? Lang.L("edit.wing") : Lang.L("edit.wattle")); break;
            default:
                Round(0.8, 1.35); Skull(0.8); Ears(Lang.L("edit.ears"), 0.5, 1.5); Tail(Lang.L("edit.tail"), 0.4, 1.3);
                Pick(Lang.L("edit.tailType"), Skin.TailKindLabels, x => (int)x.tailKind, (x, i) => x.tailKind = (TailKind)i);
                if (s.resolvedTail != TailKind.puff) Fluff(0.8, 3);
                break;
        }
    }
    static string Last(string v) { var e = System.Globalization.StringInfo.GetTextElementEnumerator(v); string l = ""; while (e.MoveNext()) { var t = e.GetTextElement(); l = l.EndsWith("\u200D") || t == "\uFE0F" || t == "\u200D" || t.StartsWith("\u200D") ? l + t : t; } return l; }
    void ChoosePicture()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = L("picture.pick"), Filter = Lang.L("picture.files") + "|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic" };
        if (d.ShowDialog(this) != true) return;
        try { using (Sticker.Read(d.FileName)) { } model.UsePicture(d.FileName); }
        catch (Exception e) when (Sticker.BadImage(e)) { MessageBox.Show(this, Lang.L("picture.bad") + "\n" + e.Message, Lang.L("studio.app")); }
    }

    void ToyTiles()
    {
        var grid = new UniformGrid { Columns = 3 };
        foreach (Plaything k in Enum.GetValues(typeof(Plaything)))
        {
            string name = L("toy." + k); var l = new TextBlock { Text = name, FontSize = 10.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }; var p = new StackPanel(); p.Children.Add(new Image { Source = Source(Toys.Picture(k, 92)), Width = 46, Height = 46 }); p.Children.Add(l);
            var f = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(3, 4, 3, 5), Child = p }; var b = Bare(f, () => { model.set.toy = k.ToString(); model.SaveSoon(); anim.toys = k;
                anim.play(k == Plaything.none ? Act.idle : Act.play, true);
                foreach (var move in moves) Highlight(move.Value, move.Key == anim.act);
                Fill(); });     // show it at once
            b.Tag = "tile"; b.Margin = new Thickness(0, 0, 6, 6); AutomationProperties.SetName(b, L("toy.title") + ": " + name); grid.Children.Add(b);
            updates.Add(s => { bool on = Toys.Read(model.set.toy) == k; f.Background = Toy.B(on ? Toy.Accent(model) : Toy.Tile(model)); l.Foreground = on ? Ink : Dark; l.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; AutomationProperties.SetItemStatus(b, on ? L("state.on") : ""); });
        }
        Head(L("toy.title")); side.Children.Add(grid); grid.Margin = new Thickness(0, 0, -6, 6); Note(L("toy.note"));
    }

    void CursorForm(bool playground)
    {
        var c = model.set;
        Slider Level(string key, double lo, double hi, Func<double> get, Action<double> put) =>
            Slide(L("cursor." + key), key, lo, hi, s => get(), v => { put(v); model.SaveSoon(); });
        if (!playground) ToyTiles();
        if (playground)
        {
            Head(Lang.L("stage.sandbox"));
            Note(Lang.L("stage.note"));
            side.Children.Add(Pill(Lang.L("stage.throw"), sandbox.Toss));
            Head(Lang.L("stage.live"));
        }
        Level("size", 36, 150, () => c.size, v => c.size = v);
        if (!playground)
        {
            Level("opacity", 0.3, 1, () => c.opacity, v => c.opacity = v);
            Check(Lang.L("cursor.hideArrow"), () => c.hidePointer, v => { c.hidePointer = v; model.SaveSoon(); });
            var dot = Check(Lang.L("cursor.dot"), () => c.showDot, v => { c.showDot = v; model.SaveSoon(); });
            updates.Add(s => dot.IsEnabled = c.hidePointer);
            Check(Lang.L("cursor.typing"), () => c.hideTyping, v => { c.hideTyping = v; model.SaveSoon(); });
            Check(Lang.L("cursor.naps"), () => c.naps, v => { c.naps = v; model.SaveSoon(); });
        }
        Check(Lang.L("stage.perch"), () => c.windowPerching, v => { c.windowPerching = v; model.SaveSoon(); });
        Check(Lang.L("stage.both"), () => c.showBones, v => { c.showBones = v; model.SaveSoon(); });
        Check(Lang.L("cursor.sounds"), () => c.sounds, v => { c.sounds = v; model.SaveSoon(); model.Sound(Act.meow); });
        var vol = Level("volume", 0, 1, () => c.soundVolume, v => c.soundVolume = v);
        vol.PreviewMouseLeftButtonUp += (o, e) => model.Sound(Act.meow);
        updates.Add(s => vol.IsEnabled = c.sounds);
        if (playground)
        {
            yarn = Pill(Lang.L("stage.yarn"), () => overlay?.ToggleYarn()); side.Children.Add(yarn);
            updates.Add(s => yarn.IsEnabled = c.enabled && overlay != null);
        }
        else
        {
            Head(L("tab.cursor"));
            Check(Lang.L("cursor.login"), () => model.AtLogin, v => {
                try { model.AtLogin = v; }
                catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is System.IO.IOException)
                { MessageBox.Show(this, Lang.L("cursor.loginRefused", "reason", e.Message), Lang.L("studio.app")); }
                Fill();
            });
        }
        Note(Lang.L("cursor.shortcut", "keys", "Ctrl + Alt + Shift + C"));
        rendererLabel = new TextBlock { Text = Lang.L("studio.renderer", "name", Renderer.Shared.Backend), FontSize = 12, Foreground = Soft,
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
        Press(tabCursor); yield return "cursor tab";
        foreach (var look in looks)
        {
            Press(look);
            if (model.set.look != (string)look.Tag || Gold.Color != Toy.C(Toy.Accent(model))) throw new InvalidOperationException("Theme switch failed");
            yield return "appearance " + model.set.look;
        }
        var previous = model.set.language;
        foreach (var lang in Lang.All.Where(l => l.file == null))
        {
            var choices = (UniformGrid)((ScrollViewer)((StackPanel)Languages().Child).Children[1]).Content;
            Press(choices.Children.OfType<Button>().First(b => AutomationProperties.GetName(b) == lang.ToString()));
            if (Lang.Now.id != lang.id || (string)tabs[1].Content != L("studio.workshop")) throw new InvalidOperationException("Language switch failed");
            yield return "appearance " + lang.id;
        }
        model.Speak(previous);
        foreach (var b in side.Children.OfType<UniformGrid>().Single().Children.OfType<Button>())
        {
            Press(b);
            if (anim.toys != Toys.Read(model.set.toy) || anim.act != (anim.toys == Plaything.none ? Act.idle : Act.play))
                throw new InvalidOperationException("Toy preview failed");
            yield return "toy " + model.set.toy;
        }
        Press(tabStyle); yield return "style tab";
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
        Press(tabs[3]);
        // Replace an in-flight sheet twice before the dispatcher can publish either result.
        string hero = model.Current.id;
        model.Select("fox"); model.Select(hero);
        yield return "sheet tab";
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
