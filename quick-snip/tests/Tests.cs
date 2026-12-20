using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Controls;
using System.Linq;
using P = System.Drawing.Point;
using R = System.Drawing.Rectangle;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace QuickSnip
{
    static class Tests
    {
        static int count;
        static string Folder { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        static void Check(bool ok, string description)
        {
            if (!ok) throw new Exception(description);
            count++;
        }
        static void Drag(Selection m, int x1, int y1, int x2, int y2)
        {
            m.Begin(new P(x1, y1), Grip.New);
            m.Update(new P(x2, y2), false);
            m.End(false);
        }
        static void Geometry()
        {
            var m = new Selection(640, 480);
            foreach (int x in new [] {10, 330})
            foreach (int y in new [] {20, 200})
            {
                Drag(m, x, y, 340 - x, 220 - y);
                Check(m.Area == new R(10, 20, 320, 180), "reverse drag");
            }
            m.Begin(new P(10, 20), Grip.New);
            m.Update(new P(120, 80), false);
            m.Update(new P(155, 100), true);
            Check(m.Area == new R(45, 40, 110, 60), "space");
            m.Update(new P(160, 110), false);
            Check(m.Area == new R(45, 40, 115, 70), "space release");
            m.End(false);
            Check(m.Hit(new P(45, 40), 6) == (Grip.Left | Grip.Top), "corner");
            Check(m.Hit(new P(110, 110), 6) == Grip.Bottom, "edge");
            Check(m.Hit(new P(80, 60), 6) == Grip.Body, "move");
            m.Begin(new P(45, 40), Grip.Left | Grip.Top);
            m.Update(new P(180, 125), false);
            Check(m.Area == new R(160, 110, 20, 15), "cross corner");
            m.End(true);
            Check(m.Area == new R(45, 40, 115, 70), "lost capture");
            m.Shift(-500, 600);
            Check(m.Area == new R(0, 410, 115, 70), "clamp");
            m.Begin(new P(115, 425), Grip.Right);
            m.Update(new P(165, 475), false);
            m.End(false);
            Check(m.Area == new R(0, 410, 165, 70), "one edge");
            Drag(m, 0, 0, 0, 0);
            Check(m.Area.Width == 165, "zero size");
            Drag(m, 640, 480, 639, 479);
            Check(m.Area == new R(639, 479, 1, 1), "last pixel");
            Drag(m, 640, 480, 0, 0);
            Check(m.Area == new R(0, 0, 640, 480), "fullscreen");
            foreach (int w in new [] {320, 800, 1280})
            foreach (int h in new [] {240, 480, 720})
            foreach (int x in new [] {0, 50, w - 1})
            foreach (int y in new [] {0, 30, h - 1})
            foreach (int rw in new [] {1, w - x})
            foreach (int rh in new [] {1, h - y})
            {
                var a = new Rect(x, y, rw, rh);
                var b = Surface.Toolbar(a, w, h);
                var tag = Surface.Badge(a, w, h, 125, b);
                var screen = new Rect(0, 0, w, h);
                Check(screen.Contains(b) && screen.Contains(tag) && !b.IntersectsWith(tag), "chrome bounds");
            }
            Check(Shortcut.Describe((3 << 8) | 65) == "Ctrl + Alt + A", "shortcut label");
            Check(!Shortcut.Valid(65) && !Shortcut.Valid(0) && Shortcut.Valid((6 << 8) | 117), "shortcut validation");
        }

        static BitmapSource Sample()
        {
            using (var b = new Drawing.Bitmap(1000, 620))
            using (var g = Drawing.Graphics.FromImage(b))
            {
                g.Clear(Drawing.Color.FromArgb(234,239,244));
                g.FillRectangle(Drawing.Brushes.White, 74, 45, 850, 525);
                using (var f = new Drawing.Font("Microsoft YaHei UI", 17))
                using (var body = new Drawing.Font("Microsoft YaHei UI", 12))
                {
                    g.DrawString("项目进度   /   本周计划", f, Drawing.Brushes.MidnightBlue, 122, 74);
                    string[] items = { "事项", "交互方案", "界面开发", "功能验证", "使用说明", "版本发布" };
                    for (int i=0; i<items.Length; i++)
                    {
                        int y = 160 + 55 * i;
                        g.FillRectangle(i == 0 ? Drawing.Brushes.AliceBlue : Drawing.Brushes.White, 120, y, 760, 54);
                        g.DrawLine(Drawing.Pens.Gainsboro, 120, y+54, 880, y+54);
                        g.DrawString(items[i], body, Drawing.Brushes.DarkSlateGray, 145, y+15);
                        g.DrawString(i == 0 ? "截止时间" : "12 月 " + (15+i) + " 日", body, Drawing.Brushes.DarkSlateGray, 440, y+15);
                        g.DrawString(i == 0 ? "状态" : (i < 3 ? "已完成" : "进行中"), body, Drawing.Brushes.Teal, 718, y+15);
                    }
                }
                b.SetPixel(13, 11, Drawing.Color.Coral);
                b.SetPixel(335, 190, Drawing.Color.DarkGreen);
                return Picture.Snapshot(b);
            }
        }

        static void Pixels(BitmapSource frame)
        {
            var crop = Picture.Crop(frame, new R(13, 11, 323, 180));
            using (var bitmap = Picture.ForPaste(crop))
            {
                Check(bitmap.GetPixel(0,0).ToArgb() == Drawing.Color.Coral.ToArgb(), "paste top left");
                Check(bitmap.GetPixel(322,179).ToArgb() == Drawing.Color.DarkGreen.ToArgb(), "paste last pixel");
                var data = new Forms.DataObject(bitmap);
                Check(data.ContainsImage(), "local clipboard payload");
            }
            var file = Path.Combine(Folder, Guid.NewGuid() + ".png");
            try
            {
                Picture.Save(frame, file);
                Picture.Save(crop, file);
                using (var bitmap = new Drawing.Bitmap(file))
                {
                    Check(bitmap.Width == 323 && bitmap.Height == 180, "png size");
                    Check(bitmap.GetPixel(0,0).ToArgb() == Drawing.Color.Coral.ToArgb(), "png first pixel");
                    Check(bitmap.GetPixel(322,179).ToArgb() == Drawing.Color.DarkGreen.ToArgb(), "png last pixel");
                }
            }
            finally { if (File.Exists(file)) File.Delete(file); }
            foreach (double scale in new[] {1.0,1.25,1.5})
            {
                var view = new Surface(frame) { Scale = scale };
                var a = view.Position(new Point(120 / scale, 110 / scale));
                var b = view.Position(new Point(440 / scale, 290 / scale));
                Drag(view.Model, a.X, a.Y, b.X, b.Y);
                Check(view.Model.Area == new R(120, 110, 320, 180), "pixel precision");
                Drag(view.Model, 105, 146, 894, 450);
                var area = new Rect(0, 0, 1000/scale, 620/scale);
                view.Measure(area.Size);
                view.Arrange(area);
                view.UpdateLayout();
                var dest = new RenderTargetBitmap(1000, 620, 96*scale, 96*scale, PixelFormats.Pbgra32);
                dest.Render(view);
                Picture.Save(dest, Path.Combine(Folder, "sample-" + (int)(scale*100) + ".png"));
                var bar = Surface.Toolbar(new Rect(105/scale,146/scale,789/scale,304/scale), area.Width, area.Height);
                Check(view.ButtonAt(new Point(bar.Right - 40, bar.Y + 24)) == ActionButton.Copy, "copy hit");
                Check(view.ButtonAt(new Point(bar.X + 40, bar.Y + 24)) == ActionButton.Cancel, "cancel hit");
                Check(view.ButtonAt(new Point(bar.X + 110, bar.Y + 24)) == ActionButton.Save, "save hit");
            }
        }

        // Only reads pixels belonging to our own synthetic test window.
        static void WindowTest(BitmapSource source)
        {
            var screen = Forms.Screen.PrimaryScreen.Bounds;
            var bounds = new R(screen.X + 20, screen.Y + 20, Math.Min(1000, screen.Width-40), Math.Min(620, screen.Height-40));
            var frame = Picture.Crop(source, new R(0,0,bounds.Width,bounds.Height));
            var window = new Overlay(bounds, frame, delegate {}, delegate {});
            try
            {
                window.Open(false);
                Drag(window.View.Model, 12, 10, bounds.Width - 20, bounds.Height - 20);
                window.View.InvalidateVisual();
                var loop = new DispatcherFrame();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
                timer.Tick += delegate { timer.Stop(); loop.Continue = false; };
                timer.Start();
                Dispatcher.PushFrame(loop);
                var at = window.View.PointToScreen(new Point(0,0));
                Check(Math.Abs(at.X - bounds.X) < 1 && Math.Abs(at.Y - bounds.Y) < 1, "window offset");
                Check(Math.Abs(window.View.ActualWidth * window.View.Scale - bounds.Width) < 1, "window size");
                var patch = Picture.Capture(new R(bounds.X + 206, bounds.Y + 184, 3, 3));
                using (var image = Picture.ForPaste(patch))
                    Check(image.GetPixel(0,0).ToArgb() == Drawing.Color.AliceBlue.ToArgb(), "live capture pixel");
                Console.WriteLine("Window and capture OK at scale " + window.View.Scale);
            }
            finally { window.Close(); }
        }

        static void Press(Overlay overlay, Key key)
        {
            overlay.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(overlay),
                Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }

        static void Lifecycle(BitmapSource sample)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            int calls = 0;
            using (var program = new Program(delegate(R bounds) {
                calls++;
                var resized = new TransformedBitmap(sample, new ScaleTransform(
                    (double)bounds.Width / sample.PixelWidth, (double)bounds.Height / sample.PixelHeight));
                resized.Freeze();
                return resized;
            }))
            {
                var tip = app.Windows.Cast<Window>().Single();
                var status = ((TextBlock)((Border)tip.Content).Child).Text;
                Console.WriteLine("Tray: " + status);
                Check(status.Contains("已就绪") || status.Contains("已被占用"), "hotkey status");
                app.Dispatcher.BeginInvoke(new Action(delegate {
                    try
                    {
                        program.Start();
                        program.Start();
                        var overlays = app.Windows.OfType<Overlay>().ToArray();
                        Check(calls == Forms.Screen.AllScreens.Length && overlays.Length == calls, "one window per screen");
                        var active = overlays[0];
                        Drag(active.View.Model, 20, 20, 340, 200);
                        Press(active, Key.Right);
                        Check(active.View.Model.Area.X == 21, "keyboard nudge");
                        Press(active, Key.Escape);
                        Check(!app.Windows.OfType<Overlay>().Any(), "escape closes all screens");
                    }
                    finally { app.Shutdown(); }
                }));
                app.Run();
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false);
                Forms.Application.EnableVisualStyles();
                Geometry();
                var frame = Sample();
                Pixels(frame);
                if (args.Length > 0 && args[0] == "1") { WindowTest(frame); Lifecycle(frame); }
                Console.WriteLine("PASS: " + count + " checks");
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}
