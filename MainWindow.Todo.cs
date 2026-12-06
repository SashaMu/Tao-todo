using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.Foundation;
using TextDecorations = Windows.UI.Text.TextDecorations;

namespace TaoTodo
{
    public sealed partial class MainWindow
    {
        private void RenderFilters()
        {
            FilterChips.Children.Clear();
            int total = S.Tasks.Count(t => !t.Archived);
            FilterChips.Children.Add(FilterChip("all", "全部", total, null));

            foreach (var tag in S.Tags)
            {
                int count = S.Tasks.Count(t => !t.Archived && t.Tags.Contains(tag.Id));
                FilterChips.Children.Add(FilterChip(tag.Id, tag.Name, count, tag));
            }

            var add = new Button
            {
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Width = 34,
                Height = 32,
                Padding = new Thickness(0),
                Background = Ui.B(P.Surface),
                BorderBrush = Ui.B(P.Line),
                Foreground = Ui.B(P.Muted),
                Content = Ui.I("\uE710", 10, P.Muted),
                CornerRadius = new CornerRadius(9)
            };
            add.Click += (s, e) => ShowTagManager();
            if (!S.Locked) FilterChips.Children.Add(add);

            PinTodoSecBtn.Foreground = Ui.B(S.CompactPin == "todo" ? P.Accent : P.Muted);
            PinTodoSecBtn.Background = Ui.B(S.CompactPin == "todo" ? P.AccentSoft : Colors.Transparent);
            FocusEntryBtn.Foreground = Ui.B(P.Ink2);
            FocusEntryBtn.Background = Ui.B(P.Surface);
            FocusEntryBtn.BorderBrush = Ui.B(P.Line);
        }

        private Button FilterChip(string id, string name, int count, TagItem tag)
        {
            bool active = S.Filter == id;
            Color fg = active ? P.Accent : (tag != null ? TagFg(tag.Color) : P.Ink2);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(Ui.T(name, 11.3, fg, semi: true));
            var countBg = active ? Theme.WithAlpha(P.Accent, 0.16) : P.SurfacePill;
            row.Children.Add(Ui.Pill(count.ToString(), active ? P.Accent : P.Muted, countBg, 9.5, 5));

            var b = new Button
            {
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Content = row,
                Height = 32,
                Background = Ui.B(active ? P.AccentSoft : P.Surface),
                BorderBrush = Ui.B(active ? P.AccentLine : P.Line),
                CornerRadius = new CornerRadius(9)
            };
            b.Click += (s, e) =>
            {
                S.Filter = id;
                if (id != "all") S.AddTag = id;
                Persist();
                RenderFilters();
                RenderTodos();
                RenderLayout();
            };
            return b;
        }

        private void RenderAddBar()
        {
            // 锁定态不显示输入条（与锁定语义一致：不可新增/编辑）
            AddHost.Visibility = S.Locked ? Visibility.Collapsed : Visibility.Visible;
            var tag = S.Tags.FirstOrDefault(t => t.Id == S.AddTag) ?? S.Tags.FirstOrDefault();
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = Ui.B(tag != null ? Theme.DotColor(tag.Color) : P.Accent),
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(Ui.T(tag?.Name ?? "标签", 10.5, P.Muted, semi: true));
            AddTagBtn.Content = row;
            AddTagBtn.Foreground = Ui.B(P.Muted);
            AddTagBtn.Background = Ui.B(Theme.WithAlpha(P.Accent, 0.07));
            AddTagBtn.BorderThickness = new Thickness(0);
            AddTagBtn.CornerRadius = new CornerRadius(8);
            AddTagBtn.Padding = new Thickness(8, 3, 8, 3);
            AddTagBtn.VerticalAlignment = VerticalAlignment.Center;
            AddPlusIcon.Foreground = Ui.B(P.Accent);
            AddBar.BorderBrush = Ui.B(P.Line);
            AddBar.Background = Ui.B(P.Surface);
        }

