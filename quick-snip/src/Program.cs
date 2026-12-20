using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

[assembly: System.Reflection.AssemblyTitle("随手截")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace QuickSnip
{
    sealed class Program : IDisposable
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly List<Overlay> windows = new List<Overlay>();
        readonly Func<System.Drawing.Rectangle, BitmapSource> capture;
        readonly HwndSource messages;
        readonly Forms.NotifyIcon tray;
        readonly Forms.ContextMenuStrip menu;
        readonly Icon icon;
        readonly Shortcut shortcut;
        readonly DispatcherTimer delay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        readonly DispatcherTimer timeout = new DispatcherTimer();
        Window toast;
        IntPtr previous;
        bool editing, disposed;

        [STAThread]
        static void Main()
        {
            bool first;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\MultiTools.QuickSnip.Wakeup.1", out first))
            {
                if (!first) { wake.Set(); return; }
                try
                {
                    AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false);
                    Forms.Application.EnableVisualStyles();
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var program = new Program(Picture.Capture))
                    {
                        var wait = ThreadPool.RegisterWaitForSingleObject(wake, delegate {
                            program.Post(program.Start);
                        }, null, Timeout.Infinite, false);
                        try { app.Run(); }
                        finally { wait.Unregister(null); }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "随手截", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        internal Program(Func<System.Drawing.Rectangle, BitmapSource> capture)
        {
            this.capture = capture;
            messages = new HwndSource(new HwndSourceParameters("QuickSnip.Input") {
                ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0
            });
            shortcut = new Shortcut(messages.Handle);
            messages.AddHook(Message);
            menu = new Forms.ContextMenuStrip();
            menu.Items.Add("开始截图", null, delegate { Schedule(); });
            menu.Items.Add("更改快捷键", null, delegate { Post(Edit); });
            menu.Items.Add("退出", null, delegate { Application.Current.Shutdown(); });
            icon = Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray = new Forms.NotifyIcon { Icon = icon, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Left) Schedule();
            };
            delay.Tick += delegate { delay.Stop(); Start(); };
            timeout.Tick += delegate { HideNotice(); };
            SystemEvents.DisplaySettingsChanged += OnDisplay;
            SystemEvents.SessionSwitch += OnSession;
            Announce();
        }

        void Post(Action action)
        {
            if (!ui.HasShutdownStarted)
                ui.BeginInvoke(new Action(delegate { if (!disposed) action(); }));
        }

        IntPtr Message(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x0312 && shortcut.Registered && w.ToInt32() == shortcut.Id)
            {
                handled = true;
                Post(Start);
            }
            return IntPtr.Zero;
        }

        void Edit()
        {
            if (editing || windows.Count != 0) return;
            delay.Stop();
            HideNotice();
            editing = true;
            try { shortcut.Edit(); }
            finally { editing = false; }
            Announce();
        }

        void Announce()
        {
            tray.Text = "随手截  ·  " + (shortcut.Registered ? shortcut.Name : "单击截图");
            Notice(shortcut.Registered ? "随手截已就绪    " + shortcut.Name + "   截图"
                : shortcut.Name + " 已被占用，请右键托盘图标更改快捷键", shortcut.Registered ? 3200 : 6500);
        }

        void Notice(string text, int milliseconds)
        {
            HideNotice();
            Rect work = SystemParameters.WorkArea;
            toast = new Window {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false, Topmost = true, Focusable = false,
                SizeToContent = SizeToContent.WidthAndHeight, Background = Brushes.Transparent,
                AllowsTransparency = true, IsHitTestVisible = false,
                Content = new Border {
                    Background = new SolidColorBrush(Color.FromRgb(22, 37, 49)), CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(20, 12, 20, 12),
                    Child = new TextBlock { Text = text, FontSize = 14, FontFamily = new FontFamily("Microsoft YaHei UI"),
                        Foreground = new SolidColorBrush(Color.FromRgb(113, 247, 218)) }
                }
            };
            toast.SourceInitialized += delegate {
                toast.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                toast.Left = work.Left + (work.Width - toast.DesiredSize.Width) / 2;
                toast.Top = work.Bottom - 86;
            };
            toast.Show();
            timeout.Interval = TimeSpan.FromMilliseconds(milliseconds);
            timeout.Start();
        }

        void HideNotice()
        {
            timeout.Stop();
            if (toast != null) { toast.Close(); toast = null; }
        }

        void Schedule()
        {
            if (editing || windows.Count > 0) return;
            delay.Stop();
            delay.Start();
        }

        internal void Start()
        {
            if (editing || windows.Count > 0 || disposed) return;
            delay.Stop();
            previous = GetForegroundWindow();
            try
            {
                if (toast != null) { HideNotice(); DwmFlush(); }
                var cursor = Forms.Cursor.Position;
                Overlay active = null;
                // Collect every frame before making even the first overlay visible.
                foreach (var screen in Forms.Screen.AllScreens)
                {
                    var bounds = screen.Bounds;
                    var overlay = new Overlay(bounds, capture(bounds), Select, Finish);
                    overlay.Closed += delegate {
                        if (windows.Contains(overlay)) Post(delegate { Finish(overlay, null); });
                    };
                    windows.Add(overlay);
                    if (bounds.Contains(cursor)) active = overlay;
                }
                if (active == null) active = windows[0];
                foreach (var window in windows) window.Open(window == active);
                active.Activate();
                active.Focus();
            }
            catch (Exception ex)
            {
                CloseAll();
                MessageBox.Show("无法截取桌面，请重试。" + Environment.NewLine + ex.Message,
                    "随手截", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        void Select(Overlay current)
        {
            foreach (var window in windows)
                if (window != current) window.Reset();
        }

        void Finish(Overlay owner, string text)
        {
            if (!windows.Contains(owner)) return;
            CloseAll();
            if (previous != IntPtr.Zero) SetForegroundWindow(previous);
            if (text != null) Notice(text, 1150);
        }

        void CloseAll()
        {
            var old = windows.ToArray();
            windows.Clear();
            foreach (var window in old) if (window.IsLoaded || window.IsVisible) window.Close();
        }

        void CancelSession() { delay.Stop(); HideNotice(); CloseAll(); }
        void OnDisplay(object sender, EventArgs e) { Post(CancelSession); }
        void OnSession(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.RemoteDisconnect
                || e.Reason == SessionSwitchReason.ConsoleDisconnect) Post(CancelSession);
        }

        public void Dispose()
        {
            disposed = true;
            SystemEvents.DisplaySettingsChanged -= OnDisplay;
            SystemEvents.SessionSwitch -= OnSession;
            CancelSession();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
            shortcut.Dispose();
            messages.Dispose();
        }
    }
}
