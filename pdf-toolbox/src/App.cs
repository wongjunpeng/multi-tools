using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyProduct("随手 PDF 工具箱")]

namespace PdfToolbox
{
    sealed class App
    {
        [STAThread]
        static void Main()
        {
            var app=new Application();
            app.Run(new App().Window);
        }
        internal readonly Window Window;
        readonly string[] titles={"合并 PDF","拆分 PDF","旋转页面","提取页面","删除页面","压缩 PDF","图片转 PDF","Word 转 PDF","PDF 转图片"};
        readonly string[] verbs={"合并","拆分","旋转","提取","删除","压缩","转换","转换","导出"};
        readonly string[] intros={
            "将多份 PDF 按列表顺序合成一份文档。","按固定页数或指定范围，将文档拆成多份。",
            "校正整份文档或指定页面的方向。","按你输入的页码顺序，创建一份新文档。",
            "去掉不需要的页面，将剩余内容另存为 PDF。","优化文件结构，可选择进一步压缩图片。",
            "一张图片一页，按列表顺序生成 PDF。","调用本机 Microsoft Word，将整份文档另存为 PDF。",
            "每页生成一张图片，按输入顺序编号并存入新文件夹。"};
        readonly string[] icons={
            "M7,2 H19 V15 H7 Z M3,6 V19 H15 M10,8 H16 M13,5 V11",
            "M3,3 H8 V18 H3 Z M14,3 H19 V18 H14 Z M11,1 V5 M11,9 V12 M11,16 V20",
            "M19,9 A8,8 0 1 0 17,16 M19,3 V9 H13",
            "M12,3 H3 V19 H12 M8,11 H20 M16,7 L20,11 16,15",
            "M2,5 H20 M8,5 V2 H14 V5 M5,5 L6,19 H16 L17,5 M9,9 V15 M13,9 V15",
            "M3,3 L9,9 M9,4 V9 H4 M19,19 L13,13 M18,13 H13 V18 M13,2 H20 V9 M2,13 V20 H9",
            "M2,3 H20 V18 H2 Z M2,15 L8,9 13,14 16,11 20,15 M15,7 A1,1 0 1 1 13,7 A1,1 0 1 1 15,7",
            "M4,1 H14 L19,6 V20 H4 Z M14,1 V6 H19 M7,9 L9,16 11.5,11 14,16 16,9",
            "M2,15 V2 H16 M6,6 H20 V19 H6 Z M6,17 L11,12 15,16 18,13 20,15 M14,10 H15"};
        readonly List<Button> nav=new List<Button>();
        readonly List<Source> pdfs=new List<Source>(),pictures=new List<Source>(),documents=new List<Source>();
        readonly Dictionary<Source,BitmapSource> thumbs=new Dictionary<Source,BitmapSource>();
        internal T Get<T>(string name) where T:class {return (T)Window.FindName(name);}
        Button Btn(string name){return Get<Button>(name);}
        TextBlock Label(string name){return Get<TextBlock>(name);}
        TextBox Box(string name){return Get<TextBox>(name);}
        void Show(string name,bool show){Get<UIElement>(name).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
        static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
        Mode tool;
        int option;
        bool changing,closeRequested;
        CancellationTokenSource pending;
        Source current;
        int page,renderId;
        Source sheetSource;
        string sheetRange;
        int firstImage,sheetVersion;
        internal Task SheetReady=Task.FromResult(0);
        bool Images {get{return tool==Mode.Images;}}
        bool Word {get{return tool==Mode.Word;}}
        bool Raster {get{return tool==Mode.ToImages;}}
        bool Multi {get{return Images||tool==Mode.Merge;}}
        List<Source> Items {get{return Word?documents:Images?pictures:pdfs;}}

        public App()
        {
            using(var resource=typeof(App).Assembly.GetManifestResourceStream("Main.xaml"))
                Window=(Window)XamlReader.Load(resource);
            Window.Width=Math.Min(Window.Width,SystemParameters.WorkArea.Width);
            Window.Height=Math.Min(Window.Height,SystemParameters.WorkArea.Height);
            var panel=Get<StackPanel>("Nav");
            for(int i=0;i<titles.Length;i++)
            {
                Mode mode=(Mode)i;
                if(i==0 || i==5)panel.Children.Add(new TextBlock {Text=i==0?"页面管理":"优化与转换",
                    FontSize=12,Foreground=Color("#9DBBC5"),Margin=new Thickness(14,i==0?0:19,0,9)});
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse(icons[i]),StrokeThickness=1.65,
                    StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                    Width=26,Height=23};
                row.Children.Add(icon);
                row.Children.Add(new TextBlock{Text=titles[i],Margin=new Thickness(9,0,0,0),VerticalAlignment=VerticalAlignment.Center});
                var button=new Button{Content=row,Tag=icon,Height=41,Margin=new Thickness(0,1,0,1),
                    HorizontalContentAlignment=HorizontalAlignment.Left,FontSize=15};
                button.Click+=(s,e)=>Select(mode);
                panel.Children.Add(button);nav.Add(button);
            }
            Btn("Add").Click+=(s,e)=>Pick();
            Get<Grid>("Empty").MouseLeftButtonUp+=(s,e)=>Pick();
            Btn("Clear").Click+=(s,e)=>{foreach(var item in Items)thumbs.Remove(item);Items.Clear();Refresh();};
            Btn("Browse").Click+=(s,e)=>{
                using(var dialog=new Forms.FolderBrowserDialog{Description="选择保存位置",SelectedPath=Box("Folder").Text})
                    if(dialog.ShowDialog()==Forms.DialogResult.OK) Box("Folder").Text=dialog.SelectedPath;
            };
            Btn("Export").Click+=async(s,e)=>await RunExport();
            Btn("Cancel").Click+=(s,e)=>{if(pending!=null)pending.Cancel();};
            Btn("Back").Click+=(s,e)=>ClosePreview();
            Btn("Prev").Click+=async(s,e)=>await View(current,page-1);
            Btn("Next").Click+=async(s,e)=>await View(current,page+1);
            Btn("Earlier").Click+=(s,e)=>SheetReady=RenderSheet(firstImage-6);
            Btn("Later").Click+=(s,e)=>SheetReady=RenderSheet(firstImage+6);
            Window.PreviewKeyDown+=async(s,e)=>{
                if(current!=null)
                {
                    if(e.Key==Key.Escape)ClosePreview();
                    else if(e.Key==Key.Left || e.Key==Key.Right)await View(current,page+(e.Key==Key.Left?-1:1));
                }
                else if(pending==null && e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control)Pick();
            };
            var work=Get<Grid>("Work");
            work.PreviewDragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            work.PreviewDrop+=async(s,e)=>{
                e.Handled=true;
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null && files.Length>0) await Import(files);
            };
            foreach(var key in new[]{"Range","Folder","OutputName"})Box(key).TextChanged+=(s,e)=>Update();
            foreach(var key in new[]{"Screen","Normal","Print"})Get<RadioButton>(key).Checked+=(s,e)=>Update();
            Window.Closing+=(s,e)=>{if(pending!=null){closeRequested=true;e.Cancel=true;pending.Cancel();}};
            Select(Mode.Merge);
        }

