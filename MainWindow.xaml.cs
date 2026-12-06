using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace TaoTodo
{
    public sealed partial class MainWindow : Window
    {
        internal AppState S;
        internal Palette P;
        private AppWindow _app;
        private IntPtr _hwnd;
        private double _scale = 1.0;
        private double _fs = 1.0;
        private bool _compact;
        /// <summary>横栏数字专用字体：几何无衬线在小字号加粗下比雅黑干净，无笔画毛刺。</summary>
        private const string NumFont = "Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI";
        /// <summary>横栏（compact）固定高度：可见内容区 46 逻辑像素。</summary>
        private const double CompactH = 46;
        private double _expandedH = 780;
        private DispatcherTimer _timer;
        private string _lastDate;
        private bool _translucent;
        private bool _suppressReveal;

        // 拖动 / 缩放
        private bool _dragging;
        private Native.POINT _dragOrigin;
        private RectInt32 _dragRect;
        private string _resizeEdge;
        private Native.POINT _rsOrigin;
        private RectInt32 _rsRect;
        private UIElement _rsCapture;

        internal string PageMode; // null / settings / history
        internal int HistYear;
        internal int HistMonth;
        internal string HistTab = "calendar";
        internal string HistSelectedDay;
        internal DateTime HistWeekStart = StartOfWeek(DateTime.Today);

        internal static DateTime StartOfWeek(DateTime d)
        {
            int diff = ((int)d.DayOfWeek + 6) % 7;
            return d.Date.AddDays(-diff);
        }

        public MainWindow()
        {
            InitializeComponent();

            S = Store.Load();
#if DEBUG
            if (Environment.GetEnvironmentVariable("TAOTODO_NO_ONB") == "1") S.OnboardingDone = true;
#endif
            P = Theme.Get(S.Theme);
            _fs = FontScale(S.FontSize);
            StateLogic.RolloverGoals(S);
            AutoArchiveIfNeeded();
            _lastDate = StateLogic.TodayKey();
            Title = "Tao-todo";

            _hwnd = WindowNative.GetWindowHandle(this);
            var wid = Win32Interop.GetWindowIdFromWindow(_hwnd);
            _app = AppWindow.GetFromWindowId(wid);
            _scale = Native.Scale(_hwnd);
            try
            {
                var ico = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
                if (System.IO.File.Exists(ico)) _app.SetIcon(ico);
            }
            catch
            {
            }
            try
            {
                var png = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "app.png");
                if (System.IO.File.Exists(png))
                {
                    var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(png));
                    LogoImage.Source = bmp;
                    CompactLogoImage.Source = bmp;
                }
            }
            catch
            {
            }

            var presenter = _app.Presenter as OverlappedPresenter;
            if (presenter != null)
            {
                presenter.IsResizable = true;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = true;
                presenter.SetBorderAndTitleBar(true, false);
            }

            BuildResizeHandles();
            LockBtn.PointerEntered += (s, e) => { _lockHover = true; ApplyLockVisual(); };
            LockBtn.PointerExited += (s, e) => { _lockHover = false; ApplyLockVisual(); };
            Native.SetLogicalSizeLimits(_hwnd, 354, 480, 620, 920);
            _app.Changed += (s, e) =>
            {
                if (e.DidSizeChange) ClampToSizeLimits();
            };
            HookDrag(Header);
            HookDrag(PageHeader);
            HookDrag(CompactLogo);
            HookDrag(CompactRoot, true);
            HookDrag(MainTabs);
            HookDrag(FilterHost);

            ApplyPalette();
            RenderAll();
            ApplySizeAndPosition();
            SetupTray();
            // 先注册热键：注册失败会退让到别的组合，界面上的快捷键文案要跟着它走
            SetupShortcuts();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            _timer.Tick += (s, e) => CheckRollover();
            _timer.Start();

            Closed += (s, e) =>
            {
                SaveBounds();
                Store.Save(S);
                DisposeTray();
            };

            _app.Closing += (s, e) =>
            {
                if (_exiting || S.CloseAction == "exit") return;
                e.Cancel = true;
                HideToTray();
            };

            DispatcherQueue.TryEnqueue(() =>
            {
                Native.SetTopMost(_hwnd, S.TopMost);
                Native.ApplyRoundedCorners(_hwnd, P.Dark, 16, _scale);
                ApplyRegionNow();
                MaybeShowOnboarding();
#if DEBUG
                var dbgPage = Environment.GetEnvironmentVariable("TAOTODO_PAGE");
                if (!string.IsNullOrEmpty(dbgPage)) OpenPage(dbgPage);
                // 月份/年份覆盖（放在 OpenPage 之后，避免被重置为当前月）
                bool dbgMonthChanged = false;
                var dbgMon = Environment.GetEnvironmentVariable("TAOTODO_HMONTH");
                if (!string.IsNullOrEmpty(dbgMon) && int.TryParse(dbgMon, out var dbgMonth) && dbgMonth >= 1 && dbgMonth <= 12)
                { HistMonth = dbgMonth; dbgMonthChanged = true; }
                var dbgYear = Environment.GetEnvironmentVariable("TAOTODO_HYEAR");
                if (!string.IsNullOrEmpty(dbgYear) && int.TryParse(dbgYear, out var dbgYr) && dbgYr >= 2000)
                { HistYear = dbgYr; dbgMonthChanged = true; }
                if (dbgMonthChanged) RenderPage();
                var dbgTab = Environment.GetEnvironmentVariable("TAOTODO_HTAB");
                if (!string.IsNullOrEmpty(dbgTab)) { HistTab = dbgTab; RenderPage(); }
                var dbgScroll = Environment.GetEnvironmentVariable("TAOTODO_SCROLLY");
                if (!string.IsNullOrEmpty(dbgScroll) && double.TryParse(dbgScroll, out var scrollY))
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        PageScroll.UpdateLayout();
                        PageScroll.ChangeView(null, scrollY, null, true);
                    });
                    var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
                    t.Tick += (s2, e2) =>
                    {
                        t.Stop();
                        PageScroll.UpdateLayout();
                        PageScroll.ChangeView(null, scrollY, null, true);
                    };
                    t.Start();
                }
                if (Environment.GetEnvironmentVariable("TAOTODO_COMPACT") == "1") SetCompact(true);
                if (Environment.GetEnvironmentVariable("TAOTODO_HIDE") == "1") HideToTray();
                if (Environment.GetEnvironmentVariable("TAOTODO_RESHOW") == "1")
                {
                    var rt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                    rt.Tick += (s3, e3) => { rt.Stop(); ShowFromTray(); };
                    rt.Start();
                }
                if (Environment.GetEnvironmentVariable("TAOTODO_TRANSLUCENT") == "1")
                {
                    S.FocusMode = true;
                    _translucent = true;
                    RenderAll();
                }
