using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using RectPx = System.Drawing.Rectangle;
using Pixel = System.Drawing.Point;
using PixelSize = System.Drawing.Size;

namespace QuickPin
{
    // A separate layered window keeps controls clickable even when the image passes input through.
    sealed class Tools
    {
        readonly Pin pin;
        readonly Window host = Desktop.Floating("随手贴 · 操作");
        readonly TextBlock percent, alphaLabel;
        readonly Slider slider;
        readonly Border strip, popup, pass;
        readonly StackPanel commands;
        Border tab;
        int tabSide;
        Pixel? menuPoint;
        bool options;
        public bool PopupOpen { get { return options; } }
        public RectPx Bounds { get; private set; }
        internal Window Window { get { return host; } }

        public Tools(Pin owner)
        {
            pin = owner;
            host.SourceInitialized += delegate {
                HwndSource.FromHwnd(new WindowInteropHelper(host).Handle).AddHook(NoFocus);
            };
            host.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e) {
                if (e.Key == System.Windows.Input.Key.Escape) { pin.Escape(); e.Handled = true; }
            };
            var row = Theme.Row();
            var mark = Theme.Glyph(Theme.PinIcon, Theme.Mint);
            mark.Margin = new Thickness(7,0,7,0);
            row.Children.Add(mark);
            row.Children.Add(Icon("缩小", "M5 12H19", delegate { pin.Step(-1); }));
            percent = Theme.Label("100%", Brushes.White);
            percent.FontFamily = new FontFamily("Segoe UI");
            row.Children.Add(Theme.ActionButton("恢复原始大小", percent, 55, pin.ResetZoom));
            row.Children.Add(Icon("放大", "M5 12H19 M12 5V19", delegate { pin.Step(1); }));
            row.Children.Add(Divider());
            row.Children.Add(Icon("不透明度", Theme.AlphaIcon, delegate { Open(null, false); }));
            row.Children.Add(Icon("贴边收起", Theme.DockIcon, pin.Fold));
            row.Children.Add(Icon("更多操作", "M4 12H5 M11.5 12H12.5 M19 12H20", delegate { Open(null, true); }));
            row.Children.Add(Divider());
            row.Children.Add(Icon("关闭", Theme.CloseIcon, pin.Remove));
            strip = Theme.Panel(row);
            pass = Theme.Chip(Theme.PassIcon, "退出穿透", pin.Restore, 0);

            var list = new StackPanel { Width = 202 };
            var top = Theme.Row();
            top.Margin = new Thickness(4, 6, 4, 2);
            top.Children.Add(Theme.Label("不透明度", Brushes.White));
            alphaLabel = Theme.Label("", Theme.Mint);
            top.Children.Add(alphaLabel);
            list.Children.Add(top);
            slider = new Slider { Minimum = 20, Maximum = 100, TickFrequency = 5,
                SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
                Margin = new Thickness(8, 6, 8, 8), Focusable = false };
            slider.ValueChanged += delegate { pin.Alpha((int)slider.Value); };
            list.Children.Add(slider);
            commands = new StackPanel();
            commands.Children.Add(Item(Theme.PassIcon,"鼠标穿透",pin.PassThrough));
            commands.Children.Add(Item("M4 10V4H10 M14 20H20V14 M4 4L20 20","恢复原始大小",pin.ResetZoom));
            commands.Children.Add(Item(Theme.DockIcon,"贴边收起",pin.Fold));
            commands.Children.Add(Item(Theme.CloseIcon,"关闭",pin.Remove));
            list.Children.Add(commands);
            list.Children.Add(Theme.ActionButton("完成", Theme.Label("完成",Theme.Mint),202, Dismiss));
            popup = Theme.Panel(list);
        }

        static IntPtr NoFocus(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x21) { handled = true; return new IntPtr(3); } // MA_NOACTIVATE
            return IntPtr.Zero;
        }
        static Border Divider()
        {
            return new Border { Width = 1, Height = 16, Background = Theme.Hover, Margin = new Thickness(3,0,3,0) };
        }
        static Button Icon(string name, string geometry, Action action)
        {
            return Theme.ActionButton(name, Theme.Glyph(geometry, Brushes.White), 34, action);
        }
        static Button Item(string path, string text, Action click)
        {
            var row = Theme.Row();
            row.Width = 182;
            row.Children.Add(Theme.Glyph(path, Theme.Secondary));
            row.Children.Add(Theme.Label(text, Brushes.White));
            return Theme.ActionButton(text, row, 202, click);
        }

        public void Open(Pixel? point, bool full)
        {
            options = true;
            menuPoint = point;
            commands.Visibility = full ? Visibility.Visible : Visibility.Collapsed;
            slider.Value = pin.Opacity;
            Show(true);
        }
        public void Dismiss() { options = false; Show(true); }
        public void Hide() { options = false; host.Hide(); }
        public void Close() { host.Close(); }

        static PixelSize Measure(Border panel, double dpi)
        {
            panel.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
            return new PixelSize((int)Math.Ceiling(panel.DesiredSize.Width * dpi),
                                 (int)Math.Ceiling(panel.DesiredSize.Height * dpi));
        }
        void Display(Border panel, RectPx rect, bool raise)
        {
            Bounds = rect;
            if (host.Content != panel) host.Content = panel;
            Desktop.Place(host, rect, raise);
        }

        public void Show(bool raise)
        {
            if (pin.Hidden || pin.Dragging || (!pin.Passing && !pin.Selected)) { Hide(); return; }
            var work = pin.Work;
            var dpi = pin.Scale;
            percent.Text = pin.Zoom + "%";
            alphaLabel.Text = pin.Opacity + "%";
            var content = pin.Passing ? pass : options ? popup : strip;
            var size = Measure(content, dpi);
            var rect = Layout.Bar(pin.Bounds, work, size, Layout.Px(10*dpi));
            if (options && menuPoint.HasValue) rect = Layout.Fit(new RectPx(menuPoint.Value,size),work);
            Display(content,rect,raise);
        }
        public void Dock(int side, int index, bool preview)
        {
            options = false;
            if (tab == null || side != tabSide)
            {
                tabSide = side;
                tab = Theme.Chip(pin.Clip.IsText ? Theme.TextIcon : Theme.ImageIcon,
                    (pin.Clip.IsText ? "文字 " : "图片 ") + pin.Number, pin.Restore, side);
            }
            var content = preview ? Theme.Chip(Theme.DockIcon,"松开收起",delegate {},side) : tab;
            var size = Measure(content,pin.Scale);
            RectPx slot = Layout.Dock(pin.Work,size,side,index,Layout.Px(7*pin.Scale));
            if (preview) slot.Y = Layout.Limit(Desktop.Mouse.Y - size.Height / 2,pin.Work.Top,pin.Work.Bottom-size.Height);
            Display(content, slot, true);
        }
    }
}
