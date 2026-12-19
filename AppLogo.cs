using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace AppHouse
{
    internal sealed class AppLogo : Grid
    {
        private readonly Image artwork;
        private readonly double side;
        private readonly Border plate;

        internal AppLogo(double size)
        {
            side = size;
            Width = Height = size;
            IsHitTestVisible = false;
            var radius = new CornerRadius(.236 * size);
            var shape = new RectangleGeometry(new Rect(0, 0, size, size), radius.TopLeft, radius.TopLeft);
            shape.Freeze();
            var shadow = new Border
            {
                Background = Brushes.White, CornerRadius = radius, Margin = new Thickness(.6),
                Effect = new DropShadowEffect { BlurRadius = 7, Opacity = .23, ShadowDepth = 2,
                    Direction = 270, Color = Color.FromRgb(32, 29, 42) }
            };
            Children.Add(shadow);

            plate = new Border { CornerRadius = radius, Background = new LinearGradientBrush(
                Colors.White, Color.FromRgb(242, 243, 246), 90), Clip = shape };
            artwork = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(artwork, BitmapScalingMode.HighQuality);
            plate.Child = artwork;
            Children.Add(plate);
            Children.Add(new Border
            {
                CornerRadius = radius, BorderThickness = new Thickness(.72),
                BorderBrush = new LinearGradientBrush(Color.FromArgb(78,255,255,255),
                    Color.FromArgb(34,30,30,38), 90)
            });
        }

        internal void SetArt(BitmapSource source, string name)
        {
            if (source == null)
            {
                plate.Background = new LinearGradientBrush(Color.FromRgb(117,169,244), Color.FromRgb(73,98,221), 90);
                plate.Child = new TextBlock { Text = System.Globalization.StringInfo.GetNextTextElement(name),
                    Foreground = Brushes.White, FontSize = side * .53, FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                return;
            }
            artwork.Source = source;
            // Logos with transparent margins need optical centering. Full-bleed icons
            // fill the tile to avoid framing an already rounded icon a second time.
            double occupancy = EdgeCoverage(source);
            var extent = occupancy > .89 ? 1.035 : (occupancy > .71 ? .90 : .825);
            artwork.Width = artwork.Height = side * extent;
            artwork.Margin = new Thickness((side - artwork.Width) / 2);
        }

        private static double EdgeCoverage(BitmapSource source)
        {
            if (source.Format != PixelFormats.Bgra32 && source.Format != PixelFormats.Pbgra32)
                source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = source.PixelWidth, h = source.PixelHeight, hit = 0, n = 0;
            byte[] alpha = new byte[w * h * 4];
            source.CopyPixels(alpha, w * 4, 0);
            for (int y = 0; y < h; y += 3)
                for (int x = 0; x < w; x += 3)
                {
                    n++;
                    if (alpha[(y*w+x)*4+3] > 170) hit++;
                }
            return hit / (double)n;
        }
    }
}