#endif
            });
        }

        internal void ApplyPalette()
        {
            P = Theme.Get(S.Theme);
            Theme.Apply(P);
            Shell.RequestedTheme = P.Dark ? ElementTheme.Dark : ElementTheme.Light;

            BgStop0.Color = P.BgTop;
            BgStop1.Color = P.BgMid;
            BgStop2.Color = P.BgBottom;

            AddBar.Background = Ui.B(P.Surface);
            AddBar.BorderBrush = Ui.B(P.Line);
            AddPlusIcon.Foreground = Ui.B(P.Accent);
            NewTaskBox.Foreground = Ui.B(P.Ink);
            NewTaskBox.PlaceholderForeground = Ui.B(P.Faint);

            TitleText.Foreground = Ui.B(P.Ink);
            SubtitleText.Foreground = Ui.B(P.Muted);
            PageTitle.Foreground = Ui.B(P.Ink);
            PageSubtitle.Foreground = Ui.B(P.Muted);
            PageBackBtn.Foreground = Ui.B(P.Muted);
            PageCloseBtn.Foreground = Ui.B(P.Muted);

            ProgressTrack.Background = Ui.B(Theme.WithAlpha(P.Muted, 0.22));
            ProgressTrack.Height = 5;
            ProgressBarFill.Background = Ui.B(P.Accent);
            SplitGrip.Background = Ui.B(Theme.WithAlpha(P.Muted, 0.45));
            ProgressLabel.Foreground = Ui.B(P.Muted);
            ProgressNum.Foreground = Ui.B(P.Ink2);
            LockNoteIcon.Foreground = Ui.B(P.Faint);
            LockNoteText.Foreground = Ui.B(P.Faint);
            ClearDoneBtn.Foreground = Ui.B(P.Accent);
            SettingsBtn.Foreground = Ui.B(P.Muted);
            FocusIcon.Foreground = Ui.B(P.Accent);
            FocusTagText.Foreground = Ui.B(P.Ink);
            FocusHintText.Foreground = Ui.B(P.Muted);
            CompactExpandBtn.Foreground = Ui.B(P.Ink2);
            PinTodoSecBtn.Foreground = Ui.B(S.CompactPin == "todo" ? P.Accent : P.Muted);
        }

        internal void RenderAll()
        {
            Theme.Apply(P);
            RenderHeader();
            RenderLayout();
            RenderFilters();
            RenderAddBar();
            RenderTodos();
            RenderMonitors();
            RenderFooter();
            RenderCompact();
            RenderPagesIfOpen();
            ApplyTranslucency();
        }

        internal void Persist()
        {
            Store.Save(S);
        }

        internal void ShowToast(string text)
        {
            var toast = new Border
            {
                Background = Ui.B(Theme.WithAlpha(P.Ink, 0.94)),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(14, 8, 14, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(12, 0, 12, 58),
                Child = Ui.T(text, 12, Colors.White)
            };
            Shell.Children.Add(toast);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.9) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                Shell.Children.Remove(toast);
            };
            timer.Start();
        }

        private void SetupShortcuts()
        {
            // 锁定没有快捷键：之前用 Ctrl+Alt+L，既会被 WinUI 渲染成飘在窗口中间的提示，
            // 又可能占用/依赖系统级热键影响其他软件，直接取消，只保留右上角按钮。
            // 关掉加速键自动提示，避免任何悬浮提示框。
            Shell.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

            var escKa = new KeyboardAccelerator { Key = VirtualKey.Escape };
            escKa.Invoked += (s, e) =>
            {
                if (PageMode != null)
                {
                    ClosePage();
                    e.Handled = true;
                }
                else if (S.FocusMode)
                {
                    ExitFocus(true);
                    e.Handled = true;
                }
            };
            Shell.KeyboardAccelerators.Add(escKa);
        }

        private void CheckRollover()
        {
            bool changed = false;
            var today = StateLogic.TodayKey();
            if (today != _lastDate)
            {
                _lastDate = today;
                changed |= StateLogic.RolloverGoals(S);
            }
            changed |= AutoArchiveIfNeeded();
            if (changed)
            {
                Persist();
                RenderAll();
            }
        }

        /// <summary>到点自动把已完成待办归档；返回状态是否发生变化。</summary>
        private bool AutoArchiveIfNeeded()
        {
            if (!S.AutoArchive) return false;
            var now = DateTime.Now;
            var due = StateLogic.LastArchiveMoment(now, S.ArchiveDay, S.ArchiveTime);
            var key = StateLogic.ArchiveStamp(due);
            if (string.IsNullOrEmpty(S.LastAutoArchive))
            {
                // 首次运行只记录基准时间，不追溯归档
                S.LastAutoArchive = key;
                return false;
            }
            if (string.CompareOrdinal(S.LastAutoArchive, key) >= 0) return false;

            S.LastAutoArchive = key;
            bool any = false;
            foreach (var t in S.Tasks.Where(t => t.Done && !t.Archived))
            {
                t.Archived = true;
                any = true;
            }
            return any;
        }

        /// <summary>手动立即归档所有已完成待办，返回条数。</summary>
        internal int ArchiveDoneNow()
        {
            var done = S.Tasks.Where(t => t.Done && !t.Archived).ToList();
            foreach (var t in done)
            {
                t.Archived = true;
                if (t.DoneAt == 0) t.DoneAt = StateLogic.NowMs();
            }
            S.LastAutoArchive = StateLogic.ArchiveStamp(
                StateLogic.LastArchiveMoment(DateTime.Now, S.ArchiveDay, S.ArchiveTime));
            if (done.Count > 0) Persist();
            return done.Count;
        }

        /* ---------------- 顶栏 / 布局 ---------------- */

        private bool _lockHover;

        /// <summary>锁定开关按钮：解锁态显示「锁定」，锁定态显示「解锁」；悬停时底色加深一档。</summary>
        private void ApplyLockVisual()
        {
            if (LockBtn == null) return;

            // 锁定态不提供任何新增入口：隐藏「添加待办」输入条
            if (AddHost != null)
                AddHost.Visibility = S.Locked ? Visibility.Collapsed : Visibility.Visible;

            if (S.Locked)
            {
                LockBtn.Background = Ui.B(_lockHover ? Theme.Blend(P.Accent, P.AccentDeep, 0.45) : P.Accent);
                LockBtn.Foreground = Ui.B(Colors.White);
                LockIcon.Glyph = "\uE72E";
                LockText.Text = "解锁";
                ToolTipService.SetToolTip(LockBtn, "解锁后可编辑、改标签、删除");
            }
            else
            {
                LockBtn.Background = Ui.B(_lockHover ? Theme.Blend(P.Accent, P.AccentSoft, 0.84) : P.AccentSoft);
                LockBtn.Foreground = Ui.B(P.Accent);
                LockIcon.Glyph = "\uE785";
                LockText.Text = "锁定";
                ToolTipService.SetToolTip(LockBtn, "锁定后仅可勾选，防止误改");
            }
        }

        internal void RenderHeader()
        {
            var now = DateTime.Now;
            SubtitleText.Text = $"{now.Month}月{now.Day}日 · {StateLogic.WeekZh(now)}";
            TitleText.Text = "待办清单";

            ApplyLockVisual();
            PinBtn.Foreground = Ui.B(S.TopMost ? P.Accent : P.Muted);
            CompactBtn.Foreground = Ui.B(P.Muted);
            HistoryBtn.Foreground = Ui.B(P.Muted);
            MinBtn.Foreground = Ui.B(P.Muted);
            CloseBtn.Foreground = Ui.B(P.Muted);
            FocusOpacityBtn.Foreground = Ui.B(_translucent ? P.Accent : P.Muted);
            FocusOpacityBtn.Background = Ui.B(_translucent ? P.AccentSoft : Colors.Transparent);
            FocusOpacityText.Text = _translucent ? Math.Round(S.FocusOpacity * 100) + "%" : "透明化";
            FocusExitBtn.Foreground = Ui.B(P.Ink2);
        }

        private void RenderLayout()
        {
            bool tabs = S.LayoutMode == "tabs";
            MainTabs.Visibility = tabs ? Visibility.Visible : Visibility.Collapsed;
            if (tabs)
            {
                bool todo = S.ActiveTab != "monitor";
                TodoPane.Visibility = todo ? Visibility.Visible : Visibility.Collapsed;
                MonitorHost.Visibility = todo ? Visibility.Collapsed : Visibility.Visible;
                SplitResizer.Visibility = Visibility.Collapsed;
                TodoRow.Height = todo ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
                MonitorRow.Height = todo ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
                StyleTab(TabTodoBtn, todo, $"待办清单 ({CountFiltered()})");
                StyleTab(TabMonitorBtn, !todo, $"目标与追踪 ({S.Goals.Count + S.Trackers.Count(t => !t.Archived)})");
            }
            else
            {
                TodoPane.Visibility = Visibility.Visible;
                MonitorHost.Visibility = Visibility.Visible;
                SplitResizer.Visibility = S.FocusMode ? Visibility.Collapsed : Visibility.Visible;
                TodoRow.Height = new GridLength(S.SplitRatio, GridUnitType.Star);
                MonitorRow.Height = new GridLength(1 - S.SplitRatio, GridUnitType.Star);
            }

            bool focus = S.FocusMode;
            FocusBar.Visibility = focus ? Visibility.Visible : Visibility.Collapsed;
            FilterHost.Visibility = focus ? Visibility.Collapsed : Visibility.Visible;
            AddHost.Visibility = focus ? Visibility.Collapsed : Visibility.Visible;
            if (focus && S.LayoutMode == "tabs")
            {
                S.ActiveTab = "todo";
                MainTabs.Visibility = Visibility.Collapsed;
                TodoPane.Visibility = Visibility.Visible;
                MonitorHost.Visibility = Visibility.Collapsed;
                TodoRow.Height = new GridLength(1, GridUnitType.Star);
                MonitorRow.Height = new GridLength(0);
            }
            if (focus)
            {
                var tag = S.Tags.FirstOrDefault(t => t.Id == S.Filter);
                FocusTagText.Text = tag?.Name ?? "全部";
                FocusIcon.Foreground = Ui.B(tag != null ? Theme.DotColor(tag.Color) : P.Accent);
            }
        }

        private void StyleTab(Button b, bool active, string text)
        {
            b.Style = (Style)Application.Current.Resources[active ? "SegTabActiveStyle" : "SegTabBtnStyle"];
            b.Background = Ui.B(active ? P.Surface : Colors.Transparent);
            b.BorderThickness = new Thickness(0);
            b.Foreground = Ui.B(active ? P.Accent : P.Ink2);
            b.Content = Ui.T(text, 12, active ? P.Accent : P.Ink2, semi: active);
        }

        private int CountFiltered()
        {
            return S.Tasks.Count(t => !t.Archived && (S.Filter == "all" || t.Tags.Contains(S.Filter)));
        }

        private void RenderFooter()
        {
            var active = S.Tasks.Where(t => !t.Archived).ToList();
            int done = active.Count(t => t.Done);
            int total = active.Count;
            ProgressNum.Text = $"{done} / {total}";
            ProgressNum.Foreground = Ui.B(P.Ink2);
            ProgressLabel.Foreground = Ui.B(P.Muted);
            ProgressBarFill.Background = Ui.B(P.Accent);
            ProgressDoneCol.Width = new GridLength(Math.Max(0.0001, total == 0 ? 0 : (double)done), GridUnitType.Star);
            ProgressRestCol.Width = new GridLength(Math.Max(0.0001, total == 0 ? 1 : (double)(total - done)), GridUnitType.Star);

            bool showClear = !S.Locked && done > 0;
            ClearDoneBtn.Visibility = showClear ? Visibility.Visible : Visibility.Collapsed;
            ClearDoneBtn.Content = "归档已完成";
            ClearDoneBtn.Foreground = Ui.B(P.Accent);

            LockNoteText.Text = S.Locked
                ? "已锁定 · 仅可勾选"
                : "已解锁 · 可编辑 / 管理";
            LockNoteText.Foreground = Ui.B(P.Faint);
            LockNoteIcon.Foreground = Ui.B(P.Faint);
            SettingsBtn.Foreground = Ui.B(P.Muted);
        }

        /* ---------------- 交互 ---------------- */

        private void ToggleLock()
        {
            S.Locked = !S.Locked;
            Persist();
            RenderAll();
            ShowToast(S.Locked ? "已锁定：不可编辑，仅可勾选" : "已解锁：可以编辑待办");
        }

        private void LockBtn_Click(object sender, RoutedEventArgs e) => ToggleLock();

        private void PinBtn_Click(object sender, RoutedEventArgs e)
        {
            S.TopMost = !S.TopMost;
            Native.SetTopMost(_hwnd, S.TopMost);
            Persist();
            RenderHeader();
        }

        private void MinBtn_Click(object sender, RoutedEventArgs e)
        {
            (_app.Presenter as OverlappedPresenter)?.Minimize();
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            if (S.CloseAction == "exit") ExitApp();
            else HideToTray();
        }

        private void CompactBtn_Click(object sender, RoutedEventArgs e) => SetCompact(true);

        private void CompactExpand_Click(object sender, RoutedEventArgs e) => SetCompact(false);

        private void SetCompact(bool on)
        {
            if (_compact == on) return;
            _compact = on;
            LayoutRoot.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            CompactRoot.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on)
            {
                _expandedH = _app.Size.Height / _scale;
                // 横栏：高度锁定在 CompactH，系统层面也不允许上下拉伸
                Native.SetLogicalSizeLimits(_hwnd, 354, CompactH, 620, CompactH);
                SetWindowLogicalSize(S.WinW, CompactH);
            }
            else
            {
                Native.SetLogicalSizeLimits(_hwnd, 354, 480, 620, 920);
                SetWindowLogicalSize(S.WinW, Math.Max(520, _expandedH));
            }
            RenderCompact();
            ApplyRegionNow();
        }

        private void TabTodo_Click(object sender, RoutedEventArgs e)
        {
            S.ActiveTab = "todo";
            Persist();
            RenderLayout();
        }

        private void TabMonitor_Click(object sender, RoutedEventArgs e)
        {
            S.ActiveTab = "monitor";
            Persist();
            RenderLayout();
        }

        private void FocusEntryBtn_Click(object sender, RoutedEventArgs e)
        {
            S.FocusMode = true;
            _translucent = false;
            Persist();
            RenderAll();
        }

        private void FocusExitBtn_Click(object sender, RoutedEventArgs e) => ExitFocus(true);

        internal void ExitFocus(bool render)
        {
            S.FocusMode = false;
            _translucent = false;
            Persist();
            if (render) RenderAll();
        }

        private void FocusOpacityBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!_translucent)
            {
                _translucent = true;
                ApplyTranslucency();
                RenderHeader();
            }
            else
            {
                ShowOpacityFlyout();
            }
        }

        private void ShowOpacityFlyout()
        {
            var flyout = new Flyout
            {
                Placement = FlyoutPlacementMode.BottomEdgeAlignedRight
            };
            var panel = new StackPanel { Width = 218, Spacing = 8 };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = Ui.T("专注透明度", 12, P.Ink2, semi: true);
            var value = Ui.T(Math.Round(S.FocusOpacity * 100) + "%", 12, P.Accent, semi: true);
            Grid.SetColumn(value, 1);
            row.Children.Add(label);
            row.Children.Add(value);

            var slider = new Slider
            {
                Minimum = 40,
                Maximum = 95,
                Value = S.FocusOpacity * 100,
                StepFrequency = 1,
                IsThumbToolTipEnabled = false
            };
            slider.ValueChanged += (s, ev) =>
            {
                S.FocusOpacity = ev.NewValue / 100.0;
                _translucent = true;
                ApplyTranslucency();
                value.Text = Math.Round(ev.NewValue) + "%";
                FocusOpacityText.Text = Math.Round(ev.NewValue) + "%";
                Persist();
            };

            var reset = new Button
            {
                Content = Ui.T("恢复不透明（100%）", 11.5, P.Accent, semi: true),
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };
            reset.Click += (s, ev) =>
            {
                _translucent = false;
                ApplyTranslucency();
                RenderHeader();
                flyout.Hide();
            };

            panel.Children.Add(row);
            panel.Children.Add(slider);
            panel.Children.Add(reset);
            flyout.Content = panel;
            flyout.ShowAt(FocusOpacityBtn);
        }

        internal void ApplyTranslucency()
        {
            bool on = S.FocusMode && _translucent;
            if (on)
            {
                try
                {
                    SystemBackdrop = new DesktopAcrylicBackdrop();
                }
                catch
                {
                    SystemBackdrop = null;
                }
                Shell.Opacity = S.FocusOpacity;
            }
            else
            {
                SystemBackdrop = null;
                Shell.Opacity = 1;
            }
        }

        private void ClearDoneBtn_Click(object sender, RoutedEventArgs e)
        {
            var done = S.Tasks.Where(t => t.Done && !t.Archived).ToList();
            foreach (var t in done)
            {
                t.Archived = true;
                if (t.DoneAt == 0) t.DoneAt = StateLogic.NowMs();
            }
            if (done.Count > 0)
            {
                Persist();
                RenderAll();
                ShowToast($"已归档 {done.Count} 条已完成待办");
            }
        }

        private void SettingsBtn_Click(object sender, RoutedEventArgs e) => OpenPage("settings");

        private void HistoryBtn_Click(object sender, RoutedEventArgs e) => OpenPage("history");

        /* ---------------- 窗口：尺寸 / 拖动 / 缩放 ---------------- */

        // 尺寸限制以"可见内容（客户区）"为口径：窗口外框需额外加上系统边框占用的像素
        private double MinOuterW => 354 + Native.FrameInsetX(_hwnd) / (_scale <= 0 ? 1 : _scale);
        private double MaxOuterW => 620 + Native.FrameInsetX(_hwnd) / (_scale <= 0 ? 1 : _scale);
        private double MinOuterH => 480 + Native.FrameInsetY(_hwnd) / (_scale <= 0 ? 1 : _scale);
        private double MaxOuterH => 920 + Native.FrameInsetY(_hwnd) / (_scale <= 0 ? 1 : _scale);

        private void ApplySizeAndPosition()
        {
            double w = Math.Clamp(S.WinW, MinOuterW, MaxOuterW);
            double h = Math.Clamp(S.WinH, MinOuterH, MaxOuterH);
            _expandedH = h;
            if (S.WinX < 0 || S.WinY < 0)
            {
                var area = DisplayArea.GetFromWindowId(_app.Id, DisplayAreaFallback.Primary);
                int px = area.WorkArea.X + area.WorkArea.Width - (int)Math.Round(w * _scale) - 24;
                int py = area.WorkArea.Y + 48;
                _app.MoveAndResize(new RectInt32(px, py, (int)Math.Round(w * _scale), (int)Math.Round(h * _scale)));
            }
            else
            {
                _app.MoveAndResize(new RectInt32((int)Math.Round(S.WinX * _scale), (int)Math.Round(S.WinY * _scale),
                    (int)Math.Round(w * _scale), (int)Math.Round(h * _scale)));
            }
            S.WinW = w;
            S.WinH = h;
        }

        private void SaveBounds()
        {
            if (_scale <= 0) return;
            S.WinW = Math.Clamp(_app.Size.Width / _scale, MinOuterW, MaxOuterW);
            S.WinH = Math.Clamp((_compact ? _expandedH : _app.Size.Height / _scale), MinOuterH, MaxOuterH);
            S.WinX = _app.Position.X / _scale;
            S.WinY = _app.Position.Y / _scale;
        }

        private void SetWindowLogicalSize(double w, double h)
        {
            _app.MoveAndResize(new RectInt32(_app.Position.X, _app.Position.Y,
                (int)Math.Round(w * _scale), (int)Math.Round(h * _scale)));
            if (!_compact)
            {
                _expandedH = h;
                S.WinH = h;
            }
            S.WinW = w;
            ApplyRegionNow();
        }

        private void ApplyRegionNow()
        {
            Native.ApplyRegion(_hwnd, _app.Size.Width, _app.Size.Height, 16, _scale);
        }

        private bool _clamping;

        /// <summary>兜底：任何原因导致窗口越界，都强行拉回 354–620 × 480–920（客户区逻辑像素）。</summary>
        private void ClampToSizeLimits()
        {
            if (_clamping || _scale <= 0) return;
            int fx = Native.FrameInsetX(_hwnd), fy = Native.FrameInsetY(_hwnd);
            int minW = (int)Math.Round(354 * _scale) + fx;
            int minH = (int)Math.Round((_compact ? CompactH : 480) * _scale) + fy;
            int maxW = (int)Math.Round(620 * _scale) + fx;
            int maxH = (int)Math.Round((_compact ? CompactH : 920) * _scale) + fy;
            var sz = _app.Size;
            int w = Math.Clamp(sz.Width, minW, maxW);
            int h = Math.Clamp(sz.Height, minH, maxH);
            if (w == sz.Width && h == sz.Height) return;
            _clamping = true;
            try
            {
                _app.MoveAndResize(new RectInt32(_app.Position.X, _app.Position.Y, w, h));
            }
            finally
            {
                _clamping = false;
            }
        }

        private void HookDrag(UIElement el, bool handledEventsToo = false)
        {
            if (handledEventsToo)
            {
                // 横栏的空白区在 ScrollViewer 里，Pressed 会被它标记为已处理，
                // 只有 handledEventsToo 才能收到，否则整条横栏拖不动
                el.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(DragArea_PointerPressed), true);
                el.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(DragArea_PointerMoved), true);
                el.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(DragArea_PointerReleased), true);
                el.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((s, e) => _dragging = false), true);
                return;
            }
            el.PointerPressed += DragArea_PointerPressed;
            el.PointerMoved += DragArea_PointerMoved;
            el.PointerReleased += DragArea_PointerReleased;
            el.PointerCaptureLost += (s, e) => _dragging = false;
        }

        private void DragArea_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed) return;
            // 横栏里没有标题栏，整条空白处（含数字区域的 ScrollViewer）都要能拖
            bool compactHost = ReferenceEquals(sender, CompactRoot);
            if (IsInsideInteractive(e.OriginalSource as DependencyObject, compactHost)) return;
            e.Handled = true;
            Native.GetCursorPos(out _dragOrigin);
            _dragRect = new RectInt32(_app.Position.X, _app.Position.Y, _app.Size.Width, _app.Size.Height);
            _dragging = true;
            (sender as UIElement)?.CapturePointer(e.Pointer);
        }

        private void DragArea_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_dragging) return;
            Native.GetCursorPos(out var p);
            // 用物理像素直接 SetWindowPos，避免 AppWindow.Move 的异步延迟造成拖影/掉帧
            Native.SetWindowPos(_hwnd, IntPtr.Zero,
                _dragRect.X + (p.X - _dragOrigin.X),
                _dragRect.Y + (p.Y - _dragOrigin.Y),
                0, 0, Native.SWP_NOMOVE_NOSIZE_MOVEONLY);
            e.Handled = true;
        }

        private void DragArea_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            (sender as UIElement)?.ReleasePointerCapture(e.Pointer);
            SaveBounds();
            Persist();
        }

        private bool IsInsideInteractive(DependencyObject node, bool allowScroll = false)
        {
            while (node != null)
            {
                if (node is Button || node is TextBox) return true;
                // 带 noDrag 标记的小胶囊自己处理点击（勾选待办），不能被当成拖动区
                if (node is FrameworkElement fe && (fe.Tag as string) == "noDrag") return true;
                if (!allowScroll && node is ScrollViewer) return true;
                // 到达窗口内容根就停下：根节点之上的外层 ScrollViewer 不算交互区，
                // 否则顶栏里的文字永远被判为「在可交互控件内」，窗口拖不动
                if (ReferenceEquals(node, CompactRoot)) return false;
                if (ReferenceEquals(node, LayoutRoot)) return false;
                node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node);
            }
            return false;
        }

        private void BuildResizeHandles()
        {
            void Add(string edge, HorizontalAlignment h, VerticalAlignment v, double width, double height, double mt = 0, double mb = 0, double ml = 0, double mr = 0)
            {
                var b = new Border
                {
                    Background = new SolidColorBrush(Colors.Transparent),
                    HorizontalAlignment = h,
                    VerticalAlignment = v,
                    Width = width,
                    Height = height,
                    Margin = new Thickness(ml, mt, mr, mb),
                    Tag = edge
                };
                b.PointerPressed += Resize_PointerPressed;
                b.PointerMoved += Resize_PointerMoved;
                b.PointerReleased += Resize_PointerReleased;
                b.PointerCaptureLost += (s, e) =>
                {
                    if (_resizeEdge == edge) _resizeEdge = null;
                };
                Shell.Children.Add(b);
            }

            const double t = 6;
            Add("n", HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, t);
            Add("s", HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, t);
            Add("w", HorizontalAlignment.Left, VerticalAlignment.Stretch, t, double.NaN);
            Add("e", HorizontalAlignment.Right, VerticalAlignment.Stretch, t, double.NaN);
            Add("nw", HorizontalAlignment.Left, VerticalAlignment.Top, t, t);
            Add("ne", HorizontalAlignment.Right, VerticalAlignment.Top, t, t);
            Add("sw", HorizontalAlignment.Left, VerticalAlignment.Bottom, t, t);
            Add("se", HorizontalAlignment.Right, VerticalAlignment.Bottom, t, t);
        }

        private void Resize_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed) return;
            if (!(sender is Border b)) return;
            var edge = b.Tag as string;
            // 横栏（compact）高度固定，不允许上下拉伸
            if (_compact && (edge.Contains("n") || edge.Contains("s"))) return;
            _resizeEdge = edge;
            Native.GetCursorPos(out _rsOrigin);
            _rsRect = new RectInt32(_app.Position.X, _app.Position.Y, _app.Size.Width, _app.Size.Height);
            _rsCapture = b;
            b.CapturePointer(e.Pointer);
            e.Handled = true;
        }

        private void Resize_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_resizeEdge == null) return;
            Native.GetCursorPos(out var p);
            int dx = p.X - _rsOrigin.X;
            int dy = p.Y - _rsOrigin.Y;
            int x = _rsRect.X, y = _rsRect.Y, w = _rsRect.Width, h = _rsRect.Height;
            int fx = Native.FrameInsetX(_hwnd);
            int fy = Native.FrameInsetY(_hwnd);
            int minW = (int)Math.Round(354 * _scale) + fx;
            int minH = (int)Math.Round((_compact ? CompactH : 480) * _scale) + fy;
            if (_compact)
            {
                // 横栏高度锁定：只有宽度可拖
                h = (int)Math.Round(CompactH * _scale) + fy;
                y = _rsRect.Y;
            }

            if (_resizeEdge.Contains("e")) w = _rsRect.Width + dx;
            if (_resizeEdge.Contains("w"))
            {
                w = _rsRect.Width - dx;
                x = _rsRect.X + dx;
                if (w < minW)
                {
                    x = _rsRect.X + _rsRect.Width - minW;
                    w = minW;
                }
            }
            if (_resizeEdge.Contains("s")) h = _rsRect.Height + dy;
            if (_resizeEdge.Contains("n"))
            {
                h = _rsRect.Height - dy;
                y = _rsRect.Y + dy;
                if (h < minH)
                {
                    y = _rsRect.Y + _rsRect.Height - minH;
                    h = minH;
                }
            }
            w = Math.Max(minW, w);
            h = Math.Max(minH, h);
            w = Math.Min((int)Math.Round(620 * _scale) + fx, w);
            h = Math.Min((int)Math.Round(920 * _scale) + fy, h);
            _app.MoveAndResize(new RectInt32(x, y, w, h));
            ApplyRegionNow();
        }

        private void Resize_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_resizeEdge == null) return;
            _resizeEdge = null;
            _rsCapture?.ReleasePointerCapture(e.Pointer);
            SaveBounds();
            Persist();
            RenderLayout();
        }

        /* ---------------- 分栏拖拽 ---------------- */

        private void SplitResizer_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed) return;
            SplitResizer.CapturePointer(e.Pointer);
            _rsOrigin = default;
            Native.GetCursorPos(out _rsOrigin);
            _rsRect = new RectInt32(_app.Position.X, _app.Position.Y, _app.Size.Width, _app.Size.Height);
            _resizeEdge = "split";
            e.Handled = true;
        }

        private void SplitResizer_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_resizeEdge != "split") return;
            Native.GetCursorPos(out var p);
            double totalH = Shell.ActualHeight;
            double topOffset = TodoPane.TransformToVisual(Shell).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
            double avail = totalH - topOffset - Footer.ActualHeight;
            if (avail <= 0) return;
            var pt = e.GetCurrentPoint(Shell).Position;
            double ratio = (pt.Y - topOffset) / avail;
            S.SplitRatio = Math.Clamp(ratio, 0.25, 0.72);
            TodoRow.Height = new GridLength(S.SplitRatio, GridUnitType.Star);
            MonitorRow.Height = new GridLength(1 - S.SplitRatio, GridUnitType.Star);
        }

        private void SplitResizer_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_resizeEdge != "split") return;
            _resizeEdge = null;
            SplitResizer.ReleasePointerCapture(e.Pointer);
            Persist();
        }

        private void SplitResizer_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
        {
            S.SplitRatio = 0.38;
            Persist();
            RenderLayout();
        }

        /* ---------------- 横栏 ---------------- */

        internal void RenderCompact()
        {
            CompactContent.Children.Clear();
            if (S.CompactPin == "goals" && S.Goals.Count > 0)
            {
                foreach (var g in S.Goals)
                {
                    CompactContent.Children.Add(CompactGoal(g));
                }
            }
            else if (S.CompactPin == "trackers" && S.Trackers.Any(t => !t.Archived))
            {
                foreach (var t in S.Trackers.Where(t => !t.Archived))
                {
                    var day = StateLogic.TrackerDay(t);
                    bool paused = t.Mode != "down" && t.Status == "paused";
                    var pill = Ui.Box(new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        Children =
                        {
                            Ui.T(t.Name, 12, P.Ink2, semi: true),
                            Ui.T(t.Mode == "down" ? $"{Math.Max(0, t.TargetDays - day + 1)} 天后" : $"Day {day}" + (paused ? " · 暂停" : ""), 12, paused ? P.Muted : P.Accent, semi: true)
                        }
                    }, 9, P.Surface, P.Line, 9);
                    CompactContent.Children.Add(pill);
                }
            }
            else if (S.CompactPin == "todo")
            {
                var first = S.Tasks.FirstOrDefault(t => !t.Archived && !t.Done);
                int left = S.Tasks.Count(t => !t.Archived && !t.Done);
                var circle = new Border
                {
                    Width = 20,
                    Height = 20,
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1.8),
                    BorderBrush = Ui.B(Theme.WithAlpha(P.Accent, 0.55)),
                    Background = Ui.B(Colors.Transparent)
                };
                var content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        circle,
                        Ui.T(first?.Title ?? "暂无待办", 12.5, P.Ink2, semi: true),
                        Ui.T($"剩 {left}", 11, P.Muted)
                    }
                };
                var pill = Ui.Box(content, 9, P.Surface, P.Line, 8);
                pill.Padding = new Thickness(9, 5, 9, 5);
                pill.Tag = "noDrag";
                if (first != null)
                {
                    pill.PointerPressed += (s, e) =>
                    {
                        ToggleTask(first);
                        e.Handled = true;
                    };
                }
                CompactContent.Children.Add(pill);
            }
            else
            {
                int open = S.Tasks.Count(t => !t.Archived && !t.Done);
                int done = S.Tasks.Count(t => !t.Archived && t.Done);
                // 数字走 Segoe UI Variable：雅黑在小字号加粗时笔画发毛，数字换成几何无衬线更干净
                var openNum = Ui.T(open.ToString(), 16, P.Accent, bold: true);
                openNum.FontFamily = new FontFamily(NumFont);
                var doneNum = Ui.T(done.ToString(), 16, Theme.Hex("#0E9384"), bold: true);
                doneNum.FontFamily = new FontFamily(NumFont);
                var panel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        openNum,
                        Ui.T("未完成", 11.5, P.Muted),
                        Ui.T("·", 11, P.Faint),
                        doneNum,
                        Ui.T("已完成", 11.5, P.Muted)
                    }
                };
                CompactContent.Children.Add(panel);
            }
        }

        private Border CompactGoal(Goal g)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = Ui.B(Theme.DotColor(g.Color)),
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(Ui.T(g.Label, 12, P.Ink2, semi: true));
            row.Children.Add(Ui.T($"{g.Count}/{g.Target}", 12, g.Count >= g.Target ? Theme.Hex("#0E9384") : P.Accent, semi: true));
            var plus = new Button
            {
                Style = (Style)Application.Current.Resources["PrimaryBtnStyle"],
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(0),
                Content = Ui.T("+", 13, Colors.White, semi: true)
            };
            plus.Click += (s, e) =>
            {
                BumpGoal(g, 1);
            };
            row.Children.Add(plus);
            var border = Ui.Box(row, 9, P.Surface, P.Line, 7);
            border.Padding = new Thickness(8, 3, 5, 3);
            return border;
        }
    }
}



