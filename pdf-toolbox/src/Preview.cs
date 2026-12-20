using System;
using System.IO;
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
                using(var stream=new InMemoryRandomAccessStream())
                {
                    var options=new PdfPageRenderOptions();
                    if(page.Size.Width>page.Size.Height) options.DestinationWidth=(uint)size;
                    else options.DestinationHeight=(uint)size;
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
