using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Pixel = System.Drawing.Point;

namespace QuickPin
{
    sealed class Board : IDisposable
    {
        readonly List<Pin> stack = new List<Pin>();
        readonly DispatcherTimer idle = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        int serial;
        public IEnumerable<Pin> Pins { get { return stack.AsReadOnly(); } }
        public Pin Selected { get; private set; }
        public bool HasHidden { get { return stack.Any(p => p.Hidden); } }

        public Board()
        {
            // A newly pasted window never activated, so clicking another program won't fire Deactivated.
            idle.Tick += delegate {
                var p = Selected;
                if (p == null || p.View.IsActive) { idle.Stop(); return; }
                if (!p.Dragging && !p.View.IsMouseOver && !p.Tools.Window.IsMouseOver &&
                    !p.Tools.Window.IsMouseCaptureWithin) Select(null);
            };
        }

        public Pin Add(Clip clip, Pixel at)
        {
            var pin = new Pin(this,++serial,clip,at,stack.Count(p => !p.Hidden && p.Side == 0));
            try
            {
                stack.Add(pin);
                Select(pin);
                return pin;
            }
            catch { Remove(pin); throw; }
        }
        public void Select(Pin next)
        {
            idle.Stop();
            Pin old = Selected;
            Selected = next;
            if (old != null && old != next) old.Draw(false);
            if (next != null)
            {
                stack.Remove(next);
                stack.Add(next);
                if (next.Tools.PopupOpen) next.Tools.Dismiss();
                next.Draw(true);
                if (!next.View.IsActive) idle.Start();
            }
        }
        public void Remove(Pin pin)
        {
            if (!stack.Remove(pin)) return;
            if (pin == Selected) { idle.Stop(); Selected = null; }
            pin.Close();
            ArrangeTabs();
        }

        public void ArrangeTabs()
        {
            foreach (var group in stack.Where(p => !p.Hidden && p.Side != 0).GroupBy(p => new { p.Work, p.Side }))
            {
                int i = 0;
                foreach (var pin in group) pin.Tools.Dock(pin.Side,i++,false);
            }
        }
        public void Toggle()
        {
            Select(null);
            bool hide = !HasHidden;
            foreach (var p in stack)
                if (!hide && !p.Hidden) p.Draw(true);
                else p.SetHidden(hide);
            ArrangeTabs();
        }
        public void Recover()
        {
            foreach (var pin in stack.Where(p => !p.Hidden && p.Passing).ToArray()) pin.Restore();
        }
        public void Refresh()
        {
            foreach (var p in stack) p.RefreshScreen();
            ArrangeTabs();
        }
        public void Dispose()
        {
            idle.Stop();
            Selected = null;
            foreach (var p in stack) p.Close();
            stack.Clear();
        }
    }
}
