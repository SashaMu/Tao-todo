using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.UI;

namespace TaoTodo
{
    public sealed partial class MainWindow
    {
        // 行内编辑态：null 表示没有编辑；"" 表示新增；其它为正在编辑的 Id
        private string _goalEditId;
        private bool _goalEditMore;
        private string _trackerEditId;
        private bool _trackerEditMore;
        private string _monTitleEdit;   // "goal" / "trk"

        private static readonly (string id, string label, string shortTag)[] CycleMap =
        {
            ("daily", "每天", ""),
            ("weekly", "每周", "周"),
            ("monthly", "每月", "月"),
            ("none", "不限", "不限")
        };

        private const double FormH = 26;

        private static readonly string[] MonColors = { "blue", "teal", "violet", "amber", "rose", "slate" };

        private Color Teal => Theme.Hex("#0E9384");
        private Color TealSoft => Theme.WithAlpha(Theme.Hex("#0E9384"), P.Dark ? 0.18 : 0.10);
        private Color Danger => Theme.Hex("#E5484D");

        /* ================= 渲染入口 ================= */

        private void RenderMonitors()
        {
            MonitorList.Children.Clear();
            bool tabs = S.LayoutMode == "tabs";

            var bar = MonBar(tabs);
            MonitorList.Children.Add(bar);
            // 分隔线放在「日常监控」下面
            MonitorList.Children.Add(new Border
            {
                Height = 1,
                Background = Ui.B(Theme.WithAlpha(P.Line, 0.9)),
                Margin = new Thickness(12, 0, 12, 0)
            });

            bool expanded = tabs || !S.MonitorsCollapsed;
            if (!expanded) return;

            MonitorList.Children.Add(GoalSectionView());
            MonitorList.Children.Add(TrackerSectionView());
        }

        /* ================= 顶部条 ================= */

