using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;

namespace SurfaceFrame;

internal static class PhotoPairing
{
    internal static bool Today(PhotoItem item, DateTime today) =>
        item.TakenAt is { } date && date.Year < today.Year && date.Month == today.Month && date.Day == today.Day;

    private static string? Folder(PhotoItem item) => item.Album ?? Path.GetDirectoryName(item.RclonePath);
    internal static int Score(PhotoItem a, PhotoItem b)
    {
        if (a.Key == b.Key) return 100;
        var folder = Folder(a);
        bool together = !string.IsNullOrEmpty(folder) && a.DriveId == b.DriveId &&
            string.Equals(folder, Folder(b), StringComparison.OrdinalIgnoreCase);
        var first = a.TakenAt ?? a.PhotoDate;
        var second = b.TakenAt ?? b.PhotoDate;
        if (first == null || second == null) return together ? 60 : 100;
        int days = Math.Abs((first.Value.Date - second.Value.Date).Days);
        if (days == 0) return (a.TakenAt != null && b.TakenAt != null ? 0 : 20) + (together ? 0 : 1);
        return together && days <= 7 ? 30 + days : 100;
    }

    internal static DisplayPhoto Compose(DisplayPhoto left, DisplayPhoto right, int width, int height)
    {
        double scale = Math.Min(1, Math.Sqrt(5242880d / ((double)width * height)));
        int w = Math.Max(8,(int)(width*scale)), h = Math.Max(8,(int)(height*scale));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0,0,w,h));
            void Draw(BitmapSource image, int start, int end)
            {
                double zoom = Math.Max((end-start)/(double)image.PixelWidth, h/(double)image.PixelHeight);
                double x = image.PixelWidth*zoom, y = image.PixelHeight*zoom;
                dc.PushClip(new RectangleGeometry(new Rect(start,0,end-start,h)));
                dc.DrawImage(image, new Rect((start+end-x)/2,(h-y)/2,x,y));
                dc.Pop();
            }
            Draw(left.Bitmap,0,w/2-1);
            Draw(right.Bitmap,w/2+1,w);
        }
        var result = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return new(left.Item,result,false,right.Item);
    }
}

internal sealed class CaptureDates(LocalStorage storage)
{
    private string FileName => Path.Combine(storage.Root,"capture-dates.jsonl");
    private readonly Dictionary<string,DateTimeOffset> dates = [];
    private bool loaded;
    internal PhotoItem Enrich(PhotoItem item)
    {
        if (!loaded)
        {
            loaded = true;
            try
            {
                if (File.Exists(FileName))
                    foreach (string line in File.ReadLines(FileName))
                    {
                        try
                        {
                            var entry = JsonSerializer.Deserialize<KeyValuePair<string,DateTimeOffset>>(line);
                            if (entry.Key != null) dates[entry.Key] = entry.Value;
                        }
                        catch (JsonException) { }
                    }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            { storage.Log("Indice date foto", e); }
        }
        if (item.TakenAt == null && dates.TryGetValue(item.CacheKey, out var date))
            return item with { TakenAt = date, PhotoDate = date };
        return item;
    }
    internal void Remember(PhotoItem item)
    {
        if (item.TakenAt is not {} date || !dates.TryAdd(item.CacheKey,date)) return;
        try
        {
            Directory.CreateDirectory(storage.Root);
            File.AppendAllText(FileName,JsonSerializer.Serialize(
                new KeyValuePair<string,DateTimeOffset>(item.CacheKey,date))+Environment.NewLine);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { storage.Log("Salvataggio date foto",e); }
    }
}
