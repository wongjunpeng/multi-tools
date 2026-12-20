using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Pixel = System.Drawing.Point;
using Region = System.Drawing.Rectangle;

namespace QuickSnip
{
    enum ActionButton { None, Cancel, Save, Copy }

    // Screen coordinates stay in pixels. Only chrome and text use device-independent units.
    sealed class Surface : FrameworkElement
    {
        static SolidColorBrush Ink(byte r, byte g, byte b, byte a = 255)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
        static readonly Brush Mint = Ink(96, 243, 214), Panel = Ink(22, 37, 49),
            Shadow = Ink(2, 15, 26, 75), Shade = Ink(6, 19, 34, 122), White = Ink(246, 253, 255),
            Hover = Ink(52, 71, 85), HoverMint = Ink(140, 255, 230);
        static readonly Typeface Font = new Typeface("Microsoft YaHei UI");
        static readonly Typeface Mono = new Typeface("Consolas");
        static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("zh-CN");
        public readonly Selection Model;
        public readonly BitmapSource Frame;
        public bool Space, ShowHint;
        public ActionButton Hovered;
        public double Scale = 1;

        public Surface(BitmapSource source)
        {
            Frame = source;
            Model = new Selection(source.PixelWidth, source.PixelHeight);
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Cursor = Cursors.Cross;
        }

        public Pixel Position(Point p)
        {
            int w = Frame.PixelWidth, h = Frame.PixelHeight;
            int x = Selection.Limit((int)Math.Round(p.X * Scale), 0, w);
            int y = Selection.Limit((int)Math.Round(p.Y * Scale), 0, h);
            return new Pixel(x == w - 1 ? w : x, y == h - 1 ? h : y);
        }

        static double Clamp(double n, double max) { return Math.Max(4, Math.Min(n, max - 4)); }

        public static Rect Toolbar(Rect a, double w, double h)
        {
            double y = a.Bottom + 12;
            if (y + 48 > h - 4) y = a.Top >= 64 ? a.Top - 60 : h - 60;
            return new Rect(Clamp(a.Right - 254, w - 254), Clamp(y, h - 48), 254, 48);
        }

        public static Rect Badge(Rect a, double w, double h, double length, Rect bar)
        {
            double y = a.Top >= 42 ? a.Top - 38 : a.Bottom + 10;
            if (y + 28 > h - 4) y = a.Top + 10;
            Rect badge = new Rect(Clamp(a.Left, w - length), Clamp(y, h - 28), length, 28);
            if (!bar.IsEmpty && Rect.Inflate(bar, 5, 5).IntersectsWith(badge))
                badge.Y = bar.Top >= 40 ? bar.Top - 36 : bar.Bottom + 8;
            return badge;
        }

        Rect LogicalArea()
        {
            Region a = Model.Area;
            return new Rect(a.X / Scale, a.Y / Scale, a.Width / Scale, a.Height / Scale);
        }

        public ActionButton ButtonAt(Point p)
        {
            if (!Model.HasArea || Model.Dragging) return ActionButton.None;
            Rect bar = Toolbar(LogicalArea(), Frame.PixelWidth / Scale, Frame.PixelHeight / Scale);
            if (!bar.Contains(p)) return ActionButton.None;
            double x = p.X - bar.X;
            return x < 81 ? ActionButton.Cancel : x < 157 ? ActionButton.Save : ActionButton.Copy;
        }

        public Grip Hit(Pixel p) { return Model.Hit(p, (int)Math.Ceiling(6 * Scale)); }

        public void UpdateCursor(Point p)
        {
            ActionButton next = ButtonAt(p);
            if (next != Hovered) { Hovered = next; InvalidateVisual(); }
            if (next != ActionButton.None) { Cursor = Cursors.Hand; return; }
            if (Model.Dragging)
            {
                if (Model.Moving || Space) Cursor = Cursors.SizeAll;
                else Cursor = Cursors.Cross;
                return;
            }
            switch (Hit(Position(p)))
            {
                case Grip.Body: Cursor = Cursors.SizeAll; break;
                case Grip.Left: case Grip.Right: Cursor = Cursors.SizeWE; break;
                case Grip.Top: case Grip.Bottom: Cursor = Cursors.SizeNS; break;
                case Grip.Left | Grip.Top: case Grip.Right | Grip.Bottom: Cursor = Cursors.SizeNWSE; break;
                case Grip.Right | Grip.Top: case Grip.Left | Grip.Bottom: Cursor = Cursors.SizeNESW; break;
                default: Cursor = Cursors.Cross; break;
            }
        }

        FormattedText Text(string value, double size, Brush color, bool mono = false)
        {
            return new FormattedText(value, Culture, FlowDirection.LeftToRight, mono ? Mono : Font, size, color, Scale);
        }

        static void Bubble(DrawingContext dc, Rect r, double radius)
        {
            dc.DrawRoundedRectangle(Shadow, null, new Rect(r.X - 1, r.Y + 2, r.Width + 2, r.Height + 2), radius, radius);
            dc.DrawRoundedRectangle(Panel, new Pen(Ink(255, 255, 255, 40), 1), r, radius, radius);
        }

