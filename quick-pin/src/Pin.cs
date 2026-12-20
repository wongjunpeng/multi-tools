using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Pixel = System.Drawing.Point;
using PixelSize = System.Drawing.Size;
using Region = System.Drawing.Rectangle;

namespace QuickPin
{
    sealed class Pin
    {
        readonly Board board;
        public readonly Clip Clip;
        public readonly int Number;
        public readonly Window View = Desktop.Floating("随手贴");
        public readonly Tools Tools;
        readonly Border border = new Border { BorderThickness = new Thickness(2), Background = Brushes.Transparent };
        readonly Grid content = new Grid { ClipToBounds = true };
        readonly TextBlock text;
        readonly ScrollViewer scroll;
        readonly Image image;
        readonly DispatcherTimer dwell = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        Region start, startWork;
        Pixel pressed;
        bool tracking, closing;
        int edge, ready, wheel;
        double savedScroll;
        internal bool HasOverflow { get { return scroll != null && scroll.ScrollableHeight > 0; } }
        public bool Dragging { get; private set; }
        public bool Passing { get; private set; }
        public bool Hidden { get; private set; }
        public int Side { get; private set; }
        public int Zoom { get; private set; }
        public int Opacity { get; private set; }
        public Region Work { get; private set; }
        public Region Area { get; private set; }
        public Region Bounds { get { return Region.Intersect(Area,Work); } }
        public bool Selected { get { return board.Selected == this; } }
        public double Scale { get; private set; }
        public string Label { get { return (Clip.IsText ? "文字 " : "图片 ") + Number; } }

