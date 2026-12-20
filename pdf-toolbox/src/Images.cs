using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace PdfToolbox
{
    static class Pictures
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static bool Supported(string path)
        {
            return new[]{".jpg",".jpeg",".png",".bmp",".tif",".tiff",".gif"}.Contains(Path.GetExtension(path).ToLowerInvariant());
        }
        static Image Load(string path)
        {
            var image=Image.FromFile(path,true);
            try
            {
                if ((long)image.Width*image.Height>80000000 || image.Width>32768 || image.Height>32768)
                    throw new ArgumentException("图片过大，请先缩小到 8000 万像素以内。");
                if (image.PropertyIdList.Contains(0x112))
                {
                    int orientation=image.GetPropertyItem(0x112).Value[0];
                    var transforms=new[]{0,0,4,2,6,5,1,7,3};
                    if(orientation>=2 && orientation<=8) image.RotateFlip((RotateFlipType)transforms[orientation]);
                }
                return image;
            }
            catch {image.Dispose();throw;}
        }
        public static byte[] Preview(string path,int max)
        {
            using(var src=Load(path))
            {
                double scale=Math.Min(1,max/(double)Math.Max(src.Width,src.Height));
                using(var b=White(src,Math.Max(1,(int)(src.Width*scale)),Math.Max(1,(int)(src.Height*scale))))
                using(var stream=new MemoryStream())
                {b.Save(stream,ImageFormat.Png);return stream.ToArray();}
            }
        }
        static Bitmap White(Image source,int w,int h)
        {
            var bitmap=new Bitmap(w,h,PixelFormat.Format24bppRgb);
            try
            {
                using(var g=Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.White);
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.DrawImage(source,new Rectangle(0,0,w,h),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
                }
                return bitmap;
            }
            catch {bitmap.Dispose();throw;}
        }

        // Generate a simple PDF with one RGB JPEG XObject per page. Only one picture is decoded at a time.
        public static void Write(Job job,string output,CancellationToken token,Action<int> progress)
        {
            int count=job.Items.Length;
            long[] offsets=new long[3*count+3];
            using(var file=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                Action<string> put=s=>{byte[] block=Encoding.ASCII.GetBytes(s);file.Write(block,0,block.Length);};
                Action<int> begin=i=>{offsets[i]=file.Position;put(i+" 0 obj\n");};
                put("%PDF-1.5\n%");
                file.Write(new byte[]{226,227,207,211,10},0,5);
                begin(1);put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
                begin(2);put("<< /Type /Pages /Count "+count+" /Kids [");
                for(int i=0;i<count;i++)put((3+3*i)+" 0 R ");
                put("] >>\nendobj\n");
                for(int i=0;i<count;i++)
                {
                    token.ThrowIfCancellationRequested();
                    int id=3+3*i;
                    using(var src=Load(job.Items[i].Path))
                    {
                        double pw=595.276,ph=841.89;
                        if(job.Option==1){pw=src.Width*.75;ph=src.Height*.75;}
                        else if(src.Width>src.Height){double tmp=pw;pw=ph;ph=tmp;}
                        double pageScale=Math.Min(1,14400/Math.Max(pw,ph));
                        pw*=pageScale;ph*=pageScale;
                        double margin=job.Margins?Math.Min(28.346,Math.Min(pw,ph)/5):0;
                        double k=Math.Min((pw-2*margin)/src.Width,(ph-2*margin)/src.Height);
                        double w=src.Width*k,h=src.Height*k;
                        begin(id);
                        put(String.Format(Inv,"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {0:0.###} {1:0.###}] ",pw,ph));
                        put("/Resources << /XObject << /Img "+(id+2)+" 0 R >> >> /Contents "+(id+1)+" 0 R >>\nendobj\n");
                        string draw=String.Format(Inv,"q\n{0:0.####} 0 0 {1:0.####} {2:0.####} {3:0.####} cm\n/Img Do\nQ\n",w,h,(pw-w)/2,(ph-h)/2);
                        begin(id+1);put("<< /Length "+draw.Length+" >>\nstream\n"+draw+"endstream\nendobj\n");
                        using(var stream=new MemoryStream())
                        using(var bitmap=White(src,src.Width,src.Height))
                        using(var opt=new EncoderParameters(1))
                        {
                            opt.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,94L);
                            bitmap.Save(stream,ImageCodecInfo.GetImageEncoders().First(x=>x.MimeType=="image/jpeg"),opt);
                            begin(id+2);
                            put("<< /Type /XObject /Subtype /Image /Width "+src.Width+" /Height "+src.Height+
                                " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+stream.Length+" >>\nstream\n");
                            stream.WriteTo(file);put("\nendstream\nendobj\n");
                        }
                    }
                    progress(i+1);
                }
                long xref=file.Position;
                put("xref\n0 "+offsets.Length+"\n0000000000 65535 f \n");
                for(int n=1;n<offsets.Length;n++)put(offsets[n].ToString("0000000000",Inv)+" 00000 n \n");
                put("trailer\n<< /Root 1 0 R /Size "+offsets.Length+" >>\nstartxref\n"+xref+"\n%%EOF\n");
            }
        }
    }
}
