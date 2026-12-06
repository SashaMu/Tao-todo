using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace TaoTodo
{
    public class Palette
    {
        public string Id = "sky";
        public string Name = "晴空蓝";
        public Color Accent;
        public Color AccentDeep;
        public Color AccentBright;
        public Color AccentSoft;
        public Color AccentLine;
        public Color BgTop;
        public Color BgMid;
        public Color BgBottom;
        public Color Surface;
        public Color Surface2;
        public Color SurfacePill;
        public Color Ink;
        public Color Ink2;
        public Color Muted;
        public Color Faint;
        public Color Line;
        public Color Border;
        public Color Hover;
        public Color Pressed;
        public bool Dark;
    }

    public static class Theme
    {
        public static readonly string[] Order = { "sky", "mint", "sunset", "lavender", "sakura", "midnight" };

        public static Color Hex(string hex)
        {
            hex = hex.TrimStart('#');
            if (hex.Length == 6)
            {
                return Color.FromArgb(255,
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16));
            }
            if (hex.Length == 8)
            {
                return Color.FromArgb(
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16),
                    Convert.ToByte(hex.Substring(6, 2), 16));
            }
            return Colors.White;
        }

        public static Color Blend(Color fg, Color bg, double t)
        {
            byte L(byte a, byte b) => (byte)Math.Round(a + (b - a) * t);
            return Color.FromArgb(255, L(fg.R, bg.R), L(fg.G, bg.G), L(fg.B, bg.B));
        }

        public static Color WithAlpha(Color c, double alpha)
        {
            return Color.FromArgb((byte)Math.Round(alpha * 255), c.R, c.G, c.B);
        }

        public static Palette Get(string id)
        {
            id = id ?? "sky";
            return id switch
            {
                "mint" => Make("mint", "薄荷青", "#0D9488", "#0F766E", "#14B8A6", "#E1F8F4", "#CBEBE5",
                    "#E8FAF5", "#F7FDFB", "#FFFFFF", "#FFFFFF", "#F3FBF9", "#ECF9F6",
                    "#102A27", "#2E4E4A", "#5F7F7A", "#8FA9A5", "#DEF2EE", "#E2F4F0", false),
                "sunset" => Make("sunset", "日落橘", "#EA580C", "#C2410C", "#FB923C", "#FFEDE0", "#F7D8C0",
                    "#FFF0E3", "#FFF9F4", "#FFFFFF", "#FFFFFF", "#FFF8F2", "#FFF3E9",
                    "#33200F", "#5A3B22", "#8A6A4E", "#B49B84", "#F8E8DB", "#FBE9DC", false),
                "lavender" => Make("lavender", "星云紫", "#7C3AED", "#5B21B6", "#8B5CF6", "#EFE8FF", "#DFD3FA",
                    "#EFE9FF", "#F9F7FF", "#FFFFFF", "#FFFFFF", "#F8F5FF", "#F3EEFF",
                    "#221741", "#453263", "#75648F", "#9C8DB4", "#E9E1FA", "#EDE6FB", false),
                "sakura" => Make("sakura", "樱花粉", "#E11D74", "#BE185D", "#F472B6", "#FFE6F0", "#F8CEE0",
                    "#FFEBF2", "#FFF7FA", "#FFFFFF", "#FFFFFF", "#FFF7FA", "#FFF0F6",
                    "#3D1029", "#6B2C49", "#94627B", "#B98CA1", "#F8DDE8", "#FBE4EE", false),
                "midnight" => Make("midnight", "极夜暗黑", "#60A5FA", "#93C5FD", "#3B82F6", "#1B2B45", "#2B3D5B",
                    "#0D1628", "#111C30", "#0F172A", "#172235", "#1E2C43", "#1C2940",
                    "#E8EEF9", "#C3CFE2", "#8FA3BF", "#7A8CA6", "#2A3850", "#26334A", true),
                _ => Make("sky", "晴空蓝", "#2563EB", "#1D4ED8", "#3B82F6", "#EAF1FF", "#DCE8FB",
                    "#F3F8FF", "#FAFCFF", "#FFFFFF", "#FFFFFF", "#F8FBFF", "#F4F8FF",
                    "#12203A", "#334763", "#7385A2", "#9AAAC2", "#E5EEFC", "#E5EDF8", false)
            };
        }

        private static Palette Make(string id, string name, string accent, string deep, string bright,
            string soft, string accentLine, string bgTop, string bgMid, string bgBottom,
            string surface, string surface2, string pill, string ink, string ink2, string muted,
            string faint, string line, string border, bool dark)
        {
            var p = new Palette
            {
                Id = id,
                Name = name,
                Accent = Hex(accent),
                AccentDeep = Hex(deep),
                AccentBright = Hex(bright),
                AccentSoft = Hex(soft),
                AccentLine = Hex(accentLine),
                BgTop = Hex(bgTop),
                BgMid = Hex(bgMid),
                BgBottom = Hex(bgBottom),
                Surface = Hex(surface),
                Surface2 = Hex(surface2),
                SurfacePill = Hex(pill),
                Ink = Hex(ink),
                Ink2 = Hex(ink2),
                Muted = Hex(muted),
                Faint = Hex(faint),
                Line = Hex(line),
                Border = Hex(border),
                Dark = dark
            };
            p.Hover = dark ? Hex("#22304A") : Hex("#EFF4FD");
            p.Pressed = dark ? Hex("#2A3A57") : Hex("#E4EDFB");
            return p;
        }

        /// <summary>把调色板写入应用级画刷，所有引用这些画刷的控件即时更新。</summary>
        public static void Apply(Palette p)
        {
            var res = Application.Current.Resources;
            void Set(string key, Color c)
            {
                if (res.TryGetValue(key, out var v) && v is SolidColorBrush b)
                {
                    b.Color = c;
                }
            }
            Set("HoverBrush", p.Hover);
            Set("PressedBrush", p.Pressed);
            Set("SurfaceBrush", p.Surface);
            Set("Surface2Brush", p.Surface2);
            Set("SurfacePillBrush", p.SurfacePill);
            Set("LineBrush", p.Line);
            Set("AccentBrush", p.Accent);
            Set("AccentSoftBrush", p.AccentSoft);
            Set("AccentLineBrush", p.AccentLine);
            Set("InkBrush", p.Ink);
            Set("MutedBrush", p.Muted);
            Set("InputFocusBrush", Theme.WithAlpha(p.AccentBright, p.Dark ? 0.85 : 0.55));
            Set("InputHoverBrush", Theme.WithAlpha(p.AccentBright, p.Dark ? 0.45 : 0.30));
        }

        public static (string fg, string soft) TagColors(string color)
        {
            return color switch
            {
                "teal" => ("#0E9384", "#E4F7F4"),
                "violet" => ("#6D5EF6", "#EEEDFF"),
                "amber" => ("#B45309", "#FFF4E3"),
                "rose" => ("#D1436A", "#FFEDF2"),
                "slate" => ("#5B7092", "#EEF2F9"),
                _ => ("#2563EB", "#EAF1FF")
            };
        }

        public static Color DotColor(string color)
        {
            return color switch
            {
                "teal" => Hex("#0E9384"),
                "violet" => Hex("#6D5EF6"),
                "amber" => Hex("#B45309"),
                "rose" => Hex("#D1436A"),
                "slate" => Hex("#5B7092"),
                _ => Hex("#2563EB")
            };
        }
    }
}
