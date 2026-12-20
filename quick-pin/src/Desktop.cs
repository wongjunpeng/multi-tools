using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace QuickPin
{
    static class Desktop
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", SetLastError = true)] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, int fallback);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int mode, out uint x, out uint y);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();

        public static Rectangle Work(Point p) { return Forms.Screen.FromPoint(p).WorkingArea; }
        public static Point Mouse { get { return Forms.Cursor.Position; } }
        public static double Scale(Point p)
        {
            uint x, y;
            return GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y) == 0 ? x / 96.0 : 1;
        }

        public static void ClickThrough(Window w, bool enabled)
        {
            // Layered windows with WS_EX_TRANSPARENT pass mouse input to other processes.
            IntPtr handle = new WindowInteropHelper(w).EnsureHandle();
            int style = GetWindowLong(handle, -20), flags = 0x20 | 0x08000000;
            int update = enabled ? style | flags : style & ~flags;
            if (style != update && SetWindowLong(handle, -20, update) == 0 && Marshal.GetLastWin32Error() != 0)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        public static Window Floating(string title)
        {
            return new Window {
                Title = title, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
                ShowInTaskbar = false, ShowActivated = false, Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual, Width = 1, Height = 1,
                UseLayoutRounding = true, SnapsToDevicePixels = true,
                FontFamily = new System.Windows.Media.FontFamily("Microsoft YaHei UI")
            };
        }

        public static void Place(Window w, Rectangle r, bool raise)
        {
            var handle = new WindowInteropHelper(w).EnsureHandle();
            if (!w.IsVisible)
            {
                Move(handle, r, false);
                w.Show();
                raise = true;
            }
            Move(handle, r, raise);
        }

        public static void Behind(Window shadow, Window face, Rectangle rect)
        {
            if (!shadow.IsVisible)
            {
                ClickThrough(shadow,true);
                shadow.Show();
            }
            if (!SetWindowPos(new WindowInteropHelper(shadow).Handle, new WindowInteropHelper(face).Handle,
                rect.X, rect.Y, rect.Width, rect.Height, 0x10 | 0x200))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        static void Move(IntPtr handle, Rectangle r, bool raise)
        {
            // Coordinates are physical pixels throughout, including negative monitor origins.
            uint flags = 0x10u | 0x200u | (raise ? 0u : 4u);
            if (!SetWindowPos(handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, flags))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        public static bool SharedEdge(Rectangle work, int edge, int y)
        {
            return Forms.Screen.AllScreens.Any(s => s.WorkingArea != work &&
                s.Bounds.Contains(edge < 0 ? work.Left - 1 : work.Right, y));
        }
    }

    static class Layout
    {
        public static int Limit(int n, int min, int max) { return Math.Max(min, Math.Min(max, n)); }
        public static int Px(double n) { return (int)Math.Round(n); }
        public static Point Center(Rectangle r) { return new Point(r.Left + r.Width / 2, r.Top + r.Height / 2); }
        public static Rectangle Fit(Rectangle r, Rectangle work)
        {
            // An oversized image can move from its first to its last pixel without disappearing.
            int dx = work.Width - r.Width, dy = work.Height - r.Height;
            r.X = work.X + Limit(r.X - work.X, Math.Min(dx, 0), Math.Max(dx, 0));
            r.Y = work.Y + Limit(r.Y - work.Y, Math.Min(dy, 0), Math.Max(dy, 0));
            return r;
        }
        public static Rectangle Resize(Rectangle r, Size size, Point pivot)
        {
            return new Rectangle(pivot.X - Px((pivot.X - r.X) * (double)size.Width / r.Width),
                pivot.Y - Px((pivot.Y - r.Y) * (double)size.Height / r.Height), size.Width, size.Height);
        }
        public static Rectangle Bar(Rectangle r, Rectangle work, Size size, int gap)
        {
            int y = r.Top - gap - size.Height;
            if (y < work.Top) y = r.Bottom + gap + size.Height <= work.Bottom ? r.Bottom + gap : r.Top + gap;
            return Fit(new Rectangle(Center(r).X - size.Width / 2, y, size.Width, size.Height), work);
        }
        public static Rectangle Dock(Rectangle work, Size size, int edge, int index, int gap)
        {
            int rows = Math.Max(1, work.Height / (size.Height + gap));
            int x = (index / rows) * (size.Width + gap);
            int y = (index % rows) * (size.Height + gap) + gap;
            return Fit(new Rectangle(edge < 0 ? work.Left + x : work.Right - x - size.Width,
                work.Top + y, size.Width, size.Height), work);
        }
        public static int Edge(Point p, Rectangle work, int margin)
        {
            return p.X <= work.Left + margin ? -1 : p.X >= work.Right - 1 - margin ? 1 : 0;
        }
    }
}
