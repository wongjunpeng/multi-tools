using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PdfToolbox
{
    enum Mode { Merge, Split, Rotate, Extract, Delete, Compress, Images, Word, ToImages }

    sealed class Source
    {
        public string Path;
        public int Count;
        public long Bytes, Stamp;
        public bool Form;
        public string Name { get { return System.IO.Path.GetFileName(Path); } }
        public void Validate()
        {
            var current = new FileInfo(Path);
            if (!current.Exists || current.Length != Bytes || current.LastWriteTimeUtc.Ticks != Stamp)
                throw new IOException(Name + " 已移动或发生变化，请重新添加。");
        }
    }

    sealed class Job
    {
        public Mode Tool;
        public Source[] Items;
        public string Range = "", Folder = "", Name = "";
        public int Option;
        public int Dpi=150;
        public bool Margins;
    }

    sealed class Result
    {
        public string Path, Message;
        public int Files;
    }

    static class Pages
    {
        // Preserve the order of user-specified ranges. Repeated page numbers are intentional for extraction.
        public static int[] Parse(string input, int count, bool defaultAll)
        {
            if (String.IsNullOrWhiteSpace(input))
            {
                if (defaultAll) return Enumerable.Range(1,count).ToArray();
                throw new ArgumentException("请输入页码，例如 1, 3-5, 8。");
            }
            var pages = new List<int>();
            foreach (var part in input.Replace('，',',').Replace('、',',').Replace('–','-').Replace('－','-').Split(','))
            {
                var pair=part.Split('-');
                int from, to;
                if (pair.Length>2 || !Number(pair[0],count,out from) || !Number(pair[pair.Length-1],count,out to))
                    throw new ArgumentException("页码应在 1 至 "+count+" 之间，例如 1, 3-5。");
                int step = from<=to ? 1 : -1;
                for (int n=from;;n+=step)
                {
                    if (pages.Count>=100000) throw new ArgumentException("一次最多选择 10 万页，请分批处理。");
                    pages.Add(n);
                    if(n==to) break;
                }
            }
            return pages.ToArray();
        }
        static bool Number(string input,int max,out int n)
        {
            return Int32.TryParse(input.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out n) && n>=1 && n<=max;
        }
        public static string Pack(IEnumerable<int> pages)
        {
            var a=pages.ToArray();
            var parts=new List<string>();
            for(int i=0;i<a.Length;i++)
            {
                int start=a[i];
                while(i+1<a.Length && a[i+1]==a[i]+1) i++;
                parts.Add(start==a[i]?start.ToString():start+"-"+a[i]);
            }
            return String.Join(",",parts);
        }
        public static int[] Selection(Job job)
        {
            int n=job.Items[0].Count;
            var picks=Parse(job.Range,n,job.Tool==Mode.Rotate || job.Tool==Mode.ToImages);
            if (job.Tool==Mode.Extract || job.Tool==Mode.ToImages) return picks;
            if (job.Tool==Mode.Rotate) return picks.Distinct().OrderBy(p=>p).ToArray();
            var keep=Enumerable.Range(1,n).Except(picks).ToArray();
            if(keep.Length==0) throw new ArgumentException("请至少保留一页。");
            return keep;
        }
        public static List<int[]> Groups(Job job)
        {
            var groups=new List<int[]>();
            int count=job.Items[0].Count;
            if (job.Option==1)
            {
                foreach(string section in job.Range.Replace('；',';').Split(';'))
                    groups.Add(Parse(section,count,false));
            }
            else
            {
                int size;
                if(!Number(job.Range,Int32.MaxValue,out size)) throw new ArgumentException("每份页数应为正整数。");
                size=Math.Min(count,size);
                for(int i=1;i<=count;i+=size)
                    groups.Add(Enumerable.Range(i,Math.Min(size,count-i+1)).ToArray());
            }
            return groups;
        }
        public static string SafeName(string input)
        {
            var name=input.Trim();
            if (name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)) name=name.Substring(0,name.Length-4).Trim();
            if (name.Length==0 || name.EndsWith(".") || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
                Regex.IsMatch(name,@"^(CON|NUL|PRN|AUX|COM[1-9]|LPT[1-9])(\.|$)",RegexOptions.IgnoreCase))
                throw new ArgumentException("请填写有效文件名，不要包含路径。");
            return name;
        }
        public static string Size(long bytes)
        {
            if (bytes<1024) return bytes+" B";
            return bytes<1048576?(bytes/1024.0).ToString("0.#")+" KB":(bytes/1048576.0).ToString("0.##")+" MB";
        }
        public static string Summary(Job j)
        {
            if(j.Items.Length==0) return j.Tool==Mode.Images?"请添加图片":j.Tool==Mode.Word?"请选择 Word 文档":"请添加 PDF";
            switch(j.Tool)
            {
                case Mode.Merge: return j.Items.Length<2?"再添加一份 PDF 即可合并":"合并为 1 份 · 共 "+j.Items.Sum(s=>s.Count)+" 页";
                case Mode.Images: return "生成 1 份 PDF · 共 "+j.Items.Length+" 页";
                case Mode.Word: return "导出整份文档 · 1 份 PDF";
                case Mode.ToImages: return "导出 "+Selection(j).Length+" 张 "+(j.Option==0?"PNG":"JPG")+" · "+j.Dpi+" dpi";
                case Mode.Split: return "将生成 "+Groups(j).Count+" 份 PDF";
                case Mode.Rotate: return "旋转 "+Selection(j).Length+" 页 · 其余页不变";
                case Mode.Extract: return "按输入顺序提取 "+Selection(j).Length+" 页";
                case Mode.Delete: return "保留 "+Selection(j).Length+" 页";
                default: return "原文件大小  "+Size(j.Items[0].Bytes);
            }
        }
    }
}
