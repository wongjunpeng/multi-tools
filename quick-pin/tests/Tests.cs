using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using Pt = System.Drawing.Point;
using Area = System.Drawing.Rectangle;
using Sz = System.Drawing.Size;

namespace QuickPin
{
    static class Tests
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pt p);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(int flags,UIntPtr bytes);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left, Top, Right, Bottom; }
        static int count;
        static void Check(bool ok,string label)
        {
            if (!ok) throw new Exception(label);
            count++;
        }
        static IntPtr Handle(Window w) { return new WindowInteropHelper(w).Handle; }
        static T Find<T>(DependencyObject root,Func<T,bool> filter) where T:DependencyObject
        {
            T item=root as T;
            if(item!=null && filter(item)) return item;
            foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                var found=Find<T>(child,filter);
                if(found!=null)return found;
            }
            return null;
        }
        static void Click(Pin pin,string name)
        {
            var button=Find<Button>(pin.Tools.Window,b=>AutomationProperties.GetName(b)==name);
            Check(button!=null,"button missing: "+name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Wait(int ms)
        {
            var loop = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += delegate { timer.Stop(); loop.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(loop);
        }
        static void Model()
        {
            foreach (int x in new[] {-1920,0,1920})
            foreach (int y in new[] {-1024,0})
            foreach (double scale in new[] {1,1.25,1.5,2})
            {
                var work = new Area(x,y,1920,1040);
                var size = new Sz(Layout.Px(320*scale),Layout.Px(46*scale));
                foreach (int dx in new[] {-100,30,1700})
                foreach (int dy in new[] {0,500,980})
                {
                    var a = Layout.Fit(new Area(x+dx,y+dy,420,310),work);
                    Check(work.Contains(a),"visible on monitor");
                    Check(work.Contains(Layout.Bar(a,work,size,10)),"toolbar inside work area");
                    var large=Layout.Fit(new Area(x+dx,y+dy,5000,3000),work);
                    Check(large.Contains(work),"large image scroll");
                }
                var a1 = new Area(x+100,y+100,400,200);
                var pivot = new Pt(x+160,y+130);
                var b = Layout.Resize(a1,new Sz(800,400),pivot);
                Check(pivot.X-b.X==120 && pivot.Y-b.Y==60,"pivot zoom");
                Check(Layout.Resize(b,a1.Size,pivot)==a1,"zoom inverse");
                Check(Layout.Edge(new Pt(x+1918,y+500),work,8)==1,"right dock");
                Check(Layout.Edge(new Pt(x+1,y+500),work,8)==-1,"left dock");
                Check(Layout.Edge(new Pt(x+16,y+500),work,8)==0,"cancel dock");
                for(int i=0;i<18;i++)
                {
                    var tab=Layout.Dock(work,new Sz(100,52),-1,i,8);
                    Check(work.Contains(tab),"tab in bounds");
                    Check(!tab.IntersectsWith(Layout.Dock(work,new Sz(100,52),-1,i+1,8)),"tab spacing");
                }
            }
            Check(Shortcut.Describe((3<<8)|86)=="Ctrl + Alt + V","default hotkey");
            Check(!Shortcut.Valid(86)&&Shortcut.Valid((3<<8)|86),"valid hotkey");
        }
        static Clip DecodeText(string text)
        {
            char[] chars=(text+'\0').ToCharArray();
            var mem=GlobalAlloc(0x40,new UIntPtr((uint)(chars.Length*2)));
            try
            {
                Marshal.Copy(chars,0,mem,chars.Length);
                return Clip.Decode(fmt=>fmt==13?mem:IntPtr.Zero);
            }
            finally { GlobalFree(mem); }
        }
        static Clip ClipTests()
        {
            Check(DecodeText("项目编号\r\nMT-0628").Text=="项目编号\r\nMT-0628","unicode text");
            foreach(var text in new[] {" ","",new string('a',100001)})
            {
                bool rejected=false;
                try { DecodeText(text); } catch (InvalidOperationException) { rejected=true; }
                Check(rejected,"invalid text");
            }
            Clip clip;
            using (var image=new Drawing.Bitmap(260,145))
            {
                using (var graphics=Drawing.Graphics.FromImage(image))
                {
                    graphics.Clear(Drawing.Color.AliceBlue);
                    graphics.FillRectangle(Drawing.Brushes.Teal,0,0,120,88);
                }
                var handle=image.GetHbitmap();
                try { clip=Clip.Decode(fmt=>fmt==2?handle:IntPtr.Zero); }
                finally { DeleteObject(handle); }
            }
            var data=new byte[4];
            clip.Image.CopyPixels(new Int32Rect(5,5,1,1),data,4,0);
            Check(data[0]==128 && data[1]==128 && data[2]==0,"bitmap survives clipboard release");
            Check(clip.Image.IsFrozen && clip.Image.PixelWidth==260 && clip.Image.PixelHeight==145,"dimensions");
            return clip;
        }

        // A separate process owns the target input. No global keystrokes or cursor moves.
        static void Target()
        {
            var work=Desktop.Work(Desktop.Mouse);
            var panel=new Forms.Form { FormBorderStyle=Forms.FormBorderStyle.None,
                StartPosition=Forms.FormStartPosition.Manual, ShowInTaskbar=false,
                Bounds=new Area(work.Left+work.Width/2-300,work.Top+work.Height/2-180,600,360) };
            var field=new Forms.TextBox { Multiline=true, Dock=Forms.DockStyle.Fill,
                Text="随手贴 · 跨窗口输入测试", BackColor=Drawing.Color.AliceBlue };
            panel.Controls.Add(field);
            var timer=new Forms.Timer { Interval=12000 };
            timer.Tick+=delegate { panel.Close(); };
            panel.Shown+=delegate {
                field.Focus(); timer.Start();
                Console.WriteLine(panel.Handle.ToInt64()+" "+field.Handle.ToInt64());
                Console.Out.Flush();
            };
            field.TextChanged+=delegate { if(field.Text.Contains("Q")){ Console.WriteLine("typed"); Console.Out.Flush(); } };
            Forms.Application.Run(panel);
        }
        static int PixelAlpha(BitmapSource image,int x,int y)
        {
            var pixel=new byte[4];
            image.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
            return pixel[3];
        }
        static void CheckFrame(Pin pin)
        {
            var shadow=Preview.Surface(pin.Frame.Shadow);
            var face=Preview.Surface(pin.View);
            int x=shadow.PixelWidth/2, y=shadow.PixelHeight/2;
            int top=(shadow.PixelHeight-face.PixelHeight)/2;
            Check(PixelAlpha(shadow,x,y)==0,"shadow center clear behind translucent image");
            Check(PixelAlpha(shadow,x,1)==0,"shadow fades to transparent before window edge");
            int under=PixelAlpha(shadow,x,shadow.PixelHeight-top+3);
            Check(under>0 && under>PixelAlpha(shadow,x,top-4),"shadow below pin stronger than above");
            Check(PixelAlpha(face,1,face.PixelHeight/2)>0,"rim remains visible without selection");
        }
        static void Integration(Clip picture)
        {
            IntPtr before=Desktop.GetForegroundWindow();
            var start=new ProcessStartInfo(Forms.Application.ExecutablePath,"target") {
                UseShellExecute=false, RedirectStandardOutput=true, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden
            };
            using(var child=Process.Start(start))
            {
                IntPtr window=IntPtr.Zero;
                try
                {
                    var line=child.StandardOutput.ReadLineAsync();
                    Check(line.Wait(4000)&&line.Result!=null,"target window start");
                    var ids=line.Result.Split(' ');
                    window=new IntPtr(long.Parse(ids[0]));
                    var field=new IntPtr(long.Parse(ids[1]));
                    SetForegroundWindow(window);
                    Wait(160);
                    Check(Desktop.GetForegroundWindow()==window,"test field in foreground");
                    NativeRect rect;
                    GetWindowRect(field,out rect);
                    var at=new Pt((rect.Left+rect.Right)/2-130,(rect.Top+rect.Bottom)/2-70);
                    using (var board=new Board())
                    {
                        var p=board.Add(picture,at);
                        Wait(250);
                        var hit=Layout.Center(p.Bounds);
                        Check(Desktop.GetForegroundWindow()==window,"pin stole focus");
                        Check(WindowFromPoint(hit)==Handle(p.View),"normal image takes clicks");
                        Check(p.Frame.Shadow.IsVisible,"live shadow");
                        var outside=new Pt(hit.X,p.Bounds.Bottom+5);
                        Check(WindowFromPoint(outside)==field,"shadow must not intercept the target input");
                        CheckFrame(p);
                        Check(p.Tools.Window.IsVisible,"initial controls");
                        Click(p,"不透明度");
                        var alpha=Find<Slider>(p.Tools.Window,s=>true);
                        alpha.Value=65;
                        Click(p,"完成");
                        Click(p,"放大");
                        Check(p.Zoom==110 && p.Opacity==65,"independent values");
                        p.Tools.Open(null,true);
                        p.Escape();
                        Check(!p.Tools.PopupOpen && p.View.IsVisible,"esc closes menu first");
                        p.ResetZoom();
                        Check(p.Zoom==100 && p.Opacity==65,"reset preserves opacity");
                        Check(Math.Abs(p.Frame.Opacity-.65)<.001,"rim follows opacity");
                        Click(p,"更多操作");
                        Click(p,"鼠标穿透");
                        Wait(200);
                        Check(WindowFromPoint(hit)==field,"cross-process hit-test");
                        Check(p.Frame.Shadow.Content is FrameworkElement &&
                            ((FrameworkElement)p.Frame.Shadow.Content).Opacity<=.35,"dim shadow during pass-through");
                        Check(WindowFromPoint(Layout.Center(p.Tools.Bounds))==Handle(p.Tools.Window),"restore stays clickable");
                        PostMessage(field,0x102,new IntPtr(81),IntPtr.Zero);
                        var typed=child.StandardOutput.ReadLineAsync();
                        Check(typed.Wait(1200)&&typed.Result=="typed","input while pinned");
                        Click(p,"退出穿透");
                        Wait(120);
                        Check(WindowFromPoint(hit)==Handle(p.View) && p.Opacity==65,"restore clickability");
                        var area=p.Area;
                        var note=board.Add(DecodeText("项目编号　MT-0628\r\n出差事由　民宿现场勘察"),at);
                        Wait(120);
                        Check(!p.Tools.Window.IsVisible && note.Tools.Window.IsVisible,"active tools");
                        Check(p.Frame.Shadow.IsVisible && note.Frame.Shadow.IsVisible,"unselected and active shadows");
                        CheckFrame(p);
                        CheckFrame(note);
                        p.Park(-1);note.Park(-1);
                        Check(!p.Frame.Shadow.IsVisible && !note.Frame.Shadow.IsVisible,"no parked shadow");
                        Check(!p.Tools.Bounds.IntersectsWith(note.Tools.Bounds),"multiple tabs");
                        board.Toggle();
                        Check(!p.Tools.Window.IsVisible && !note.Tools.Window.IsVisible,"hide tabs");
                        var added=board.Add(picture,at);
                        Check(!p.Tools.Window.IsVisible && added.View.IsVisible,"no leak on paste");
                        board.Toggle();
                        Check(p.Tools.Window.IsVisible && note.Tools.Window.IsVisible && !p.View.IsVisible,"show tabs");
                        Click(p,p.Label);
                        Check(p.Area==area && p.Opacity==65 && p.View.IsVisible,"restore folded image");
                        Check(p.Frame.Shadow.IsVisible,"restore shadow");
                        p.PassThrough();
                        board.Toggle();
                        Check(!p.Frame.Shadow.IsVisible && !added.Frame.Shadow.IsVisible,"hide shadows");
                        board.Toggle();
                        Check(p.Passing && p.Tools.Window.IsVisible,"pass survives toggle");
                        board.Recover();
                        p.Escape();
                        Check(!p.View.IsVisible && board.Pins.Count()==2,"escape removes only current");
                        Check(!p.Frame.Shadow.IsVisible,"no orphan shadow");
                        var longNote=board.Add(new Clip(String.Join(Environment.NewLine,Enumerable.Repeat("行程信息",150))),at);
                        Wait(100);
                        Check(longNote.HasOverflow,"text scroll");
                        longNote.Alpha(1);Check(longNote.Opacity==20,"min alpha");
                        longNote.Alpha(140);Check(longNote.Opacity==100,"max alpha");
                        board.Refresh();
                    }
                    using (var board=new Board())
                    {
                        var note=board.Add(DecodeText("项目编号　MT-0628\r\n出差事由　民宿现场勘察"),at);
                        var ticket=board.Add(new Clip(Preview.Ticket()),at);
                        ticket.ChangeZoom(Layout.Px(ticket.Scale*100),Layout.Center(ticket.Bounds));
                        Wait(160);
                        Preview.Save(note,ticket);
                    }
                    Console.WriteLine("Window activation, input, hit-testing, tabs and text scrolling passed.");
                }
                finally
                {
                    if (window!=IntPtr.Zero) PostMessage(window,0x10,IntPtr.Zero,IntPtr.Zero);
                    if (before!=IntPtr.Zero) SetForegroundWindow(before);
                    child.WaitForExit(1000);
                }
            }
        }
        static void Lifecycle(Clip picture)
        {
            int n=0;
            using (var program=new Program(delegate {
                n++;
                if (n==1) return null;
                if (n==2) return picture;
                throw new InvalidOperationException("测试剪贴板为空");
            }))
            {
                program.PinClipboard();
                Wait(210);
                Check(program.Board.Pins.Count()==1,"busy clipboard retries");
                program.PinClipboard();
                Check(program.Board.Pins.Count()==1,"invalid clipboard leaves existing pins");
                Console.WriteLine("Tray started, shortcut registered: "+program.Registered);
            }
        }
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
                Forms.Application.EnableVisualStyles();
                if (args.Contains("target")) { Target(); return 0; }
                uint seq=GetClipboardSequenceNumber();
                Model();
                var picture=ClipTests();
                if (args.Contains("1"))
                {
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    Integration(picture);
                    Lifecycle(picture);
                    app.Shutdown();
                }
                Console.WriteLine("PASS: "+count+" checks; clipboard sequence unchanged: "+(seq==GetClipboardSequenceNumber()));
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex);return 1; }
        }
    }
}
