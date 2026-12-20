using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SurfaceFrame;

public partial class MainWindow
{
    private bool contrastQueued;

    private void QueueContrast()
    {
        if (contrastQueued) return;
        contrastQueued = true;
        Dispatcher.InvokeAsync(() =>
        {
            contrastQueued = false;
            if (closed || !PhotoClockWeather.IsVisible || FrontPhoto.Source is not BitmapSource photo) return;
            foreach (var label in new[] { PhotoClockText, PhotoWeatherText })
            {
                if (!label.IsVisible || label.ActualWidth <= 0 || label.ActualHeight <= 0) continue;
                var area = new Rect(label.TranslatePoint(new Point(), PhotoLayer), label.RenderSize);
                var black = OverlayContrast.UseBlack(photo, PhotoLayer.RenderSize, area,
                    FrontPhoto.Stretch == Stretch.UniformToFill);
                label.Foreground = black ? Brushes.Black : Brushes.White;
                label.Effect = black ? OverlayContrast.LightHalo : OverlayContrast.DarkHalo;
            }
        }, DispatcherPriority.Loaded);
    }
}

internal static class OverlayContrast
{
    internal static readonly DropShadowEffect LightHalo = Halo(Colors.White);
    internal static readonly DropShadowEffect DarkHalo = Halo(Colors.Black);
    private static DropShadowEffect Halo(Color color)
    {
        var effect = new DropShadowEffect { Color = color, BlurRadius = 9, ShadowDepth = 0, Opacity = .95 };
        effect.Freeze();
        return effect;
    }

    // Sample only the label footprint. Letterboxing and transparent pixels sit over black.
    internal static bool UseBlack(BitmapSource photo, Size viewport, Rect area, bool fill)
    {
        int w = photo.PixelWidth, h = photo.PixelHeight;
        double sx = viewport.Width / w, sy = viewport.Height / h;
        double scale = fill ? Math.Max(sx, sy) : Math.Min(sx, sy);
        if (scale <= 0) return false;
        BitmapSource pixels = photo.Format == PixelFormats.Pbgra32 ? photo :
            new FormatConvertedBitmap(photo, PixelFormats.Pbgra32, null, 0);
        byte[] row = new byte[4 * w];
        double sum = 0;
        for (int j = 0; j < 9; j++)
        {
            int y = (int)Math.Floor((area.Y + (j + .5) * area.Height / 9 - viewport.Height / 2) / scale + h / 2d);
            if (y < 0 || y >= h) continue;
            pixels.CopyPixels(new Int32Rect(0, y, w, 1), row, row.Length, 0);
            for (int i = 0; i < 21; i++)
            {
                int x = (int)Math.Floor((area.X + (i + .5) * area.Width / 21 - viewport.Width / 2) / scale + w / 2d);
                if (x < 0 || x >= w) continue;
                int p = x * 4;
                sum += .2126 * Linear(row[p+2]) + .7152 * Linear(row[p+1]) + .0722 * Linear(row[p]);
            }
        }
        // Equal contrast against pure black and white at relative luminance ~0.179.
        return sum / (9 * 21) > .179;
    }

    private static double Linear(byte value) => value <= 10 ? value / 3294.6 :
        Math.Pow((value / 255d + .055) / 1.055, 2.4);
}
