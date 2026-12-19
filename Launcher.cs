using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PathShape = System.Windows.Shapes.Path;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("应用程序")]
[assembly: System.Reflection.AssemblyProduct("AppHouse")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.2.0")]

namespace AppHouse
{
    internal sealed class Launcher : Window
    {
        private const double Radius = 27;
        private const int Columns = 7;
        private const int CompleteRows = 4;
        private const double FrameHeight = 83; // Border, search header and scrolling margins.

        private static readonly Brush Ink = ColorBrush("#ED15161B");
        private static readonly Brush Muted = ColorBrush("#9D2B2C32");
        private static readonly Brush Soft = ColorBrush("#13252630");
        private static readonly Brush Blue = ColorBrush("#007AFF");
        private static readonly ControlTemplate FlatButton = MakeTemplate();
        private static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        private readonly TextBox search = new TextBox();
        private readonly StackPanel menuPanel = new StackPanel();
        private readonly Border menu = new Border();
        private readonly Button more = new Button();
        private readonly Border glass = new Border();
        private readonly Grid layout = new Grid();
        private readonly Grid viewport = new Grid();
        private readonly ScrollViewer scroll = new ScrollViewer();
        private readonly UniformGrid tiles = new UniformGrid();
        private readonly StackPanel empty = new StackPanel();
        private readonly TextBlock message = new TextBlock();
        private readonly Button emptyAction = new Button();
        private readonly TextBlock emptyActionLabel = new TextBlock();
        private readonly Border thumb = new Border();
        private readonly DispatcherTimer fade = new DispatcherTimer();
        private readonly DispatcherTimer change = new DispatcherTimer();
        private readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Button> buttons = new List<Button>();
        private readonly Dictionary<string, AppLogo> visibleLogos = new Dictionary<string, AppLogo>(StringComparer.OrdinalIgnoreCase);
        private readonly AppSettings settings = new AppSettings();
        private List<AppEntry> catalog, results;
        private string appsFolder;
        private FileSystemWatcher watcher;
        private bool listView, folderAvailable, busy, closing;
        private int selected = -1;
        private int revision;
        private double cellWidth, cellHeight, logoSize;
        private readonly double scale;
        private readonly bool preview;

        internal Launcher(bool testing)
        {
            preview = testing;
            Title = "应用程序";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = preview;
            FontFamily = UiFont;
            Foreground = Ink;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            var display = Forms.Screen.FromPoint(Forms.Cursor.Position);
            var bounds = display.WorkingArea;
            var dpi = GetMonitorScale(bounds);
            scale = Math.Min(1.0, Math.Min((bounds.Width/dpi-48) / 756, (bounds.Height/dpi-180) / 500));
            scale = Math.Max(.70, scale);
            cellWidth = Math.Floor(108 * scale);
            cellHeight = Math.Floor(96 * scale);
            logoSize = Math.Round(57 * scale);
            Width = Columns * cellWidth + 44;
            // Show four rows, the top padding of the next tile and half its icon.
            Height = Math.Min(FrameHeight + CompleteRows * cellHeight + 8 * scale + logoSize / 2,
                bounds.Height/dpi - 64);
            Left = (bounds.Left + bounds.Width / 2.0) / dpi - Width / 2;
            Top = (bounds.Top + bounds.Height / 2.0) / dpi - Height / 2 - Math.Min(24, Math.Max(0, (bounds.Height / dpi - Height) / 2 - 20));
            listView = settings.ReadListView();
            appsFolder = settings.ReadAppsFolder();
            BuildUi();
            ReadDirectory(false);

            SourceInitialized += delegate { glass.Background = Glass.CreateBackground(this); };
            Loaded += delegate {
                Activate();
                search.Focus();
                Keyboard.Focus(search);
                if (SystemParameters.ClientAreaAnimation)
                {
                    layout.BeginAnimation(OpacityProperty, new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));
                    var translate = new TranslateTransform();
                    layout.RenderTransform = translate;
                    translate.BeginAnimation(TranslateTransform.YProperty,
                        new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(190)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                }
            };
            PreviewKeyDown += OnKey;
            Deactivated += delegate { if (!preview && !busy) Dismiss(); };
            Closed += delegate {
                closing = true;
                Interlocked.Increment(ref revision);
                change.Stop();
                fade.Stop();
                StopWatching();
            };
            change.Interval = TimeSpan.FromMilliseconds(240);
            change.Tick += delegate { change.Stop(); RefreshDirectory(); };
            WatchDirectory();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Drawing.Point point, int flags);
        [System.Runtime.InteropServices.DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        private static double GetMonitorScale(Drawing.Rectangle bounds)
        {
            uint x, y;
            var monitor = MonitorFromPoint(new Drawing.Point(bounds.Left+8,bounds.Top+8),2);
            return GetDpiForMonitor(monitor,0,out x,out y) == 0 ? x / 96.0 : 1;
        }

        private static SolidColorBrush ColorBrush(string value)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze();
            return brush;
        }

        private static ControlTemplate MakeTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(BorderThicknessProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
            presenter.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            border.AppendChild(presenter);
            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }

        private static void Configure(Button b, string name, UIElement content)
        {
            b.Template = FlatButton;
            b.Content = content;
            b.Focusable = false;
            b.Background = Brushes.Transparent;
            b.BorderThickness = new Thickness(0);
            b.Cursor = Cursors.Hand;
            AutomationProperties.SetName(b,name);
        }

        private static PathShape Vector(string data, Brush stroke, double thickness)
        {
            return new PathShape { Data = Geometry.Parse(data), Stroke = stroke, StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center };
        }

        private static void AnimateHover(Button b)
        {
            b.MouseEnter += delegate { b.Background = Soft; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        }

        private void BuildUi()
        {
            Content = glass;
            glass.BorderThickness = new Thickness(1);
            glass.BorderBrush = new LinearGradientBrush(Color.FromArgb(234,255,255,255),
                Color.FromArgb(141,255,255,255), 90);
            glass.CornerRadius = new CornerRadius(Radius);
            glass.SizeChanged += delegate {
                // Clip the entire visual tree to the same anti-aliased outline.
                var shape = new RectangleGeometry(new Rect(glass.RenderSize),Radius,Radius);
                shape.Freeze();
                glass.Clip = shape;
            };
            glass.Child = layout;
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(60) });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1,GridUnitType.Star) });
            var header = new Grid { Margin = new Thickness(20,0,16,0) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(35) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(37) });
            layout.Children.Add(header);
            var searchGlass = Vector("M 16,9 A 7,7 0 1 1 2,9 A 7,7 0 1 1 16,9 M 14,14 L 20,20", Muted,2.4);
            searchGlass.HorizontalAlignment = HorizontalAlignment.Left;
            searchGlass.Margin = new Thickness(4,0,0,2);
            header.Children.Add(searchGlass);
            var placeholder = new TextBlock { Text = "搜索应用程序", Foreground = ColorBrush("#9425252B"),
                FontSize = 21, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3,-1,0,0),
                IsHitTestVisible = false };
            header.Children.Add(placeholder);
            Grid.SetColumn(placeholder,1);
            search.Background = Brushes.Transparent;
            search.BorderBrush = Brushes.Transparent;
            search.BorderThickness = new Thickness(0);
            search.Padding = new Thickness(0);
            search.FontSize = 21;
            search.Foreground = Ink;
            search.CaretBrush = Blue;
            search.SelectionBrush = Blue;
            search.VerticalContentAlignment = VerticalAlignment.Center;
            search.FocusVisualStyle = null;
            search.MaxLength = 192;
            search.ContextMenu = null;
            AutomationProperties.SetName(search,"搜索应用程序");
            Grid.SetColumn(search,1);
            header.Children.Add(search);
            var clear = new Button { Width = 30, Height = 30, Visibility = Visibility.Collapsed };
            var closeMark = new Grid { Width = 18, Height = 18 };
            closeMark.Children.Add(new System.Windows.Shapes.Ellipse { Fill = ColorBrush("#8A38383C") });
            closeMark.Children.Add(Vector("M 1,1 L 8,8 M 1,8 L 8,1",Brushes.White,1.7));
            Configure(clear,"清除搜索",closeMark);
            clear.Click += delegate { search.Clear(); search.Focus(); };
            Grid.SetColumn(clear,2);
            header.Children.Add(clear);
            search.TextChanged += delegate {
                placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                clear.Visibility = search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                menu.Visibility = Visibility.Collapsed;
                RenderResults();
            };
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            for (int i = 0; i < 3; i++)
                dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, Margin = new Thickness(2), Fill = ColorBrush("#BC24252A") });
            Configure(more,"更多选项",dots);
            more.Width = more.Height = 36;
            more.Click += delegate { if (menu.IsVisible) HideMenu(); else ShowMenu(); };
            AnimateHover(more);
            Grid.SetColumn(more,3);
            header.Children.Add(more);
            header.Children.Add(new Border { Background = ColorBrush("#26000000"), VerticalAlignment = VerticalAlignment.Bottom,
                Height = 1, Margin = new Thickness(0,0,5,0) });
            Grid.SetColumnSpan(header.Children[header.Children.Count-1],4);
            layout.Children.Add(viewport);
            Grid.SetRow(viewport,1);
            scroll.Margin = new Thickness(21,8,21,13);
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroll.Focusable = false;
            scroll.PanningMode = PanningMode.VerticalOnly;
            scroll.Content = tiles;
            tiles.VerticalAlignment = VerticalAlignment.Top;
            viewport.Children.Add(scroll);
            thumb.Width = 4;
            thumb.CornerRadius = new CornerRadius(2);
            thumb.Background = ColorBrush("#6635363C");
            thumb.HorizontalAlignment = HorizontalAlignment.Right;
            thumb.VerticalAlignment = VerticalAlignment.Top;
            thumb.Opacity = 0;
            thumb.IsHitTestVisible = false;
            viewport.Children.Add(thumb);
            fade.Interval = TimeSpan.FromSeconds(.85);
            fade.Tick += delegate {
                fade.Stop();
                thumb.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(220)));
            };
            scroll.ScrollChanged += delegate {
                if (scroll.ScrollableHeight <= .5) { thumb.Visibility = Visibility.Hidden; return; }
                thumb.Visibility = Visibility.Visible;
                thumb.Height = Math.Max(30, scroll.ViewportHeight * scroll.ViewportHeight / scroll.ExtentHeight);
                double top = scroll.VerticalOffset / scroll.ScrollableHeight * (scroll.ViewportHeight - thumb.Height);
                thumb.Margin = new Thickness(0,8+top,6,0);
                thumb.BeginAnimation(OpacityProperty,null);
                thumb.Opacity = 1;
                fade.Stop(); fade.Start();
            };
            empty.VerticalAlignment = VerticalAlignment.Center;
            empty.Margin = new Thickness(0,0,0,40);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Children.Add(Vector("M 36,19 A 17,17 0 1 1 2,19 A 17,17 0 1 1 36,19 M 31,31 L 45,45",ColorBrush("#78333339"),4.3));
            message.Foreground = Muted;
            message.FontSize = 18;
            message.Margin = new Thickness(0,14,0,0);
            message.TextAlignment = TextAlignment.Center;
            empty.Children.Add(message);
            emptyAction.Margin = new Thickness(0,8,0,0);
            emptyAction.Height = 32;
            emptyAction.HorizontalAlignment = HorizontalAlignment.Center;
            emptyActionLabel.Foreground = Blue;
            emptyActionLabel.FontSize = 14;
            emptyActionLabel.HorizontalAlignment = HorizontalAlignment.Center;
            emptyActionLabel.Margin = new Thickness(10,0,10,0);
            Configure(emptyAction,"打开应用文件夹",emptyActionLabel);
            emptyAction.Click += delegate { if (Directory.Exists(appsFolder)) OpenAppsFolder(); else ChooseAppsFolder(); };
            AnimateHover(emptyAction);
            empty.Children.Add(emptyAction);
            viewport.Children.Add(empty);
            BuildMenu();
        }

        private void BuildMenu()
        {
            menu.Visibility = Visibility.Collapsed;
            menu.HorizontalAlignment = HorizontalAlignment.Right;
            menu.VerticalAlignment = VerticalAlignment.Top;
            menu.Margin = new Thickness(0,49,12,0);
            menu.Width = 214;
            menu.Padding = new Thickness(6);
            menu.CornerRadius = new CornerRadius(17);
            menu.BorderThickness = new Thickness(1);
            menu.BorderBrush = Brushes.White;
            menu.Background = ColorBrush("#FAF9F9FC");
            menu.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 21,
                ShadowDepth = 5, Opacity = .23, Direction = 270 };
            menu.Child = menuPanel;
            Grid.SetRowSpan(menu,2);
            layout.Children.Add(menu);
            PreviewMouseDown += delegate(object sender, MouseButtonEventArgs e) {
                if (menu.IsVisible && !menu.IsMouseOver && !more.IsMouseOver)
                {
                    HideMenu();
                    e.Handled = true;
                }
            };
        }

        private void MenuOption(string name, bool check, Action action, string tip = null)
        {
            var b = new Button { Height = 34, Margin = new Thickness(0,1,0,1), ToolTip = tip };
            var row = new Grid();
            if (check)
            {
                var tick = Vector("M 1,6 L 5,10 L 13,1",Ink,1.8);
                tick.HorizontalAlignment = HorizontalAlignment.Left;
                tick.Margin = new Thickness(9,0,0,0);
                row.Children.Add(tick);
            }
            row.Children.Add(new TextBlock { Text = name, Margin = new Thickness(31,0,4,0),
                FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            Configure(b,name,row);
            b.Click += delegate { HideMenu(); action(); };
            AnimateHover(b);
            menuPanel.Children.Add(b);
        }

        private void ShowMenu()
        {
            menuPanel.Children.Clear();
            MenuOption("图标网格",!listView,delegate { ChangeView(false); });
            MenuOption("列表",listView,delegate { ChangeView(true); });
            menuPanel.Children.Add(new Border { Background = Soft, Height = 1, Margin = new Thickness(8,5,8,5) });
            MenuOption("打开应用文件夹",false,OpenAppsFolder,appsFolder);
            MenuOption("选择应用文件夹…",false,ChooseAppsFolder);
            if (!UsesDefaultAppsFolder()) MenuOption("恢复默认文件夹",false,RestoreAppsFolder);
            MenuOption("刷新应用",false,RefreshDirectory);
            menu.Visibility = Visibility.Visible;
        }

        private void HideMenu() { menu.Visibility = Visibility.Collapsed; search.Focus(); }

        private void ChangeView(bool list)
        {
            listView = list;
            try { settings.SetListView(list); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            RenderResults();
        }

        private bool UsesDefaultAppsFolder()
        {
            return StringComparer.OrdinalIgnoreCase.Equals(appsFolder,settings.DefaultAppsFolder);
        }

        private void OpenAppsFolder()
        {
            if (UsesDefaultAppsFolder() && !Directory.Exists(appsFolder))
            {
                if (!TryChangeAppsFolder(delegate { Directory.CreateDirectory(appsFolder); return appsFolder; })) return;
            }
            Launch(appsFolder,"应用文件夹");
        }

        private void ChooseAppsFolder()
        {
            if (busy) return;
            busy = true;
            string chosen = null;
            try
            {
                using (var picker = new Forms.FolderBrowserDialog())
                {
                    picker.Description = "选择存放应用程序快捷方式的文件夹。";
                    picker.ShowNewFolderButton = true;
                    if (Directory.Exists(appsFolder)) picker.SelectedPath = appsFolder;
                    if (picker.ShowDialog(new DialogOwner(new WindowInteropHelper(this).Handle)) == Forms.DialogResult.OK)
                        chosen = picker.SelectedPath;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                MessageBox.Show(this,"无法打开文件夹选择窗口。\n" + ex.Message,"应用程序",MessageBoxButton.OK,MessageBoxImage.Information);
            }
            finally
            {
                busy = false;
                if (!closing) { Activate(); search.Focus(); }
            }
            if (chosen != null && !closing) TryChangeAppsFolder(delegate { return settings.SetAppsFolder(chosen); });
        }

        private void RestoreAppsFolder() { TryChangeAppsFolder(settings.RestoreDefaultAppsFolder); }

        private bool TryChangeAppsFolder(Func<string> save)
        {
            if (busy) return false;
            busy = true;
            try
            {
                string folder = save();
                if (StringComparer.OrdinalIgnoreCase.Equals(appsFolder,folder)) RefreshDirectory();
                else
                {
                    StopWatching();
                    change.Stop();
                    appsFolder = folder;
                    icons.Clear();
                    WatchDirectory();
                    ReadDirectory(false);
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,"无法设置应用文件夹。\n" + ex.Message,"应用程序",MessageBoxButton.OK,MessageBoxImage.Information);
                search.Focus();
                return false;
            }
            finally { busy = false; }
        }

        private sealed class DialogOwner : Forms.IWin32Window
        {
            internal DialogOwner(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; private set; }
        }

        private void RefreshDirectory()
        {
            if (watcher == null) WatchDirectory();
            ReadDirectory(true);
        }

        private void ReadDirectory(bool preservePosition)
        {
            int ticket = Interlocked.Increment(ref revision);
            folderAvailable = Directory.Exists(appsFolder);
            catalog = folderAvailable ? AppCatalog.Scan(appsFolder) : new List<AppEntry>();
            var entries = catalog;
            RenderResults(preservePosition);
            if (entries.Count == 0) return;
            var load = new Thread(delegate() {
                foreach (AppEntry app in entries)
                {
                    if (ticket != Volatile.Read(ref revision)) return;
                    BitmapSource art = ShellIcons.Load(app.Path,160);
                    if (ticket != Volatile.Read(ref revision)) return;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                        if (ticket != revision) return;
                        icons[app.Path] = art;
                        AppLogo logo;
                        if (visibleLogos.TryGetValue(app.Path,out logo)) logo.SetArt(art,app.Name);
                    }));
                }
                foreach (var app in entries)
                {
                    if (ticket != Volatile.Read(ref revision)) return;
                    var keywords = app.Keywords.Value;
                }
            });
            load.IsBackground = true;
            load.SetApartmentState(ApartmentState.STA);
            load.Start();
        }

        private void WatchDirectory()
        {
            if (!Directory.Exists(appsFolder)) return;
            try {
                watcher = new FileSystemWatcher(appsFolder);
                watcher.IncludeSubdirectories = true;
                watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;
                watcher.Created += ScheduleRefresh;
                watcher.Deleted += ScheduleRefresh;
                watcher.Renamed += ScheduleRefresh;
                watcher.Changed += ScheduleRefresh;
                watcher.Error += WatcherError;
                watcher.EnableRaisingEvents = true;
            }
            catch (ArgumentException) { StopWatching(); }
            catch (IOException) { StopWatching(); }
            catch (UnauthorizedAccessException) { StopWatching(); }
        }

        private void StopWatching()
        {
            if (watcher == null) return;
            watcher.Dispose();
            watcher = null;
        }

        private void WatcherError(object sender, ErrorEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (closing || sender != watcher) return;
                StopWatching();
                change.Stop(); change.Start();
            }));
        }

        private void ScheduleRefresh(object sender, FileSystemEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (closing || sender != watcher) return;
                change.Stop(); change.Start();
            }));
        }

        private void RenderResults(bool preservePosition = false)
        {
            string previous = preservePosition && selected >= 0 && selected < results.Count ? results[selected].Path : null;
            double offset = scroll.VerticalOffset;
            results = AppCatalog.Search(catalog,search.Text);
            if (!preservePosition) scroll.ScrollToHome();
            tiles.Children.Clear();
            visibleLogos.Clear();
            buttons.Clear();
            tiles.Columns = listView ? 1 : Columns;
            selected = -1;
            empty.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            message.Text = catalog.Count == 0 ? (folderAvailable ?
                "将应用快捷方式放入应用文件夹" : "找不到应用文件夹") : "未找到应用程序";
            emptyAction.Visibility = catalog.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            emptyActionLabel.Text = folderAvailable ? "打开应用文件夹" : "选择应用文件夹…";
            AutomationProperties.SetName(emptyAction,emptyActionLabel.Text);
            emptyAction.ToolTip = folderAvailable ? appsFolder : null;
            for (int i = 0; i < results.Count; ++i) AddTile(i,results[i]);
            if (preservePosition)
            {
                if (previous != null) selected = results.FindIndex(app => StringComparer.OrdinalIgnoreCase.Equals(app.Path,previous));
                if (selected < 0 && search.Text.Trim().Length != 0 && results.Count != 0) selected = 0;
                Paint(selected);
                scroll.ScrollToVerticalOffset(offset);
            }
            else if (search.Text.Trim().Length != 0 && results.Count != 0) SelectIndex(0);
        }

        private void AddTile(int index, AppEntry entry)
        {
            var button = new Button { Height = listView ? 52 : cellHeight, ToolTip = entry.Name };
            ToolTipService.SetInitialShowDelay(button,700);
            var box = new StackPanel { Orientation = listView ? Orientation.Horizontal : Orientation.Vertical,
                HorizontalAlignment = listView ? HorizontalAlignment.Left : HorizontalAlignment.Center };
            var logo = new AppLogo(listView ? 36 : logoSize);
            if (listView) logo.Margin = new Thickness(14,0,0,0);
            visibleLogos.Add(entry.Path,logo);
            BitmapSource source;
            if (icons.TryGetValue(entry.Path,out source)) logo.SetArt(source,entry.Name);
            box.Children.Add(logo);
            var label = new TextBlock {
                Text = entry.Name, TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = listView ? new Thickness(14,0,0,0) : new Thickness(0,6,0,0),
                FontSize = listView ? 14 : Math.Max(11,12.65 * scale), Foreground = Ink,
                TextAlignment = listView ? TextAlignment.Left : TextAlignment.Center,
                Width = listView ? Width - 140 : cellWidth - 10
            };
            box.Children.Add(label);
            Configure(button,entry.Name,box);
            button.Click += delegate { Launch(entry.Path,entry.Name); };
            button.MouseEnter += delegate { Paint(index); };
            button.MouseLeave += delegate { Paint(index); };
            button.RenderTransformOrigin = new Point(.5,.5);
            button.PreviewMouseLeftButtonDown += delegate { button.RenderTransform = new ScaleTransform(.94,.94); };
            button.LostMouseCapture += delegate { button.RenderTransform = Transform.Identity; };
            buttons.Add(button);
            tiles.Children.Add(button);
        }

        private void Paint(int index)
        {
            if (index < 0 || index >= buttons.Count) return;
            var b = buttons[index];
            b.Background = selected == index ? ColorBrush("#2A007AFF") : b.IsMouseOver ? Soft : Brushes.Transparent;
        }

        private void SelectIndex(int index)
        {
            if (results.Count == 0) return;
            int last = selected;
            selected = Math.Min(results.Count-1,Math.Max(0,index));
            Paint(last);
            Paint(selected);
            buttons[selected].BringIntoView();
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            int cols = listView ? 1 : Columns;
            if (e.Key == Key.Escape)
            {
                if (menu.IsVisible) HideMenu();
                else Dismiss();
            }
            else if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
            { HideMenu(); search.SelectAll(); }
            else if (e.Key == Key.F5) RefreshDirectory();
            else if (e.Key == Key.Enter && results.Count > 0)
            {
                var app = results[Math.Max(0,selected)];
                Launch(app.Path,app.Name);
            }
            else if (e.Key == Key.Down) SelectIndex(selected < 0 ? 0 : selected+cols);
            else if (e.Key == Key.Up) SelectIndex(selected < 0 ? 0 : selected-cols);
            else if (e.Key == Key.Tab) SelectIndex(selected + (Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1));
            else if (e.Key == Key.Right && search.CaretIndex == search.Text.Length && Keyboard.Modifiers == ModifierKeys.None)
                SelectIndex(selected+1);
            else if (e.Key == Key.Left && (search.Text.Length == 0 || selected > 0) && Keyboard.Modifiers == ModifierKeys.None)
                SelectIndex(selected-1);
            else return;
            e.Handled = true;
        }

        private void Launch(string path, string name)
        {
            if (busy) return;
            busy = true;
            try
            {
                Process.Start(new ProcessStartInfo {
                    FileName = path, UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(path) ?? appsFolder
                });
                Dismiss();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,"无法打开“" + name + "”。\n" + ex.Message,"应用程序",MessageBoxButton.OK,MessageBoxImage.Information);
                search.Focus();
            }
            finally { busy = false; }
        }

        internal void Dismiss()
        {
            if (closing) return;
            closing = true;
            Close();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // A second click on the Dock icon dismisses the active launcher.
            bool created;
            using (var toggle = new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\AppHouse.Open",out created))
            {
                if (!created) { toggle.Set(); return; }
                // This is a short-lived, mostly static surface. Avoid starting a dedicated
                // GPU rendering context alongside the wallpaper for each Dock click.
                RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var window = new Launcher(args.Contains("--preview"));
                var wait = ThreadPool.RegisterWaitForSingleObject(toggle,delegate {
                    window.Dispatcher.BeginInvoke(new Action(window.Dismiss));
                },null,-1,true);
                app.Run(window);
                wait.Unregister(null);
            }
        }
    }
}