        private UIElement MonBar(bool tabs)
        {
            var bar = new Grid { Padding = new Thickness(12, 7, 10, 8), MinHeight = 34 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new Grid { VerticalAlignment = VerticalAlignment.Center };
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            if (!tabs)
            {
                var chev = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 18, Height = 20, Padding = new Thickness(0),
                    Content = Ui.I(S.MonitorsCollapsed ? "\uE76C" : "\uE70D", 8, P.Muted)
                };
                chev.Click += (s, e) =>
                {
                    S.MonitorsCollapsed = !S.MonitorsCollapsed;
                    Persist();
                    RenderMonitors();
                };
                titleRow.Children.Add(chev);
            }
            titleRow.Children.Add(Ui.T("日常监控", 13, P.Ink, bold: true));
            left.Children.Add(titleRow);

            int goalDone = S.Goals.Count(g => g.Count >= g.Target);
            bool allDone = S.Goals.Count > 0 && goalDone == S.Goals.Count;
            var activeTrackers = S.Trackers.Where(t => !t.Archived).ToList();

            // 摘要：目标部分可省略，追踪部分固定贴右，避免省略号夹在中间
            var sum = new Grid { Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            sum.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sum.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (S.Goals.Count > 0)
            {
                var parts = new List<string>();
                foreach (var g in S.Goals.Take(2)) parts.Add($"{g.Label} {g.Count}/{g.Target}");
                if (S.Goals.Count > 2) parts.Add("+" + (S.Goals.Count - 2));
                var sumText = Ui.T(string.Join(" · ", parts), 11, allDone ? Teal : P.Accent, semi: true);
                sumText.TextTrimming = TextTrimming.CharacterEllipsis;
                sum.Children.Add(sumText);
                var tail = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                tail.Children.Add(Ui.T("· " + S.TrackerTitle + " ", 11, P.Muted));
                tail.Children.Add(Ui.T(activeTrackers.Count.ToString(), 11, P.Accent, semi: true));
                Grid.SetColumn(tail, 1);
                sum.Children.Add(tail);
            }
            else
            {
                sum.Children.Add(Ui.T($"{S.TrackerTitle} {activeTrackers.Count}", 11, P.Muted));
            }
            Grid.SetColumn(sum, 1);
            left.Children.Add(sum);
            bar.Children.Add(left);

            if (!S.Locked)
            {
                var addBtn = new Button
                {
                    Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                    Height = 24,
                    Padding = new Thickness(8, 0, 7, 0),
                    CornerRadius = new CornerRadius(6),
                    Background = Ui.B(P.SurfacePill),
                    BorderBrush = Ui.B(P.AccentLine),
                    Foreground = Ui.B(P.Accent),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var addContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
                addContent.Children.Add(Ui.T("+ 新建", 10.5, P.Accent, semi: true));
                addContent.Children.Add(Ui.I("\uE70D", 7, P.Accent));
                addBtn.Content = addContent;
                addBtn.Click += (s, e) => ShowMonMenu(addBtn, "新建", new[]
                {
                    ("\uE710", "新建目标", (Action)(() => { _goalEditId = ""; _goalEditMore = false; _trackerEditId = null; S.GoalCollapsed = false; RenderMonitors(); }), false),
                    ("\uE710", "新建追踪", (Action)(() => { _trackerEditId = ""; _trackerEditMore = false; _goalEditId = null; S.TrackerCollapsed = false; RenderMonitors(); }), false)
                });
                AutomationProperties.SetName(addBtn, "新建");
                Grid.SetColumn(addBtn, 1);
                bar.Children.Add(addBtn);
            }

            return bar;
        }

        /* ================= 分区头 ================= */

        private UIElement SectionHead(string sec, string title, string badge, bool badgeDone)
        {
            if (_monTitleEdit == sec)
            {
                var form = new Grid { Padding = new Thickness(2, 2, 2, 4), ColumnSpacing = 4 };
                form.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                form.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                form.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var input = MonInput(title, 20);
                input.Height = 26;
                form.Children.Add(input);
                var cancel = SmallTextBtn("取消", () => { _monTitleEdit = null; RenderMonitors(); }, false);
                Grid.SetColumn(cancel, 1);
                form.Children.Add(cancel);
                var save = SmallPrimaryBtn("保存", () =>
                {
                    var v = input.Text?.Trim() ?? "";
                    if (string.IsNullOrEmpty(v)) return;
                    if (sec == "goal") S.GoalTitle = v; else S.TrackerTitle = v;
                    _monTitleEdit = null;
                    Persist();
                    RenderMonitors();
                    RenderCompact();
                });
                Grid.SetColumn(save, 2);
                form.Children.Add(save);
                return form;
            }

            var head = new Grid { Padding = new Thickness(2, 4, 0, 3) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            bool collapsed = sec == "goal" ? S.GoalCollapsed : S.TrackerCollapsed;
            var toggle = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                HorizontalAlignment = HorizontalAlignment.Left,
                Height = 22,
                Padding = new Thickness(2, 0, 6, 0)
            };
            var headRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
            headRow.Children.Add(Ui.I(collapsed ? "\uE76C" : "\uE70D", 7.5, P.Muted));
            headRow.Children.Add(Ui.T(title, 11.5, P.Ink2, bold: true));
            if (!string.IsNullOrEmpty(badge))
            {
                headRow.Children.Add(new Border
                {
                    Background = Ui.B(badgeDone ? TealSoft : P.AccentSoft),
                    CornerRadius = new CornerRadius(99),
                    Padding = new Thickness(7, 1, 7, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.T(badge, 10.5, badgeDone ? Teal : P.Accent, semi: true)
                });
            }
            toggle.Content = headRow;
            toggle.Click += (s, e) =>
            {
                if (sec == "goal") S.GoalCollapsed = !S.GoalCollapsed; else S.TrackerCollapsed = !S.TrackerCollapsed;
                Persist();
                RenderMonitors();
            };
            head.Children.Add(toggle);

            var pin = IconMiniBtn("\uE718", S.CompactPin == (sec == "goal" ? "goals" : "trackers"));
            pin.Click += (s, e) =>
            {
                var key = sec == "goal" ? "goals" : "trackers";
                S.CompactPin = S.CompactPin == key ? "" : key;
                Persist();
                RenderMonitors();
                RenderCompact();
            };
            ToolTipService.SetToolTip(pin, "钉到横栏");
            Grid.SetColumn(pin, 1);
            head.Children.Add(pin);

            if (!S.Locked)
            {
                var pencil = IconMiniBtn("\uE70F", false);
                ToolTipService.SetToolTip(pencil, "修改分区标题");
                pencil.Click += (s, e) =>
                {
                    _monTitleEdit = sec;
                    RenderMonitors();
                };
                Grid.SetColumn(pencil, 2);
                head.Children.Add(pencil);
            }

            return head;
        }

        /* ================= 每日目标 ================= */

        private UIElement GoalSectionView()
        {
            var wrap = new StackPanel { Margin = new Thickness(10, 4, 10, 2) };
            int done = S.Goals.Count(g => g.Count >= g.Target);
            bool allDone = S.Goals.Count > 0 && done == S.Goals.Count;
            wrap.Children.Add(SectionHead("goal", S.GoalTitle, $"{done}/{S.Goals.Count} 达标", allDone));

            if (!S.GoalCollapsed)
            {
                if (S.Goals.Count == 0 && _goalEditId == null)
                {
                    wrap.Children.Add(EmptyHint(S.Locked ? "暂无目标（解锁后点右上「+ 新建」）" : "暂无目标，点右上「+ 新建」添加一个"));
                }
                foreach (var g in S.Goals.ToList())
                {
                    if (wrap.Children.Count > 1) wrap.Children.Add(RowSeparator());
                    if (!S.Locked && _goalEditId == g.Id) wrap.Children.Add(GoalEditForm(g, false));
                    else wrap.Children.Add(GoalRowView(g));
                }
                if (!S.Locked && _goalEditId == "")
                {
                    var fresh = new Goal
                    {
                        Id = StateLogic.NewId(), Target = 3, Step = 1, Cycle = "daily",
                        Color = "blue", LastReset = StateLogic.PeriodKey("daily")
                    };
                    wrap.Children.Add(GoalEditForm(fresh, true));
                }
            }
            return wrap;
        }

        private UIElement GoalRowView(Goal g)
        {
            bool reached = g.Count >= g.Target;
            var row = new Grid { Padding = new Thickness(4, 6, 0, 6), ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            if (reached)
            {
                left.Children.Add(new Border
                {
                    Width = 15, Height = 15, CornerRadius = new CornerRadius(8),
                    Background = Ui.B(Teal),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.I("\uE73E", 8, Colors.White)
                });
            }
            else
            {
                left.Children.Add(new Border
                {
                    Width = 8, Height = 8, CornerRadius = new CornerRadius(4),
                    Background = Ui.B(Theme.DotColor(g.Color)),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            var label = Ui.T(g.Label, 13 * _fs, reached ? P.Muted : P.Ink, semi: true);
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            label.MaxWidth = 128 * _fs;
            left.Children.Add(label);

            if (!string.IsNullOrEmpty(g.Category))
            {
                var (fg, soft) = Theme.TagColors(g.Color);
                left.Children.Add(new Border
                {
                    Background = Ui.B(Theme.Hex(soft)),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(5, 0, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.T(g.Category, 9.5, Theme.Hex(fg), semi: true)
                });
            }
            var cycle = CycleMap.FirstOrDefault(c => c.id == g.Cycle);
            if (g.Cycle != "daily" && !string.IsNullOrEmpty(cycle.shortTag))
            {
                left.Children.Add(new Border
                {
                    Background = Ui.B(P.SurfacePill),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 0, 4, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.T(cycle.shortTag, 9, P.Muted, semi: true)
                });
            }
            row.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };

            var ratioContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            ratioContent.Children.Add(Ui.T($"{g.Count} / {g.Target}", 12, reached ? Teal : P.Ink2, semi: true));
            if (!string.IsNullOrEmpty(g.Unit)) ratioContent.Children.Add(Ui.T(g.Unit, 10, reached ? Teal : P.Muted));
            right.Children.Add(new Border
            {
                Background = Ui.B(reached ? TealSoft : P.SurfacePill),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = ratioContent
            });

            Button dec = null;
            if (S.Locked)
            {
                dec = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 24, Height = 24, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(6),
                    Background = Ui.B(P.Surface),
                    BorderBrush = Ui.B(P.AccentLine),
                    BorderThickness = new Thickness(1),
                    Opacity = 0,
                    VerticalAlignment = VerticalAlignment.Center,
                    Content = Ui.T("−", 13, P.Ink2, semi: true)
                };
                ToolTipService.SetToolTip(dec, $"减少 {Math.Max(1, g.Step)}");
                dec.Click += (s, e) => BumpGoal(g, -1);
                right.Children.Add(dec);
            }

            var plus = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Width = 24, Height = 24, Padding = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Background = Ui.B(P.Accent),
                VerticalAlignment = VerticalAlignment.Center,
                Content = Ui.I("\uE710", 10, Colors.White)
            };
            ToolTipService.SetToolTip(plus, $"增加 {Math.Max(1, g.Step)}");
            plus.Click += (s, e) => BumpGoal(g, 1);
            right.Children.Add(plus);

            if (!S.Locked)
            {
                var more = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 24, Height = 24, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(6),
                    Foreground = Ui.B(P.Muted),
                    VerticalAlignment = VerticalAlignment.Center,
                    Content = Ui.I("\uE712", 12, P.Muted)
                };
                AutomationProperties.SetName(more, "更多操作");
                more.Click += (s, e) => ShowMonMenu(more, g.Label, new[]
                {
                    ("\uE738", $"减少 {Math.Max(1, g.Step)}", (Action)(() => BumpGoal(g, -1)), false),
                    ("\uE70F", "编辑目标", (Action)(() => { _goalEditId = g.Id; _goalEditMore = false; RenderMonitors(); }), false),
                    ("\uE74D", "删除目标", (Action)(() => DeleteGoal(g)), true)
                });
                right.Children.Add(more);
            }

            Grid.SetColumn(right, 1);
            row.Children.Add(right);

            var border = new Border
            {
                Background = Ui.B(reached ? Theme.WithAlpha(Teal, P.Dark ? 0.14 : 0.06) : Colors.Transparent),
                CornerRadius = new CornerRadius(6),
                Child = row
            };
            Color hover = reached ? Theme.WithAlpha(Teal, P.Dark ? 0.20 : 0.11) : (P.Dark ? Theme.WithAlpha(P.Accent, 0.12) : P.SurfacePill);
            border.PointerEntered += (s, e) =>
            {
                border.Background = Ui.B(hover);
                if (dec != null) dec.Opacity = 1;
            };
            border.PointerExited += (s, e) =>
            {
                border.Background = Ui.B(reached ? Theme.WithAlpha(Teal, P.Dark ? 0.14 : 0.06) : Colors.Transparent);
                if (dec != null) dec.Opacity = 0;
            };
            return border;
        }

        /* ================= 天数追踪 ================= */

        private UIElement TrackerSectionView()
        {
            var wrap = new StackPanel { Margin = new Thickness(10, 2, 10, 6) };
            var active = S.Trackers.Where(t => !t.Archived).ToList();
            var archived = S.Trackers.Where(t => t.Archived).ToList();
            wrap.Children.Add(SectionHead("trk", S.TrackerTitle, active.Count.ToString(), false));

            if (!S.TrackerCollapsed)
            {
                if (active.Count == 0 && _trackerEditId == null)
                {
                    wrap.Children.Add(EmptyHint(S.Locked ? "暂无追踪（解锁后点右上「+ 新建」）" : "暂无追踪，点右上「+ 新建」添加"));
                }
                foreach (var t in active)
                {
                    if (wrap.Children.Count > 1) wrap.Children.Add(RowSeparator());
                    if (!S.Locked && _trackerEditId == t.Id) wrap.Children.Add(TrackerEditForm(t, false));
                    else wrap.Children.Add(TrackerRowView(t, false));
                }
                if (!S.Locked && _trackerEditId == "")
                {
                    var fresh = new Tracker
                    {
                        Id = StateLogic.NewId(), Mode = "up", StartDate = StateLogic.TodayKey(),
                        TargetDays = 30, Color = "blue"
                    };
                    wrap.Children.Add(TrackerEditForm(fresh, true));
                }

                if (archived.Count > 0)
                {
                    var archHead = new Button
                    {
                        Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                        Height = 24,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Padding = new Thickness(2, 0, 6, 0),
                        Margin = new Thickness(0, 4, 0, 0)
                    };
                    var ah = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
                    ah.Children.Add(Ui.I(S.TrackersArchivedCollapsed ? "\uE76C" : "\uE70D", 7, P.Faint));
                    ah.Children.Add(Ui.T($"已归档 {archived.Count}", 11, P.Muted, semi: true));
                    archHead.Content = ah;
                    archHead.Click += (s, e) =>
                    {
                        S.TrackersArchivedCollapsed = !S.TrackersArchivedCollapsed;
                        Persist();
                        RenderMonitors();
                    };
                    wrap.Children.Add(archHead);
                    if (!S.TrackersArchivedCollapsed)
                    {
                        foreach (var t in archived) wrap.Children.Add(TrackerRowView(t, true));
                    }
                }
            }
            return wrap;
        }

        private UIElement TrackerRowView(Tracker t, bool archived)
        {
            bool down = t.Mode == "down";
            bool paused = !archived && !down && t.Status == "paused";

            var row = new Grid { Padding = new Thickness(4, 6, 0, 6), ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Border
            {
                Width = 8, Height = 8, CornerRadius = new CornerRadius(4),
                Background = Ui.B(Theme.WithAlpha(Theme.DotColor(t.Color), paused ? 0.55 : 1.0)),
                VerticalAlignment = VerticalAlignment.Center
            });
            var name = Ui.T(t.Name, 13 * _fs, P.Ink, semi: true);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.MaxWidth = 180 * _fs;
            left.Children.Add(name);
            if (!string.IsNullOrEmpty(t.Category))
            {
                var (catFg, catSoft) = Theme.TagColors(t.Color);
                left.Children.Add(new Border
                {
                    Background = Ui.B(Theme.Hex(catSoft)),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(5, 0, 5, 1),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = Ui.T(t.Category, 9.5, Theme.Hex(catFg), semi: true)
                });
            }
            row.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            var (text, fg, bg) = TrackerPill(t, archived, paused);
            right.Children.Add(new Border
            {
                Background = Ui.B(bg),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = Ui.T(text, 11, fg, semi: true)
            });

            if (!S.Locked)
            {
                var more = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 24, Height = 24, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(6),
                    VerticalAlignment = VerticalAlignment.Center,
                    Content = Ui.I("\uE712", 12, P.Muted)
                };
                AutomationProperties.SetName(more, "更多操作");
                more.Click += (s, e) =>
                {
                    if (archived)
                    {
                        ShowMonMenu(more, t.Name, new[]
                        {
                            ("\uE768", "恢复追踪", (Action)(() => { t.Archived = false; t.Status = "active"; Persist(); RenderMonitors(); RenderCompact(); }), false),
                            ("\uE74D", "删除", (Action)(() => DeleteTracker(t)), true)
                        });
                    }
                    else
                    {
                        var items = new List<(string, string, Action, bool)>();
                        if (!down)
                        {
                            items.Add(paused
                                ? ("\uE768", "继续计时", (Action)(() => { t.Status = "active"; Persist(); RenderMonitors(); }), false)
                                : ("\uE769", "暂停计时", (Action)(() => { t.Status = "paused"; Persist(); RenderMonitors(); }), false));
                        }
                        items.Add(("\uE70F", "编辑追踪", (Action)(() => { _trackerEditId = t.Id; _trackerEditMore = false; RenderMonitors(); }), false));
                        items.Add(("\uE7B8", "归档追踪", (Action)(() => { t.Archived = true; Persist(); RenderMonitors(); RenderCompact(); }), false));
                        items.Add(("\uE74D", "删除", (Action)(() => DeleteTracker(t)), true));
                        ShowMonMenu(more, t.Name, items.ToArray());
                    }
                };
                right.Children.Add(more);
            }

            Grid.SetColumn(right, 1);
            row.Children.Add(right);

            var border = new Border
            {
                Background = Ui.B(Colors.Transparent),
                CornerRadius = new CornerRadius(6),
                Opacity = archived ? 0.76 : (paused ? 0.84 : 1.0),
                Child = row
            };
            border.PointerEntered += (s, e) => border.Background = Ui.B(P.Dark ? Theme.WithAlpha(P.Accent, 0.12) : P.SurfacePill);
            border.PointerExited += (s, e) => border.Background = Ui.B(Colors.Transparent);
            return border;
        }

        private (string text, Color fg, Color bg) TrackerPill(Tracker t, bool archived, bool paused)
        {
            int day = StateLogic.TrackerDay(t);
            if (t.Mode == "down")
            {
                int left = t.TargetDays - day + 1;
                if (archived) return ($"目标 {t.TargetDays} 天", P.Muted, P.SurfacePill);
                if (left > 0) return ($"剩 {left} 天", P.Accent, P.AccentSoft);
                if (left == 0) return ("今天截止", P.Accent, P.AccentSoft);
                return ($"逾期 {-left} 天", Danger, Theme.WithAlpha(Danger, P.Dark ? 0.20 : 0.10));
            }
            if (archived) return ($"Day {day}", P.Muted, P.SurfacePill);
            if (paused) return ($"Day {day} · 暂停", P.Muted, P.SurfacePill);
            return ($"Day {day}", P.Accent, P.AccentSoft);
        }

        /* ================= 行内编辑表单 ================= */

        private UIElement GoalEditForm(Goal g, bool isNew)
        {
            var panel = new StackPanel { Spacing = 6 };

            // 第一行：名称 + 目标值 + 收起 + 取消 + 保存
            var line1 = new Grid { ColumnSpacing = 4 };
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var nameBox = MonInput(g.Label, 24);
            nameBox.PlaceholderText = "目标名称";
            line1.Children.Add(nameBox);
            var targetBox = MonNumberInput(g.Target.ToString(), 4, 54);
            targetBox.Box.PlaceholderText = "目标";
            Grid.SetColumn(targetBox, 1);
            line1.Children.Add(targetBox);
            panel.Children.Add(line1);

            TextBox unitBox = null, catBox = null;
            NumField stepBox = null;
            ComboBox cycleBox = null;
            var colors = new List<Button>();
            string picked = g.Color;

            if (!_goalEditMore)
            {
                // 第二行：单位 / 每次 / 周期
                var line2 = new Grid { ColumnSpacing = 4 };
                line2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                line2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                line2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                unitBox = MonInput(g.Unit, 4);
                unitBox.PlaceholderText = "单位";
                unitBox.Width = 68;
                line2.Children.Add(unitBox);
                stepBox = MonNumberInput(Math.Max(1, g.Step).ToString(), 4, 54);
                stepBox.Box.PlaceholderText = "每次";
                Grid.SetColumn(stepBox, 1);
                line2.Children.Add(stepBox);
                cycleBox = new ComboBox
                {
                    FontSize = 11,
                    Height = 26,
                    CornerRadius = new CornerRadius(7),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(8, 0, 4, 0)
                };
                foreach (var c in CycleMap) cycleBox.Items.Add(c.label);
                cycleBox.SelectedIndex = Math.Max(0, Array.FindIndex(CycleMap, c => c.id == g.Cycle));
                Grid.SetColumn(cycleBox, 2);
                line2.Children.Add(cycleBox);
                panel.Children.Add(line2);

                // 第三行：分类 + 颜色
                var line3 = new Grid { ColumnSpacing = 6 };
                line3.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                line3.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                catBox = MonInput(g.Category, 16);
                catBox.PlaceholderText = "分类(可选)";
                line3.Children.Add(catBox);
                var dots = ColorDots(picked, c => picked = c, colors);
                Grid.SetColumn(dots, 1);
                line3.Children.Add(dots);
                panel.Children.Add(line3);
            }

            var moreBtn = SmallTextBtn(_goalEditMore ? "展开" : "收起", () =>
            {
                _goalEditMore = !_goalEditMore;
                RenderMonitors();
            }, false);
            Grid.SetColumn(moreBtn, 2);
            line1.Children.Add(moreBtn);

            var cancel = SmallTextBtn("取消", () =>
            {
                _goalEditId = null;
                _goalEditMore = false;
                RenderMonitors();
            }, false);
            cancel.Margin = new Thickness(0, 0, 2, 0);
            Grid.SetColumn(cancel, 3);
            line1.Children.Add(cancel);

            var save = SmallPrimaryBtn("保存", () =>
            {
                var label = nameBox.Text?.Trim() ?? "";
                if (string.IsNullOrEmpty(label))
                {
                    ShowToast("请填写目标名称");
                    return;
                }
                g.Label = label;
                g.Target = Math.Max(1, ParseInt(targetBox.Text, g.Target));
                if (stepBox != null) g.Step = Math.Max(1, ParseInt(stepBox.Text, g.Step));
                if (unitBox != null) g.Unit = unitBox.Text?.Trim() ?? "";
                if (catBox != null) g.Category = catBox.Text?.Trim() ?? "";
                if (cycleBox != null && cycleBox.SelectedIndex >= 0) g.Cycle = CycleMap[cycleBox.SelectedIndex].id;
                g.Color = picked;
                g.Count = Math.Min(g.Count, g.Target);
                if (g.Cycle == "none") g.LastReset = "";
                else if (isNew) { g.LastReset = StateLogic.PeriodKey(g.Cycle); g.Count = 0; }
                if (isNew) S.Goals.Add(g);
                _goalEditId = null;
                _goalEditMore = false;
                Persist();
                RenderMonitors();
                RenderCompact();
                RenderFooter();
            });
            Grid.SetColumn(save, 4);
            line1.Children.Add(save);

            return MonFormCard(panel);
        }

        private UIElement TrackerEditForm(Tracker t, bool isNew)
        {
            var panel = new StackPanel { Spacing = 6 };

            var nameBox = MonInput(t.Name, 40);
            nameBox.PlaceholderText = "追踪名称";
            panel.Children.Add(nameBox);

            string mode = t.Mode;
            var line1 = new Grid { ColumnSpacing = 4 };
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var seg = new Border
            {
                Background = Ui.B(P.SurfacePill),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 }
            };
            var segRow = (StackPanel)seg.Child;
            Button upBtn = null, downBtn = null;
            void PaintMode()
            {
                foreach (var (b, id) in new[] { (upBtn, "up"), (downBtn, "down") })
                {
                    bool on = mode == id;
                    b.Background = Ui.B(on ? P.Surface : Colors.Transparent);
                    b.Foreground = Ui.B(on ? P.Accent : P.Muted);
                }
            }
            Button ModeBtn(string text, string id)
            {
                var b = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Height = 22, Padding = new Thickness(8, 0, 8, 0),
                    CornerRadius = new CornerRadius(5),
                    Content = Ui.T(text, 10.5, P.Muted, semi: true)
                };
                b.Click += (s, e) => { mode = id; PaintMode(); };
                return b;
            }
            upBtn = ModeBtn("正计时", "up");
            downBtn = ModeBtn("倒计时", "down");
            segRow.Children.Add(upBtn);
            segRow.Children.Add(downBtn);
            PaintMode();
            line1.Children.Add(seg);

            var dateBox = MonInput(DateText(t.StartDate), 10);
            dateBox.PlaceholderText = "2026/12/05";
            Grid.SetColumn(dateBox, 1);
            line1.Children.Add(dateBox);
            panel.Children.Add(line1);

            var line2 = new Grid { ColumnSpacing = 6 };
            line2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var catBox = MonInput(t.Category, 16);
            catBox.PlaceholderText = "分类(可选)";
            line2.Children.Add(catBox);
            string picked = t.Color;
            var colors = new List<Button>();
            var dotsEl = ColorDots(picked, c => picked = c, colors);
            Grid.SetColumn(dotsEl, 1);
            line2.Children.Add(dotsEl);
            if (!_trackerEditMore) panel.Children.Add(line2);

            var actions = new Grid();
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var collapse = SmallTextBtn(_trackerEditMore ? "展开" : "收起", () =>
            {
                _trackerEditMore = !_trackerEditMore;
                RenderMonitors();
            }, false);
            actions.Children.Add(collapse);
            var hint = Ui.T(mode == "down" ? "日期 = 截止日" : "日期 = 起始日", 9.5, P.Faint);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(hint, 1);
            actions.Children.Add(hint);

            var cancel = SmallTextBtn("取消", () =>
            {
                _trackerEditId = null;
                _trackerEditMore = false;
                RenderMonitors();
            }, false);
            cancel.Margin = new Thickness(0, 0, 3, 0);
            Grid.SetColumn(cancel, 2);
            actions.Children.Add(cancel);

            var save = SmallPrimaryBtn("保存", () =>
            {
                var nm = nameBox.Text?.Trim() ?? "";
                if (string.IsNullOrEmpty(nm))
                {
                    ShowToast("请填写追踪名称");
                    return;
                }
                DateTime parsed;
                if (!DateTime.TryParse(dateBox.Text?.Trim(), out parsed)) parsed = DateTime.Today;
                t.Name = nm;
                t.Mode = mode;
                t.StartDate = parsed.ToString("yyyy-MM-dd");
                if (mode == "down")
                {
                    // 倒计时：输入的是截止日，反推目标天数
                    t.TargetDays = Math.Max(1, (parsed.Date - DateTime.Today).Days + 1);
                }
                t.Category = catBox.Text?.Trim() ?? "";
                t.Color = picked;
                if (isNew)
                {
                    t.Status = "active";
                    S.Trackers.Add(t);
                }
                _trackerEditId = null;
                _trackerEditMore = false;
                Persist();
                RenderMonitors();
                RenderCompact();
            });
            Grid.SetColumn(save, 3);
            actions.Children.Add(save);
            panel.Children.Add(actions);

            return MonFormCard(panel);
        }

        /* ================= 小部件 ================= */

        /// <summary>表单里所有输入框：统一高度 26，文字靠左、上下居中，去原生清除按钮与滚动箭头。</summary>
        private TextBox MonInput(string text, int maxLen, double height = FormH)
        {
            var tb = new TextBox
            {
                Style = (Style)Application.Current.Resources["MonTextBoxStyle"],
                Text = text ?? "",
                MaxLength = maxLen,
                FontSize = 11.5,
                Height = height,
                Padding = new Thickness(8, 0, 8, 0),
                CornerRadius = new CornerRadius(7),
                BorderBrush = Ui.B(P.Line),
                Background = Ui.B(P.Surface),
                Foreground = Ui.B(P.Ink),
                TextAlignment = TextAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                IsSpellCheckEnabled = false,
                TextWrapping = TextWrapping.NoWrap,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            WireInputChrome(tb);
            return tb;
        }

        /// <summary>聚焦时四边描淡蓝、悬停略深，并维护自定义模板里的占位文字。</summary>
        private void WireInputChrome(TextBox tb)
        {
            var normal = new SolidColorBrush(P.Line);
            var hover = new SolidColorBrush(Theme.WithAlpha(P.AccentBright, P.Dark ? 0.55 : 0.30));
            var focus = new SolidColorBrush(Theme.WithAlpha(P.AccentBright, P.Dark ? 0.95 : 0.62));
            bool over = false;

            tb.Loaded += (s, e) =>
            {
                var shell = FindByName(tb, "Shell") as Border;
                var ph = FindByName(tb, "Ph") as TextBlock;
                if (ph != null)
                {
                    void Sync() => ph.Visibility = string.IsNullOrEmpty(tb.Text) ? Visibility.Visible : Visibility.Collapsed;
                    Sync();
                    tb.TextChanged += (s2, e2) => Sync();
                }
                if (shell == null) return;

                void Apply()
                {
                    bool focused = tb.FocusState != FocusState.Unfocused;
                    shell.BorderBrush = focused ? focus : (over ? hover : normal);
                    shell.BorderThickness = new Thickness(focused ? 1.6 : 1);
                }
                Apply();
                tb.GotFocus += (s2, e2) => Apply();
                tb.LostFocus += (s2, e2) => Apply();
                tb.PointerEntered += (s2, e2) => { over = true; Apply(); };
                tb.PointerExited += (s2, e2) => { over = false; Apply(); };
            };
        }
        private static void StripChrome(TextBox tb)
        {
            void Kill()
            {
                var btn = FindByName(tb, "DeleteButton");
                if (btn == null) return;
                if (btn.Parent is Panel pnl) { pnl.Children.Remove(btn); return; }
                btn.Visibility = Visibility.Collapsed;
                btn.Width = 0;
                btn.Opacity = 0;
                btn.IsHitTestVisible = false;
            }
            tb.Loaded += (s, e) =>
            {
                tb.ApplyTemplate();
                Kill();
                tb.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Kill);
                tb.TextChanged += (s2, e2) => Kill();
                tb.GotFocus += (s2, e2) => Kill();
            };
        }

        private static FrameworkElement FindByName(DependencyObject root, string name)
        {
            int n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
                if (child is FrameworkElement fe && fe.Name == name) return fe;
                var deep = FindByName(child, name);
                if (deep != null) return deep;
            }
            return null;
        }

