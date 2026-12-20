using System;
using System.Drawing;

namespace QuickSnip
{
    [Flags]
    enum Grip { New = 0, Left = 1, Right = 2, Top = 4, Bottom = 8, Body = 16 }

    // All coordinates here are local physical pixels. Right and Bottom are exclusive.
    sealed class Selection
    {
        readonly int width, height;
        Point anchor, tip, previous;
        Rectangle original;
        Grip grip;
        public Rectangle Area { get; private set; }
        public bool Dragging { get; private set; }
        public bool HasArea { get { return Area.Width > 0 && Area.Height > 0; } }
        public bool Moving { get { return grip == Grip.Body; } }

        public Selection(int w, int h) { width = w; height = h; }

        public static int Limit(int value, int low, int high)
        {
            return Math.Max(low, Math.Min(high, value));
        }

        public Grip Hit(Point p, int pad)
        {
            Rectangle a = Area;
            if (!HasArea || !Rectangle.Inflate(a, pad + 1, pad + 1).Contains(p)) return Grip.New;
            int dx = Math.Min(pad, a.Width / 3), dy = Math.Min(pad, a.Height / 3);
            Grip g = Grip.New;
            if (p.X < a.Left + dx) g |= Grip.Left;
            else if (p.X >= a.Right - dx) g |= Grip.Right;
            if (p.Y < a.Top + dy) g |= Grip.Top;
            else if (p.Y >= a.Bottom - dy) g |= Grip.Bottom;
            return g == Grip.New ? Grip.Body : g;
        }

        public void Begin(Point p, Grip target)
        {
            original = Area;
            Dragging = true;
            previous = p;
            grip = target;
            if (target == Grip.New)
            {
                anchor = tip = p;
                Area = Rectangle.Empty;
                return;
            }
            bool left = (grip & Grip.Left) != 0, top = (grip & Grip.Top) != 0;
            anchor = new Point(left ? Area.Right : Area.Left, top ? Area.Bottom : Area.Top);
            tip = new Point(left ? Area.Left : Area.Right, top ? Area.Top : Area.Bottom);
        }

        public void Shift(int dx, int dy)
        {
            dx = Limit(dx, -Area.Left, width - Area.Right);
            dy = Limit(dy, -Area.Top, height - Area.Bottom);
            anchor.Offset(dx, dy);
            tip.Offset(dx, dy);
            Area = new Rectangle(Area.X + dx, Area.Y + dy, Area.Width, Area.Height);
        }

        public void Update(Point p, bool space)
        {
            if (!Dragging) return;
            int dx = p.X - previous.X, dy = p.Y - previous.Y;
            previous = p;
            if (Moving || (space && HasArea)) Shift(dx, dy);
            else {
                if (grip == Grip.New || (grip & (Grip.Left | Grip.Right)) != 0)
                    tip.X = Limit(tip.X + dx, 0, width);
                if (grip == Grip.New || (grip & (Grip.Top | Grip.Bottom)) != 0)
                    tip.Y = Limit(tip.Y + dy, 0, height);
            }
            Area = Rectangle.FromLTRB(Math.Min(anchor.X, tip.X), Math.Min(anchor.Y, tip.Y),
                                      Math.Max(anchor.X, tip.X), Math.Max(anchor.Y, tip.Y));
        }

        public void End(bool cancel)
        {
            if (Dragging && (cancel || !HasArea)) Area = original;
            Dragging = false;
        }

        public void Clear() { Dragging = false; Area = Rectangle.Empty; }
    }
}
