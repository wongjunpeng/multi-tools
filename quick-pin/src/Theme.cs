using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QuickPin
{
    static class Theme
    {
        public static readonly Brush Navy = ColorOf(22, 40, 52), Mint = ColorOf(96, 243, 214),
            Hover = ColorOf(49, 70, 82), Secondary = ColorOf(192, 211, 220);
        public const string PinIcon = "M13 3L21 11 M14 4L8.5 9.5 5 10 4 11 13 20 14 19 14.5 15.5 20 10 M8.5 15.5L3 21";
        public const string PassIcon = "M5 9V5H9 M15 5H19V9 M5 15V19H9 M11 11L21 15 17 16 15 20Z";
        public const string DockIcon = "M19 4V20 M4 12H14 M9 7L14 12 9 17";
        public const string CloseIcon = "M6 6L18 18 M18 6L6 18";
        public const string ImageIcon = "M3 4H21V20H3Z M3 18L9 12 12 15 16 10 21 16 M7 8H9";
        public const string TextIcon = "M4 3H20V14L13 21H4Z M13 21V14H20 M8 8H16 M8 12H11";
        public const string AlphaIcon = "M12 3A9 9 0 1 1 12 21A9 9 0 1 1 12 3 M12 3V21 M10 5V19 M8 6V18 M6 8V16";

        public static Brush ColorOf(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        public static FrameworkElement Glyph(string path, Brush color)
        {
            var glyph = new Path { Data = Geometry.Parse(path), StrokeThickness = 2,
                Stroke = color, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            var box = new Canvas { Width = 24, Height = 24 };
            box.Children.Add(glyph);
            return new Viewbox { Width = 19, Height = 19, Child = box };
        }

        static ControlTemplate ButtonTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            return new ControlTemplate(typeof(Button)) { VisualTree = border };
        }
        static readonly ControlTemplate ButtonStyle = ButtonTemplate();
        public static Button ActionButton(string label, object child, double width, Action action)
        {
            var b = new Button { ToolTip = label, Width = width, Height = 34, Content = child, FontSize = 13,
                Cursor = Cursors.Hand, Foreground = Brushes.White, Background = Brushes.Transparent,
                Template = ButtonStyle, Focusable = false };
            System.Windows.Automation.AutomationProperties.SetName(b, label);
            b.MouseEnter += delegate { b.Background = label == "关闭" ? ColorOf(163, 61, 61) : Hover; };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.Click += delegate { action(); };
            return b;
        }

        public static Border Panel(UIElement inner)
        {
            return new Border { Background = Navy, CornerRadius = new CornerRadius(10),
                Padding = new Thickness(5), BorderThickness = new Thickness(1),
                BorderBrush = ColorOf(56, 79, 90), Child = inner };
        }
        public static StackPanel Row()
        {
            return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        }
        public static TextBlock Label(string value, Brush brush)
        {
            return new TextBlock { Text = value, Foreground = brush, FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
        }

        public static Border Chip(string icon, string label, Action click, int side)
        {
            var row = Row();
            row.Children.Add(Glyph(icon, Mint));
            row.Children.Add(Label(label, Mint));
            var chip = Panel(ActionButton(label, row, label.Length * 14 + 40, click));
            if (side != 0) chip.CornerRadius = side < 0 ? new CornerRadius(0,10,10,0) : new CornerRadius(10,0,0,10);
            return chip;
        }

        public static Grid Paper(ScrollViewer scroll)
        {
            var sheet = new Grid { Background = new LinearGradientBrush(
                Color.FromRgb(255, 248, 203), Color.FromRgb(255, 235, 159), 75) };
            sheet.Children.Add(scroll);
            sheet.Children.Add(new Path {
                Data = Geometry.Parse("M0 18V4Q0 0 4 0H18Z"), Fill = ColorOf(241, 197, 97),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false });
            return sheet;
        }
    }
}