        private void AddTagBtn_Click(object sender, RoutedEventArgs e)
        {
            var flyout = new Flyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
            var panel = new StackPanel { Width = 180, Spacing = 2 };
            panel.Children.Add(Ui.T("选择标签", 11, P.Muted, semi: true));
            foreach (var tag in S.Tags)
            {
                var item = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Height = 32,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(8, 0, 8, 0),
                    Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 7,
                        Children =
                        {
                            new Border
                            {
                                Width = 7, Height = 7, CornerRadius = new CornerRadius(4),
                                Background = Ui.B(Theme.DotColor(tag.Color)), VerticalAlignment = VerticalAlignment.Center
                            },
                            Ui.T(tag.Name, 12, tag.Id == S.AddTag ? P.Accent : P.Ink2, semi: tag.Id == S.AddTag)
                        }
                    }
                };
                item.Click += (s, ev) =>
                {
                    S.AddTag = tag.Id;
                    Persist();
                    RenderAddBar();
                    flyout.Hide();
                };
                panel.Children.Add(item);
            }
            var manage = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Height = 30,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 0, 8, 0),
                Content = Ui.T("＋ 管理标签", 11.5, P.Accent, semi: true)
            };
            manage.Click += (s, ev) =>
            {
                flyout.Hide();
                ShowTagManager();
            };
            panel.Children.Add(new Border { Height = 1, Background = Ui.B(P.Line), Margin = new Thickness(2, 4, 2, 4) });
            panel.Children.Add(manage);
            flyout.Content = panel;
            flyout.ShowAt(AddTagBtn);
        }

        private void RenderTodos()
        {
            TodoList.Children.Clear();
            var items = S.Tasks.Where(t => !t.Archived)
                .Where(t => S.Filter == "all" || t.Tags.Contains(S.Filter))
                .Where(t => !S.FocusMode || !t.Done)
                .ToList();

            var open = items.Where(t => !t.Done).ToList();
            var done = S.ShowDone
                ? items.Where(t => t.Done).OrderByDescending(t => t.DoneAt).ToList()
                : new List<TodoTask>();

            if (open.Count == 0 && done.Count == 0)
            {
                var empty = new StackPanel { Spacing = 8, Margin = new Thickness(0, 34, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                empty.Children.Add(Ui.I("\uE762", 30, Theme.WithAlpha(P.Faint, 0.9)));
                empty.Children.Add(Ui.T(S.FocusMode ? "这个标签下暂时没有未完成待办" : "还没有待办，添加第一条吧", 12, P.Faint));
                TodoList.Children.Add(empty);
                return;
            }

            foreach (var task in open)
            {
                TodoList.Children.Add(BuildTaskBlock(task));
            }

            if (done.Count > 0)
            {
                TodoList.Children.Add(BuildDoneHeader(done.Count));
                if (!_doneCollapsed)
                {
                    foreach (var task in done)
                    {
                        TodoList.Children.Add(BuildTaskBlock(task));
                    }
                }
            }
        }

        private bool _doneCollapsed;

        private UIElement BuildDoneHeader(int count)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(Ui.T("已完成", 10.5, P.Muted, semi: true));
            panel.Children.Add(Ui.Pill(count.ToString(), P.Muted, P.SurfacePill, 9.5, 5));
            panel.Children.Add(Ui.I(_doneCollapsed ? "\uE70D" : "\uE70E", 8, P.Faint));

            var btn = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(6, 0, 6, 0),
                Height = 28,
                Margin = new Thickness(0, 4, 0, 2),
                Background = Ui.B(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = panel
            };
            btn.Click += (s, e) =>
            {
                _doneCollapsed = !_doneCollapsed;
                RenderTodos();
            };
            return btn;
        }

        /// <summary>矢量绘制勾选圆：Ellipse + 折线 Path，边缘按像素抗锯齿渲染，避免 Border 圆角出现锯齿。</summary>
        private UIElement CheckCircle(bool done, Color accent, double size)
        {
            var host = new Grid { Width = size, Height = size };

            host.Children.Add(new Ellipse
            {
                Width = size,
                Height = size,
                StrokeThickness = 1.6,
                Stroke = Ui.B(done ? accent : Theme.WithAlpha(P.Faint, 0.85)),
                Fill = Ui.B(done ? accent : Colors.Transparent),
                StrokeLineJoin = PenLineJoin.Round
            });

            if (done)
            {
                var figure = new PathFigure
                {
                    StartPoint = new Point(size * 0.27, size * 0.52),
                    IsClosed = false,
                    IsFilled = false
                };
                figure.Segments.Add(new LineSegment { Point = new Point(size * 0.43, size * 0.68) });
                figure.Segments.Add(new LineSegment { Point = new Point(size * 0.74, size * 0.34) });

                var geometry = new PathGeometry();
                geometry.Figures.Add(figure);

                host.Children.Add(new Path
                {
                    Data = geometry,
                    Stroke = Ui.B(Colors.White),
                    StrokeThickness = Math.Max(1.5, size * 0.10),
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round
                });
            }

            return host;
        }

        private UIElement BuildTaskBlock(TodoTask task)
        {
            var block = new StackPanel { Spacing = 0 };
            bool done = task.Done;
            var row = new Grid { Padding = new Thickness(3, 4, 3, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 勾选圆点
            var circle = CheckCircle(done, P.Accent, 19);
            var checkBtn = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Width = 22,
                Height = 26,
                Padding = new Thickness(0),
                Content = circle,
                Background = Ui.B(Colors.Transparent),
                CornerRadius = new CornerRadius(8),
                VerticalAlignment = VerticalAlignment.Top
            };
            ToolTipService.SetToolTip(checkBtn, "标记完成");
            checkBtn.Click += (s, e) => ToggleTask(task);
            Grid.SetColumn(checkBtn, 0);
            row.Children.Add(checkBtn);

            // 文本
            var textCol = new StackPanel { Spacing = 3, Margin = new Thickness(6, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            var titleRow = new Grid();
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = Ui.T(task.Title, 12.5 * _fs, done ? P.Faint : P.Ink, semi: true);
            title.TextWrapping = TextWrapping.NoWrap;
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.TextAlignment = TextAlignment.Left;
            title.MaxLines = 1;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.MaxWidth = 190 * _fs;
            titleRow.Children.Add(title);

            // 有子项时：单击名称展开 / 收起子项列表
            if (task.Subs.Count > 0)
            {
                title.Tapped += (s, e) =>
                {
                    ToggleExpanded(task.Id);
                    e.Handled = true;
                };
                textCol.Tapped += (s, e) =>
                {
                    ToggleExpanded(task.Id);
                    e.Handled = true;
                };
                ToolTipService.SetToolTip(title, IsExpanded(task.Id) ? "点击收起子项" : "点击展开子项");
            }

            StackPanel tagRow = null;
            if (task.Tags.Count > 0)
            {
                tagRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                foreach (var id in task.Tags.Take(2))
                {
                    var tag = S.Tags.FirstOrDefault(t => t.Id == id);
                    if (tag != null) tagRow.Children.Add(TagPill(tag));
                }
                Grid.SetColumn(tagRow, 1);
                titleRow.Children.Add(tagRow);
            }
            // 名称与标签都靠左排；空间不够时优先压缩名称，标签不被裁掉
            // reserve = 右侧为操作条让出的宽度（静止时 4）
            void ApplyTitleReserve(double reserve)
            {
                double avail = textCol.ActualWidth > 8
                    ? textCol.ActualWidth
                    : row.ActualWidth - checkBtn.ActualWidth - 12 - reserve;
                double tagW = 0;
                foreach (var c in titleRow.Children)
                    if (c is FrameworkElement fe && !ReferenceEquals(c, title) && fe.Visibility == Visibility.Visible)
                        tagW += fe.ActualWidth + 6;
                double want = Math.Max(24, Math.Min(190 * _fs, avail - tagW - 2));
                if (Math.Abs(title.MaxWidth - want) > 0.5) title.MaxWidth = want;
            }
            titleRow.Loaded += (s, e) => ApplyTitleReserve(textCol.Margin.Right);
            textCol.SizeChanged += (s, e) => ApplyTitleReserve(textCol.Margin.Right);
            textCol.Children.Add(titleRow);

            // 日期小字：只显示待办自己设置的截止日期（不拿创建日期冒充）
            // 无日期时保留同高空位，保证所有待办行柱体高度一致
            var metaRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Background = Ui.B(Colors.Transparent), Height = 14 * _fs };
            if (!string.IsNullOrEmpty(task.Due))
            {
                var overdue = !done && StateLogic.IsOverdue(task.Due);
                metaRow.Children.Add(Ui.I("\uE823", 9, overdue ? Theme.Hex("#E5484D") : P.Faint));
                metaRow.Children.Add(Ui.T(StateLogic.DueLabel(task.Due), 9.8, overdue ? Theme.Hex("#E5484D") : P.Muted));
                metaRow.Tapped += (s, e) => { e.Handled = true; ShowTaskMenu(task, metaRow); };
                ToolTipService.SetToolTip(metaRow, "修改截止日期");
            }
            textCol.Children.Add(metaRow);

            // 图片缩略图
            if (task.Images != null && task.Images.Count > 0)
            {
                var imgRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 2, 0, 0) };
                foreach (var name in task.Images.ToList())
                {
                    imgRow.Children.Add(BuildThumb(task, name));
                }
                textCol.Children.Add(imgRow);
            }
            Grid.SetColumn(textCol, 1);
            row.Children.Add(textCol);

            // 子任务进度 / 添加子步骤
            Button badgeBtn = null;
            if (task.Subs.Count > 0)
            {
                int subDone = task.Subs.Count(x => x.Done);
                bool all = subDone == task.Subs.Count;
                bool expanded = IsExpanded(task.Id);
                var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
                badgeRow.Children.Add(Ui.T($"{subDone}/{task.Subs.Count}", 9.8, all ? Theme.Hex("#0E9384") : P.Accent, semi: true));
                badgeRow.Children.Add(Ui.I(expanded ? "\uE70E" : "\uE70D", 8, all ? Theme.Hex("#0E9384") : P.Accent));
                var badge = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Content = badgeRow,
                    Padding = new Thickness(8, 3, 7, 3),
                    Background = Ui.B(all ? Theme.WithAlpha(Theme.Hex("#0E9384"), 0.12) : P.AccentSoft),
                    CornerRadius = new CornerRadius(7),
                    BorderThickness = new Thickness(0),
                    Height = 22,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -1, 0, 0)
                };
                badge.Click += (s, e) => ToggleExpanded(task.Id);
                Grid.SetColumn(badge, 2);
                row.Children.Add(badge);
                badgeBtn = badge;
            }

            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = Ui.B(Colors.Transparent),
                Child = row
            };
            rowBorder.DoubleTapped += (s, e) =>
            {
                e.Handled = true;
                // 有子项的行：双击不再弹编辑器（单击已用于展开/收起），编辑走操作条「编辑」
                if (task.Subs.Count > 0) return;
                _ = ShowTaskEditor(task);
            };

            // 悬停操作条（浮在行右侧，不占布局宽度）
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 0,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 1, 4, 0),
                Opacity = 0,
                IsHitTestVisible = false,
                // 卡片底色 = 行悬停底色（不透明合成，避免叠加后比选中行更深）
                Background = Ui.B(Theme.Blend(P.Accent, P.Dark ? P.Surface2 : P.Surface, P.Dark ? 0.84 : 0.915)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(2, 0, 2, 0)
            };
            actions.Children.Add(RowAction("\uE91B", "添加图片", () => _ = AddImage(task), P.Muted));
            if (!done)
            {
                actions.Children.Add(RowAction("\uE710", "添加子项", () => _ = AddSubTask(task), P.Muted));
            }
            actions.Children.Add(RowAction("\uE70F", "编辑", () => _ = ShowTaskEditor(task), P.Muted));
            actions.Children.Add(RowAction("\uE7B8", "归档到回顾", () => ArchiveTask(task), P.Muted));
            actions.Children.Add(RowAction("\uE74D", "删除", () => DeleteTask(task), Theme.Hex("#E5484D")));

            var host = new Grid();
            host.Background = Ui.B(Colors.Transparent); // 需要命中测试，让整块（含浮层）统一接管指针事件
            host.Children.Add(rowBorder);

            // 给操作条预留右侧空间由 actions.Loaded 按实测宽度计算（见下）

            // 锁定态：不提供任何编辑入口（图片/子项/编辑/归档/删除全部隐藏）
            if (S.Locked)
            {
                block.Children.Add(host);
            }
            else
            {
                host.Children.Add(actions);
                // 有子项角标时，操作条整体左移让开，避免盖住「1/2」
                actions.Loaded += (s, e) =>
                {
                    double bw = actions.ActualWidth > 0 ? actions.ActualWidth : 114;
                    if (badgeBtn != null)
                        actions.Margin = new Thickness(0, 1, badgeBtn.ActualWidth + 9, 0);
                };
                if (Environment.GetEnvironmentVariable("TAOTODO_HOVERALL") == "1")
                {
                    actions.Opacity = 1;
                    actions.IsHitTestVisible = true;
                }
                // 指针事件挂在 host（父级）而不是 rowBorder：鼠标移到浮层按钮上仍属于 host，
                // 不会触发 PointerExited，避免按钮闪烁
                host.PointerEntered += (s, e) =>
                {
                    if (!done) rowBorder.Background = Ui.B(Theme.WithAlpha(P.Accent, P.Dark ? 0.16 : 0.085));
                    // 有子项进度角标时，操作条左移让开，避免盖住「1/2」
                    double gap = badgeBtn != null ? badgeBtn.ActualWidth + 9 : 4;
                    actions.Margin = new Thickness(0, 1, gap, 0);
                    // 悬停时才为操作条让出文字空间，静态时标题保持完整可读
                    double bw = actions.ActualWidth > 0 ? actions.ActualWidth : 114;
                    // 文字列本身已止于角标左缘，这里只需让出「操作条宽度 + 与角标的间隙」
                    double reserve = 4 + bw + (badgeBtn != null ? 9 : 4);
                    // 悬停时为操作条腾位置：先让标签暂时隐藏，名称尽量保持完整
                    if (tagRow != null) tagRow.Visibility = Visibility.Collapsed;
                    textCol.Margin = new Thickness(6, 0, reserve, 0);
                    ApplyTitleReserve(reserve);
                    // 布局跑完后再按真实宽度算一次（标签刚隐藏时 ActualWidth 还是旧值）
                    DispatcherQueue.TryEnqueue(() => ApplyTitleReserve(reserve));
                    actions.Opacity = 1;
                    actions.IsHitTestVisible = true;
                };
                host.PointerExited += (s, e) =>
                {
                    if (!done) rowBorder.Background = Ui.B(Colors.Transparent);
                    if (tagRow != null) tagRow.Visibility = Visibility.Visible;
                    textCol.Margin = new Thickness(6, 0, 4, 0);
                    ApplyTitleReserve(4);
                    actions.Opacity = 0;
                    actions.IsHitTestVisible = false;
                };
                block.Children.Add(host);
            }

            // 子任务
            if (task.Subs.Count > 0 && IsExpanded(task.Id))
            {
                var subs = new StackPanel { Spacing = 1 };
                foreach (var sub in task.Subs)
                {
                    subs.Children.Add(BuildSubRow(task, sub));
                }
                if (!S.Locked)
                {
                    var addSub = new Button
                    {
                        Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                        Height = 26,
                        Padding = new Thickness(6, 0, 6, 0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Content = new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 5,
                            Children = { Ui.I("\uE710", 8, P.Accent), Ui.T("添加子步骤", 10.5, P.Accent) }
                        }
                    };
                    addSub.Click += (s, e) => _ = AddSubTask(task);
                    subs.Children.Add(addSub);
                }
                var branch = new Border
                {
                    Margin = new Thickness(38, 0, 8, 6),
                    Padding = new Thickness(10, 0, 0, 0),
                    BorderBrush = Ui.B(P.Line),
                    BorderThickness = new Thickness(1, 0, 0, 0),
                    Child = subs
                };
                block.Children.Add(branch);
            }

            return block;
        }

        private Button RowAction(string glyph, string tip, Action act, Color color)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Width = 22,
                Height = 24,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
                Background = Ui.B(Colors.Transparent),
                Content = Ui.I(glyph, 11, color)
            };
            ToolTipService.SetToolTip(b, tip);
            b.Click += (s, e) => act();
            return b;
        }

        private static string ImageDir
        {
            get
            {
                var d = System.IO.Path.Combine(Store.Dir, "images");
                System.IO.Directory.CreateDirectory(d);
                return d;
            }
        }

        private UIElement BuildThumb(TodoTask task, string fileName)
        {
            var path = System.IO.Path.Combine(ImageDir, fileName);
            var host = new Grid { Width = 40, Height = 40 };

            var bmp = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            try { bmp.UriSource = new Uri(path); } catch { }
            var frame = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = Ui.B(Theme.WithAlpha(P.Line, 0.9)),
                Background = Ui.B(P.SurfacePill),
                Child = new Image
                {
                    Stretch = Stretch.UniformToFill,
                    Source = bmp
                }
            };
            var clip = new RectangleGeometry { Rect = new Rect(0, 0, 40, 40) };
            frame.Clip = clip;
            ToolTipService.SetToolTip(frame, "点击查看大图");
            frame.Tapped += (s, e) =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
            };
            host.Children.Add(frame);

            var close = new Button
            {
                Width = 16,
                Height = 16,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -4, -4, 0),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(0),
                Background = Ui.B(Theme.WithAlpha(Colors.Black, 0.55)),
                Content = Ui.I("\uE711", 7, Colors.White)
            };
            ToolTipService.SetToolTip(close, "移除图片");
            close.Click += (s, e) =>
            {
                task.Images.Remove(fileName);
                try { System.IO.File.Delete(path); } catch { }
                Persist();
                RenderTodos();
            };
            host.Children.Add(close);
            return host;
        }

        private async Task AddImage(TodoTask task)
        {
            if (S.Locked) { ShowToast("已锁定：解锁后可添加图片"); return; }
            try
            {
                var picker = new Windows.Storage.Pickers.FileOpenPicker();
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.PicturesLibrary;
                picker.FileTypeFilter.Add(".png");
                picker.FileTypeFilter.Add(".jpg");
                picker.FileTypeFilter.Add(".jpeg");
                picker.FileTypeFilter.Add(".gif");
                picker.FileTypeFilter.Add(".bmp");
                picker.FileTypeFilter.Add(".webp");
                var file = await picker.PickSingleFileAsync();
                if (file == null) return;

                var ext = System.IO.Path.GetExtension(file.Name);
                var name = Guid.NewGuid().ToString("N") + ext;
                System.IO.File.Copy(file.Path, System.IO.Path.Combine(ImageDir, name), true);
                task.Images.Add(name);
                Persist();
                RenderTodos();
            }
            catch (Exception ex)
            {
                ShowToast("添加图片失败：" + ex.Message);
            }
        }

        private void ArchiveTask(TodoTask task)
        {
            if (S.Locked) { ShowToast("已锁定：解锁后可归档"); return; }
            // 归档只移出清单，不改完成任务状态：已完成仍是已完成，未完成仍是未完成
            bool wasDone = task.Done;
            task.Archived = true;
            Persist();
            RenderTodos();
            RenderFilters();
            RenderFooter();
            ShowToast(wasDone ? "已归档到回顾" : "已归档到回顾（仍未完成）");
        }

        private void DeleteTask(TodoTask task)
        {
            if (S.Locked)
            {
                ShowToast("已锁定：解锁后可删除");
                return;
            }
            S.Tasks.Remove(task);
            Persist();
            RenderTodos();
            RenderFilters();
            RenderFooter();
            ShowToast("已删除待办");
        }

        private UIElement BuildSubRow(TodoTask parent, SubTask sub)
        {
            var g = new Grid { Padding = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var line = new Border
            {
                Width = 1,
                Background = Ui.B(P.Line),
                Margin = new Thickness(0, 0, 9, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            var circle = CheckCircle(sub.Done, Theme.Hex("#0E9384"), 16);
            var btn = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Width = 24,
                Height = 22,
                Padding = new Thickness(0),
                Content = circle,
                VerticalAlignment = VerticalAlignment.Center
            };
            btn.Click += (s, e) =>
            {
                sub.Done = !sub.Done;
                SyncParentDone(parent);
                Persist();
                RenderTodos();
                RenderFooter();
            };
            g.Children.Add(btn);

            if (_subEditId == sub.Id && !S.Locked)
            {
                var eb = MonInput(sub.Title, 200, 24);
                eb.FontSize = 11.5 * _fs;
                eb.Margin = new Thickness(6, 0, 2, 0);
                Grid.SetColumn(eb, 1);
                bool finished = false;
                void Commit(bool save)
                {
                    if (finished) return;
                    finished = true;
                    if (save)
                    {
                        var v = eb.Text?.Trim();
                        if (!string.IsNullOrEmpty(v)) sub.Title = v;
                    }
                    _subEditId = null;
                    Persist();
                    RenderTodos();
                }
                eb.KeyDown += (s, e) =>
                {
                    if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; Commit(true); }
                    else if (e.Key == Windows.System.VirtualKey.Escape) { e.Handled = true; Commit(false); }
                };
                eb.LostFocus += (s, e) => Commit(true);
                eb.Loaded += (s, e) =>
                {
                    eb.Focus(FocusState.Programmatic);
                    eb.SelectionStart = eb.Text.Length;
                };
                g.Children.Add(eb);
            }
            else
            {
                var t = Ui.T(sub.Title, 11.5 * _fs, sub.Done ? P.Faint : P.Ink2);
                if (sub.Done) t.TextDecorations = TextDecorations.Strikethrough;
                t.Margin = new Thickness(7, 0, 0, 0);
                t.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(t, 1);
                // 单击名称即进入编辑（锁定态提示）
                var hit = new Border
                {
                    Background = Ui.B(Colors.Transparent),
                    Padding = new Thickness(0, 2, 0, 2),
                    Child = t
                };
                hit.Tapped += (s, e) =>
                {
                    e.Handled = true;
                    if (S.Locked) { ShowToast("已锁定：解锁后可编辑"); return; }
                    _subEditId = sub.Id;
                    RenderTodos();
                };
                Grid.SetColumn(hit, 1);
                g.Children.Add(hit);
            }

            if (!S.Locked)
            {
                var del = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 22,
                    Height = 22,
                    Padding = new Thickness(0),
                    Content = Ui.I("\uE711", 8, P.Faint),
                    Opacity = 0.85
                };
                del.Click += (s, e) =>
                {
                    parent.Subs.Remove(sub);
                    Persist();
                    RenderTodos();
                };
                Grid.SetColumn(del, 2);
                g.Children.Add(del);
            }
            return g;
        }

        private Border TagPill(TagItem tag)
        {
            Color fg = TagFg(tag.Color);
            Color bg = P.Dark ? Theme.WithAlpha(fg, 0.16) : Theme.Hex(Theme.TagColors(tag.Color).soft);
            var dot = new Border
            {
                Width = 5,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = Ui.B(fg),
                VerticalAlignment = VerticalAlignment.Center
            };
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(dot);
            content.Children.Add(Ui.T(tag.Name, 9.5, fg, semi: true));
            return new Border
            {
                Background = Ui.B(bg),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 0, 6, 0),
                Height = 18,
                VerticalAlignment = VerticalAlignment.Center,
                Child = content
            };
        }

        private Color TagFg(string color)
        {
            var c = Theme.DotColor(color);
            return P.Dark ? Theme.Blend(c, Colors.White, 0.38) : c;
        }

        // 子项行内重命名：正在编辑的子项 Id（null 表示无）
        private string _subEditId;

        private bool IsExpanded(string id)
        {
            return S.Expanded.TryGetValue(id, out var v) ? v : false;
        }

        private void ToggleExpanded(string id)
        {
            S.Expanded[id] = !IsExpanded(id);
            Persist();
            RenderTodos();
        }

        internal void ToggleTask(TodoTask task)
        {
            task.Done = !task.Done;
            task.DoneAt = task.Done ? StateLogic.NowMs() : 0;
            if (task.Done)
            {
                foreach (var s in task.Subs) s.Done = true;
            }
            Persist();
            RenderTodos();
            RenderFooter();
            RenderFilters();
            RenderCompact();
        }

        private void SyncParentDone(TodoTask task)
        {
            task.Done = task.Subs.Count > 0 && task.Subs.All(s => s.Done);
            task.DoneAt = task.Done ? (task.DoneAt == 0 ? StateLogic.NowMs() : task.DoneAt) : 0;
        }

        private void NewTaskBox_GotFocus(object sender, RoutedEventArgs e)
        {
            AddBar.BorderBrush = Ui.B(P.Accent);
            AddBar.Background = Ui.B(P.Surface);
        }

        private void NewTaskBox_LostFocus(object sender, RoutedEventArgs e)
        {
            AddBar.BorderBrush = Ui.B(P.Line);
        }

        private void NewTaskBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key != Windows.System.VirtualKey.Enter) return;
            var text = NewTaskBox.Text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            var task = new TodoTask
            {
                Id = StateLogic.NewId(),
                Title = text,
                CreatedAt = StateLogic.NowMs(),
                Tags = string.IsNullOrEmpty(S.AddTag) ? new List<string>() : new List<string> { S.AddTag }
            };
            S.Tasks.Insert(0, task);
            NewTaskBox.Text = "";
            Persist();
            RenderTodos();
            RenderFooter();
            RenderFilters();
        }

        private void ShowTaskMenu(TodoTask task, FrameworkElement anchor)
        {
            var menu = new MenuFlyout();
            var edit = new MenuFlyoutItem { Text = "编辑待办" };
            edit.Click += (s, e) => _ = ShowTaskEditor(task);
            menu.Items.Add(edit);

            var addSub = new MenuFlyoutItem { Text = "添加子步骤" };
            addSub.Click += (s, e) => _ = AddSubTask(task);
            menu.Items.Add(addSub);

            var due = new MenuFlyoutSubItem { Text = string.IsNullOrEmpty(task.Due) ? "设置日期" : "日期：" + StateLogic.DueLabel(task.Due) };
            void AddDue(string label, int days)
            {
                var it = new MenuFlyoutItem { Text = label };
                it.Click += (s, e) =>
                {
                    task.Due = days < 0 ? "" : DateTime.Today.AddDays(days).ToString("yyyy-MM-dd");
                    Persist();
                    RenderTodos();
                };
                due.Items.Add(it);
            }
            AddDue("今天", 0);
            AddDue("明天", 1);
            AddDue("一周后", 7);
            var clear = new MenuFlyoutItem { Text = "清除日期" };
            clear.Click += (s, e) =>
            {
                task.Due = "";
                Persist();
                RenderTodos();
            };
            due.Items.Add(clear);
            due.IsEnabled = !S.Locked;
            menu.Items.Add(due);

            menu.Items.Add(new MenuFlyoutSeparator());
            var del = new MenuFlyoutItem { Text = S.Locked ? "删除待办（需先解锁）" : "删除待办", IsEnabled = !S.Locked };
            del.Click += (s, e) =>
            {
                S.Tasks.Remove(task);
                Persist();
                RenderTodos();
                RenderFooter();
                RenderFilters();
                ShowToast("已删除待办");
            };
            menu.Items.Add(del);

            menu.ShowAt(anchor);
        }

        private async Task ShowTaskEditor(TodoTask task)
        {
            if (S.Locked) { ShowToast("已锁定：解锁后可编辑"); return; }
            var panel = new StackPanel { Spacing = 10, Width = 300 };
            var titleBox = new TextBox { Text = task.Title, Header = "待办内容", MaxLength = 200 };
            panel.Children.Add(titleBox);

            panel.Children.Add(Ui.T("标签", 12, P.Ink2, semi: true));
            var tagsPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var selected = new HashSet<string>(task.Tags);
            var toggles = new List<(TagItem tag, ToggleButton btn)>();
            foreach (var tag in S.Tags)
            {
                var tb = new ToggleButton
                {
                    Content = tag.Name,
                    IsChecked = selected.Contains(tag.Id),
                    Height = 30,
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(9, 0, 9, 0),
                    FontSize = 12
                };
                tb.Checked += (s, e) => selected.Add(tag.Id);
                tb.Unchecked += (s, e) => selected.Remove(tag.Id);
                toggles.Add((tag, tb));
                tagsPanel.Children.Add(tb);
            }
            panel.Children.Add(tagsPanel);

            var dueCheck = new CheckBox { Content = "设置截止日期", IsChecked = !string.IsNullOrEmpty(task.Due), FontSize = 12 };
            panel.Children.Add(dueCheck);
            var picker = new DatePicker
            {
                Date = DateTime.TryParse(task.Due, out var d) ? new DateTimeOffset(d) : DateTimeOffset.Now,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsEnabled = dueCheck.IsChecked == true
            };
            dueCheck.Checked += (s, e) => picker.IsEnabled = true;
            dueCheck.Unchecked += (s, e) => picker.IsEnabled = false;
            panel.Children.Add(picker);

            var dlg = new ContentDialog
            {
                XamlRoot = Shell.XamlRoot,
                Content = new ScrollViewer { Content = panel, MaxHeight = 420 },
                PrimaryButtonText = "保存",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = P.Dark ? ElementTheme.Dark : ElementTheme.Light
            };

            var res = await dlg.ShowAsync();
            if (res != ContentDialogResult.Primary) return;
            var t = titleBox.Text?.Trim();
            if (string.IsNullOrEmpty(t)) return;
            task.Title = t;
            task.Tags = S.Tags.Where(x => selected.Contains(x.Id)).Select(x => x.Id).ToList();
            task.Due = dueCheck.IsChecked == true ? picker.Date.ToString("yyyy-MM-dd") : "";
            Persist();
            RenderTodos();
            RenderFilters();
            RenderFooter();
        }

        private async Task<ContentDialogResult> ShowDlgSafe(ContentDialog dlg)
        {
            try
            {
                return await dlg.ShowAsync();
            }
            catch (Exception ex)
            {
                try
                {
                    var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tao-todo");
                    System.IO.Directory.CreateDirectory(dir);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(dir, "dialog-error.log"), DateTime.Now.ToString("HH:mm:ss") + " " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine);
                }
                catch { }
                return ContentDialogResult.None;
            }
        }

        private async Task AddSubTask(TodoTask task)
        {
            if (S.Locked) { ShowToast("已锁定：解锁后可添加子项"); return; }
            var box = new TextBox { PlaceholderText = "子步骤内容", MaxLength = 200, Width = 280 };
            var dlg = new ContentDialog
            {
                XamlRoot = Shell.XamlRoot,
                Title = "添加子步骤",
                Content = box,
                PrimaryButtonText = "添加",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary,
                RequestedTheme = P.Dark ? ElementTheme.Dark : ElementTheme.Light
            };
            box.Loaded += (s, e) => box.Focus(FocusState.Programmatic);
            bool enterSubmit = false;
            box.KeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Enter)
                {
                    enterSubmit = true;
                    e.Handled = true;
                    dlg.Hide();
                }
            };
            var res = await ShowDlgSafe(dlg);
            if (res != ContentDialogResult.Primary && !enterSubmit) return;
            var text = box.Text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            task.Subs.Add(new SubTask { Id = StateLogic.NewId(), Title = text });
            S.Expanded[task.Id] = true;
            SyncParentDone(task);
            Persist();
            RenderTodos();
            RenderFooter();
        }

        private async void ShowTagManager()
        {
            var panel = new StackPanel { Spacing = 8, Width = 300 };
            var listPanel = new StackPanel { Spacing = 2 };
            panel.Children.Add(Ui.T("现有标签", 11, P.Muted, semi: true));
            panel.Children.Add(listPanel);

            void Refresh()
            {
                listPanel.Children.Clear();
                foreach (var tag in S.Tags.ToList())
                {
                    var row = new Grid { Height = 32 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.Children.Add(new Border
                    {
                        Width = 8,
                        Height = 8,
                        CornerRadius = new CornerRadius(4),
                        Background = Ui.B(Theme.DotColor(tag.Color)),
                        Margin = new Thickness(0, 0, 8, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    var nameBlock = Ui.T(tag.Name, 12.5, P.Ink2);
                    Grid.SetColumn(nameBlock, 1);
                    row.Children.Add(nameBlock);
                    var del = new Button
                    {
                        Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                        Width = 24,
                        Height = 24,
                        Padding = new Thickness(0),
                        Content = Ui.I("\uE74D", 9, P.Faint)
                    };
                    var captured = tag;
                    del.Click += (s, e) =>
                    {
                        S.Tags.Remove(captured);
                        foreach (var t in S.Tasks) t.Tags.Remove(captured.Id);
                        if (S.Filter == captured.Id) S.Filter = "all";
                        if (S.AddTag == captured.Id) S.AddTag = S.Tags.FirstOrDefault()?.Id;
                        StateLogic.Normalize(S);
                        Persist();
                        RenderAll();
                        Refresh();
                    };
                    Grid.SetColumn(del, 2);
                    row.Children.Add(del);
                    listPanel.Children.Add(row);
                }
            }
            Refresh();

            panel.Children.Add(new Border { Height = 1, Background = Ui.B(P.Line), Margin = new Thickness(0, 4, 0, 4) });
            var newName = new TextBox { PlaceholderText = "新标签名称", MaxLength = 20 };
            panel.Children.Add(newName);
            var colorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            string pickedColor = "blue";
            var swatches = new List<Button>();
            foreach (var color in new[] { "blue", "teal", "violet", "amber", "rose", "slate" })
            {
                var sw = new Button
                {
                    Width = 22,
                    Height = 22,
                    Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(11),
                    Background = Ui.B(Theme.DotColor(color)),
                    BorderThickness = new Thickness(2),
                    BorderBrush = Ui.B(color == pickedColor ? P.Ink : Colors.Transparent),
                    Tag = color
                };
                sw.Click += (s, e) =>
                {
                    pickedColor = (string)sw.Tag;
                    foreach (var b in swatches)
                        b.BorderBrush = Ui.B((string)b.Tag == pickedColor ? P.Ink : Colors.Transparent);
                };
                swatches.Add(sw);
                colorRow.Children.Add(sw);
            }
            panel.Children.Add(colorRow);

            var addBtn = new Button
            {
                Content = "添加标签",
                Style = (Style)Application.Current.Resources["PrimaryBtnStyle"],
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                CornerRadius = new CornerRadius(9)
            };
            addBtn.Click += (s, e) =>
            {
                var name = newName.Text?.Trim();
                if (string.IsNullOrEmpty(name)) return;
                S.Tags.Add(new TagItem { Id = StateLogic.NewId(), Name = name, Color = pickedColor });
                newName.Text = "";
                Persist();
                RenderAll();
                Refresh();
            };
            panel.Children.Add(addBtn);

            var dlg = new ContentDialog
            {
                XamlRoot = Shell.XamlRoot,
                Title = "管理标签",
                Content = new ScrollViewer { Content = panel, MaxHeight = 420 },
                CloseButtonText = "完成",
                RequestedTheme = P.Dark ? ElementTheme.Dark : ElementTheme.Light
            };
            await dlg.ShowAsync();
        }

        private void PinTodoSec_Click(object sender, RoutedEventArgs e)
        {
            S.CompactPin = S.CompactPin == "todo" ? "" : "todo";
            Persist();
            RenderFilters();
            RenderMonitors();
            RenderCompact();
            ShowToast(S.CompactPin == "todo" ? "待办已钉到横栏" : "已取消钉选");
        }
    }
}




