using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

[assembly: System.Reflection.AssemblyTitle("随手贴")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace QuickPin
{
    sealed class Program : IDisposable
    {
        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly HwndSource messages;
        readonly Forms.NotifyIcon tray;
        readonly Forms.ContextMenuStrip menu;
        readonly Icon icon;
        readonly Shortcut shortcut;
        readonly DispatcherTimer retry = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        readonly DispatcherTimer timeout = new DispatcherTimer();
        readonly Func<Clip> read;
        readonly Board board = new Board();
        Window toast;
        int attempts;
        bool editing, disposed;
        internal Board Board { get { return board; } }
        internal bool Registered { get { return shortcut.Registered; } }

        [STAThread]
        static void Main()
        {
            bool first;
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\MultiTools.QuickPin.Wakeup.1", out first))
            {
                if (!first) { wake.Set(); return; }
                try
                {
                    AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
                    Forms.Application.EnableVisualStyles();
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    using (var program = new Program(Clip.Read))
                    {
                        var wait = ThreadPool.RegisterWaitForSingleObject(wake, delegate {
                            program.Post(program.PinClipboard);
                        }, null,Timeout.Infinite,false);
                        try { app.Run(); }
                        finally { wait.Unregister(null); }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message,"随手贴",MessageBoxButton.OK,MessageBoxImage.Error);
                }
            }
        }

        internal Program(Func<Clip> reader)
        {
            read = reader;
            messages = new HwndSource(new HwndSourceParameters("QuickPin.Input") {
                ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0
            });
            shortcut = new Shortcut(messages.Handle);
            messages.AddHook(Message);
            menu = new Forms.ContextMenuStrip();
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                MenuItems(); e.Cancel = false;
            };
            MenuItems();
            icon = Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            tray = new Forms.NotifyIcon { Icon = icon, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate(object sender, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Left) Post(PinClipboard);
            };
            retry.Tick += delegate { TryRead(); };
            timeout.Tick += delegate { HideNotice(); };
            SystemEvents.DisplaySettingsChanged += OnDisplay;
            SystemEvents.UserPreferenceChanged += OnPreference;
            Announce();
        }

        void MenuItems()
        {
            foreach (var item in menu.Items.Cast<Forms.ToolStripItem>().ToArray()) item.Dispose();
            menu.Items.Add("贴出剪贴板内容",null,delegate { Post(PinClipboard); });
            menu.Items.Add(board.HasHidden ? "显示全部" : "隐藏全部",null,delegate { Post(board.Toggle); }).Enabled = board.Pins.Any();
            var tabs = new Forms.ToolStripMenuItem("已收起");
            foreach (var p in board.Pins.Where(p => p.Side != 0 && !p.Hidden))
            {
                Pin pin = p;
                tabs.DropDownItems.Add(pin.Label,null,delegate { Post(pin.Restore); });
            }
            tabs.Enabled = tabs.DropDownItems.Count > 0;
            menu.Items.Add(tabs);
            menu.Items.Add("退出所有鼠标穿透",null,delegate { Post(board.Recover); }).Enabled =
                board.Pins.Any(p => p.Passing && !p.Hidden);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("更改快捷键",null,delegate { Post(Edit); });
            menu.Items.Add("退出随手贴",null,delegate { Post(Exit); });
        }

        void Exit()
        {
            if (editing) return;
            if (board.Pins.Any() && MessageBox.Show("退出后将关闭所有贴图，包括隐藏和收起的内容。继续退出？",
                "随手贴",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            Dispose();
            Application.Current.Shutdown();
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
                Post(PinClipboard);
            }
            return IntPtr.Zero;
        }
        internal void PinClipboard()
        {
            if (editing || disposed) return;
            attempts = 0;
            HideNotice();
            TryRead();
        }
        void TryRead()
        {
            retry.Stop();
            try
            {
                Clip clip = read();
                if (clip != null) board.Add(clip,Desktop.Mouse);
                else if (++attempts < 4) retry.Start();
                else Notice("剪贴板正忙，请稍后再试。",2200);
            }
            catch (InvalidOperationException ex) { Notice(ex.Message,2400); }
            catch (Exception) { Notice("无法读取这项内容，请重新复制图片或文字。",2400); }
        }

        void Edit()
        {
            if (editing) return;
            HideNotice();
            editing = true;
            try { shortcut.Edit(); }
            finally { editing = false; }
            Announce();
        }

        void Announce()
        {
            tray.Text = "随手贴  ·  " + (shortcut.Registered ? shortcut.Name : "单击贴出");
            Notice(shortcut.Registered ? "随手贴已就绪    " + shortcut.Name + "   贴出图片或文字"
                : shortcut.Name + " 已被占用，请右键托盘图标更改快捷键", shortcut.Registered ? 2800 : 5500);
        }

        void Notice(string text, int milliseconds)
        {
            HideNotice();
            var work = Desktop.Work(Desktop.Mouse);
            double dpi = Desktop.Scale(Layout.Center(work));
            toast = Desktop.Floating("随手贴 · 提示");
            var label = Theme.Label(text,Theme.Mint);
            label.MaxWidth = Math.Min(480,work.Width/dpi - 50);
            label.TextWrapping = TextWrapping.Wrap;
            label.Margin = new Thickness(13,6,13,6);
            var panel = Theme.Panel(label);
            toast.Content = panel;
            panel.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            int width = (int)Math.Ceiling(panel.DesiredSize.Width*dpi), height = (int)Math.Ceiling(panel.DesiredSize.Height*dpi);
            Desktop.ClickThrough(toast,true);
            Desktop.Place(toast,new System.Drawing.Rectangle(work.Left+(work.Width-width)/2,
                work.Bottom-height-Layout.Px(40*dpi),width,height),true);
            timeout.Interval = TimeSpan.FromMilliseconds(milliseconds);
            timeout.Start();
        }
        void HideNotice()
        {
            timeout.Stop();
            if (toast != null) { toast.Close(); toast = null; }
        }
        void OnDisplay(object sender, EventArgs e) { Post(board.Refresh); }
        void OnPreference(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop) Post(board.Refresh);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            SystemEvents.DisplaySettingsChanged -= OnDisplay;
            SystemEvents.UserPreferenceChanged -= OnPreference;
            retry.Stop();
            HideNotice();
            board.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
            shortcut.Dispose();
            messages.Dispose();
        }
    }
}
