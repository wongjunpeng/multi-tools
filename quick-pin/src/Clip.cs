using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickPin
{
    sealed class Clip
    {
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr memory);
        [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
        static extern int ReadBitmapInfo(IntPtr bitmap, int size, out BitmapInfo info);
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo
        {
            public int Type, Width, Height, Stride;
            public ushort Planes, Depth;
            public IntPtr Bits;
        }

        public readonly BitmapSource Image;
        public readonly string Text;
        public bool IsText { get { return Image == null; } }
        public Clip(BitmapSource image) { Image = image; }
        public Clip(string text) { Text = text; }

        // Read only native bitmap and Unicode data on explicit request. Do not deserialize objects.
        public static Clip Read()
        {
            if (!OpenClipboard(IntPtr.Zero)) return null;
            try { return Decode(GetClipboardData); }
            finally { CloseClipboard(); }
        }

        internal static Clip Decode(Func<uint, IntPtr> get)
        {
            IntPtr bitmap = get(2); // CF_BITMAP (also synthesized from CF_DIB)
            if (bitmap != IntPtr.Zero)
            {
                BitmapInfo info;
                if (ReadBitmapInfo(bitmap, Marshal.SizeOf(typeof(BitmapInfo)), out info) == 0)
                    throw new InvalidOperationException("图片读取失败，请重新复制。");
                if ((long)info.Width * info.Height > 64000000 || info.Width > 32768 || info.Height > 32768)
                    throw new InvalidOperationException("图片过大，请先缩小或分区截图。");
                var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero,
                    Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                var copy = new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);
                copy.Freeze();
                return new Clip(copy);
            }
            IntPtr memory = get(13); // CF_UNICODETEXT
            if (memory != IntPtr.Zero)
            {
                int length = (int)Math.Min(100001UL, GlobalSize(memory).ToUInt64() / 2);
                IntPtr ptr = GlobalLock(memory);
                if (ptr == IntPtr.Zero) return null;
                try
                {
                    string text = Marshal.PtrToStringUni(ptr, length);
                    int end = text.IndexOf('\0');
                    if (end >= 0) text = text.Substring(0, end);
                    if (text.Length > 100000) throw new InvalidOperationException("文字超过 10 万字，请分段复制。");
                    if (!String.IsNullOrWhiteSpace(text)) return new Clip(text);
                }
                finally { GlobalUnlock(memory); }
            }
            throw new InvalidOperationException("请先复制图片或文字，再贴到桌面。");
        }
    }
}
