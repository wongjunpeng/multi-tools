using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows;
using System.Windows.Media.Imaging;
using Media=System.Windows.Media;
using Point=System.Drawing.Point;
using FontStyle=System.Drawing.FontStyle;
using Rectangle=System.Drawing.Rectangle;
using Brushes=System.Drawing.Brushes;

namespace QuickPin
{
    // Compose the actual WPF surfaces over a fictional expense form, never capture the user's desktop.
    static class Preview
    {
        static Color RGB(string hex) { return ColorTranslator.FromHtml("#"+hex); }
        static void Print(Graphics g,string content,int x,int y,int size,string color,bool bold=false)
        {
            using (var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using (var brush=new SolidBrush(RGB(color))) g.DrawString(content,font,brush,x,y);
        }
        static void Box(Graphics g,int x,int y,int w,int h,int r,Color fill)
        {
            using (var path=new GraphicsPath())
            using (var brush=new SolidBrush(fill))
            {
                int d=r*2;
                path.AddArc(x,y,d,d,180,90);
                path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);
                path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();
                g.FillPath(brush,path);
            }
        }
        static BitmapSource ToSource(Bitmap b)
        {
            using (var stream=new MemoryStream())
            {
                b.Save(stream,ImageFormat.Png);
                stream.Position=0;
                var image=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                image.Freeze();
                return image;
            }
        }
        static void Hills(Graphics g,string color,params int[] xy)
        {
            Point[] pts=new Point[xy.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=new Point(xy[i*2],xy[i*2+1]);
            using(var brush=new SolidBrush(RGB(color)))g.FillPolygon(brush,pts);
        }
        internal static BitmapSource Ticket()
        {
            using(var b=new Bitmap(480,270))
            using(var g=Graphics.FromImage(b))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.Clear(RGB("fffdf7"));
                using(var sky=new LinearGradientBrush(new Rectangle(0,0,480,195),RGB("e6fbfa"),RGB("c4e9e5"),90f))
                    g.FillRectangle(sky,0,0,480,195);
                const string ink="15404a";
                Hills(g,"11766c",24,34,33,18,39,18,30,34);
                Hills(g,"11766c",33,34,42,18,52,34,46,34,42,28,39,34);
                Print(g,"山 海 铁 路",58,15,14,"11766c",true);
                Print(g,"NO. 060817",367,16,13,ink);
                Print(g,"杭州东",21,44,32,ink,true);
                Print(g,"黄山北",356,44,32,ink,true);
                Print(g,"G7317",211,44,17,ink,true);
                using(var line=new Pen(RGB("2d726c"),2))
                    g.DrawLines(line,new Point[]{new Point(165,77),new Point(315,77),new Point(304,71)});
                Print(g,"08:42",24,87,17,ink,true);
                Print(g,"10:16",397,87,17,ink,true);
                using(var sun=new SolidBrush(RGB("ffac5c")))g.FillEllipse(sun,296,98,49,49);
                Hills(g,"83bcb2",0,125,74,139,120,108,159,136,173,128,206,143,281,117,312,140,354,119,395,141,480,114,480,192,0,192);
                Hills(g,"4e9993",0,133,60,145,102,133,150,148,202,154,255,134,275,141,299,124,326,147,389,128,430,135,480,113,480,194,0,194);
                Hills(g,"acdbcf",70,151,397,150,480,194,20,194);
                using(var rail=new Pen(RGB("3e6262"),5))
                {
                    for(int i=103;i<386;i+=49)g.DrawArc(rail,i,165,49,59,180,180);
                    g.DrawLine(rail,75,163,416,163);
                }
                Hills(g,"fffdf6",111,145,295,145,310,150,322,161,111,161);
                using(var windows=new SolidBrush(RGB(ink)))
                {
                    for(int i=116;i<292;i+=10)g.FillRectangle(windows,i,148,8,5);
                    g.FillRectangle(Brushes.OrangeRed,111,156,205,3);
                }
                Hills(g,ink,298,148,305,148,313,154,305,154);
                Hills(g,"236a6c",0,98,29,128,90,145,169,169,35,180,0,180);
                Hills(g,"236a6c",480,105,432,129,388,149,322,170,480,172);
                foreach(int x in new[]{8,25,48,61,89,106,367,385,412,420,444,463,474})
                {
                    int y=110+Math.Min(x,480-x)/3+x%13;
                    Hills(g,ink,x-14,y+36,x,y,x+14,y+36);
                }
                Hills(g,ink,0,145,94,166,146,186,230,194,0,194);
                Hills(g,ink,480,142,390,160,309,188,226,194,480,194);
                using(var line=new Pen(RGB("9abfb7"),1.4f){DashStyle=DashStyle.Dash})
                    g.DrawLine(line,0,199,480,199);
                Print(g,"乘车日期",22,210,13,"557773");
                Print(g,"二等座",172,210,13,"557773");
                Print(g,"票价",301,210,13,"557773");
                Print(g,"2026.06.28",22,232,18,ink,true);
                Print(g,"05 车 08 A",172,232,18,ink,true);
                Print(g,"¥120.00",299,229,22,"bb5227",true);
                using(var bar=new SolidBrush(RGB(ink)))
                    for(int i=408;i<457;i+=5)g.FillRectangle(bar,i,216,1+i%4,34);
                return ToSource(b);
            }
        }
        static BitmapSource Form()
        {
            using(var b=new Bitmap(1010,580))
            using(var g=Graphics.FromImage(b))
            {
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var bg=new LinearGradientBrush(new Rectangle(0,0,1010,580),RGB("eef7ff"),RGB("aac8e9"),35f))
                    g.FillRectangle(bg,0,0,1010,580);
                Box(g,36,54,531,485,16,Color.FromArgb(24,26,55,73));
                Box(g,36,48,531,485,16,Color.White);
                Box(g,64,69,34,34,8,RGB("e7f2ff"));
                using(var line=new Pen(RGB("4072af"),1.7f))
                {
                    g.DrawRectangle(line,74,78,14,16);
                    g.DrawLine(line,77,83,85,83); g.DrawLine(line,77,88,83,88);
                }
                Print(g,"差旅报销单",107,71,20,"1f3350",true);
                g.DrawLine(Pens.Gainsboro,37,121,564,121);
                string[] names={"出发站","到达站","车次","票价（元）","项目编号","出差事由"};
                string[] data={"杭州东","黄山北","G7317","120.00","MT-0628","填写出差事由"};
                for(int i=0;i<6;i++)
                {
                    int x=(i==1||i==3)?312:65, y=143+80*(i<4?i/2:i-2), w=i<4?224:471;
                    Print(g,names[i],x,y,14,"536680");
                    Box(g,x,y+25,w,40,7,i==5?RGB("5186c4"):RGB("dce4ef"));
                    Box(g,x+1,y+26,w-2,38,6,RGB("f9fbff"));
                    Print(g,data[i],x+11,y+34,15,i==5?"8293ab":"1f3350");
                }
                Print(g,"已填 5 / 6 项",65,482,13,"536680");
                Box(g,432,472,104,38,8,RGB("3967a9"));
                Print(g,"核对信息",451,480,15,"ffffff");
                return ToSource(b);
            }
        }
        internal static RenderTargetBitmap Surface(Window w)
        {
            var element=(FrameworkElement)w.Content;
            element.UpdateLayout();
            int width=(int)Math.Round(element.ActualWidth),height=(int)Math.Round(element.ActualHeight);
            if (width<2 || height<2)throw new Exception("Window layout missing");
            var pixels=new RenderTargetBitmap(width,height,96,96,Media.PixelFormats.Pbgra32);
            pixels.Render(element);
            return pixels;
        }
        static void Layer(Media.DrawingContext dc,Window w,double x,double y)
        {
            var pixels=Surface(w);
            dc.DrawImage(pixels,new Rect(x,y,pixels.Width,pixels.Height));
        }
        static void LayerPin(Media.DrawingContext dc,Pin pin,double x,double y)
        {
            var shadow=pin.Frame.Shadow;
            Layer(dc,shadow,x-(shadow.ActualWidth-pin.View.ActualWidth)/2,
                y-(shadow.ActualHeight-pin.View.ActualHeight)/2);
            Layer(dc,pin.View,x,y);
        }
        internal static void Save(Pin note,Pin ticket)
        {
            Save(note,ticket,false);
            Save(note,ticket,true);
        }
        static void Save(Pin note,Pin ticket,bool dark)
        {
            var visual=new Media.DrawingVisual();
            using(var dc=visual.RenderOpen())
            {
                if (dark)
                {
                    dc.DrawRectangle(Theme.ColorOf(44,53,68),null,new Rect(0,0,1010,580));
                    LayerPin(dc,note,590,331);
                    LayerPin(dc,ticket,82,128);
                    Layer(dc,ticket.Tools.Window,164,69);
                }
                else
                {
                    dc.DrawImage(Form(),new Rect(0,0,1010,580));
                    LayerPin(dc,note,588,412);
                    LayerPin(dc,ticket,494,112);
                    Layer(dc,ticket.Tools.Window,580,56);
                }
            }
            var dest=new RenderTargetBitmap(1010,580,96,96,Media.PixelFormats.Pbgra32);
            dest.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(dest));
            using(var stream=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,dark?"dark.png":"preview.png")))
                encoder.Save(stream);
        }
    }
}
