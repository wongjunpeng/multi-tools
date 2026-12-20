using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace QuickSnip
{
    sealed class Shortcut : IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        const int Default = (3 << 8) | 65;
        static readonly string Config = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "MultiTools", "QuickSnip", "hotkey.txt");
        readonly IntPtr handle;
        int id;
        public int Value { get; private set; }
        public bool Registered { get { return id != 0; } }
        public int Id { get { return id; } }
        public string Name { get { return Describe(Value); } }

        public static bool Valid(int value)
        {
            int mod = value >> 8, key = value & 255;
            return mod > 0 && mod <= 7 && (mod & 3) != 0 &&
                ((key >= 65 && key <= 90) || (key >= 48 && key <= 57) || (key >= 112 && key <= 123));
        }

        public static string Describe(int value)
        {
            int mod = value >> 8, key = value & 255;
            return ((mod & 2) != 0 ? "Ctrl + " : "") + ((mod & 1) != 0 ? "Alt + " : "")
                + ((mod & 4) != 0 ? "Shift + " : "") + (key >= 112 ? "F" + (key - 111) : ((char)key).ToString());
        }

        public Shortcut(IntPtr hwnd)
        {
            handle = hwnd;
            Value = Default;
            int saved;
            try
            {
                if (File.Exists(Config) && int.TryParse(File.ReadAllText(Config), out saved) && Valid(saved))
                    Value = saved;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            TrySet(Value, false);
        }

        bool TrySet(int value, bool store)
        {
            if (!Valid(value)) return false;
            if (Registered && Value == value) return true;
            int next = id == 1 ? 2 : 1;
            if (!RegisterHotKey(handle, next, (uint)(value >> 8) | 0x4000, (uint)(value & 255))) return false;
            try
            {
                if (store)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Config));
                    File.WriteAllText(Config, value.ToString());
                }
            }
            catch { UnregisterHotKey(handle, next); throw; }
            if (Registered) UnregisterHotKey(handle, id);
            id = next;
            Value = value;
            return true;
        }

        public void Edit()
        {
            int candidate = Value;
            var window = new Window {
                Title = "随手截   ·   更改快捷键", SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize,
                Background = Brushes.White, FontFamily = new FontFamily("Microsoft YaHei UI"), Foreground = Brushes.Black,
                Topmost = true
            };
            var panel = new StackPanel { Width = 340, Margin = new Thickness(24, 20, 24, 20) };
            window.Content = panel;
            panel.Children.Add(new TextBlock { Text = "按下新的截图快捷键", FontSize = 16, FontWeight = FontWeights.SemiBold });
            var display = new TextBlock { Text = Name, FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Brushes.White, Margin = new Thickness(12) };
            panel.Children.Add(new Border { Child = display, CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(22, 37, 49)), Margin = new Thickness(0, 16, 0, 10) });
            var info = new TextBlock { TextWrapping = TextWrapping.Wrap, MinHeight = 42, Foreground = Brushes.DimGray,
                Text = "组合 Ctrl 或 Alt 与字母、数字或 F1–F12，可加 Shift。" };
            panel.Children.Add(info);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            panel.Children.Add(row);
            var cancel = new Button { Content = "取消", Width = 80, Height = 32, IsCancel = true };
            var save = new Button { Content = "确定", Width = 80, Height = 32, IsDefault = true, Margin = new Thickness(8, 0, 0, 0) };
            row.Children.Add(cancel);
            row.Children.Add(save);
            window.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                Key key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key == Key.Escape || key == Key.Enter || key == Key.Tab) return;
                e.Handled = true;
                int value = ((int)Keyboard.Modifiers << 8) | KeyInterop.VirtualKeyFromKey(key);
                if (!Valid(value)) return;
                candidate = value;
                display.Text = Describe(candidate);
                info.Text = "按回车确认，按 Esc 放弃更改。";
                info.Foreground = Brushes.DimGray;
            };
            save.Click += delegate {
                try
                {
                    if (TrySet(candidate, true)) { window.DialogResult = true; return; }
                    info.Text = "该快捷键已被占用，请按下其他组合键。";
                }
                catch (Exception ex) { info.Text = "无法保存快捷键。" + ex.Message; }
                info.Foreground = Brushes.Firebrick;
            };
            window.ShowDialog();
        }

        public void Dispose() { if (Registered) UnregisterHotKey(handle, id); id = 0; }
    }
}
