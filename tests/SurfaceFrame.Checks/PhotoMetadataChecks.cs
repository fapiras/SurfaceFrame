using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SurfaceFrame;

internal static class PhotoMetadataChecks
{
    internal static void Run()
    {
        var item = new PhotoItem("d", "i", "test.jpg", "1", 1, 10, 10, 1);
        var metadata = new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/exif/{ushort=36867}", "2020:03:04 12:34:56");
        var encoder = new JpegBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(1,1,96,96,PixelFormats.Bgr24,null,new byte[3],3), null, metadata, null));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;
        var result = PhotoMetadata.Read(stream, item);
        if (result.TakenAt is not { Year: 2020, Month: 3, Day: 4 } || stream.Position != 0)
            throw new System.InvalidOperationException("Metadati EXIF o posizione stream errati");
        var same = result with { ItemId = "second", Album = "Roma" };
        var first = result with { Album = "Roma" };
        var trip = same with { TakenAt = same.TakenAt!.Value.AddDays(3) };
        if (PhotoPairing.Score(first,same) >= PhotoPairing.Score(first,trip) ||
            PhotoPairing.Score(first,trip) >= 100 || PhotoPairing.Score(first,trip with { Album = "Bari" }) < 100 ||
            PhotoPairing.Score(first,first) < 100 || !PhotoPairing.Today(first,new DateTime(2026,3,4)) ||
            PhotoPairing.Today(first,new DateTime(2020,3,4))) throw new Exception("Abbinamento o anniversario errato");
        BitmapSource Solid(byte shade) => BitmapSource.Create(2,4,96,96,PixelFormats.Gray8,null,Enumerable.Repeat(shade,8).ToArray(),2);
        var pair = PhotoPairing.Compose(new(first,Solid(255)),new(same,Solid(0)),100,60);
        byte[] pixels = new byte[100*60*4];
        pair.Bitmap.CopyPixels(pixels,400,0);
        if (pixels[20*4] < 240 || pixels[80*4] > 15 || pair.Partner != same || !pair.Bitmap.IsFrozen)
            throw new Exception("Composizione errata");
        var settings = new FrameSettings { OnlyStars = true };
        settings.Stars.Add(first.Key);
        if (!settings.Allows(first) || settings.Allows(same)) throw new Exception("Preferiti");
        settings.Hidden.Add(first.Key);
        if (settings.Allows(first)) throw new Exception("Esclusione");
        if (!NearbyCity.Label("39.2238, 9.1217").Contains("Cagliari") || NearbyCity.Label("0, 0") != "0, 0")
            throw new Exception("Località vicina");
        Console.WriteLine("OK: EXIF, ricordi, viaggio, composizione pixel, preferiti, esclusioni, località.");
        using var bad = new MemoryStream(new byte[] { 1,2,3 });
        if (PhotoMetadata.Read(bad, item) != item || bad.Position != 0)
            throw new System.InvalidOperationException("File non valido");
    }
}