        public Pin(Board owner, int number, Clip clip, Pixel cursor, int offset)
        {
            board = owner; Number = number; Clip = clip;
            Region work = Desktop.Work(cursor);
            SetWork(work);
            Opacity = Zoom = 100;
            View.Title = "随手贴 · " + Label;
            View.Content = border;
            border.Child = content;
            if (clip.IsText)
            {
                text = new TextBlock { Text = clip.Text, TextWrapping = TextWrapping.Wrap,
                    Foreground = Theme.ColorOf(73, 54, 28), Margin = new Thickness(19,15,20,18) };
                scroll = new ScrollViewer { Content = text, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
                content.Children.Add(Theme.Paper(scroll));
            }
            else
            {
                image = new Image { Source = clip.Image, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top };
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                var canvas = new Canvas();
                canvas.Children.Add(image);
                content.Children.Add(canvas);
                double fit = Math.Min(work.Width * .72 / clip.Image.PixelWidth, work.Height * .72 / clip.Image.PixelHeight);
                Zoom = Layout.Limit((int)Math.Floor(fit * 100),1,100);
            }
            PixelSize size = Dimensions();
            int gap = Layout.Px(18*Scale);
            int x = cursor.X + gap + size.Width <= work.Right ? cursor.X + gap : cursor.X - gap - size.Width;
            int y = cursor.Y + gap + size.Height <= work.Bottom ? cursor.Y + gap : cursor.Y - gap - size.Height;
            Area = Layout.Fit(new Region(x,y,size.Width,size.Height),work);
            int shift = Layout.Px(28*Scale) * (offset % 8);
            Area = Layout.Fit(new Region(Area.Left + (Area.Right+shift>work.Right ? -shift : shift),
                 Area.Top + (Area.Bottom+shift>work.Bottom ? -shift : shift),size.Width,size.Height),work);
            Tools = new Tools(this);
            dwell.Tick += delegate {
                dwell.Stop();
                if (Dragging && edge != 0) Preview(edge);
            };
            View.Deactivated += delegate {
                if (!closing && Selected && !tracking && !Tools.Window.IsActive) board.Select(null);
            };
            View.PreviewMouseLeftButtonDown += Down;
            View.PreviewMouseLeftButtonUp += delegate { FinishDrag(false); };
            View.LostMouseCapture += delegate { if (!View.IsMouseCaptureWithin) FinishDrag(true); };
            View.MouseMove += Move;
            View.PreviewMouseWheel += Wheel;
            View.PreviewMouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if (Passing || tracking) return;
                e.Handled = true; board.Select(this); Tools.Open(Desktop.Mouse,true);
            };
            View.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape && !e.IsRepeat) { Escape(); e.Handled = true; }
            };
            View.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (closing || View.Dispatcher.HasShutdownStarted) return;
                e.Cancel = true;
                View.Dispatcher.BeginInvoke(new Action(Remove));
            };
        }

        void SetWork(Region work)
        {
            Work = work;
            Scale = Desktop.Scale(Layout.Center(work));
        }
        int BorderPx { get { return Layout.Px(2*Scale); } }
        PixelSize Dimensions()
        {
            int frame = BorderPx*2;
            double factor = Zoom / 100.0;
            if (Clip.IsText)
            {
                text.FontSize = 17 * factor;
                text.LineHeight = 28 * factor;
                double width = Math.Min(360,Work.Width / Scale - 8);
                text.Measure(new Size(width-18,Double.PositiveInfinity));
                int h = (int)Math.Ceiling(Math.Max(74, text.DesiredSize.Height + 6)*Scale);
                return new PixelSize(Layout.Px(width*Scale)+frame, Math.Min(Layout.Px(Work.Height*.68),h+frame));
            }
            return new PixelSize(Math.Max(1, Layout.Px(Clip.Image.PixelWidth*factor))+frame,
                                 Math.Max(1, Layout.Px(Clip.Image.PixelHeight*factor))+frame);
        }

        internal void Draw(bool raise)
        {
            if (closing || Hidden || Side != 0) return;
            var visible = Bounds;
            if (image != null)
            {
                // Clip large zoom levels to the current monitor. Keep only one backing bitmap.
                image.Width = Math.Max(1, Area.Width - 2*BorderPx) / Scale;
                image.Height = Math.Max(1, Area.Height - 2*BorderPx) / Scale;
                Canvas.SetLeft(image,(Area.Left-visible.Left)/Scale);
                Canvas.SetTop(image,(Area.Top-visible.Top)/Scale);
            }
            border.BorderBrush = Selected && !Passing ? Theme.Mint : Brushes.Transparent;
            content.Opacity = (Passing ? Math.Min(35,Opacity) : Opacity)/100.0;
            Desktop.Place(View,visible,raise);
            if (!Dragging) Tools.Show(raise);
        }

        public void Step(int direction)
        {
            ChangeZoom(Next(direction),Layout.Center(Bounds));
        }
        int Next(int d)
        {
            int step = Clip.IsText || Zoom >= 50 ? 10 : Zoom < 10 ? 1 : 5;
            return Zoom + d*step;
        }
        public void ResetZoom()
        {
            if (Tools.PopupOpen) Tools.Dismiss();
            ChangeZoom(100,Layout.Center(Bounds));
        }
        public void ChangeZoom(int value, Pixel pivot)
        {
            Zoom = Clip.IsText ? Layout.Limit(value,60,250) : Layout.Limit(value,1,500);
            Area = Layout.Fit(Layout.Resize(Area,Dimensions(),pivot),Work);
            Draw(false);
        }
        public void Alpha(int value)
        {
            value = Layout.Limit(value,20,100);
            if (Opacity == value) return;
            Opacity = value;
            content.Opacity = (Passing ? Math.Min(value,35) : value)/100.0;
            if (Selected) Tools.Show(false);
        }
        void Wheel(object sender, MouseWheelEventArgs e)
        {
            if (Passing || tracking) return;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (!ctrl && HasOverflow) return;
            e.Handled = true;
            wheel += e.Delta;
            while (Math.Abs(wheel) >= 120)
            {
                int d = Math.Sign(wheel);
                wheel -= 120*d;
                if (ctrl) Alpha(Opacity + 5*d);
                else ChangeZoom(Next(d),Desktop.Mouse);
            }
        }

        void Down(object sender, MouseButtonEventArgs e)
        {
            if (Passing) return;
            board.Select(this);
            var node = e.OriginalSource as DependencyObject;
            while (node is Visual && node != View)
            {
                if (node is ScrollBar) return;
                node = VisualTreeHelper.GetParent(node);
            }
            e.Handled = true;
            if (e.ClickCount == 2) { ResetZoom(); return; }
            pressed = Desktop.Mouse;
            start = Area; startWork = Work;
            tracking = View.CaptureMouse();
        }

        void Move(object sender, MouseEventArgs e)
        {
            if (!tracking) return;
            if (e.LeftButton == MouseButtonState.Released) { FinishDrag(false); return; }
            Pixel p = Desktop.Mouse;
            int dx = p.X-pressed.X, dy = p.Y-pressed.Y;
            if (!Dragging)
            {
                if (Math.Abs(dx)+Math.Abs(dy)<4) return;
                Dragging = true;
                Tools.Hide();
                View.Cursor = Cursors.SizeAll;
            }
            var work = Desktop.Work(p);
            if (work != Work)
            {
                SetWork(work);
                edge = ready = 0;
                dwell.Stop(); Tools.Hide();
            }
            var size = startWork == Work ? start.Size : Dimensions();
            var next = Layout.Resize(start,size,pressed);
            next.Offset(dx,dy);
            Area = Layout.Fit(next,Work);
            Draw(false);
            int side = Layout.Edge(p,Work,Layout.Px(12*Scale));
            if (side == edge) return;
            edge = side;
            dwell.Stop();
            if (edge == 0) Preview(0);
            else if (Desktop.SharedEdge(Work,edge,p.Y)) { Preview(0); dwell.Start(); }
            else Preview(edge);
        }
        void Preview(int side)
        {
            ready = side;
            if (side == 0) Tools.Hide(); else Tools.Dock(side,0,true);
        }
        void FinishDrag(bool cancel)
        {
            if (!tracking) return;
            tracking = false;
            if (View.IsMouseCaptured) View.ReleaseMouseCapture();
            View.Cursor = Cursors.Arrow;
            if (!Dragging) return;
            Dragging = false;
            dwell.Stop();
            int side = ready;
            ready = edge = 0;
            if (cancel || (side != 0 && startWork == Work)) { SetWork(startWork); Area = start; }
            if (side != 0 && !cancel) Park(side); else Draw(true);
        }
        public void Escape()
        {
            if (tracking) FinishDrag(true);
            else if (Tools.PopupOpen) Tools.Dismiss();
            else if (Passing) Restore();
            else if (Selected) Remove();
        }

        public void PassThrough()
        {
            if (Hidden || Side != 0 || Passing) return;
            board.Select(null);
            Desktop.ClickThrough(View,true);
            Passing = true;
            Draw(true);
        }
        public void Fold()
        {
            Park(Layout.Center(Bounds).X < Layout.Center(Work).X ? -1 : 1);
        }
        internal void Park(int side)
        {
            if (Hidden || Passing) return;
            board.Select(null);
            Side = side;
            if (scroll != null) savedScroll = scroll.VerticalOffset;
            View.Hide();
            board.ArrangeTabs();
        }
        public void Restore()
        {
            if (Hidden) return;
            if (Passing) Desktop.ClickThrough(View,false);
            Passing = false;
            bool folded = Side != 0;
            Side = 0;
            if (folded) board.ArrangeTabs();
            board.Select(this);
            if (folded && scroll != null) scroll.ScrollToVerticalOffset(savedScroll);
        }
        public void SetHidden(bool hide)
        {
            if (hide == Hidden) return;
            if (tracking) FinishDrag(true);
            Hidden = hide;
            if (hide) { Tools.Hide(); View.Hide(); }
            else Draw(true);
        }
        public void RefreshScreen()
        {
            FinishDrag(true);
            SetWork(Desktop.Work(Layout.Center(Bounds)));
            Area = Layout.Fit(new Region(Area.Location,Dimensions()),Work);
            Draw(false);
        }
        internal void Remove() { if (!closing) board.Remove(this); }
        internal void Close()
        {
            closing = true; tracking = false;
            dwell.Stop();
            Tools.Close();
            View.Close();
        }
    }
}
