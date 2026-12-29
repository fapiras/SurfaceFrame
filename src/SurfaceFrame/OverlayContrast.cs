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
            var label = PhotoClockText.IsVisible ? PhotoClockText : PhotoWeatherText;
            if (!label.IsVisible || label.ActualWidth <= 0 || label.ActualHeight <= 0) return;
            var area = new Rect(label.TranslatePoint(new Point(), PhotoLayer), label.RenderSize);
            bool black = OverlayContrast.UseBlack(photo, PhotoLayer.RenderSize, area,
                FrontPhoto.Stretch == Stretch.UniformToFill, label);
            PhotoClockText.Foreground = PhotoWeatherText.Foreground = black ? Brushes.Black : Brushes.White;
            PhotoClockText.Effect = PhotoWeatherText.Effect = black ? OverlayContrast.LightHalo : OverlayContrast.DarkHalo;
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

    // Rasterize the actual glyphs without the halo. Spaces and empty margins carry no weight.
    internal static byte[] Ink(TextBlock label, int columns, int rows)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(columns / label.ActualWidth, rows / label.ActualHeight));
            var text = new FormattedText(label.Text, System.Globalization.CultureInfo.InvariantCulture,
                label.FlowDirection, new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch),
                label.FontSize, Brushes.White, null, TextFormattingMode.Display, VisualTreeHelper.GetDpi(label).PixelsPerDip);
            dc.DrawGeometry(Brushes.White, null, text.BuildGeometry(new Point()));
            dc.Pop();
        }
        var mask = new RenderTargetBitmap(columns,rows,96,96,PixelFormats.Pbgra32);
        mask.Render(visual);
        var bytes = new byte[columns*rows*4];
        mask.CopyPixels(bytes,columns*4,0);
        return bytes;
    }

    internal static bool UseBlack(BitmapSource photo, Size viewport, Rect area, bool fill, TextBlock? label = null)
    {
        int w = photo.PixelWidth, h = photo.PixelHeight;
        double sx = viewport.Width / w, sy = viewport.Height / h;
        double scale = fill ? Math.Max(sx, sy) : Math.Min(sx, sy);
        if (scale <= 0) return false;
        BitmapSource pixels = photo.Format == PixelFormats.Pbgra32 ? photo :
            new FormatConvertedBitmap(photo, PixelFormats.Pbgra32, null, 0);
        int cols = Math.Clamp((int)area.Width, 16, 320), rows = Math.Clamp((int)area.Height, 12, 144);
        var ink = label == null ? null : Ink(label,cols,rows);
        if (ink != null && !ink.Any(x => x != 0)) ink = null;
        byte[] row = new byte[4 * w];
        double score = 0;
        for (int j = 0; j < rows; j++)
        {
            int y = (int)Math.Floor((area.Y + (j + .5) * area.Height / rows - viewport.Height / 2) / scale + h / 2d);
            bool inside = y >= 0 && y < h;
            if (inside) pixels.CopyPixels(new Int32Rect(0,y,w,1),row,row.Length,0);
            for (int i = 0; i < cols; i++)
            {
                int weight = ink?[(j*cols+i)*4+3] ?? 255;
                if (weight == 0) continue;
                int x = (int)Math.Floor((area.X + (i + .5) * area.Width / cols - viewport.Width / 2) / scale + w / 2d);
                int p = x*4;
                double l = !inside || x < 0 || x >= w ? 0 :
                    .2126*Linear(row[p+2]) + .7152*Linear(row[p+1]) + .0722*Linear(row[p]);
                // Bound each vote so a few sky highlights cannot outweigh dark strokes.
                score += weight * Math.Clamp(Math.Log((l+.05)/.229),-.55,.55);
            }
        }
        return score > 0;
    }

    private static double Linear(byte value) => value <= 10 ? value / 3294.6 :
        Math.Pow((value / 255d + .055) / 1.055, 2.4);
}
