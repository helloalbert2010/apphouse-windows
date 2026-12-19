using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Gdi = System.Drawing.Imaging;

namespace AppHouse
{
    internal static class Glass
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect { internal int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr handle, out WindowRect rect);

        internal static Brush CreateBackground(Window window)
        {
            if (SystemParameters.HighContrast) return SystemColors.WindowBrush;
            if (Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "EnableTransparency", 1)) == 0) return new SolidColorBrush(Color.FromRgb(243,245,249));

            BitmapSource backdrop = CaptureBackdrop(new WindowInteropHelper(window).Handle);
            var tint = new LinearGradientBrush(
                Color.FromArgb(backdrop == null ? (byte)226 : (byte)157,253,252,255),
                Color.FromArgb(backdrop == null ? (byte)212 : (byte)120,247,248,252),75);
            if (backdrop == null) return tint;

            // Draw the blur and its tint inside the same WPF geometry as the border.
            // A window-wide DWM accent would use its own corner radius.
            var area = new Rect(0,0,1,1);
            var picture = new DrawingGroup { Opacity = .91 };
            picture.Children.Add(new ImageDrawing(backdrop,area));
            var glass = new DrawingGroup();
            glass.Children.Add(picture);
            glass.Children.Add(new GeometryDrawing(tint,null,new RectangleGeometry(area)));
            var brush = new DrawingBrush(glass) { Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        // Called before the launcher is shown. The backdrop is downsampled and kept
        // only in memory while the panel is open, so it can't capture the panel itself.
        private static BitmapSource CaptureBackdrop(IntPtr window)
        {
            WindowRect rect;
            if (!GetWindowRect(window,out rect)) return null;
            int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
            if (width < 1 || height < 1 || width > 7680 || height > 4320) return null;

            try
            {
                int w = Math.Max(10,width / 12), h = Math.Max(10,height / 12);
                using (var frame = new Drawing.Bitmap(width,height,Gdi.PixelFormat.Format32bppRgb))
                using (var reduced = new Drawing.Bitmap(w,h,Gdi.PixelFormat.Format32bppRgb))
                {
                    using (var graphics = Drawing.Graphics.FromImage(frame))
                        graphics.CopyFromScreen(rect.Left,rect.Top,0,0,frame.Size,
                            Drawing.CopyPixelOperation.SourceCopy);
                    using (var graphics = Drawing.Graphics.FromImage(reduced))
                    {
                        graphics.InterpolationMode = Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                        graphics.DrawImage(frame,new Drawing.Rectangle(0,0,w,h));
                    }

                    var bits = reduced.LockBits(new Drawing.Rectangle(0,0,w,h),
                        Gdi.ImageLockMode.ReadOnly,Gdi.PixelFormat.Format32bppRgb);
                    byte[] pixels = new byte[w * h * 4];
                    try
                    {
                        for (int y = 0; y < h; ++y)
                            Marshal.Copy(IntPtr.Add(bits.Scan0,y * bits.Stride),pixels,y * w * 4,w * 4);
                    }
                    finally { reduced.UnlockBits(bits); }

                    // Three small box passes approximate a Gaussian, with 36 physical
                    // pixels per pass before downsampling. Clamp samples at each edge.
                    byte[] scratch = new byte[pixels.Length];
                    for (int i = 0; i < 3; ++i)
                    {
                        Blur(pixels,scratch,w,h,3,true);
                        Blur(scratch,pixels,w,h,3,false);
                    }
                    var image = BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,pixels,w * 4);
                    image.Freeze();
                    return image;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (ExternalException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private static void Blur(byte[] from, byte[] to, int width, int height, int radius, bool horizontal)
        {
            for (int y = 0; y < height; ++y)
                for (int x = 0; x < width; ++x)
                {
                    int b = 0, g = 0, r = 0;
                    for (int i = -radius; i <= radius; ++i)
                    {
                        int col = horizontal ? Math.Max(0,Math.Min(width-1,x+i)) : x;
                        int row = horizontal ? y : Math.Max(0,Math.Min(height-1,y+i));
                        int ix = (row * width + col) * 4;
                        b += from[ix];
                        g += from[ix+1];
                        r += from[ix+2];
                    }
                    int at = (y * width + x) * 4, length = radius * 2 + 1;
                    to[at] = (byte)(b / length);
                    to[at+1] = (byte)(g / length);
                    to[at+2] = (byte)(r / length);
                }
        }
    }
}