        static void Line(DrawingContext dc, Pen pen, double x, double y, double x2, double y2)
        {
            dc.DrawLine(pen, new Point(x, y), new Point(x2, y2));
        }

        void DrawButton(DrawingContext dc, ActionButton id, Rect r, string label)
        {
            bool copy = id == ActionButton.Copy, hover = Hovered == id;
            if (copy || hover)
                dc.DrawRoundedRectangle(copy ? (hover ? HoverMint : Mint) : Hover, null, r, 7, 7);
            Brush ink = copy ? Panel : White;
            var pen = new Pen(ink, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            double x = r.X + 13, y = r.Y + 18;
            if (id == ActionButton.Cancel)
            {
                Line(dc, pen, x + 2, y - 5, x + 12, y + 5);
                Line(dc, pen, x + 2, y + 5, x + 12, y - 5);
            }
            else if (id == ActionButton.Save)
            {
                Line(dc, pen, x + 7, y - 7, x + 7, y + 2);
                Line(dc, pen, x + 3, y - 2, x + 7, y + 2);
                Line(dc, pen, x + 11, y - 2, x + 7, y + 2);
                Line(dc, pen, x, y + 3, x, y + 6);
                Line(dc, pen, x, y + 6, x + 14, y + 6);
                Line(dc, pen, x + 14, y + 6, x + 14, y + 3);
            }
            else
            {
                dc.DrawRoundedRectangle(null, pen, new Rect(x + 4, y - 3, 10, 10), 1.6, 1.6);
                Line(dc, pen, x, y + 2, x, y - 7);
                Line(dc, pen, x, y - 7, x + 9, y - 7);
                double end = r.Right - 12;
                Line(dc, pen, end, y - 4, end, y + 2);
                Line(dc, pen, end, y + 2, end - 9, y + 2);
                Line(dc, pen, end - 6, y - 1, end - 9, y + 2);
                Line(dc, pen, end - 6, y + 5, end - 9, y + 2);
            }
            var text = Text(label, 13, ink);
            dc.DrawText(text, new Point(x + 21, y - text.Height / 2));
        }

        void DrawBar(DrawingContext dc, Rect b)
        {
            Bubble(dc, b, 12);
            DrawButton(dc, ActionButton.Cancel, new Rect(b.X + 6, b.Y + 6, 73, 36), "取消");
            DrawButton(dc, ActionButton.Save, new Rect(b.X + 82, b.Y + 6, 73, 36), "保存");
            DrawButton(dc, ActionButton.Copy, new Rect(b.X + 158, b.Y + 6, 90, 36), "复制");
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = Frame.PixelWidth / Scale, h = Frame.PixelHeight / Scale;
            Rect full = new Rect(0, 0, w, h);
            dc.DrawImage(Frame, full);
            if (!Model.HasArea)
            {
                dc.DrawRectangle(Shade, null, full);
                if (ShowHint)
                {
                    var hint = Text("拖动框选    ·    Esc 取消", 14, White);
                    Rect r = new Rect((w - hint.Width) / 2 - 18, 30, hint.Width + 36, 40);
                    Bubble(dc, r, 12);
                    dc.DrawText(hint, new Point(r.Left + 18, r.Top + (40 - hint.Height) / 2));
                }
                return;
            }
            Rect a = LogicalArea();
            dc.DrawRectangle(Shade, null, new Rect(0, 0, w, a.Top));
            dc.DrawRectangle(Shade, null, new Rect(0, a.Bottom, w, Math.Max(0, h - a.Bottom)));
            dc.DrawRectangle(Shade, null, new Rect(0, a.Top, a.Left, a.Height));
            dc.DrawRectangle(Shade, null, new Rect(a.Right, a.Top, Math.Max(0, w - a.Right), a.Height));
            var border = Rect.Inflate(a, 1, 1);
            dc.DrawRectangle(null, new Pen(Panel, 3), border);
            dc.DrawRectangle(null, new Pen(Mint, 1.6), border);
            Rect bar = Rect.Empty;
            if (!Model.Dragging)
            {
                for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if ((i == 1 && j == 1) || (i == 1 && a.Width < 35) || (j == 1 && a.Height < 35)) continue;
                    double x = a.X + a.Width * i / 2, y = a.Y + a.Height * j / 2;
                    dc.DrawRoundedRectangle(Mint, new Pen(Panel, 1), new Rect(x - 4, y - 4, 8, 8), 1, 1);
                }
                bar = Toolbar(a, w, h);
                DrawBar(dc, bar);
            }
            var number = Text(Model.Area.Width + " × " + Model.Area.Height + " px", 13, White, true);
            var note = Model.Dragging && !Model.Moving && w > 380
                ? Text(Space ? "平移中" : "按住空格平移", 12, Mint) : null;
            var badge = Badge(a, w, h, number.Width + 20 + (note == null ? 0 : note.Width + 12), bar);
            Bubble(dc, badge, 6);
            dc.DrawText(number, new Point(badge.X + 10, badge.Y + 14 - number.Height / 2));
            if (note != null) dc.DrawText(note, new Point(badge.X + 22 + number.Width, badge.Y + 14 - note.Height / 2));
        }
    }
}