        /// <summary>数字输入框：只收数字；聚焦时右侧显示 −/+ 微调按钮。</summary>
        private sealed class NumField : Grid
        {
            public TextBox Box;
            public string Text => Box.Text;
        }

        private NumField MonNumberInput(string text, int maxLen, double width)
        {
            var host = new NumField { Width = width, Height = FormH };
            var tb = MonInput(text, maxLen);
            tb.TextAlignment = TextAlignment.Center;
            tb.HorizontalContentAlignment = HorizontalAlignment.Center;
            tb.Padding = new Thickness(6, 0, 18, 0);   // 常驻右侧留白给加减按钮，数字不压按钮
            tb.InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } };
            host.Box = tb;
            bool fixing = false;
            tb.TextChanged += (s, e) =>
            {
                if (fixing) return;
                var raw = tb.Text ?? "";
                var digits = new string(raw.Where(char.IsDigit).ToArray());
                if (digits == raw) return;
                fixing = true;
                tb.Text = digits;
                tb.SelectionStart = digits.Length;
                fixing = false;
            };
            host.Children.Add(tb);

            var stepper = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Spacing = 0,
                Width = 12,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0),
                Visibility = Visibility.Collapsed
            };

            Button StepBtn(string glyph, int delta)
            {
                var b = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Width = 12, Height = 10, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(3), IsTabStop = false,
                    Content = new FontIcon { Glyph = glyph, FontSize = 6.5, Foreground = Ui.B(P.Muted) }
                };
                b.Click += (s, e) =>
                {
                    int v = ParseInt(tb.Text, 1);
                    v = Math.Max(1, v + delta);
                    tb.Text = v.ToString();
                    tb.SelectionStart = tb.Text.Length;
                    tb.Focus(FocusState.Programmatic);
                };
                return b;
            }

            stepper.Children.Add(StepBtn("\uE710", 1));
            stepper.Children.Add(StepBtn("\uE738", -1));
            host.Children.Add(stepper);

            bool pointerInside = false;
            // 聚焦只显示加减按钮，不改内边距，数字位置保持不动
            void Show() { stepper.Visibility = Visibility.Visible; }
            void Hide() { stepper.Visibility = Visibility.Collapsed; }
            tb.GotFocus += (s, e) => Show();
            tb.LostFocus += (s, e) => { if (!pointerInside) Hide(); };
            host.PointerEntered += (s, e) => pointerInside = true;
            host.PointerExited += (s, e) =>
            {
                pointerInside = false;
                if (tb.FocusState == FocusState.Unfocused) Hide();
            };
            return host;
        }

        private Border MonFormCard(UIElement child)
        {
            return new Border
            {
                Background = Ui.B(P.Surface2),
                BorderBrush = Ui.B(P.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 4, 0, 4),
                Child = child
            };
        }

        private StackPanel ColorDots(string selected, Action<string> onPick, List<Button> keep)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            foreach (var c in MonColors)
            {
                bool on = c == selected;
                var dot = new Button
                {
                    Width = 15, Height = 15, Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(8),
                    Background = Ui.B(Theme.DotColor(c)),
                    BorderThickness = new Thickness(2),
                    BorderBrush = Ui.B(on ? P.Ink : Colors.Transparent),
                    Tag = c
                };
                dot.Click += (s, e) =>
                {
                    onPick((string)dot.Tag);
                    foreach (var b in keep) b.BorderBrush = Ui.B((string)b.Tag == (string)dot.Tag ? P.Ink : Colors.Transparent);
                };
                keep.Add(dot);
                row.Children.Add(dot);
            }
            return row;
        }

        private Button IconMiniBtn(string glyph, bool active)
        {
            return new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Width = 24, Height = 22, Padding = new Thickness(0),
                CornerRadius = new CornerRadius(6),
                Background = Ui.B(active ? P.AccentSoft : Colors.Transparent),
                VerticalAlignment = VerticalAlignment.Center,
                Content = Ui.I(glyph, 10, active ? P.Accent : P.Faint)
            };
        }

        private Button SmallTextBtn(string text, Action act, bool accent)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Height = 26,
                Padding = new Thickness(8, 0, 8, 0),
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center,
                Content = Ui.T(text, 10.5, accent ? P.Accent : P.Muted, semi: true)
            };
            b.Click += (s, e) => act();
            return b;
        }

        private Button SmallPrimaryBtn(string text, Action act)
        {
            var b = new Button
            {
                Style = (Style)Application.Current.Resources["PrimaryBtnStyle"],
                Height = 26,
                Padding = new Thickness(12, 0, 12, 0),
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center,
                Content = Ui.T(text, 10.5, Colors.White, semi: true)
            };
            b.Click += (s, e) => act();
            return b;
        }

        private UIElement RowSeparator()
        {
            return new Border
            {
                Height = 1,
                Background = Ui.B(Theme.WithAlpha(P.Line, 0.7)),
                Margin = new Thickness(12, 0, 4, 0)
            };
        }

        private UIElement EmptyHint(string text)
        {
            return new Border
            {
                Padding = new Thickness(6, 6, 6, 8),
                Child = Ui.T(text, 10.5, P.Faint)
            };
        }

        private void ShowMonMenu(FrameworkElement anchor, string head, (string icon, string text, Action act, bool danger)[] items)
        {
            var panel = new StackPanel { Spacing = 1, MinWidth = 140 };
            if (!string.IsNullOrEmpty(head))
            {
                var headText = Ui.T(head, 10.5, P.Faint, semi: true);
                headText.TextTrimming = TextTrimming.CharacterEllipsis;
                headText.MaxWidth = 130;
                panel.Children.Add(new Border { Padding = new Thickness(8, 2, 8, 5), Child = headText });
            }
            var flyout = new Flyout
            {
                Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
                Content = new Border
                {
                    Background = Ui.B(P.Surface),
                    BorderBrush = Ui.B(P.Line),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(4),
                    Child = panel
                }
            };
            foreach (var item in items)
            {
                var b = new Button
                {
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Height = 29,
                    Padding = new Thickness(8, 0, 10, 0),
                    CornerRadius = new CornerRadius(7),
                    IsTabStop = false
                };
                var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
                content.Children.Add(Ui.I(item.icon, 11, item.danger ? Danger : P.Muted));
                content.Children.Add(Ui.T(item.text, 11.5, item.danger ? Danger : P.Ink2));
                b.Content = content;
                b.Click += (s, e) =>
                {
                    flyout.Hide();
                    item.act();
                };
                panel.Children.Add(b);
            }
            flyout.ShowAt(anchor);
        }

        private static int ParseInt(string text, int fallback)
        {
            return int.TryParse((text ?? "").Trim(), out var v) ? v : fallback;
        }

        private static string DateText(string iso)
        {
            return DateTime.TryParse(iso, out var d) ? d.ToString("yyyy/MM/dd") : DateTime.Today.ToString("yyyy/MM/dd");
        }

        /* ================= 数据操作 ================= */

        internal void BumpGoal(Goal g, int dir)
        {
            int next = g.Count + dir * Math.Max(1, g.Step);
            g.Count = Math.Clamp(next, 0, g.Target);
            Persist();
            RenderMonitors();
            RenderCompact();
            RenderFooter();
        }

        private void DeleteGoal(Goal g)
        {
            S.Goals.Remove(g);
            Persist();
            RenderMonitors();
            RenderCompact();
            RenderFooter();
            ShowToast($"已删除目标「{g.Label}」");
        }

        private void DeleteTracker(Tracker t)
        {
            S.Trackers.Remove(t);
            Persist();
            RenderMonitors();
            RenderCompact();
            ShowToast($"已删除追踪「{t.Name}」");
        }
    }
}


















