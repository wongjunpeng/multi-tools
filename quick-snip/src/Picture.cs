using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using WpfFormats = System.Windows.Media.PixelFormats;

namespace QuickSnip
{
    static class Picture
    {
        [DllImport("gdi32.dll", SetLastError = true)]
        static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h,
                                  IntPtr src, int sx, int sy, uint operation);

        public static BitmapSource Capture(Rectangle bounds)
        {
            using (var image = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppRgb))
            {
                using (var desktop = Graphics.FromHwnd(IntPtr.Zero))
                using (var g = Graphics.FromImage(image))
                {
                    IntPtr src = desktop.GetHdc();
                    try
                    {
                        IntPtr dst = g.GetHdc();
                        try
                        {
                            // SRCCOPY | CAPTUREBLT includes layered windows.
                            if (!BitBlt(dst, 0, 0, bounds.Width, bounds.Height, src, bounds.X, bounds.Y, 0x40CC0020))
                                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                        }
                        finally { g.ReleaseHdc(dst); }
                    }
                    finally { desktop.ReleaseHdc(src); }
                }
                return Snapshot(image);
            }
        }

        public static BitmapSource Snapshot(Bitmap image)
        {
            var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height),
                                      ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                var frame = BitmapSource.Create(image.Width, image.Height, 96, 96, WpfFormats.Bgr32,
                                                null, data.Scan0, data.Stride * image.Height, data.Stride);
                frame.Freeze();
                return frame;
            }
            finally { image.UnlockBits(data); }
        }

        public static BitmapSource Crop(BitmapSource frame, Rectangle area)
        {
            var crop = new CroppedBitmap(frame, new Int32Rect(area.X, area.Y, area.Width, area.Height));
            crop.Freeze();
            return crop;
        }

        // Opaque 24-bit bitmap avoids alpha interpretation differences between paste targets.
        public static Bitmap ForPaste(BitmapSource crop)
        {
            var source = new FormatConvertedBitmap(crop, WpfFormats.Bgr24, null, 0);
            var image = new Bitmap(crop.PixelWidth, crop.PixelHeight, PixelFormat.Format24bppRgb);
            try
            {
                var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height),
                                          ImageLockMode.WriteOnly, image.PixelFormat);
                try { source.CopyPixels(Int32Rect.Empty, data.Scan0, data.Stride * image.Height, data.Stride); }
                finally { image.UnlockBits(data); }
                return image;
            }
            catch { image.Dispose(); throw; }
        }

        public static void Copy(BitmapSource crop)
        {
            using (var image = ForPaste(crop))
                System.Windows.Forms.Clipboard.SetDataObject(image, true, 5, 60);
        }

        public static void Save(BitmapSource crop, string path)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(crop));
            string temp = Path.Combine(Path.GetDirectoryName(path), Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    encoder.Save(stream);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                created = false;
            }
            finally { if (created) File.Delete(temp); }
        }
    }
}
