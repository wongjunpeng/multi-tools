using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Region = System.Drawing.Rectangle;

namespace QuickPin
{
    // Keep the visible frame inside the hit area, and the shadow entirely outside it.
    sealed class PinFrame : Border
    {
        public const int Rim = 3;
        const int PaddingDip = 28;
        static readonly Brush Active = Bevel(0xBAFFEE,0x57EDCF,0x159B90);
        static readonly Brush Paper = Bevel(0xFFFDE6,0xFFE79E,0xDBAD50);
        static readonly Brush Silver = Bevel(0xFFFFFF,0xE8EEF3,0xA0B0BF);
        readonly Border inner;
        readonly Brush resting;
        readonly CastShadow shade = new CastShadow();
        internal readonly Window Shadow = Desktop.Floating("随手贴 · 投影");

        static Brush Bevel(int top, int middle, int bottom)
        {
            var gradient = new LinearGradientBrush { StartPoint = new Point(.25,0), EndPoint = new Point(.75,1) };
            gradient.GradientStops.Add(new GradientStop(Rgb(top),0));
            gradient.GradientStops.Add(new GradientStop(Rgb(middle),.45));
            gradient.GradientStops.Add(new GradientStop(Rgb(middle),.56));
            gradient.GradientStops.Add(new GradientStop(Rgb(bottom),1));
            gradient.Freeze();
            return gradient;
        }
        static Color Rgb(int n) { return Color.FromRgb((byte)(n >> 16),(byte)(n >> 8),(byte)n); }

        public PinFrame(UIElement content, bool paper)
        {
            resting = paper ? Paper : Silver;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(4);
            BorderBrush = new SolidColorBrush(Color.FromArgb(125,20,37,47));
            inner = new Border { BorderThickness = new Thickness(Rim-1), CornerRadius = new CornerRadius(3),
                Child = content, Background = Brushes.Transparent };
            Child = inner;
            Shadow.Content = shade;
            Shadow.IsHitTestVisible = false;
        }

        public void SetState(bool selected, bool passing, int alpha)
        {
            inner.BorderBrush = selected && !passing ? Active : resting;
            double opacity = (passing ? Math.Min(35,alpha) : alpha) / 100.0;
            Opacity = opacity;
            shade.Opacity = opacity * (selected ? 1 : .83);
        }

        public void Position(Window face, Region rect, double scale)
        {
            int pad = Layout.Px(PaddingDip * scale);
            Desktop.Behind(Shadow,face,Region.Inflate(rect,pad,pad));
        }

        // Draw a broad soft shadow and a tighter contact shadow. No blur pass over the bitmap.
        sealed class CastShadow : FrameworkElement
        {
            protected override void OnRender(DrawingContext dc)
            {
                double w = ActualWidth - 2*PaddingDip, h = ActualHeight - 2*PaddingDip;
                if (w <= 0 || h <= 0) return;
                var body = new Rect(PaddingDip,PaddingDip,w,h);
                // The center must remain clear even under a translucent pin.
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,
                    new RectangleGeometry(new Rect(RenderSize)),new RectangleGeometry(body,4,4)));
                for (int i=18;i>=1;i--)
                {
                    var r = Rect.Inflate(body,i,i);
                    r.Offset(1,7);
                    int a = 1 + (18-i)*6/17;
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)a,8,24,43)),null,r,4+i,4+i);
                }
                for (int i=5;i>=1;i--)
                {
                    var r = Rect.Inflate(body,i,i);
                    r.Offset(0,2);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)(20-3*i),8,23,34)),null,r,4+i,4+i);
                }
                dc.Pop();
            }
        }
    }
}
