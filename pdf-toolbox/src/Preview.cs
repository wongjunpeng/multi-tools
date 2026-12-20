using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;

namespace PdfToolbox
{
    static class Preview
    {
        // The system WinMD files expose the raw asynchronous operations.
        static async Task<T> Wait<T>(IAsyncOperation<T> task)
        {
            while(task.Status==AsyncStatus.Started)await Task.Delay(15);
            return task.GetResults();
        }
        static async Task<byte[]> Render(string path,int index,int size)
        {
            var file=await Wait(StorageFile.GetFileFromPathAsync(path));
            using(var input=await Wait(file.OpenAsync(FileAccessMode.Read)))
            {
                var doc=await Wait(PdfDocument.LoadFromStreamAsync(input));
                using(var page=doc.GetPage((uint)index))
                {
                    var options=new PdfPageRenderOptions();
                    if(page.Size.Width>page.Size.Height) options.DestinationWidth=(uint)size;
                    else options.DestinationHeight=(uint)size;
                    return await RenderPage(page,options);
                }
            }
        }
        static async Task<byte[]> RenderPage(PdfPage page,PdfPageRenderOptions options)
        {
            using(var stream=new InMemoryRandomAccessStream())
            {
                var op=page.RenderToStreamAsync(stream,options);
                while(op.Status==AsyncStatus.Started)await Task.Delay(15);
                op.GetResults();
                stream.Seek(0);
                using(var reader=new DataReader(stream))
                {
                    var bytes=new byte[await Wait<uint>(reader.LoadAsync((uint)stream.Size))];
                    reader.ReadBytes(bytes);
                    return bytes;
                }
            }
        }
        // PdfPage.Size uses 96 device-independent units per inch. Keep the PDF open
        // across pages, but release each raster before rendering the next.
        internal static async Task Export(Job job,int[] pages,string[] targets,Action<int,string> report,CancellationToken token)
        {
            if(job.Dpi!=96 && job.Dpi!=150 && job.Dpi!=300)throw new ArgumentException("请选择有效分辨率。");
            var file=await Wait(StorageFile.GetFileFromPathAsync(job.Items[0].Path));
            using(var input=await Wait(file.OpenAsync(FileAccessMode.Read)))
            {
                var doc=await Wait(PdfDocument.LoadFromStreamAsync(input));
                if(doc.PageCount!=job.Items[0].Count)throw new InvalidDataException("预览组件读取的页数不符。");
                for(int i=0;i<pages.Length;i++)
                {
                    token.ThrowIfCancellationRequested();
                    report(5+90*i/pages.Length,"正在导出第 "+pages[i]+" 页  ·  "+(i+1)+" / "+pages.Length);
                    token.ThrowIfCancellationRequested();
                    using(var page=doc.GetPage((uint)(pages[i]-1)))
                    {
                        double width=Math.Max(1,Math.Round(page.Size.Width*job.Dpi/96.0));
                        double height=Math.Max(1,Math.Round(page.Size.Height*job.Dpi/96.0));
                        if(width>16384 || height>16384 || width*height>40000000)
                            throw new InvalidDataException("第 "+pages[i]+" 页的图像过大，请降低分辨率或缩小原始页面。");
                        var options=new PdfPageRenderOptions{DestinationWidth=(uint)width,DestinationHeight=(uint)height};
                        byte[] pixels=await RenderPage(page,options);
                        token.ThrowIfCancellationRequested();
                        Save(pixels,targets[i],job.Dpi,job.Option==1);
                        using(var check=Image.FromFile(targets[i]))
                            if(check.Width!=width || check.Height!=height)throw new InvalidDataException("图片尺寸核验失败。");
                    }
                }
            }
        }
        static void Save(byte[] bytes,string path,int dpi,bool jpeg)
        {
            using(var input=new MemoryStream(bytes))
            using(var bitmap=new Bitmap(input))
            {
                bitmap.SetResolution(dpi,dpi);
                if(!jpeg){bitmap.Save(path,ImageFormat.Png);return;}
                using(var settings=new EncoderParameters(1))
                {
                    settings.Param[0]=new EncoderParameter(Encoder.Quality,92L);
                    bitmap.Save(path,ImageCodecInfo.GetImageEncoders().First(c=>c.MimeType=="image/jpeg"),settings);
                }
            }
        }
        public static async Task<BitmapImage> Load(Source item,int index,int size)
        {
            item.Validate();
            byte[] bytes=Pictures.Supported(item.Path)?Pictures.Preview(item.Path,size):await Render(item.Path,index,size);
            var image=new BitmapImage();
            using(var stream=new MemoryStream(bytes))
            {
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=stream;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
    }
}
