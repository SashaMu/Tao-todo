using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaoTodo
{
    public class TagItem
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Color { get; set; } = "blue";
    }

    public class SubTask
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public bool Done { get; set; }
    }

    public class TodoTask
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public bool Done { get; set; }
        public List<string> Tags { get; set; } = new();
        public List<SubTask> Subs { get; set; } = new();
        public string Due { get; set; } = "";
        public long CreatedAt { get; set; }
        public long DoneAt { get; set; }
        public bool Archived { get; set; }
        public List<string> Images { get; set; } = new();
    }

    public class Goal
    {
        public string Id { get; set; } = "";
        public string Label { get; set; } = "";
        public string Category { get; set; } = "";
        public string Color { get; set; } = "blue";
        public string Unit { get; set; } = "";
        public int Step { get; set; } = 1;
        public int Target { get; set; } = 1;
        public string Cycle { get; set; } = "daily"; // daily / weekly / monthly / none
        public int Count { get; set; }
        public string LastReset { get; set; } = "";
    }

    public class Tracker
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string Color { get; set; } = "blue";
        public string Mode { get; set; } = "up"; // up / down
        public string StartDate { get; set; } = "";
        public int TargetDays { get; set; } = 30;
        public string Status { get; set; } = "active"; // active / paused
        public bool Archived { get; set; }
    }

    public class AppState
    {
        public List<TagItem> Tags { get; set; } = new();
        public List<TodoTask> Tasks { get; set; } = new();
        public string Filter { get; set; } = "all";
        public bool Locked { get; set; } = true;
        public bool ShowDone { get; set; } = true;
        public string AddTag { get; set; } = "work";
        public string FontSize { get; set; } = "normal";
        public string LayoutMode { get; set; } = "split";
        public string ActiveTab { get; set; } = "todo";
        public string Theme { get; set; } = "sky";
        public double SplitRatio { get; set; } = 0.38;
        public string CompactPin { get; set; } = "";
        public double FocusOpacity { get; set; } = 0.78;
        public bool FocusMode { get; set; }
        public bool GoalCollapsed { get; set; }
        public bool TrackerCollapsed { get; set; }
        public bool MonitorsCollapsed { get; set; }
        public bool OnboardingDone { get; set; }
        public string CloseAction { get; set; } = "tray";
        public bool TopMost { get; set; } = true;
        public bool WeeklyReview { get; set; } = true;
        public bool AutoArchive { get; set; } = true;
        public int ArchiveDay { get; set; } = 1;
        public string ArchiveTime { get; set; } = "00:00";
        public string LastAutoArchive { get; set; } = "";
        public double WinW { get; set; } = 380;
        public double WinH { get; set; } = 780;
        public double WinX { get; set; } = -1;
        public double WinY { get; set; } = -1;
        public List<Goal> Goals { get; set; } = new();
        public List<Tracker> Trackers { get; set; } = new();
        public string GoalTitle { get; set; } = "每日目标";
        public string TrackerTitle { get; set; } = "天数追踪";
        public bool TrackersArchivedCollapsed { get; set; }
        public Dictionary<string, bool> Expanded { get; set; } = new();
    }

    public static class Store
    {
        public static string Dir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tao-todo");

        public static string FilePath => Path.Combine(Dir, "data.json");

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static AppState Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    var st = JsonSerializer.Deserialize<AppState>(json, Options);
                    if (st != null)
                    {
                        StateLogic.Normalize(st);
                        return st;
                    }
                }
            }
            catch
            {
                // 数据损坏时回退到默认状态
            }

            // 解析失败绝不让默认状态覆盖用户原文件：先把疑似损坏的原文另存一份
            try
            {
                if (File.Exists(FilePath))
                {
                    Directory.CreateDirectory(Dir);
                    var bad = Path.Combine(Dir, $"data.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                    File.Copy(FilePath, bad, true);
                }
            }
            catch { }

            return StateLogic.CreateDefault();
        }

        public static void Save(AppState state)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                // 覆盖前留存上一版，避免任何异常写坏后无回滚点
                if (File.Exists(FilePath))
                {
                    try { File.Copy(FilePath, Path.Combine(Dir, "data.bak.json"), true); } catch { }
                }
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(state, Options));
                File.Copy(tmp, FilePath, true);
                File.Delete(tmp);
            }
            catch
            {
            }
        }
    }

    public static class StateLogic
    {
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 10);

        public static string TodayKey() => DateTime.Now.ToString("yyyy-MM-dd");

        public static long NowMs() => DateTimeOffset.Now.ToUnixTimeMilliseconds();

        public static void Normalize(AppState st)
        {
            st.Tags ??= new List<TagItem>();
            st.Tasks ??= new List<TodoTask>();
            st.Goals ??= new List<Goal>();
            st.Trackers ??= new List<Tracker>();
            st.Expanded ??= new Dictionary<string, bool>();
            if (string.IsNullOrWhiteSpace(st.GoalTitle)) st.GoalTitle = "每日目标";
            if (string.IsNullOrWhiteSpace(st.TrackerTitle)) st.TrackerTitle = "天数追踪";
            if (st.Tags.Count == 0)
            {
                st.Tags = new List<TagItem>
                {
                    new() { Id = "work", Name = "工作", Color = "blue" },
                    new() { Id = "life", Name = "生活", Color = "teal" },
                    new() { Id = "study", Name = "学习", Color = "violet" }
                };
            }
            var ids = st.Tags.Select(t => t.Id).ToHashSet();
            st.Filter = st.Filter == "all" || ids.Contains(st.Filter) ? st.Filter : "all";
            if (!ids.Contains(st.AddTag ?? "")) st.AddTag = st.Tags[0].Id;
            st.SplitRatio = Math.Clamp(st.SplitRatio <= 0 ? 0.38 : st.SplitRatio, 0.25, 0.72);
            st.FocusOpacity = Math.Clamp(st.FocusOpacity <= 0 ? 0.78 : st.FocusOpacity, 0.4, 0.95);
            if (st.FontSize is not ("small" or "normal" or "large" or "xlarge")) st.FontSize = "normal";
            if (st.LayoutMode is not ("split" or "tabs")) st.LayoutMode = "split";
            if (st.Theme is not ("sky" or "mint" or "sunset" or "lavender" or "sakura" or "midnight")) st.Theme = "sky";
            if (st.CompactPin is not ("todo" or "goals" or "trackers")) st.CompactPin = "";
            if (st.CloseAction is not ("exit" or "tray")) st.CloseAction = "tray";
            st.ArchiveDay = Math.Clamp(st.ArchiveDay <= 0 ? 1 : st.ArchiveDay, 1, 31);
            var (ah, am) = ParseTime(st.ArchiveTime);
            st.ArchiveTime = TimeText(ah, am);
            if (st.WinW < 340) st.WinW = 340;
            if (st.WinH < 520) st.WinH = 780;
            foreach (var t in st.Tasks)
            {
                t.Tags ??= new List<string>();
                t.Subs ??= new List<SubTask>();
                t.Tags = t.Tags.Where(ids.Contains).Distinct().ToList();
                foreach (var s in t.Subs)
                {
                    if (string.IsNullOrEmpty(s.Id)) s.Id = NewId();
                }
                if (string.IsNullOrEmpty(t.Id)) t.Id = NewId();
            }
            foreach (var g in st.Goals)
            {
                if (string.IsNullOrEmpty(g.Id)) g.Id = NewId();
                if (g.Target <= 0) g.Target = 1;
                if (g.Step <= 0) g.Step = 1;
            }
            foreach (var tr in st.Trackers)
            {
                if (string.IsNullOrEmpty(tr.Id)) tr.Id = NewId();
                if (string.IsNullOrEmpty(tr.StartDate)) tr.StartDate = TodayKey();
                if (tr.TargetDays <= 0) tr.TargetDays = 30;
                if (tr.Status is not ("active" or "paused")) tr.Status = "active";
            }
        }

        public static AppState CreateDefault()
        {
            var st = new AppState
            {
                Tags = new List<TagItem>
                {
                    new() { Id = "work", Name = "工作", Color = "blue" },
                    new() { Id = "game", Name = "游戏攻略", Color = "violet" },
                    new() { Id = "life", Name = "生活", Color = "teal" },
                    new() { Id = "study", Name = "学习", Color = "violet" }
                },
                AddTag = "work",
                Goals = new List<Goal>
                {
                    new() { Id = NewId(), Label = "发帖数", Category = "社媒", Color = "blue", Unit = "条", Step = 1, Target = 30, Cycle = "monthly", Count = 5, LastReset = MonthKey() },
                    new() { Id = NewId(), Label = "每日日常", Category = "习惯", Color = "teal", Unit = "次", Step = 1, Target = 3, Cycle = "daily", Count = 1, LastReset = TodayKey() }
                },
                Trackers = new List<Tracker>
                {
                    new() { Id = NewId(), Name = "桌面工作台", Category = "项目", Color = "blue", Mode = "up", StartDate = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd"), TargetDays = 30 }
                },
                Tasks = new List<TodoTask>
                {
                    new()
                    {
                        Id = NewId(), Title = "收集黑神话套装", Tags = new() { "game" }, Due = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd"),
                        CreatedAt = NowMs(),
                        Subs = new List<SubTask>
                        {
                            new() { Id = NewId(), Title = "金箍棒", Done = true },
                            new() { Id = NewId(), Title = "锁子黄金甲", Done = true }
                        }
                    },
                    new()
                    {
                        Id = NewId(), Title = "整理售前产品演示方案", Tags = new() { "work" }, CreatedAt = NowMs(),
                        Subs = new List<SubTask>
                        {
                            new() { Id = NewId(), Title = "梳理客户关注点", Done = true },
                            new() { Id = NewId(), Title = "补充演示脚本", Done = false }
                        }
                    },
                    new() { Id = NewId(), Title = "回复客户邮件", Tags = new() { "work" }, CreatedAt = NowMs() }
                }
            };
            foreach (var t in st.Tasks)
            {
                st.Expanded[t.Id] = t.Subs.Count > 0;
            }
            return st;
        }

        public static string MonthKey() => DateTime.Now.ToString("yyyy-MM");

        public static string WeekKey(DateTime d)
        {
            var diff = ((int)d.DayOfWeek + 6) % 7; // Monday = 0
            return d.AddDays(-diff).ToString("yyyy-MM-dd");
        }

        public static string PeriodKey(string cycle)
        {
            var now = DateTime.Now;
            return cycle switch
            {
                "weekly" => WeekKey(now),
                "monthly" => now.ToString("yyyy-MM"),
                "none" => "",
                _ => now.ToString("yyyy-MM-dd")
            };
        }

        /// <summary>按周期重置目标计数，返回是否发生变化。</summary>
        public static bool RolloverGoals(AppState st)
        {
            bool changed = false;
            foreach (var g in st.Goals)
            {
                if (g.Cycle == "none") continue;
                var key = PeriodKey(g.Cycle);
                if (string.IsNullOrEmpty(g.LastReset))
                {
                    g.LastReset = key;
                    changed = true;
                    continue;
                }
                if (g.LastReset != key)
                {
                    g.Count = 0;
                    g.LastReset = key;
                    changed = true;
                }
            }
            return changed;
        }

        public static int TrackerDay(Tracker t)
        {
            if (!DateTime.TryParse(t.StartDate, out var start)) return 1;
            var days = (DateTime.Today - start.Date).Days;
            return Math.Max(1, days + 1);
        }

        /* ---------------- 自动归档 ---------------- */

        public static (int H, int M) ParseTime(string s)
        {
            if (!string.IsNullOrWhiteSpace(s))
            {
                var parts = s.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out var h) && int.TryParse(parts[1], out var m)
                    && h >= 0 && h < 24 && m >= 0 && m < 60)
                {
                    return (h, m);
                }
            }
            return (0, 0);
        }

        public static string TimeText(int h, int m) => $"{h:00}:{m:00}";

        private static DateTime MomentOf(int year, int month, int day, (int H, int M) t)
        {
            int d = Math.Min(Math.Max(1, day), DateTime.DaysInMonth(year, month));
            return new DateTime(year, month, d, t.H, t.M, 0);
        }

        /// <summary>最近一次（含今天）应当触发的归档时刻。</summary>
        public static DateTime LastArchiveMoment(DateTime now, int day, string time)
        {
            var t = ParseTime(time);
            for (int i = 0; i < 4; i++)
            {
                var m = now.AddMonths(-i);
                var cand = MomentOf(m.Year, m.Month, day, t);
                if (cand <= now) return cand;
            }
            return MomentOf(now.Year, now.Month, day, t);
        }

        /// <summary>下一次归档时刻。</summary>
        public static DateTime NextArchiveMoment(DateTime now, int day, string time)
        {
            var t = ParseTime(time);
            for (int i = 0; i < 4; i++)
            {
                var m = now.AddMonths(i);
                var cand = MomentOf(m.Year, m.Month, day, t);
                if (cand > now) return cand;
            }
            return MomentOf(now.Year, now.Month, day, t);
        }

        public static string ArchiveStamp(DateTime t) => t.ToString("yyyy-MM-dd HH:mm");

        public static string DateTimeCn(DateTime t) =>
            $"{t.Year}年{t.Month}月{t.Day}日 {t.Hour:00}:{t.Minute:00}";

        public static string DueLabel(string iso)
        {
            if (string.IsNullOrEmpty(iso) || !DateTime.TryParse(iso, out var d)) return "";
            var today = DateTime.Today;
            var diff = (d.Date - today).Days;
            if (diff == 0) return "今天";
            if (diff == 1) return "明天";
            if (diff == -1) return "昨天";
            if (diff < 0) return $"逾期 {-diff} 天";
            return d.Month + "月" + d.Day + "日";
        }

        public static bool IsOverdue(string iso)
        {
            return !string.IsNullOrEmpty(iso) && DateTime.TryParse(iso, out var d) && d.Date < DateTime.Today;
        }

        /// <summary>毫秒时间戳 → 「今天 / 昨天 / 12月5日」这种小字日期。</summary>
        public static string DayLabel(long ms)
        {
            if (ms <= 0) return "";
            var t = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime.Date;
            var diff = (t - DateTime.Today).Days;
            if (diff == 0) return "今天";
            if (diff == -1) return "昨天";
            if (diff == -2) return "前天";
            if (t.Year == DateTime.Today.Year) return t.Month + "月" + t.Day + "日";
            return t.Year + "年" + t.Month + "月" + t.Day + "日";
        }

        public static int DaysInMonth(int year, int month) => DateTime.DaysInMonth(year, month);

        public static string WeekZh(DateTime d) => "周" + "日一二三四五六"[(int)d.DayOfWeek];
    }
}

