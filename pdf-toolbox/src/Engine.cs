using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PdfToolbox
{
    static class Engine
    {
        public static readonly string Qpdf=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","qpdf.exe");

        // Arguments are passed directly to the private executable, never through a shell.
        internal static string Run(CancellationToken token,params string[] args)
        {
            token.ThrowIfCancellationRequested();
            if(!File.Exists(Qpdf)) throw new FileNotFoundException("缺少 engine 文件夹。请完整解压工具箱后运行。");
            if(args.Any(a=>a.IndexOfAny(new[]{'\r','\n','\0','"'})>=0)) throw new ArgumentException("路径中含有无效字符。");
            string command=String.Join(" ",args.Select(a=>"\""+a+"\""));
            if(command.Length<30000)return Invoke(token,command,args[0]);
            // Long page lists exceed CreateProcess limits. The last argument is the staged PDF.
            string list=Path.Combine(Path.GetDirectoryName(args.Last()),"args.txt");
            try
            {
                File.WriteAllLines(list,args,new UTF8Encoding(false));
                return Invoke(token,"\"@"+list+"\"",args[0]);
            }
            finally {File.Delete(list);}
        }
        static string Invoke(CancellationToken token,string command,string first)
        {
            var start=new ProcessStartInfo(Qpdf,command) {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
                RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8,
                StandardErrorEncoding=Encoding.UTF8, WorkingDirectory=Path.GetDirectoryName(Qpdf)
            };
            using(var process=Process.Start(start))
            {
                var output=process.StandardOutput.ReadToEndAsync();
                var error=process.StandardError.ReadToEndAsync();
                try
                {
                    while(!process.WaitForExit(100))
                    {
                        if(!token.IsCancellationRequested)continue;
                        try {process.Kill();}catch(InvalidOperationException){}
                        process.WaitForExit();token.ThrowIfCancellationRequested();
                    }
                }
                finally { if(!process.HasExited) {try{process.Kill();}catch(InvalidOperationException){} process.WaitForExit();} }
                Task.WaitAll(output,error);
                token.ThrowIfCancellationRequested();
                if(first=="--is-encrypted" && (process.ExitCode==0 || process.ExitCode==2))
                    return process.ExitCode==0?"yes":"no";
                if(process.ExitCode!=0)
                {
                    string detail=error.Result.Trim();
                    if(detail.Length>420)detail=detail.Substring(0,420);
                    throw new InvalidDataException((process.ExitCode==3?"PDF 结构出现警告，已停止以保护文件。":"无法处理 PDF，请检查文件是否完整、可读。")+
                        Environment.NewLine+detail);
                }
                return output.Result.Trim();
            }
        }
        internal static int Count(string path,CancellationToken token)
        {
            int n;
            if(!int.TryParse(Run(token,"--show-npages",path),out n)||n<1)throw new InvalidDataException("没有可处理的页面。");
            return n;
        }
        public static Source Inspect(string path,bool images,CancellationToken token)
        {
            var f=new FileInfo(path);
            if(!f.Exists || f.Length==0)throw new IOException("文件不存在或内容为空。");
            var s=new Source{Path=f.FullName,Bytes=f.Length,Stamp=f.LastWriteTimeUtc.Ticks,Count=1};
            if(images)
            {
                if(!Pictures.Supported(path))throw new ArgumentException("请添加 JPG、PNG、BMP、GIF 或 TIFF 图片。");
            }
            else
            {
                if(!f.Extension.Equals(".pdf",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("请添加 PDF 文件。");
                if(Run(token,"--is-encrypted",s.Path)=="yes")throw new InvalidDataException("暂不处理加密 PDF，请选择未加密的原件。");
                s.Count=Count(s.Path,token);
                var form=Run(token,"--json","--json-key=acroform",s.Path);
                s.Form=Regex.IsMatch(form,"\"hasacroform\"\\s*:\\s*true");
                if(Regex.IsMatch(form,"\"fieldtype\"\\s*:\\s*\"/Sig\""))
                    throw new InvalidDataException("检测到数字签名字段，请使用签名前的副本。");
            }
            s.Validate();
            return s;
        }

        // Use a private staging directory next to the target to publish a complete file or a whole folder at once.
        public static Result Execute(Job job,Action<int,string> report,CancellationToken token)
        {
            if(job.Items==null || job.Items.Length==0)throw new ArgumentException("请先添加文件。");
            bool split=job.Tool==Mode.Split;
            bool raster=job.Tool==Mode.ToImages;
            bool directory=split || raster;
            if(job.Tool==Mode.Merge && job.Items.Length<2)throw new ArgumentException("请添加至少两份 PDF。");
            if(job.Tool!=Mode.Merge && job.Tool!=Mode.Images && job.Items.Length!=1)
                throw new ArgumentException("此操作一次只处理一个文件。");
            if(job.Items.Any(x=>x.Form) && job.Tool!=Mode.Compress && job.Tool!=Mode.Rotate && !raster)
                throw new InvalidDataException("检测到交互表单。为避免丢失字段，请改用无表单的 PDF。");
            if(!Directory.Exists(job.Folder))throw new IOException("请选择可用的输出文件夹。");
            string name=Pages.SafeName(job.Name);
            var groups=split?Pages.Groups(job):null;
            var primary=job.Items[0];
            var source=primary.Path;
            string folder=Path.GetFullPath(job.Folder);
            string work=Path.Combine(folder,".pdfbox-"+Guid.NewGuid().ToString("N"));
            string output=Path.Combine(work,"output.pdf");
            int count=primary.Count,files=1;
            var locks=new List<FileStream>();
            var tempFiles=new List<string>();
            try
            {
                foreach(var item in job.Items)
                {
                    token.ThrowIfCancellationRequested();
                    locks.Add(File.Open(item.Path,FileMode.Open,FileAccess.Read,FileShare.Read));
                    item.Validate();
                }
                Directory.CreateDirectory(work);
                report(4,"正在准备文件…");
                if(raster)
                {
                    var pages=Pages.Selection(job);
                    files=pages.Length;
                    string ext=job.Option==0?".png":".jpg";
                    string digits="D"+Math.Max(3,files.ToString().Length);
                    for(int i=1;i<=files;i++)
                        tempFiles.Add(Path.Combine(work,name+"_"+i.ToString(digits)+ext));
                    Preview.Export(job,pages,tempFiles.ToArray(),report,token).GetAwaiter().GetResult();
                }
                else if(split)
                {
                    files=groups.Count;
                    for(int i=0;i<files;i++)
                    {
                        report(5+i*90/files,"拆分并核验第 "+(i+1)+" / "+files+" 份");
                        string target=Path.Combine(work,name+"_"+(i+1).ToString("D3")+".pdf");
                        tempFiles.Add(target);
                        Run(token,"--empty","--pages",source,Pages.Pack(groups[i]),"--",target);
                        Verify(target,groups[i].Length,token);
                    }
                }
                else
                {
                    tempFiles.Add(output);
                    report(15,"正在处理页面…");
                    switch(job.Tool)
                    {
                        case Mode.Merge:
                            var args=new List<string>{"--empty","--pages"};
                            foreach(var input in job.Items){args.Add(input.Path);args.Add("1-z");}
                            args.Add("--");args.Add(output);
                            Run(token,args.ToArray());
                            count=job.Items.Sum(s=>s.Count);break;
                        case Mode.Rotate:
                            string angle=new[]{"+90","+180","-90"}[job.Option];
                            Run(token,source,"--rotate="+angle+":"+Pages.Pack(Pages.Selection(job)),output);break;
                        case Mode.Delete:case Mode.Extract:
                            var pages=Pages.Selection(job);count=pages.Length;
                            Run(token,"--empty","--pages",source,Pages.Pack(pages),"--",output);break;
                        case Mode.Compress:
                            report(22,"正在优化文件结构和图像…");
                            var parameters=new List<string>{source,"--object-streams=generate","--compress-streams=y","--recompress-flate","--compression-level=9"};
                            if(job.Option>0)
                            {
                                parameters.Add("--optimize-images");
                                parameters.Add("--jpeg-quality="+(job.Option==1?"80":"55"));
                            }
                            parameters.Add(output);
                            Run(token,parameters.ToArray());break;
                        case Mode.Images:
                            count=job.Items.Length;
                            Pictures.Write(job,output,token,i=>report(10+70*i/count,"正在转换图片 "+i+" / "+count));break;
                        case Mode.Word:
                            report(25,"正在通过 Word 导出，取消将在当前步骤结束后生效…");
                            WordExport.Write(source,output,token);
                            count=Count(output,token);
                            break;
                        default: throw new ArgumentException("未选择工具。");
                    }
                    report(86,"正在核验 PDF 结构和页数…");
                    Verify(output,count,token);
                }
                token.ThrowIfCancellationRequested();
                string message=raster?"已导出 "+files+" 张图片":split?"已导出 "+files+" 份 PDF":"已导出 "+count+" 页";
                if(!directory)
                {
                    long length=new FileInfo(output).Length;
                    if(job.Tool==Mode.Compress)
                    {
                        if(length>=primary.Bytes)
                            return new Result{Message="文件已较紧凑，没有生成更大的副本。"};
                        message=Pages.Size(primary.Bytes)+" → "+Pages.Size(length)+"，节省 "+(1.0-length/(double)primary.Bytes).ToString("P1");
                    }
                    else message+="  ·  "+Pages.Size(length);
                }
                var path=Unique(folder,name,directory);
                if(directory) Directory.Move(work,path); else File.Move(output,path);
                return new Result{Path=path,Files=files,Message=message};
            }
            finally
            {
                foreach(var stream in locks)stream.Dispose();
                foreach(var file in tempFiles) if(File.Exists(file)) File.Delete(file);
                if(Directory.Exists(work)) Directory.Delete(work,false);
            }
        }
        static void Verify(string path,int count,CancellationToken token)
        {
            Run(token,"--check",path);
            if(Count(path,token)!=count)throw new InvalidDataException("结果页数不符，已取消导出。");
        }
        static string Unique(string folder,string name,bool isDir)
        {
            for(int i=1;i<=9999;i++)
            {
                string path=Path.Combine(folder,name+(i==1?"":" ("+i+")")+(isDir?"":".pdf"));
                if(!File.Exists(path)&&!Directory.Exists(path))return path;
            }
            throw new IOException("存在过多同名文件，请更换名称。");
        }
    }
}
