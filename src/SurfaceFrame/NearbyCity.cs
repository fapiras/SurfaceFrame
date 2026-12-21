using System.Globalization;
using System.Text;

namespace SurfaceFrame;

// GeoNames cities5000, CC BY 4.0. Latitude-sorted records followed by UTF-8 names.
internal static class NearbyCity
{
    private static readonly Lazy<byte[]> Index = new(() =>
    {
        using var stream = typeof(NearbyCity).Assembly.GetManifestResourceStream("Cities.bin")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    });

    internal static string Label(string gps)
    {
        var parts = gps.Split(',');
        if (parts.Length != 2 || !double.TryParse(parts[0],CultureInfo.InvariantCulture,out double lat) ||
            !double.TryParse(parts[1],CultureInfo.InvariantCulture,out double lon)) return gps;
        var data = Index.Value;
        int n = BitConverter.ToInt32(data), lo = 0, hi = n, match = -1;
        double best = Math.Pow(20 / 111.2,2), cos = Math.Cos(lat*Math.PI/180);
        while (lo < hi)
        {
            int mid = (lo+hi)/2;
            if (BitConverter.ToSingle(data,4+12*mid) < lat-.18) lo = mid+1; else hi = mid;
        }
        for (int i=lo; i<n; i++)
        {
            int offset = 4+12*i;
            double dy = BitConverter.ToSingle(data,offset)-lat;
            if (dy > .18) break;
            double dx = Math.IEEERemainder(BitConverter.ToSingle(data,offset+4)-lon,360)*cos;
            if (dx*dx + dy*dy >= best) continue;
            best = dx*dx+dy*dy;
            match = 4+12*n+BitConverter.ToInt32(data,offset+8);
        }
        return match < 0 ? gps : "≈ " + Encoding.UTF8.GetString(data,match,Array.IndexOf(data,(byte)0,match)-match);
    }
}
