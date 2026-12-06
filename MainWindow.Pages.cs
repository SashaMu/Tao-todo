using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace TaoTodo
{
    public sealed partial class MainWindow
    {
        internal void OpenPage(string mode)
        {
            PageMode = mode;
            if (mode == "history")
            {
                var now = DateTime.Now;
                HistYear = now.Year;
                HistMonth = now.Month;
                HistTab = "calendar";
                HistSelectedDay = now.ToString("yyyy-MM-dd");
                HistWeekStart = StartOfWeek(now);
            }
            LayoutRoot.Visibility = Visibility.Collapsed;
            PageHost.Visibility = Visibility.Visible;
            PageTitle.Text = mode == "settings" ? "设置" : "回顾";
            PageSubtitle.Text = mode == "settings" ? "外观、行为与回顾选项" : "按时间查看每天完成过的待办";
            RenderPage();
        }

        private void ClosePage()
        {
            PageMode = null;
            PageHost.Visibility = Visibility.Collapsed;
            LayoutRoot.Visibility = Visibility.Visible;
            RenderAll();
        }

        private void PageBack_Click(object sender, RoutedEventArgs e) => ClosePage();
        private void PageClose_Click(object sender, RoutedEventArgs e) => ClosePage();

        private void RenderPagesIfOpen()
        {
            if (PageMode == null) return;
            if (PageHost.Visibility != Visibility.Visible) return;
            RenderPage();
        }

        private void RenderPage()
        {
            if (PageMode == "settings") BuildSettings();
            else BuildHistory();
        }

        private Border Card(UIElement child, double pad = 12)
        {
            return new Border
            {
                Background = Ui.B(P.Surface),
                BorderBrush = Ui.B(P.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(pad),
                Child = child
            };
        }

        private void BuildSettings()
        {
            PageBody.Children.Clear();
            // 回顾页会把「月份导航 / 页签 / 月历」放进 PageFixed，切回设置时必须清掉，否则残留
            PageFixed.Children.Clear();

            /* 外观皮肤 */
            var themeGrid = new Grid { ColumnSpacing = 6, RowSpacing = 6, Margin = new Thickness(0, 2, 0, 0) };
            for (int i = 0; i < 3; i++)
                themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            themeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < Theme.Order.Length; i++)
            {
                var id = Theme.Order[i];
                var pal = Theme.Get(id);
                bool active = S.Theme == id;

                // 色块：淡色底 + 右端圆点，颜色只靠这一小块和圆点体现
                var swatchBase = P.Dark ? pal.Surface2 : pal.Surface;
                var dot = new Border
                {
                    Width = 10,
                    Height = 10,
                    CornerRadius = new CornerRadius(5),
                    Background = Ui.B(pal.Accent),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };

                var swatch = new Border
                {
                    Height = 26,
                    CornerRadius = new CornerRadius(6),
                    Background = Ui.B(Theme.Blend(pal.Accent, swatchBase, 0.87)),
                    Child = dot
                };

                var name = Ui.T(pal.Name, 10.5, active ? pal.Accent : P.Ink2, semi: true);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                name.TextAlignment = TextAlignment.Center;

                var inner = new StackPanel { Spacing = 4 };
                inner.Children.Add(swatch);
                inner.Children.Add(name);

                var tile = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(active ? 1.6 : 1),
                    BorderBrush = Ui.B(active ? pal.Accent : P.Line),
                    Background = Ui.B(active ? Theme.Blend(pal.Accent, P.Surface, 0.93) : P.Surface),
                    Padding = new Thickness(7, 7, 7, 6),
                    Child = inner
                };
                tile.PointerPressed += (s, e) =>
                {
                    S.Theme = id;
                    P = Theme.Get(id);
                    Persist();
                    ApplyPalette();
                    RenderAll();
                    BuildSettings();
                    e.Handled = true;
                };

                Grid.SetColumn(tile, i % 3);
                Grid.SetRow(tile, i / 3);
                themeGrid.Children.Add(tile);
            }
            PageBody.Children.Add(SectionCard("外观皮肤", "6 款渐变配色，支持极夜暗黑模式", themeGrid));

            /* 新手使用教程 */
            var replay = new Button
            {
                Content = Ui.T("重新查看", 10.5, P.Accent, semi: true),
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0)
            };
            replay.Click += (s, e) =>
            {
                S.OnboardingDone = false;
                _onbStep = 0;
                Persist();
                ClosePage();
                MaybeShowOnboarding();
            };
            PageBody.Children.Add(SectionCard("新手使用教程", "30 秒重温核心功能", null, replay));

            // 版本信息（按需求不展示版本框）

            /* 字体大小 */
            var fontSeg = Segmented(new[]
            {
                ("small", "小"), ("normal", "标准"), ("large", "大"), ("xlarge", "视障人士")
            }, S.FontSize, id =>
            {
                S.FontSize = id;
                _fs = FontScale(S.FontSize);
                Persist();
                RenderAll();
            }, stretch: true);
            PageBody.Children.Add(SectionCard("字体大小", "调节任务、目标与回顾的文字大小，「视障人士」约放大 1.2 倍", fontSeg));

            /* 界面布局 */
            var layoutPanel = new StackPanel { Spacing = 6 };
            layoutPanel.Children.Add(OptionRow("上下分栏（默认）", "上半部分待办，下半部分目标与追踪，一屏同看",
                S.LayoutMode == "split", () =>
                {
                    S.LayoutMode = "split";
                    Persist();
                    RenderAll();
                    BuildSettings();
                }));
            layoutPanel.Children.Add(OptionRow("双页切换", "顶部两枚页签，切换待办清单与目标追踪，专注无干扰",
                S.LayoutMode == "tabs", () =>
                {
                    S.LayoutMode = "tabs";
                    Persist();
                    RenderAll();
                    BuildSettings();
                }));
            PageBody.Children.Add(SectionCard("界面布局", null, layoutPanel));

            /* 专注模式 */
            var focusPanel = new StackPanel { Spacing = 4 };
            var fRow = new Grid();
            fRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fRow.Children.Add(Ui.T("专注时的不透明度", 11, P.Ink2));
            var fVal = Ui.T(Math.Round(S.FocusOpacity * 100) + "%", 11, P.Accent, semi: true);
            Grid.SetColumn(fVal, 1);
            fRow.Children.Add(fVal);
            focusPanel.Children.Add(fRow);
            var fSlider = new Slider
            {
                Minimum = 40,
                Maximum = 95,
                Value = S.FocusOpacity * 100,
                StepFrequency = 1,
                IsThumbToolTipEnabled = false,
                Margin = new Thickness(0, 2, 0, 0)
            };
            fSlider.ValueChanged += (s, e) =>
            {
                S.FocusOpacity = e.NewValue / 100;
                fVal.Text = Math.Round(e.NewValue) + "%";
                if (S.FocusMode && _translucent)
                {
                    ApplyTranslucency();
                    FocusOpacityText.Text = Math.Round(e.NewValue) + "%";
                }
                Persist();
            };
            focusPanel.Children.Add(fSlider);
            PageBody.Children.Add(SectionCard("专注模式", "专注栏点「透明化」后半透显示，点百分比可随时调整", focusPanel));

            /* 点击 × 时 */
            var closeSeg = Segmented(new[] { ("tray", "最小化到托盘"), ("exit", "直接退出") },
                S.CloseAction, id =>
                {
                    S.CloseAction = id;
                    Persist();
                }, stretch: true);
            PageBody.Children.Add(SectionCard("点击 × 时", "选择关闭按钮的行为", closeSeg));

            /* 周总结 */
            var weekCard = SectionCard("周总结", "在「回顾」里增加一个按周查看待办的页面",
                null, Switch(S.WeeklyReview, on =>
                {
                    S.WeeklyReview = on;
                    if (!on && HistTab == "week") HistTab = "calendar";
                    Persist();
                    BuildSettings();
                }));
            PageBody.Children.Add(weekCard);

            /* 自动归档 */
            var archPanel = new StackPanel { Spacing = 9 };
            var whenRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            whenRow.Children.Add(Ui.T("每月", 11, P.Muted));

            var dayBox = new ComboBox
            {
                Height = 30,
                Width = 78,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(8)
            };
            for (int d = 1; d <= 31; d++) dayBox.Items.Add(new ComboBoxItem { Content = d + " 日", FontSize = 11 });
            dayBox.SelectedIndex = Math.Clamp(S.ArchiveDay - 1, 0, 30);
            dayBox.SelectionChanged += (s, e) =>
            {
                if (dayBox.SelectedIndex < 0) return;
                S.ArchiveDay = dayBox.SelectedIndex + 1;
                Persist();
                BuildSettings();
            };
            whenRow.Children.Add(dayBox);
            whenRow.Children.Add(Ui.T("时间", 11, P.Muted));

            var (ah, am) = StateLogic.ParseTime(S.ArchiveTime);
            var timeBox = new TextBox
            {
                Text = StateLogic.TimeText(ah, am),
                Width = 56,
                Height = 26,
                FontSize = 11,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = Ui.B(Colors.Transparent),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            void CommitTime()
            {
                var parsed = StateLogic.ParseTime(timeBox.Text);
                S.ArchiveTime = StateLogic.TimeText(parsed.H, parsed.M);
                Persist();
                BuildSettings();
            }
            timeBox.LostFocus += (s, e) => CommitTime();
            timeBox.KeyDown += (s, e) =>
            {
                if (e.Key == Windows.System.VirtualKey.Enter) CommitTime();
            };

            var timeField = new Border
            {
                Background = Ui.B(P.Surface2),
                BorderBrush = Ui.B(P.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(4, 1, 6, 1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 2,
                    Children =
                    {
                        timeBox,
                        Ui.I("\uE823", 10, P.Muted)
                    }
                }
            };
            whenRow.Children.Add(timeField);
            archPanel.Children.Add(whenRow);

            var next = StateLogic.NextArchiveMoment(DateTime.Now, S.ArchiveDay, S.ArchiveTime);
            var nextTb = Ui.T("下次自动归档　" + StateLogic.DateTimeCn(next), 10.5, P.Ink2, semi: true);
            nextTb.TextWrapping = TextWrapping.Wrap;
            archPanel.Children.Add(nextTb);
            var hint = Ui.T("若当月天数少于所选日期，将按当月最后一天触发。", 9.5, P.Faint);
            hint.TextWrapping = TextWrapping.Wrap;
            archPanel.Children.Add(hint);

            var archNow = new Button
            {
                Content = Ui.T("立即归档已完成", 10.5, P.Accent, semi: true),
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 2, 0, 0)
            };
            archNow.Click += (s, e) =>
            {
                int n = ArchiveDoneNow();
                RenderAll();
                ShowToast(n > 0 ? $"已归档 {n} 条完成待办" : "没有可归档的完成待办");
                BuildSettings();
            };
            archPanel.Children.Add(archNow);

            var archCard = SectionCard("自动归档", "每月按设定的日期把已完成待办移入「回顾」", archPanel,
                Switch(S.AutoArchive, on =>
                {
                    S.AutoArchive = on;
                    if (on) AutoArchiveIfNeeded();
                    Persist();
                    BuildSettings();
                }));
            PageBody.Children.Add(archCard);

            /* 数据存储位置 */
            var dataPanel = new StackPanel { Spacing = 8 };
            var path = Ui.T(Store.Dir, 9.5, P.Muted);
            path.TextWrapping = TextWrapping.Wrap;
            dataPanel.Children.Add(path);
            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var openBtn = new Button
            {
                Content = Ui.T("打开数据文件夹", 10.5, P.Ink2, semi: true),
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0)
            };
            openBtn.Click += (s, e) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(Store.Dir);
                    System.Diagnostics.Process.Start("explorer.exe", Store.Dir);
                }
                catch
                {
                }
            };
            btnRow.Children.Add(openBtn);
            var backupBtn = new Button
            {
                Content = Ui.T("备份数据", 10.5, P.Ink2, semi: true),
                Style = (Style)Application.Current.Resources["ChipBtnStyle"],
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0)
            };
            backupBtn.Click += (s, e) =>
            {
                try
                {
                    var dir = System.IO.Path.Combine(Store.Dir, "backup");
                    System.IO.Directory.CreateDirectory(dir);
                    var target = System.IO.Path.Combine(dir, "data-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json");
                    Store.Save(S);
                    System.IO.File.Copy(Store.FilePath, target, true);
                    ShowToast("已备份到 backup 文件夹");
                }
                catch
                {
                    ShowToast("备份失败，请稍后再试");
                }
            };
            btnRow.Children.Add(backupBtn);
            dataPanel.Children.Add(btnRow);
            PageBody.Children.Add(SectionCard("数据存储位置", "纯本地存储，数据只保存在本机", dataPanel));

            var footer = Ui.T("Tao-todo 1.0.0 · 本地存储 · 无账号", 9.5, P.Faint);
            footer.HorizontalAlignment = HorizontalAlignment.Center;
            footer.Margin = new Thickness(0, 6, 0, 8);
            PageBody.Children.Add(footer);
        }

        /* ---------------- 设置页控件 ---------------- */

        private Border SectionCard(string title, string sub, UIElement body, FrameworkElement right = null)
        {
            var panel = new StackPanel { Spacing = 8 };
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            texts.Children.Add(Ui.T(title, 13, P.Ink, semi: true));
            if (!string.IsNullOrEmpty(sub))
            {
                var s = Ui.T(sub, 9.5, P.Faint);
                s.TextWrapping = TextWrapping.Wrap;
                texts.Children.Add(s);
            }
            head.Children.Add(texts);
            if (right != null)
            {
                right.VerticalAlignment = VerticalAlignment.Center;
                right.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetColumn(right, 1);
                head.Children.Add(right);
            }
            panel.Children.Add(head);
            if (body != null) panel.Children.Add(body);
            return Card(panel, 11);
        }

        private Border Segmented((string Id, string Label)[] items, string selected, Action<string> pick, bool stretch = false)
        {
            var outer = new Border
            {
                Background = Ui.B(P.Surface2),
                BorderBrush = Ui.B(P.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(2)
            };

            Panel host;
            if (stretch)
            {
                var g = new Grid { ColumnSpacing = 2 };
                for (int i = 0; i < items.Length; i++)
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                host = g;
            }
            else
            {
                host = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            }

            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                bool on = item.Id == selected;
                var b = new Button
                {
                    Content = Ui.T(item.Label, 11, on ? P.Accent : P.Muted, semi: on),
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Height = 27,
                    Padding = new Thickness(6, 0, 6, 0),
                    CornerRadius = new CornerRadius(8),
                    Background = Ui.B(on ? P.Surface : Colors.Transparent),
                    BorderThickness = new Thickness(on ? 1 : 0),
                    BorderBrush = Ui.B(on ? P.AccentLine : Colors.Transparent),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center
                };
                b.Click += (s, e) =>
                {
                    if (item.Id == selected) return;
                    pick(item.Id);
                    BuildSettings();
                };
                if (stretch) Grid.SetColumn(b, i);
                host.Children.Add(b);
            }

            outer.Child = host;
            return outer;
        }

        private Border OptionRow(string title, string desc, bool selected, Action pick)
        {
            var ring = new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(selected ? 4.5 : 1.2),
                BorderBrush = Ui.B(selected ? P.Accent : Theme.WithAlpha(P.Faint, 0.9)),
                Background = Ui.B(Colors.Transparent),
                VerticalAlignment = VerticalAlignment.Center
            };

            var texts = new StackPanel { Spacing = 1 };
            texts.Children.Add(Ui.T(title, 11.5, selected ? P.Accent : P.Ink, semi: true));
            var d = Ui.T(desc, 9.5, P.Muted);
            d.TextWrapping = TextWrapping.Wrap;
            texts.Children.Add(d);

            var g = new Grid { ColumnSpacing = 8 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(ring);
            Grid.SetColumn(texts, 1);
            g.Children.Add(texts);

            var bd = new Border
            {
                Background = Ui.B(selected ? P.AccentSoft : Colors.Transparent),
                BorderBrush = Ui.B(selected ? P.AccentLine : P.Line),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 8, 9, 8),
                Child = g
            };
            bd.PointerPressed += (s, e) =>
            {
                pick();
                e.Handled = true;
            };
            return bd;
        }

        private Border Switch(bool on, Action<bool> change)
        {
            var knob = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = Ui.B(Colors.White),
                Margin = new Thickness(2),
                HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            var track = new Border
            {
                Width = 40,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = Ui.B(on ? P.Accent : Theme.WithAlpha(P.Faint, 0.45)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = knob
            };
            track.PointerPressed += (s, e) =>
            {
                change(!on);
                e.Handled = true;
            };
            return track;
        }

        private static double FontScale(string size) => size switch
        {
            "small" => 0.92,
            "large" => 1.08,
            "xlarge" => 1.16,
            _ => 1.0
        };

        /// <summary>固定高度卡片：两个总结页签的同名组件高度一致，切换不跳动。</summary>
        private Border SizedCard(UIElement content, double pad, double height)
        {
            var bd = Card(content, pad);
            bd.MinHeight = height;
            return bd;
        }

        /// <summary>标签分布：标签名 + 进度条 + 条数（与原版回顾页一致）。</summary>
        private UIElement TagDistribution(IEnumerable<TodoTask> doneTasks)
        {
            var list = doneTasks.ToList();
            var rows = S.Tags
                .Select(tag => (tag.Name, Count: list.Count(t => t.Tags.Contains(tag.Id))))
                .Where(x => x.Count > 0)
                .OrderByDescending(x => x.Count)
                .ToList();

            var panel = new StackPanel { Spacing = 9 };
            panel.Children.Add(Ui.T("标签分布", 11.5, P.Ink2, semi: true));

            if (rows.Count == 0)
            {
                panel.Children.Add(Ui.T("这段时间还没有完成的带标签待办", 10.5, P.Faint));
                return SizedCard(panel, 11, 62);
            }

            int max = rows.Max(r => r.Count);
            foreach (var (name, count) in rows)
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var label = Ui.T(name, 10, P.Ink2);
                label.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(label);

                var track = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center };
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(count, GridUnitType.Star) });
                track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, max - count), GridUnitType.Star) });

                var back = new Border
                {
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = Ui.B(Theme.WithAlpha(P.Accent, 0.14))
                };
                Grid.SetColumnSpan(back, 2);
                track.Children.Add(back);

                var fill = new Border
                {
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = Ui.B(P.Accent)
                };
                Grid.SetColumn(fill, 0);
                track.Children.Add(fill);

                Grid.SetColumn(track, 1);
                row.Children.Add(track);

                var num = Ui.T(count.ToString(), 10, P.Muted, semi: true);
                Grid.SetColumn(num, 2);
                row.Children.Add(num);

                panel.Children.Add(row);
            }

            return SizedCard(panel, 11, 62);
        }

        /* ---------------- 回顾 ---------------- */

        /// <summary>2×2 统计卡片：小号灰色标题在上，大号主色数字在下（与原版回顾页一致）。</summary>
        private UIElement StatCards((string Label, string Value)[] items)
        {
            var grid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int rows = (items.Length + 1) / 2;
            for (int i = 0; i < rows; i++)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (int i = 0; i < items.Length; i++)
            {
                var (label, value) = items[i];
                var text = new StackPanel { Spacing = 3 };
                text.Children.Add(Ui.T(label, 10, P.Muted));
                var v = Ui.T(value, 21, P.Accent, bold: true);
                text.Children.Add(v);

                var card = new Border
                {
                    Background = Ui.B(P.Surface),
                    BorderBrush = Ui.B(P.Line),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(11),
                    Height = 70,
                    Child = text
                };
                Grid.SetColumn(card, i % 2);
                Grid.SetRow(card, i / 2);
                grid.Children.Add(card);
            }
            return grid;
        }

        private void BuildHistory()
        {
            PageBody.Children.Clear();
            PageFixed.Children.Clear();

            if (HistTab == "week" && S.WeeklyReview)
            {
                PageBody.Children.Add(BuildWeekly());
                return;
            }

            int monthDone = S.Tasks.Count(t =>
            {
                if (t.DoneAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.DoneAt).LocalDateTime;
                return d.Year == HistYear && d.Month == HistMonth;
            });
            // 本月归档数：已完成按完成日、未完成按创建日归入月份
            int monthArchived = S.Tasks.Count(t =>
            {
                if (!t.Archived) return false;
                long ms = t.DoneAt > 0 ? t.DoneAt : t.CreatedAt;
                if (ms <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
                return d.Year == HistYear && d.Month == HistMonth;
            });
            PageSubtitle.Text = HistTab == "summary"
                ? $"{HistMonth} 月完成 {monthDone} 条 · 含归档 {monthArchived} 条 · 本月汇总"
                : $"{HistMonth} 月 {monthDone} 条记录 · 含归档 {monthArchived} 条 · 点击日期查看";

            // 导航 + 页签固定在顶部
            PageFixed.Children.Add(BuildMonthNav());
            PageFixed.Children.Add(BuildHistoryTabs());

            if (HistTab == "calendar")
            {
                // 月份切换后，把选中日拉回该月范围内，列表只显示对应月份的数据
                EnsureSelectedDayInMonth();
                // 月历网格也固定，只有下方「所选日期明细」滚动
                PageFixed.Children.Add(BuildCalendarCard());
                var list = BuildSelectedDayList();
                if (list != null) PageBody.Children.Add(list);
            }
            else
            {
                PageBody.Children.Add(BuildMonthSummary());
            }
        }

        /// <summary>保证选中日期落在当前显示的月份内；不在则挑今天或当月最后一个有记录的日期。</summary>
        private void EnsureSelectedDayInMonth()
        {
            if (!string.IsNullOrEmpty(HistSelectedDay) && DateTime.TryParse(HistSelectedDay, out var sel)
                && sel.Year == HistYear && sel.Month == HistMonth)
                return;

            var today = DateTime.Today;
            if (today.Year == HistYear && today.Month == HistMonth)
            {
                HistSelectedDay = today.ToString("yyyy-MM-dd");
                return;
            }

            for (int d = DateTime.DaysInMonth(HistYear, HistMonth); d >= 1; d--)
            {
                var date = new DateTime(HistYear, HistMonth, d);
                if (TaskEntriesOn(date).Count > 0)
                {
                    HistSelectedDay = date.ToString("yyyy-MM-dd");
                    return;
                }
            }
            HistSelectedDay = "";
        }

        private UIElement BuildMonthNav()
        {
            var nav = new Grid { Margin = new Thickness(0, 0, 0, 2), Height = 30 };
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var prev = new Button { Style = (Style)Application.Current.Resources["IconBtnStyle"], Content = Ui.I("\uE76B", 9, P.Muted), VerticalAlignment = VerticalAlignment.Center };
            prev.Click += (s, e) =>
            {
                HistMonth--;
                if (HistMonth < 1) { HistMonth = 12; HistYear--; }
                BuildHistory();
            };

            var label = Ui.T($"{HistYear} 年 {HistMonth} 月", 14, P.Ink, bold: true);
            label.VerticalAlignment = VerticalAlignment.Center;

            var next = new Button { Style = (Style)Application.Current.Resources["IconBtnStyle"], Content = Ui.I("\uE76C", 9, P.Muted), VerticalAlignment = VerticalAlignment.Center };
            next.Click += (s, e) =>
            {
                HistMonth++;
                if (HistMonth > 12) { HistMonth = 1; HistYear++; }
                BuildHistory();
            };

            // 箭头紧贴年月，整组水平居中
            var center = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            center.Children.Add(prev);
            center.Children.Add(label);
            center.Children.Add(next);
            Grid.SetColumn(center, 1);
            nav.Children.Add(center);

            var monthBtn = new Button
            {
                Content = "本月",
                Style = (Style)Application.Current.Resources["NavChipBtnStyle"],
                Height = 28,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            monthBtn.Click += (s, e) =>
            {
                var now = DateTime.Now;
                HistYear = now.Year;
                HistMonth = now.Month;
                HistSelectedDay = now.ToString("yyyy-MM-dd");
                BuildHistory();
            };
            Grid.SetColumn(monthBtn, 2);
            nav.Children.Add(monthBtn);
            return nav;
        }
        private UIElement BuildHistoryTabs()
        {
            var items = S.WeeklyReview
                ? new[] { ("calendar", "月历"), ("week", "周总结"), ("summary", "月度总结") }
                : new[] { ("calendar", "月历"), ("summary", "月度总结") };

            var outer = new Border
            {
                Background = Ui.B(Theme.WithAlpha(P.Accent, 0.09)),
                BorderBrush = Ui.B(Theme.WithAlpha(P.Accent, 0.10)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(4),
                Height = 42,
                Margin = new Thickness(0, 0, 0, 2)
            };

            var grid = new Grid { ColumnSpacing = 4 };
            for (int i = 0; i < items.Length; i++)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            for (int i = 0; i < items.Length; i++)
            {
                var (id, text) = items[i];
                bool on = HistTab == id;
                var b = new Button
                {
                    Content = text,
                    Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                    Height = 34,
                    FontSize = 12,
                    FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                    Foreground = Ui.B(on ? P.Accent : P.Ink2),
                    Background = Ui.B(on ? P.Surface : Colors.Transparent),
                    BorderBrush = Ui.B(on ? P.AccentLine : Colors.Transparent),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                b.Click += (s, e) =>
                {
                    HistTab = id;
                    BuildHistory();
                    PageScroll.ChangeView(null, 0, null, true);
                };
                Grid.SetColumn(b, i);
                grid.Children.Add(b);
            }

            outer.Child = grid;
            return outer;
        }

        /* ---------------- 周总结 ---------------- */

        private UIElement BuildWeekly()
        {
            var host = new StackPanel { Spacing = 8 };
            var start = HistWeekStart.Date;
            var end = start.AddDays(6);

            var nav = new Grid { Margin = new Thickness(0, 0, 0, 2), Height = 30 };
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            nav.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var prev = new Button { Style = (Style)Application.Current.Resources["IconBtnStyle"], Content = Ui.I("\uE76B", 9, P.Muted), VerticalAlignment = VerticalAlignment.Center };
            prev.Click += (s, e) =>
            {
                HistWeekStart = start.AddDays(-7);
                BuildHistory();
            };

            var label = Ui.T($"{start.Month} 月 {start.Day} 日 – {end.Month} 月 {end.Day} 日", 13, P.Ink, bold: true);
            label.VerticalAlignment = VerticalAlignment.Center;

            var next = new Button { Style = (Style)Application.Current.Resources["IconBtnStyle"], Content = Ui.I("\uE76C", 9, P.Muted), VerticalAlignment = VerticalAlignment.Center };
            next.Click += (s, e) =>
            {
                HistWeekStart = start.AddDays(7);
                BuildHistory();
            };

            var center = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            center.Children.Add(prev);
            center.Children.Add(label);
            center.Children.Add(next);
            Grid.SetColumn(center, 1);
            nav.Children.Add(center);

            var thisWeek = new Button
            {
                Content = "本周",
                Style = (Style)Application.Current.Resources["NavChipBtnStyle"],
                Height = 28,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            thisWeek.Click += (s, e) =>
            {
                HistWeekStart = StartOfWeek(DateTime.Today);
                BuildHistory();
            };
            Grid.SetColumn(thisWeek, 2);
            nav.Children.Add(thisWeek);
            PageFixed.Children.Add(nav);
            PageFixed.Children.Add(BuildHistoryTabs());

            var days = Enumerable.Range(0, 7).Select(i => start.AddDays(i)).ToList();
            var counts = days.Select(d => TasksDoneOn(d).Count()).ToList();
            int total = counts.Sum();
            int active = counts.Count(c => c > 0);
            int weekArchived = S.Tasks.Count(t =>
            {
                if (!t.Archived) return false;
                long ms = t.DoneAt > 0 ? t.DoneAt : t.CreatedAt;
                if (ms <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime.Date;
                return d >= start && d <= end;
            });
            PageSubtitle.Text = $"本周 {total} 条记录 · 含归档 {weekArchived} 条 · 按天查看";

            // 概览
            int created = S.Tasks.Count(t =>
            {
                if (t.CreatedAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.CreatedAt).LocalDateTime.Date;
                return d >= start && d <= end;
            });
            string rate = created == 0 ? "—" : Math.Min(100, (int)Math.Round(total * 100.0 / created)) + "%";
            host.Children.Add(StatCards(new[]
            {
                ("新增待办", created.ToString()),
                ("已完成", total.ToString()),
                ("完成率", rate),
                ("活跃天数", active.ToString())
            }));

            var weekDone = S.Tasks.Where(t =>
            {
                if (t.DoneAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.DoneAt).LocalDateTime.Date;
                return d >= start && d <= end;
            }).ToList();

            // 柱状图
            var chartCard = new StackPanel { Spacing = 6 };
            chartCard.Children.Add(Ui.T("每日完成", 11.5, P.Ink2, semi: true));
            var chart = new Grid { Height = 86, Margin = new Thickness(0, 2, 0, 0) };
            for (int i = 0; i < 7; i++)
                chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int max = Math.Max(1, counts.Max());

            for (int i = 0; i < 7; i++)
            {
                var day = days[i];
                bool isToday = day.Date == DateTime.Today;
                var col = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
                var num = Ui.T(counts[i] > 0 ? counts[i].ToString() : "", 9, isToday ? P.Accent : P.Muted, semi: true);
                num.HorizontalAlignment = HorizontalAlignment.Center;
                num.Height = 12;
                col.Children.Add(num);

                double h = counts[i] == 0 ? 5 : 10 + 38.0 * counts[i] / max;
                var bar = new Border
                {
                    Width = 16,
                    Height = h,
                    CornerRadius = new CornerRadius(5),
                    Background = Ui.B(counts[i] == 0
                        ? Theme.WithAlpha(P.Faint, 0.25)
                        : (isToday ? P.Accent : Theme.WithAlpha(P.Accent, 0.45))),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                col.Children.Add(bar);

                var wd = Ui.T(StateLogic.WeekZh(day).Substring(1), 9, isToday ? P.Accent : P.Faint, semi: isToday);
                wd.HorizontalAlignment = HorizontalAlignment.Center;
                col.Children.Add(wd);

                Grid.SetColumn(col, i);
                chart.Children.Add(col);
            }
            chartCard.Children.Add(chart);
            host.Children.Add(SizedCard(chartCard, 11, 134));
            host.Children.Add(TagDistribution(weekDone));

            // 明细（直接显示在页面上，不再套卡片）
            var detail = new StackPanel { Spacing = 2, Margin = new Thickness(2, 4, 2, 0) };
            bool any = false;
            int groupIndex = 0;
            for (int i = 0; i < 7; i++)
            {
                var day = days[i];
                var items = TaskEntriesOn(day);
                if (items.Count == 0) continue;
                any = true;
                int doneCount = items.Count(x => x.Done);
                detail.Children.Add(DayHead($"{day.Month} 月 {day.Day} 日 · {StateLogic.WeekZh(day)}", $"{items.Count} 条 · 完成 {doneCount}", groupIndex == 0 ? 2 : 10));
                groupIndex++;
                foreach (var t in items)
                {
                    detail.Children.Add(ReviewTaskRow(t));
                }
            }
            if (!any) detail.Children.Add(Ui.T("这一周还没有记录", 10.5, P.Faint));
            host.Children.Add(detail);

            return host;
        }

        /// <summary>日期小节头：日期深色加粗，统计信息浅色（参考原版样式）。</summary>
        private UIElement DayHead(string strong, string weak, double topMargin)
        {
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, topMargin, 0, 4)
            };
            row.Children.Add(Ui.T(strong, 10.5, P.Ink2, semi: true));
            row.Children.Add(Ui.T(weak, 10, P.Faint));
            return row;
        }

        private static string Clock(long ms)
        {
            if (ms <= 0) return "—";
            var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
            return $"{d.Month} 月 {d.Day} 日 {d:HH:mm}";
        }

        /// <summary>回顾明细行：标题＋标签，第二行“添加于 … / 完成于 …”（与原版回顾页一致）。</summary>
        private UIElement ReviewTaskRow(TodoTask task, double titleSize = 11)
        {
            var wrap = new StackPanel { Spacing = 3, Margin = new Thickness(0, 3, 0, 3) };

            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            var tick = task.Done
                ? Ui.I("\uE73E", titleSize + 2, Theme.Hex("#0E9384"))
                : Ui.I("\uEA3A", titleSize + 1, P.Faint);
            if (task.Done) tick.FontWeight = Microsoft.UI.Text.FontWeights.Bold;
            tick.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(tick);

            var title = Ui.T(task.Title, titleSize + 1, P.Ink2);
            title.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            title.MaxWidth = task.Archived ? 130 : 200;
            title.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(title);

            foreach (var id in task.Tags.Take(2))
            {
                var tag = S.Tags.FirstOrDefault(x => x.Id == id);
                if (tag == null) continue;
                var pill = TagPill(tag);
                pill.VerticalAlignment = VerticalAlignment.Center;
                line.Children.Add(pill);
            }

            // 徽章行：已归档 / 截止时间各自独占一行，不与「添加于/完成于」挤在一起
            var badges = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 9,
                Margin = new Thickness(titleSize + 6, 1, 0, 0)
            };
            if (task.Archived)
                badges.Children.Add(Ui.T("已归档", 8.5, Theme.Hex("#E4811F"), semi: true));
            if (!task.Done && !string.IsNullOrWhiteSpace(task.Due))
            {
                bool overdue = StateLogic.IsOverdue(task.Due);
                var label = StateLogic.DueLabel(task.Due);
                // 逾期时 DueLabel 已含「逾期 N 天」，不再叠加「截止」
                var text = overdue ? label : $"截止 {label}";
                badges.Children.Add(Ui.T(text, 8.5, overdue ? Theme.Hex("#E5484D") : P.Muted, semi: overdue));
            }

            var meta = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, Margin = new Thickness(titleSize + 6, 0, 0, 0) };
            meta.Children.Add(Ui.T($"添加于 {Clock(task.CreatedAt)}", 8.5, P.Faint));
            if (task.Done && task.DoneAt > 0)
                meta.Children.Add(Ui.T($"完成于 {Clock(task.DoneAt)}", 8.5, Theme.Hex("#0E9384")));
            else if (!task.Done)
                meta.Children.Add(Ui.T("未完成", 9, Theme.Hex("#E4811F"), semi: true));

            // 已归档条目提供「恢复」：回到待办清单，可再次编辑/勾选
            if (task.Archived && !S.Locked)
            {
                var restore = new Button
                {
                    Content = Ui.T("恢复", 9.5, P.Accent, semi: true),
                    Width = 46,
                    Height = 22,
                    Padding = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = Ui.B(P.AccentSoft),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(7)
                };
                ToolTipService.SetToolTip(restore, "恢复到待办清单");
                restore.Click += (s, e) => RestoreTask(task);

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var left = new StackPanel { Spacing = 3 };
                left.Children.Add(line);
                if (badges.Children.Count > 0) left.Children.Add(badges);
                left.Children.Add(meta);
                grid.Children.Add(left);
                Grid.SetColumn(restore, 1);
                grid.Children.Add(restore);
                wrap.Children.Add(grid);

                var rowHostArchived = new Border
                {
                    Background = Ui.B(Colors.Transparent),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(4, 1, 4, 1),
                    Margin = new Thickness(-3, 0, -3, 0),
                    Child = wrap
                };
                rowHostArchived.PointerEntered += (s, e) =>
                    rowHostArchived.Background = Ui.B(Theme.WithAlpha(P.Accent, P.Dark ? 0.10 : 0.045));
                rowHostArchived.PointerExited += (s, e) =>
                    rowHostArchived.Background = Ui.B(Colors.Transparent);
                return rowHostArchived;
            }

            wrap.Children.Add(line);
            if (badges.Children.Count > 0) wrap.Children.Add(badges);
            wrap.Children.Add(meta);

            // 整行包裹：鼠标悬停时轻微加深底色
            var rowHost = new Border
            {
                Background = Ui.B(Colors.Transparent),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(-3, 0, -3, 0),
                Child = wrap
            };
            rowHost.PointerEntered += (s, e) =>
                rowHost.Background = Ui.B(Theme.WithAlpha(P.Accent, P.Dark ? 0.10 : 0.045));
            rowHost.PointerExited += (s, e) =>
                rowHost.Background = Ui.B(Colors.Transparent);
            return rowHost;
        }

        /// <summary>把已归档的待办恢复到清单：取消归档、放回未完成状态。</summary>
        private void RestoreTask(TodoTask task)
        {
            if (S.Locked) { ShowToast("已锁定：解锁后可恢复"); return; }
            task.Archived = false;
            task.Done = false;
            task.DoneAt = 0;
            Persist();
            RenderAll();
            ShowToast($"已恢复「{task.Title}」到待办清单");
        }

        private IEnumerable<TodoTask> TasksDoneOn(DateTime day)
        {
            return S.Tasks.Where(t =>
            {
                if (t.DoneAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.DoneAt).LocalDateTime.Date;
                return d == day.Date;
            });
        }

        /// <summary>某天的回顾条目：当天完成的 + 当天添加但仍未完成的。</summary>
        private List<TodoTask> TaskEntriesOn(DateTime day)
        {
            var done = TasksDoneOn(day).OrderBy(t => t.DoneAt).ToList();
            var today = DateTime.Today;
            var dayDate = day.Date;

            // 未完成条目：当天添加的 + 从更早日期遗留至今仍未完成的（未归档）
            var pending = S.Tasks
                .Where(t => !t.Done && t.CreatedAt > 0)
                .Where(t =>
                {
                    var created = DateTimeOffset.FromUnixTimeMilliseconds(t.CreatedAt).LocalDateTime.Date;
                    if (created == dayDate) return true;
                    // 遗留未完成：创建日早于所选日，且所选日不晚于今天
                    return !t.Archived && created < dayDate && dayDate <= today;
                })
                .OrderBy(t => t.CreatedAt)
                .ToList();

            var doneIds = new HashSet<string>(done.Select(t => t.Id));
            pending.RemoveAll(t => doneIds.Contains(t.Id));
            return done.Concat(pending).ToList();
        }

        private static DateTime TaskEntryDate(TodoTask t)
        {
            long ms = t.DoneAt > 0 ? t.DoneAt : t.CreatedAt;
            return DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime.Date;
        }

        private UIElement BuildCalendarCard()
        {
            var panel = new StackPanel { Spacing = 4 };

            var week = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            for (int i = 0; i < 7; i++) week.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[] names = { "一", "二", "三", "四", "五", "六", "日" };
            for (int i = 0; i < 7; i++)
            {
                var tb = Ui.T(names[i], 10, P.Faint);
                tb.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetColumn(tb, i);
                week.Children.Add(tb);
            }
            panel.Children.Add(week);

            var first = new DateTime(HistYear, HistMonth, 1);
            int offset = ((int)first.DayOfWeek + 6) % 7;
            int days = DateTime.DaysInMonth(HistYear, HistMonth);
            var grid = new Grid();
            for (int i = 0; i < 7; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int rowCount = (offset + days + 6) / 7;
            for (int i = 0; i < rowCount; i++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(45) });

            for (int d = 1; d <= days; d++)
            {
                var date = new DateTime(HistYear, HistMonth, d);
                int idx = offset + d - 1;
                var cell = BuildDayCell(date);
                Grid.SetColumn(cell, idx % 7);
                Grid.SetRow(cell, idx / 7);
                grid.Children.Add(cell);
            }
            panel.Children.Add(grid);

            return Card(panel, 11);
        }

        /// <summary>所选日期的明细列表（放在滚动区）。</summary>
        private UIElement BuildSelectedDayList()
        {
            if (string.IsNullOrEmpty(HistSelectedDay) || !DateTime.TryParse(HistSelectedDay, out var sel))
                return null;

            var listWrap = new StackPanel { Spacing = 2, Margin = new Thickness(2, 2, 2, 0) };
            var items = TaskEntriesOn(sel);
            listWrap.Children.Add(DayHead($"{sel.Month} 月 {sel.Day} 日 · {StateLogic.WeekZh(sel)}", $"{items.Count} 条 · 完成 {items.Count(x => x.Done)}", 2));
            if (items.Count == 0)
            {
                listWrap.Children.Add(Ui.T("这一天还没有记录", 10.5, P.Faint));
            }
            else
            {
                foreach (var t in items)
                {
                    listWrap.Children.Add(ReviewTaskRow(t, 11.5));
                }
            }
            return listWrap;
        }

        private FrameworkElement BuildDayCell(DateTime date)
        {
            var done = TasksDoneOn(date).ToList();
            bool isToday = date.Date == DateTime.Today;
            bool selected = HistSelectedDay == date.ToString("yyyy-MM-dd");

            var stack = new StackPanel
            {
                Spacing = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var num = Ui.T(date.Day.ToString(), 11.5,
                isToday ? Colors.White : (selected ? P.Accent : P.Ink2), semi: isToday || selected);
            num.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(num);

            if (done.Count > 0)
            {
                stack.Children.Add(new Border
                {
                    Background = Ui.B(isToday ? Theme.WithAlpha(Colors.White, 0.30) : P.AccentSoft),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(4, 0, 4, 1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = Ui.T(done.Count.ToString(), 8.5, isToday ? Colors.White : P.Accent, semi: true)
                });
            }
            else
            {
                // 没有完成项但有未完成待办（当天新增或遗留未完成）：用弱色数字提示有记录
                int openCount = TaskEntriesOn(date).Count(t => !t.Done);
                if (openCount > 0)
                {
                    stack.Children.Add(new Border
                    {
                        Background = Ui.B(isToday ? Theme.WithAlpha(Colors.White, 0.20) : P.Surface2),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(4, 0, 4, 1),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Child = Ui.T(openCount.ToString(), 8.5,
                            isToday ? Colors.White : (selected ? P.Accent : P.Muted), semi: true)
                    });
                }
            }

            var border = new Border
            {
                Background = Ui.B(isToday ? P.Accent : (selected ? P.AccentSoft : P.Surface2)),
                BorderBrush = Ui.B(selected && !isToday ? P.AccentLine : Colors.Transparent),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(2),
                Child = stack
            };
            border.PointerPressed += (s, e) =>
            {
                HistSelectedDay = date.ToString("yyyy-MM-dd");
                BuildHistory();
                PageScroll.ChangeView(null, 0, null, true);
            };
            return border;
        }
        private UIElement BuildMonthSummary()
        {
            var host = new StackPanel { Spacing = 8 };
            var start = new DateTime(HistYear, HistMonth, 1);
            var end = start.AddMonths(1);

            var done = S.Tasks.Where(t =>
            {
                if (t.DoneAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.DoneAt).LocalDateTime;
                return d >= start && d < end;
            }).ToList();

            int activeDays = done.Select(t => DateTimeOffset.FromUnixTimeMilliseconds(t.DoneAt).LocalDateTime.Date).Distinct().Count();
            int createdCount = S.Tasks.Count(t =>
            {
                if (t.CreatedAt <= 0) return false;
                var d = DateTimeOffset.FromUnixTimeMilliseconds(t.CreatedAt).LocalDateTime;
                return d >= start && d < end;
            });
            string rateText = createdCount == 0 ? "—" : Math.Min(100, (int)Math.Round(done.Count * 100.0 / createdCount)) + "%";

            host.Children.Add(StatCards(new[]
            {
                ("新增待办", createdCount.ToString()),
                ("已完成", done.Count.ToString()),
                ("完成率", rateText),
                ("活跃天数", activeDays.ToString())
            }));

            // 每日完成
            int daysInMonth = DateTime.DaysInMonth(HistYear, HistMonth);
            var counts = Enumerable.Range(1, daysInMonth)
                .Select(d => TasksDoneOn(new DateTime(HistYear, HistMonth, d)).Count())
                .ToList();
            int max = Math.Max(1, counts.Max());

            var chartCard = new StackPanel { Spacing = 6 };
            chartCard.Children.Add(Ui.T("每日完成", 11.5, P.Ink2, semi: true));
            // 每列结构固定：柱体 + 固定高日号位。日号位始终占位（无日号留空），
            // 因此所有柱体（含 0 值小点）底边落在同一条基线上。
            var chart = new Grid { Height = 86, Margin = new Thickness(0, 2, 0, 0) };
            for (int i = 0; i < daysInMonth; i++)
                chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            for (int i = 0; i < daysInMonth; i++)
            {
                int dayNum = i + 1;
                var date = new DateTime(HistYear, HistMonth, dayNum);
                bool isToday = date.Date == DateTime.Today;

                var col = new StackPanel
                {
                    Spacing = 3,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    HorizontalAlignment = HorizontalAlignment.Center
                };

                double h = counts[i] == 0 ? 3 : 8 + 44.0 * counts[i] / max;
                col.Children.Add(new Border
                {
                    Width = 5,
                    Height = h,
                    CornerRadius = new CornerRadius(3),
                    Background = Ui.B(counts[i] == 0
                        ? Theme.WithAlpha(P.Faint, 0.22)
                        : (isToday ? P.Accent : Theme.WithAlpha(P.Accent, 0.45))),
                    HorizontalAlignment = HorizontalAlignment.Center
                });

                // 日号位：固定高度，未标注的日子也保留空位，保证柱底对齐
                var labHost = new Grid { Height = 10 };
                if (dayNum == 1 || dayNum == daysInMonth || (dayNum % 5 == 0 && daysInMonth - dayNum >= 2))
                {
                    var lab = Ui.T(dayNum.ToString(), 8, isToday ? P.Accent : P.Muted, semi: isToday);
                    lab.HorizontalAlignment = HorizontalAlignment.Center;
                    lab.VerticalAlignment = VerticalAlignment.Center;
                    labHost.Children.Add(lab);
                }
                col.Children.Add(labHost);

                Grid.SetColumn(col, i);
                chart.Children.Add(col);
            }
            chartCard.Children.Add(chart);
            host.Children.Add(SizedCard(chartCard, 11, 134));
            host.Children.Add(TagDistribution(done));

            // 本月明细（直接显示，按天分组）
            var detail = new StackPanel { Spacing = 2, Margin = new Thickness(2, 4, 2, 0) };

            var entries = done
                .Concat(S.Tasks.Where(t => !t.Done && t.CreatedAt > 0 &&
                    DateTimeOffset.FromUnixTimeMilliseconds(t.CreatedAt).LocalDateTime >= start &&
                    DateTimeOffset.FromUnixTimeMilliseconds(t.CreatedAt).LocalDateTime < end))
                .ToList();

            var groups = entries
                .GroupBy(TaskEntryDate)
                .OrderByDescending(g => g.Key)
                .ToList();

            if (groups.Count == 0)
            {
                detail.Children.Add(Ui.T("这个月还没有完成的待办", 10.5, P.Faint));
            }
            else
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    var g = groups[i];
                    var items = g.OrderBy(t => t.Done ? 0 : 1)
                        .ThenBy(t => t.Done ? t.DoneAt : t.CreatedAt)
                        .ToList();
                    int doneCount = items.Count(x => x.Done);
                    detail.Children.Add(DayHead($"{g.Key.Month} 月 {g.Key.Day} 日 · {StateLogic.WeekZh(g.Key)}", $"{items.Count} 条 · 完成 {doneCount}", i == 0 ? 4 : 10));

                    foreach (var t in items)
                    {
                        detail.Children.Add(ReviewTaskRow(t));
                    }
                }
            }
            host.Children.Add(detail);

            return host;
        }
        /* ---------------- 引导 ---------------- */

        private int _onbStep;

        private void MaybeShowOnboarding()
        {
            if (S.OnboardingDone) return;
            OnboardingHost.Visibility = Visibility.Visible;
            RenderOnboarding();
        }

        private void RenderOnboarding()
        {
            OnboardingHost.Children.Clear();
            var steps = new[]
            {
                ("欢迎使用 Tao-todo", "轻量离线桌面待办。窗口默认置顶，拖动顶栏可移动，拖拽四边可缩放。"),
                ("勾选即完成", "锁定状态下也能勾选待办、给目标计数。需要编辑、改标签或删除时，点右上角「解锁编辑」。"),
                ("目标与横栏", "每日目标按周期自动归零，天数追踪记录 Day N。点右上角收起按钮变横栏，可钉选板块常驻桌面。")
            };
            var (title, desc) = steps[Math.Clamp(_onbStep, 0, 2)];

            var card = new StackPanel { Spacing = 10, Width = 300, HorizontalAlignment = HorizontalAlignment.Center };
            var logo = new Border
            {
                Width = 46, Height = 46, CornerRadius = new CornerRadius(13),
                Background = Ui.B(P.Accent),
                Child = Ui.I("\uE73E", 20, Colors.White),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            card.Children.Add(logo);
            card.Children.Add(Ui.T(title, 18, P.Ink, bold: true));
            var d = Ui.T(desc, 12, P.Ink2);
            d.TextWrapping = TextWrapping.Wrap;
            d.LineHeight = 21;
            card.Children.Add(d);

            var dots = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                dots.Children.Add(new Border
                {
                    Width = i == _onbStep ? 16 : 6,
                    Height = 6,
                    CornerRadius = new CornerRadius(3),
                    Background = Ui.B(i == _onbStep ? P.Accent : Theme.WithAlpha(P.Faint, 0.5))
                });
            }
            card.Children.Add(dots);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
            var skip = new Button
            {
                Content = "跳过",
                Style = (Style)Application.Current.Resources["SoftHoverBtnStyle"],
                Height = 34,
                Padding = new Thickness(12, 0, 12, 0),
                Foreground = Ui.B(P.Muted)
            };
            skip.Click += (s, e) => FinishOnboarding();
            actions.Children.Add(skip);

            var nextBtn = new Button
            {
                Content = _onbStep >= 2 ? "开始使用" : "下一步",
                Style = (Style)Application.Current.Resources["PrimaryBtnStyle"],
                Height = 34,
                Padding = new Thickness(18, 0, 18, 0),
                CornerRadius = new CornerRadius(10)
            };
            nextBtn.Click += (s, e) =>
            {
                if (_onbStep >= 2) FinishOnboarding();
                else
                {
                    _onbStep++;
                    RenderOnboarding();
                }
            };
            actions.Children.Add(nextBtn);
            card.Children.Add(actions);

            var wrap = Card(card, 16);
            wrap.Width = 348;
            wrap.HorizontalAlignment = HorizontalAlignment.Center;
            wrap.VerticalAlignment = VerticalAlignment.Center;
            wrap.Background = Ui.B(P.Surface);
            OnboardingHost.Children.Add(wrap);
        }

        private void FinishOnboarding()
        {
            S.OnboardingDone = true;
            Persist();
            OnboardingHost.Visibility = Visibility.Collapsed;
        }
    }
}