        internal void Select(Mode mode)
        {
            changing=true;
            tool=mode;option=0;
            int k=(int)mode;
            for(int i=0;i<nav.Count;i++)
            {
                nav[i].Background=Color(i==k?"#225051":"#122F3C");
                nav[i].Foreground=Color(i==k?"#73F0D3":"#E0EBF0");
                ((System.Windows.Shapes.Path)nav[i].Tag).Stroke=nav[i].Foreground;
            }
            Label("Heading").Text=titles[k];Label("Intro").Text=intros[k];
            Btn("Add").Content=Word?"＋  选择 Word":Images?"＋  添加图片":Multi?"＋  添加 PDF":"＋  选择 PDF";
            Btn("Export").Content="开始"+verbs[k];
            Label("Prompt").Text=Word?"点击选择 Word 文档，或拖到这里":Images?"点击添加图片，或拖到这里":"点击添加 PDF，或拖到这里";
            Label("Formats").Text=Word?"DOC · DOCX":Images?"JPG · PNG · BMP · GIF · TIFF":Multi?"支持一次添加多份文件":"每次处理一份 PDF";
            Label("NameLabel").Text=mode==Mode.Split||Raster?"新文件夹和文件前缀":"文件名（.pdf）";
            Label("RangeTitle").Text=Raster?"导出页码（留空为全部）":mode==Mode.Rotate?"旋转页码（留空为全部）":mode==Mode.Delete?"删除页码":"提取页码";
            Show("RangePanel",Raster||mode==Mode.Split||mode==Mode.Rotate||mode==Mode.Extract||mode==Mode.Delete);
            Show("Resolution",Raster);
            Show("Margin",Images);
            Box("OutputName").Text=Images?"图片合集":verbs[k]+"结果";
            SuggestName();
            Box("Range").Text="";
            var choices=Get<StackPanel>("Choices");
            choices.Children.Clear();
            var options=new string[0];
            switch(mode)
            {
                case Mode.Merge: Label("Hint").Text="点击缩略图预览页面，用右侧箭头调整顺序。第一份文件会排在最前面。";break;
                case Mode.Split: options=new[]{"按固定页数拆分","按页码分组"};break;
                case Mode.Rotate: options=new[]{"右 90°","180°","左 90°"};break;
                case Mode.Compress: options=new[]{"无损 · 优化文件结构","均衡 · 适度压缩图片","更小 · 优先节省空间"};break;
                case Mode.Images: options=new[]{"A4 · 自动横竖版","按图片比例 · 96 dpi"};break;
                case Mode.Word: Label("Hint").Text=WordExport.Installed?
                    "请仅选择可信文档。导出时由 Word 只读打开，按打印质量生成 PDF，不显示修订标记。":
                    "未检测到 Microsoft Word。请在已安装并激活桌面版 Word 的电脑上使用此功能。";break;
                case Mode.ToImages: options=new[]{"PNG · 无损","JPG · 小体积"};break;
                case Mode.Extract: Label("Hint").Text="例如 1, 3-5, 2。支持倒序和重复页码，页码从 1 开始。";break;
                default: Label("Hint").Text="例如 2, 4-6。至少保留一页，原文件不会被修改。";break;
            }
            choices.Orientation=mode==Mode.Rotate||Raster?Orientation.Horizontal:Orientation.Vertical;
            for(int i=0;i<options.Length;i++)
            {
                int n=i;
                var radio=new RadioButton{Content=options[i],Margin=new Thickness(0,12,12,0),VerticalContentAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
                radio.Checked+=(s,e)=>Choose(n);
                choices.Children.Add(radio);
                if(i==0)radio.IsChecked=true;
            }
            changing=false;
            Refresh();
        }
        void Choose(int n)
        {
            option=n;
            switch(tool)
            {
                case Mode.Split:
                    Label("RangeTitle").Text=n==0?"每份页数":"每组页码";
                    Box("Range").Text=n==0?"1":"";
                    Label("Hint").Text=n==0?"末尾不足一份的页面单独保存。":"例如 1-3; 4,6。分号隔开不同文件，逗号连接同一份里的页面。";break;
                case Mode.Rotate: Label("Hint").Text="例如 1, 3-5。按当前页面方向旋转，重复页码只旋转一次。";break;
                case Mode.Compress: Label("Hint").Text=n==0?"保持图片画质，文字仍可选中。若体积未变小，将跳过导出。":"图片可能变模糊，文字层保留。若体积未变小，将跳过导出。";break;
                case Mode.Images: Label("Hint").Text="图片等比居中，透明处填白。动图和多页图片只取首帧。";break;
                case Mode.ToImages: Label("Hint").Text="页码示例 1, 3-5。打印选 300 dpi。";break;
            }
            Update();
        }
        void SuggestName()
        {
            if((Word||Raster) && Items.Count==1)
                Box("OutputName").Text=Path.GetFileNameWithoutExtension(Items[0].Path)+(Raster?"_图片":"");
        }
        internal Job Read()
        {
            return new Job{Tool=tool,Items=Items.ToArray(),Name=Box("OutputName").Text,Range=Box("Range").Text,
                Folder=Box("Folder").Text.Trim(),Option=option,Margins=Get<CheckBox>("Margin").IsChecked==true,
                Dpi=Get<RadioButton>("Screen").IsChecked==true?96:Get<RadioButton>("Print").IsChecked==true?300:150};
        }
        void Update()
        {
            if(changing)return;
            var j=Read();
            var source=Raster && Items.Count==1?Items[0]:null;
            if(source!=sheetSource || (source!=null && j.Range!=sheetRange))
            {
                sheetSource=source;sheetRange=j.Range;
                SheetReady=RenderSheet(0);
            }
            bool valid=Items.Count>0 && (tool!=Mode.Merge || Items.Count>1);
            var summary=Label("Summary");
            try
            {
                if(!Multi && Items.Count>1)throw new ArgumentException("请点击「选用」保留一份文件。");
                Pages.SafeName(j.Name);
                summary.Text=Pages.Summary(j);
                if(valid && j.Folder.Length==0)throw new ArgumentException("请选择保存位置。");
                summary.Foreground=Color("#087769");
            }
            catch(ArgumentException ex){valid=false;summary.Foreground=Color("#B2502C");summary.Text=ex.Message;}
            Btn("Export").IsEnabled=valid && (!Word || WordExport.Installed);
        }
        // Only render the six pages in the current group, in the actual export order.
        async Task RenderSheet(int start)
        {
            int version=++sheetVersion;
            var source=sheetSource;
            var sheet=Get<System.Windows.Controls.Primitives.UniformGrid>("Sheet");
            sheet.Children.Clear();
            Show("OutputPreview",false);
            if(source==null)return;
            int[] pages;
            try {pages=Pages.Parse(sheetRange,source.Count,true);}
            catch(ArgumentException){return;}
            firstImage=start;
            int end=Math.Min(start+6,pages.Length);
            Btn("Earlier").IsEnabled=start>0;
            Btn("Later").IsEnabled=end<pages.Length;
            Label("SheetTitle").Text="导出预览   "+(start+1)+"–"+end+" / "+pages.Length;
            Show("OutputPreview",true);
            await Task.Delay(150);
            for(int i=start;i<end && version==sheetVersion;i++)
            {
                int number=pages[i];
                var card=new StackPanel();
                var image=new Image{Height=86,Stretch=Stretch.Uniform};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                card.Children.Add(image);
                var label=new TextBlock{Text="第 "+number+" 页",HorizontalAlignment=HorizontalAlignment.Center,
                    FontSize=12,Margin=new Thickness(0,5,0,0)};
                card.Children.Add(label);
                var button=new Button{Content=card,Background=Color("#F1F6F7"),Padding=new Thickness(6,9,6,7),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(3),ToolTip="点击查看原页"};
                button.Click+=async(s,e)=>await View(source,number-1);
                sheet.Children.Add(button);
                try
                {
                    image.Source=number==1 && thumbs.ContainsKey(source)?thumbs[source]:
                        await Task.Run(()=>Preview.Load(source,number-1,240));
                }
                catch(Exception){label.Text="第 "+number+" 页 · 无预览";}
            }
        }

        void Refresh()
        {
            Label("ListTitle").Text="文件列表  ·  "+Items.Count;
            Label("Foot").Text=Items.Count==0?"支持拖放文件，也可以按 Ctrl + O 选择":Word?"Word 文档不提供内置预览":
                Items.Sum(i=>i.Count)+" 页    ·    "+Pages.Size(Items.Sum(i=>i.Bytes))+"    ·    点击文件预览";
            Btn("Clear").IsEnabled=Items.Count>0;
            Show("Empty",Items.Count==0);
            var rows=Get<StackPanel>("Rows");rows.Children.Clear();
            foreach(var item in Items)rows.Children.Add(Row(item));
            Update();
        }
        Button ActionButton(string text,string hint,Action action)
        {
            var b=new Button{Content=text,ToolTip=hint,Padding=new Thickness(8,5,8,5),Margin=new Thickness(3,0,0,0),
                Background=Color("#F0F5F7"),VerticalAlignment=VerticalAlignment.Center};
            b.Click+=(s,e)=>action();return b;
        }
        UIElement Row(Source item)
        {
            var panel=new DockPanel();
            int i=Items.IndexOf(item);
            var cmds=new StackPanel{Orientation=Orientation.Horizontal};
            if(Multi)
            {
                var up=ActionButton("↑","向上移动",()=>Move(item,-1));up.IsEnabled=i>0;
                var down=ActionButton("↓","向下移动",()=>Move(item,1));down.IsEnabled=i<Items.Count-1;
                cmds.Children.Add(up);cmds.Children.Add(down);
            }
            else if(Items.Count>1)cmds.Children.Add(ActionButton("选用","仅保留此文件",()=>{
                foreach(var other in Items.Where(x=>x!=item))thumbs.Remove(other);
                Items.RemoveAll(x=>x!=item);SuggestName();Refresh();
            }));
            cmds.Children.Add(ActionButton("×","移出列表",()=>{Items.Remove(item);thumbs.Remove(item);Refresh();}));
            DockPanel.SetDock(cmds,Dock.Right);panel.Children.Add(cmds);
            var info=new DockPanel{Cursor=Word?Cursors.Arrow:Cursors.Hand,Background=Brushes.Transparent,ToolTip=item.Path};
            if(!Word)info.MouseLeftButtonUp+=async(s,e)=>await View(item,0);
            info.Children.Add(new TextBlock{Text=(i+1).ToString("D2"),FontSize=12,Foreground=Color("#64808C"),VerticalAlignment=VerticalAlignment.Center});
            var mini=new Border{Width=49,Height=64,Margin=new Thickness(12,0,14,0),Background=Color("#F3F6F8")};
            if(thumbs.ContainsKey(item)) mini.Child=new Image{Source=thumbs[item],Stretch=Stretch.Uniform};
            else mini.Child=new TextBlock{Text=Word?"W":"PDF",FontSize=Word?24:14,Foreground=Color("#285CA7"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(mini);
            var details=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            details.Children.Add(new TextBlock{Text=item.Name,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold});
            details.Children.Add(new TextBlock{Text=(Word?"Word 文档":item.Count+" 页")+"   ·   "+Pages.Size(item.Bytes),Foreground=Color("#637B88"),FontSize=13,Margin=new Thickness(0,6,0,0)});
            info.Children.Add(details);panel.Children.Add(info);
            return new Border{Child=panel,BorderBrush=Color("#E0E8ED"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),
                Padding=new Thickness(12,11,10,11),Margin=new Thickness(0,0,0,9)};
        }
        internal void Move(Source s,int offset)
        {
            int i=Items.IndexOf(s)+offset;
            if(i<0||i>=Items.Count)return;
            Items.Remove(s);Items.Insert(i,s);Refresh();
        }
        async void Pick()
        {
            var dialog=new OpenFileDialog{Multiselect=Multi,Filter=Word?"Word 文档|*.doc;*.docx":Images?"图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff":"PDF 文档|*.pdf"};
            if(dialog.ShowDialog(Window)==true)await Import(dialog.FileNames);
        }
        void Notify(string text){MessageBox.Show(Window,text,"随手 PDF",MessageBoxButton.OK,MessageBoxImage.Information);}
        void Start(string text)
        {
            pending=new CancellationTokenSource();
            Get<Grid>("Work").IsEnabled=false;
            Label("Status").Text=text;Get<ProgressBar>("Bar").Value=0;Show("Busy",true);
        }
        void Finish()
        {
            pending.Dispose();pending=null;
            Show("Busy",false);Get<Grid>("Work").IsEnabled=true;
            if(closeRequested)Window.Close();
        }
        internal async Task Import(string[] files)
        {
            if(pending!=null)return;
            if(!Multi && files.Length!=1){Notify("此工具一次处理一份文档，请单独选择。");return;}
            Start("正在读取文件…");
            var token=pending.Token;
            string path="";
            try
            {
                var added=new List<Source>();
                var cache=new Dictionary<Source,BitmapSource>();
                bool images=Images,word=Word;
                foreach(string file in files)
                {
                    path=file;
                    Label("Status").Text="读取 "+(added.Count+1)+" / "+files.Length+"   "+Path.GetFileName(path);
                    var item=await Task.Run(()=>word?WordExport.Inspect(file):Engine.Inspect(file,images,token));
                    if(!word)try {cache[item]=await Task.Run(()=>Preview.Load(item,0,160));}
                    catch(Exception){if(images)throw new InvalidDataException("图片无法读取，请检查格式和大小。");}
                    token.ThrowIfCancellationRequested();
                    added.Add(item);Get<ProgressBar>("Bar").Value=added.Count*100.0/files.Length;
                }
                if(!Multi){foreach(var old in Items)thumbs.Remove(old);Items.Clear();}
                Items.AddRange(added);
                SuggestName();
                foreach(var pair in cache)thumbs.Add(pair.Key,pair.Value);
                if(String.IsNullOrWhiteSpace(Box("Folder").Text))Box("Folder").Text=Path.GetDirectoryName(added[0].Path);
                Refresh();
            }
            catch(OperationCanceledException){}
            catch(Exception ex){Notify(Path.GetFileName(path)+"\n"+ex.Message+"\n本次未添加文件。");}
            finally {Finish();}
        }
        async Task RunExport()
        {
            if(pending!=null)return;
            var job=Read();
            Start("准备导出…");
            var token=pending.Token;
            Result result=null;
            try
            {
                result=await Task.Run(()=>Engine.Execute(job,(value,msg)=>Window.Dispatcher.Invoke(new Action(()=>{
                    Label("Status").Text=msg;Get<ProgressBar>("Bar").Value=value;
                })),token));
            }
            catch(OperationCanceledException){}
            catch(Exception ex){Notify("导出失败\n"+ex.Message);}
            finally{Finish();}
            if(result==null||closeRequested)return;
            if(result.Path==null){Notify(result.Message);return;}
            if(MessageBox.Show(Window,result.Message+"\n"+result.Path+"\n\n打开所在文件夹？","导出完成",
                MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
            {
                try{Process.Start("explorer.exe","/select,\""+Path.GetFullPath(result.Path)+"\"");}
                catch(Exception ex){Notify(ex.Message);}
            }
        }
        void ClosePreview()
        {
            renderId++;current=null;
            Get<Image>("Page").Source=null;
            Show("Viewer",false);Get<Grid>("Work").IsEnabled=true;
        }
        internal async Task View(Source item,int index)
        {
            if(item==null||index<0||index>=item.Count)return;
            int id=++renderId;
            current=item;page=index;
            Get<Grid>("Work").IsEnabled=false;
            Show("Viewer",true);
            Btn("Prev").IsEnabled=index>0;Btn("Next").IsEnabled=index+1<item.Count;
            Label("PreviewTitle").Text=item.Name;
            Label("Position").Text="正在加载…";
            Get<Image>("Page").Source=null;
            try
            {
                var bitmap=await Task.Run(()=>Preview.Load(item,index,1500));
                if(id!=renderId)return;
                Get<Image>("Page").Source=bitmap;
                Label("Position").Text=(index+1)+" / "+item.Count;
            }
            catch(Exception ex)
            {
                if(id!=renderId)return;
                ClosePreview();Notify("此页无法预览，请使用本机阅读器查看。\n"+ex.Message);
            }
        }
    }
}
