using System;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace TaoTodo
{
    internal static class Ui
    {
        public const string IconFont = "Segoe Fluent Icons, Segoe MDL2 Assets";
        public const string TextFont = "Microsoft YaHei UI";

        public static SolidColorBrush B(Color c) => new(c);

        public static TextBlock T(string text, double size, Color color, bool bold = false, bool semi = false)
        {
            var tb = new TextBlock
            {
                Text = text ?? "",
                FontSize = size,
                Foreground = B(color),
                FontFamily = new FontFamily(TextFont),
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (bold) tb.FontWeight = FontWeights.Bold;
            else if (semi) tb.FontWeight = FontWeights.SemiBold;
            return tb;
        }

        public static FontIcon I(string glyph, double size, Color color)
        {
            return new FontIcon
            {
                Glyph = glyph,
                FontSize = size,
                Foreground = B(color),
                FontFamily = new FontFamily(IconFont)
            };
        }

        public static Border Pill(string text, Color fg, Color bg, double size = 10.5, double padH = 7)
        {
            return new Border
            {
                Background = B(bg),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(padH, 2.5, padH, 2.5),
                VerticalAlignment = VerticalAlignment.Center,
                Child = T(text, size, fg, semi: true)
            };
        }

        public static Border Box(UIElement child, double radius = 12, Color? bg = null, Color? border = null, double pad = 0)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(radius),
                Padding = new Thickness(pad),
                Child = child,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (bg.HasValue) b.Background = B(bg.Value);
            if (border.HasValue)
            {
                b.BorderBrush = B(border.Value);
                b.BorderThickness = new Thickness(1);
            }
            return b;
        }

        public static Button Btn(UIElement content, string styleKey, double h = 0, double w = 0)
        {
            var b = new Button
            {
                Content = content,
                Style = (Style)Application.Current.Resources[styleKey]
            };
            if (h > 0) b.Height = h;
            if (w > 0) b.Width = w;
            return b;
        }
    }
}
