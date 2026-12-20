using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Region = System.Drawing.Rectangle;

namespace QuickSnip
{
    sealed class Overlay : Window
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr handle, IntPtr order, int x, int y, int w, int h, uint flags);

        public readonly Surface View;
        readonly Region bounds;
        readonly DispatcherTimer hint = new DispatcherTimer();
        readonly Action<Overlay> choose;
        readonly Action<Overlay, string> complete;
        bool busy;
        ActionButton pressed;
        Selection Box { get { return View.Model; } }

        public Overlay(Region screen, BitmapSource frame, Action<Overlay> select, Action<Overlay, string> finish)
        {
            bounds = screen;
            choose = select;
            complete = finish;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = screen.Width;
            Height = screen.Height;
            Left = screen.Left;
            Top = screen.Top;
            Background = System.Windows.Media.Brushes.Black;
            View = new Surface(frame);
            Content = View;
            hint.Interval = TimeSpan.FromSeconds(2.2);
            hint.Tick += delegate { DismissHint(); };
            Closed += delegate { hint.Stop(); };
            PreviewMouseLeftButtonDown += Down;
            PreviewMouseLeftButtonUp += Up;
            PreviewMouseRightButtonDown += delegate { if (!busy) complete(this, null); };
            MouseMove += MovePointer;
            LostMouseCapture += delegate {
                pressed = ActionButton.None;
                if (Box.Dragging) { Box.End(true); View.InvalidateVisual(); }
            };
            PreviewKeyDown += KeyPressed;
            PreviewKeyUp += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Space) SetSpace(false);
            };
        }

        public void Open(bool active)
        {
            var helper = new WindowInteropHelper(this);
            IntPtr handle = helper.EnsureHandle();
            Position(handle);
            View.ShowHint = active;
            Show();
            Position(handle);
            if (active) hint.Start();
        }

        void Position(IntPtr handle)
        {
            if (!SetWindowPos(handle, new IntPtr(-1), bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x10))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            View.Scale = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;
            View.InvalidateVisual();
        }

        void DismissHint()
        {
            hint.Stop();
            View.ShowHint = false;
            View.InvalidateVisual();
        }

        public void Reset()
        {
            Box.Clear();
            DismissHint();
        }

        void Down(object sender, MouseButtonEventArgs e)
        {
            if (busy || Box.Dragging) return;
            e.Handled = true;
            Activate();
            Point p = e.GetPosition(View);
            pressed = View.ButtonAt(p);
            if (pressed != ActionButton.None) { View.CaptureMouse(); return; }
            choose(this);
            DismissHint();
            var pixel = View.Position(p);
            Grip target = View.Hit(pixel);
            if (target == Grip.Body && e.ClickCount == 2) { Export(false); return; }
            if (!View.CaptureMouse()) return;
            View.Space = false;
            Box.Begin(pixel, target);
            View.UpdateCursor(p);
            View.InvalidateVisual();
        }

        void MovePointer(object sender, MouseEventArgs e)
        {
            if (busy) return;
            Point p = e.GetPosition(View);
            if (Box.Dragging)
            {
                Box.Update(View.Position(p), View.Space);
                View.InvalidateVisual();
            }
            View.UpdateCursor(p);
        }

        void Up(object sender, MouseButtonEventArgs e)
        {
            if (busy) return;
            Point p = e.GetPosition(View);
            var button = pressed;
            if (Box.Dragging)
            {
                Box.Update(View.Position(p), View.Space);
                Box.End(false);
                View.Space = false;
            }
            View.ReleaseMouseCapture();
            pressed = ActionButton.None;
            View.UpdateCursor(p);
            View.InvalidateVisual();
            if (button == ActionButton.None || button != View.ButtonAt(p)) return;
            if (button == ActionButton.Cancel) complete(this, null);
            else Export(button == ActionButton.Save);
        }

        void SetSpace(bool down)
        {
            View.Space = down;
            View.UpdateCursor(Mouse.GetPosition(View));
            View.InvalidateVisual();
        }

        void KeyPressed(object sender, KeyEventArgs e)
        {
            if (busy) return;
            e.Handled = true;
            if (e.Key == Key.Escape || (e.SystemKey == Key.F4 && Keyboard.Modifiers == ModifierKeys.Alt))
            { complete(this, null); return; }
            if (Box.Dragging)
            {
                if (e.Key == Key.Space && !e.IsRepeat) SetSpace(true);
                return;
            }
            if (!Box.HasArea) return;
            int step = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 10 : 1;
            switch (e.Key)
            {
                case Key.Left: Box.Shift(-step, 0); break;
                case Key.Right: Box.Shift(step, 0); break;
                case Key.Up: Box.Shift(0, -step); break;
                case Key.Down: Box.Shift(0, step); break;
                case Key.Enter: Export(false); return;
                case Key.S: if (Keyboard.Modifiers == ModifierKeys.Control) Export(true); return;
            }
            View.InvalidateVisual();
            View.UpdateCursor(Mouse.GetPosition(View));
        }

        void Export(bool save)
        {
            if (busy || !Box.HasArea || Box.Dragging) return;
            busy = true;
            try
            {
                var part = Picture.Crop(View.Frame, Box.Area);
                if (save)
                {
                    var dialog = new SaveFileDialog {
                        Title = "保存截图", FileName = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"),
                        AddExtension = true, DefaultExt = ".png", Filter = "PNG 图片 (*.png)|*.png",
                        OverwritePrompt = true
                    };
                    if (dialog.ShowDialog(this) != true || !IsVisible) return;
                    Picture.Save(part, dialog.FileName);
                }
                else Picture.Copy(part);
                complete(this, (save ? "已保存" : "已复制") + "   ·   " + part.PixelWidth + " × " + part.PixelHeight);
            }
            catch (Exception ex)
            {
                if (IsVisible) MessageBox.Show(this, (save ? "保存失败，请重试或选择复制。" : "复制失败，请重试或选择保存。")
                    + Environment.NewLine + ex.Message, "随手截", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally { busy = false; }
        }
    }
}
