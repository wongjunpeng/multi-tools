using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PdfToolbox
{
    static class Tests
    {
        static string dir;
        static Source a,b;
        static Source Inspect(string file){return Engine.Inspect(Path.Combine(dir,file),Pictures.Supported(file),CancellationToken.None);}
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        static Job Make(Mode mode,string name,string range="",int option=0,params Source[] items)
        {
            return new Job{Tool=mode,Name=name,Folder=dir,Range=range,Option=option,Items=items.Length==0?new[]{a}:items};
        }
        static Result Run(Job job)
        {
            return Engine.Execute(job,(p,s)=>{},CancellationToken.None);
        }
        static void Reject<T>(Action action) where T:Exception
        {
            try {action();}catch(T){return;}
            throw new Exception("Expected "+typeof(T));
        }
        static void Operations()
        {
            a=Inspect("01 项目方案.pdf");b=Inspect("02 预算明细.pdf");
            Check(a.Count==5 && b.Count==3,"counts");
            Reject<InvalidDataException>(()=>Inspect("locked.pdf"));
            var form=Inspect("form.pdf");
            Reject<InvalidDataException>(()=>Run(Make(Mode.Merge,"表单","",0,form,a)));
            Reject<ArgumentException>(()=>Pages.Parse("0,6",5,false));
            Reject<ArgumentException>(()=>Pages.SafeName("../file"));
            Reject<ArgumentException>(()=>Pages.Groups(Make(Mode.Split,"x","1;;3",1)));
            Reject<ArgumentException>(()=>Run(Make(Mode.Delete,"删除","1-5")));
            Reject<ArgumentException>(()=>Run(Make(Mode.Merge,"合并")));
            var merge=Make(Mode.Merge,"合并","",0,b,a);
            Run(merge);Run(merge);
            Run(Make(Mode.Extract,"提取","5-3，1,1"));
            Run(Make(Mode.Delete,"删除","2,4"));
            Run(Make(Mode.Rotate,"旋转","2,2-3",2));
            Run(Make(Mode.Rotate,"整份"));
            Run(Make(Mode.Split,"拆分","2"));
            Run(Make(Mode.Split,"分组","1-3；5,2",1));
            Run(Make(Mode.Compress,"无损"));
            Check(Run(Make(Mode.Compress,"重复压缩","",0,Inspect("无损.pdf"))).Path==null,"no larger copy");
            var job=Make(Mode.Images,"图片","",0,Inspect("横版.jpg"),Inspect("竖版.png"));
            job.Margins=true;Run(job);
            job.Name="原图";job.Margins=false;job.Option=1;Run(job);
            var img=Inspect("图片.pdf");
            Run(Make(Mode.Compress,"均衡","",1,img));
            Run(Make(Mode.Compress,"更小","",2,img));
            using(var cancel=new CancellationTokenSource())
            {
                Reject<OperationCanceledException>(()=>Engine.Execute(Make(Mode.Split,"取消","1"),
                    (p,s)=>{if(p>10)cancel.Cancel();},cancel.Token));
                Check(!Directory.Exists(Path.Combine(dir,"取消")),"partial split");
            }
            var changed=Inspect("01 项目方案.pdf");
            changed.Stamp--;
            Reject<IOException>(()=>Run(Make(Mode.Rotate,"过期","",0,changed)));
            Console.WriteLine("Engine checks passed.");
        }
        static void Capture(App ui,string name)
        {
            var panel=(FrameworkElement)ui.Window.Content;
            panel.Measure(new Size(1080,670));
            panel.Arrange(new Rect(0,0,1080,670));
            panel.UpdateLayout();
            var frame=new RenderTargetBitmap(1080,670,96,96,PixelFormats.Pbgra32);
            frame.Render(panel);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(frame));
            using(var file=File.Create(Path.Combine(dir,name+".png")))encoder.Save(file);
        }
        static async Task Interface()
        {
            var ui=new App();
            Capture(ui,"empty");
            await Task.Run(()=>Preview.Load(a,0,160));
            await ui.Import(new[]{a.Path,b.Path,Path.Combine(dir,"03 实施计划.pdf"),Path.Combine(dir,"04 设计附录.pdf")});
            ui.Move(ui.Read().Items[0],1);
            Check(ui.Read().Items[0].Path==b.Path,"import");
            ui.Move(ui.Read().Items[1],-1);
            ui.Get<TextBox>("OutputName").Text="项目资料汇编";
            ui.Get<TextBox>("Folder").Text=@"D:\项目资料\交付";
            Capture(ui,"toolbox");
            await ui.View(ui.Read().Items[0],1);
            Check(ui.Get<Image>("Page").Source!=null,"preview");
            Capture(ui,"preview");
            ui.Get<Button>("Back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ui.Select(Mode.Extract);
            Check(!ui.Get<Button>("Export").IsEnabled,"multiple selected");
            ui.Get<Button>("Clear").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await ui.Import(new[]{a.Path});
            foreach(Mode mode in Enum.GetValues(typeof(Mode)))
            {
                ui.Select(mode);
                Check(ui.Read().Tool==mode,"mode");
                if(mode==Mode.Extract || mode==Mode.Delete)ui.Get<TextBox>("Range").Text="1,3";
                if(mode==Mode.Images)await ui.Import(new[]{Path.Combine(dir,"横版.jpg")});
                Check(ui.Get<Button>("Export").IsEnabled==(mode!=Mode.Merge),"settings "+mode);
                if(mode==Mode.Rotate)Capture(ui,"rotate");
            }
            Console.WriteLine("Window checks passed.");
        }
        [STAThread]
        static int Main(string[] args)
        {
            dir=args[0];
            try
            {
                Operations();
                var app=new Application();
                app.Startup+=async(s,e)=>{
                    try {await Interface();app.Shutdown(0);}
                    catch(Exception ex){Console.Error.WriteLine(ex);app.Shutdown(1);}
                };
                return app.Run();
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
