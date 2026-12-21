using System.Globalization;
using System.Windows.Media.Imaging;

namespace SurfaceFrame;

internal static class PhotoMetadata
{
    internal static string? GraphPlace(System.Text.Json.JsonElement location)
    {
        if (location.ValueKind == System.Text.Json.JsonValueKind.Object &&
            location.TryGetProperty("latitude",out var a) && a.ValueKind == System.Text.Json.JsonValueKind.Number &&
            location.TryGetProperty("longitude",out var b) && b.ValueKind == System.Text.Json.JsonValueKind.Number &&
            a.TryGetDouble(out var lat) && b.TryGetDouble(out var lon))
            return string.Create(CultureInfo.InvariantCulture,$"{lat:F4}, {lon:F4}");
        return null;
    }

    internal static PhotoItem Read(Stream input, PhotoItem item)
    {
        if (!input.CanSeek) return item;
        long position = input.Position;
        try
        {
            var decoder = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if (decoder.Frames.Count == 0 || decoder.Frames[0].Metadata is not BitmapMetadata metadata) return item;
            string? date = Query(metadata, "/app1/ifd/exif/{ushort=36867}") as string;
            DateTimeOffset? captured = item.TakenAt;
            if (captured is null && DateTime.TryParseExact(date?.TrimEnd('\0'), "yyyy:MM:dd HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
                captured = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
            string? place = item.Place;
            var lat = Coordinate(metadata, 2, 1);
            var lon = Coordinate(metadata, 4, 3);
            if (place is null && lat is not null && lon is not null)
                place = string.Create(CultureInfo.InvariantCulture, $"{lat:F4}, {lon:F4}");
            return item with { TakenAt = captured, Place = place, PhotoDate = captured ?? item.PhotoDate };
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or IOException or ArgumentException or FormatException or OverflowException or System.Runtime.InteropServices.COMException)
        { return item; }
        finally { input.Position = position; }
    }

    private static object? Query(BitmapMetadata metadata, string path)
    {
        try { return metadata.GetQuery(path); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or InvalidOperationException) { return null; }
    }

    private static double? Coordinate(BitmapMetadata metadata, int index, int refIndex)
    {
        var values = Query(metadata, $"/app1/ifd/gps/{{ushort={index}}}") as ulong[];
        string? reference = Query(metadata, $"/app1/ifd/gps/{{ushort={refIndex}}}") as string;
        if (values is not { Length: >= 3 } || string.IsNullOrEmpty(reference)) return null;
        static double Rational(ulong x) => (uint)(x >> 32) == 0 ? double.NaN : (double)(uint)x / (uint)(x >> 32);
        double value = Rational(values[0]) + Rational(values[1]) / 60 + Rational(values[2]) / 3600;
        if (!double.IsFinite(value) || value > (index == 2 ? 90 : 180)) return null;
        return reference[0] is 'S' or 'W' ? -value : value;
    }
}
