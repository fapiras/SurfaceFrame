using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media.Imaging;

namespace SurfaceFrame;

public partial class MainWindow
{
    private const int PauseFeature = 1;
    private const int PreviousFeature = 16;
    private const int NextFeature = 32;
    private const int PlayFeature = 16384;
    private const string BoseEntity = "media_player.soggiorno_bose_soundbar";
    private readonly HttpClient boseClient = new(new HttpClientHandler
        { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(6), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
    private sealed record BoseConnection(string Origin, string Token);
    internal sealed record BoseTrack(string Title, string Artist, string Album, string Picture, bool Paused, int Features);
    private BoseConnection? boseConnection;
    private BoseTrack? boseTrack;
    private string? boseCoverPath;
    private bool bosePolling;
    private bool boseCommandPending;
    private DateTime boseDue;

    private void UpdateBose(DateTime now)
    {
        var connection = settings.ShowBosePlayer && settings.DashboardUri is { } uri &&
            !string.IsNullOrEmpty(settings.WeatherTokenProtected)
            ? new BoseConnection(uri.GetLeftPart(UriPartial.Authority), settings.WeatherTokenProtected) : null;
        if (connection != boseConnection)
        {
            boseConnection = connection;
            boseTrack = null;
            boseDue = DateTime.MinValue;
            boseCoverPath = null;
            BoseCover.Source = null;
            BoseCover.Visibility = Visibility.Collapsed;
            BoseCommandStatus.Text = "";
        }

        bool visible = mode == Mode.Frame && current is not null && NightBlack.Visibility != Visibility.Visible;
        BosePanel.Visibility = visible && boseTrack is not null ? Visibility.Visible : Visibility.Collapsed;
        if (visible && connection is not null && !bosePolling && !boseCommandPending && now >= boseDue)
            _ = PollBoseAsync(connection);
    }

    private async Task PollBoseAsync(BoseConnection connection)
    {
        bosePolling = true;
        try
        {
            using var request = BoseRequest(connection, HttpMethod.Get, new Uri(new Uri(connection.Origin), "/api/states/" + BoseEntity));
            using var response = await boseClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (closed || connection != boseConnection)
                return;

            boseTrack = ReadBoseTrack(json.RootElement);
            if (boseTrack is { } track)
            {
                BoseTitle.Text = track.Title;
                BoseDetails.Text = string.Join(" · ", new[] { track.Artist, track.Album }.Where(x => x.Length > 0));
                BoseToggle.Content = track.Paused ? "▶" : "⏸";
                AutomationProperties.SetName(BoseToggle, track.Paused ? "Riprendi" : "Pausa");
                BosePrevious.IsEnabled = (track.Features & PreviousFeature) != 0;
                BoseNext.IsEnabled = (track.Features & NextFeature) != 0;
                BoseToggle.IsEnabled = (track.Features & (track.Paused ? PlayFeature : PauseFeature)) != 0;
                await SetBoseCoverAsync(connection, track.Picture);
            }
            else
                BoseCommandStatus.Text = "";
        }
        catch (Exception error) when (IsBoseRequestError(error))
        {
            if (connection == boseConnection)
                boseTrack = null;
        }
        finally
        {
            boseDue = DateTime.UtcNow.AddSeconds(3);
            bosePolling = false;
        }
    }

    internal static BoseTrack? ReadBoseTrack(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("attributes", out var attributes) ||
            attributes.ValueKind != JsonValueKind.Object)
            return null;
        string state = BoseText(root, "state");
        string title = BoseText(attributes, "media_title");
        string artist = BoseText(attributes, "media_artist");
        string kind = BoseText(attributes, "media_content_type").ToLowerInvariant();
        if (state is not ("playing" or "paused") || title.Length == 0 ||
            (kind is "video" or "tvshow" or "movie" or "channel" && artist.Length == 0))
            return null;
        int features = attributes.TryGetProperty("supported_features", out var flag) &&
            flag.ValueKind == JsonValueKind.Number && flag.TryGetInt32(out int parsed) ? parsed : 0;
        return new(title, artist, BoseText(attributes, "media_album_name"),
            BoseText(attributes, "entity_picture"), state == "paused", features);
    }

    private static string BoseText(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!.Trim() : "";

    private async Task SetBoseCoverAsync(BoseConnection connection, string path)
    {
        if (path == boseCoverPath)
            return;
        boseCoverPath = path;
        BoseCover.Source = null;
        BoseCover.Visibility = Visibility.Collapsed;
        var origin = new Uri(connection.Origin);
        if (!Uri.TryCreate(origin, path, out var cover) || cover.GetLeftPart(UriPartial.Authority) != connection.Origin ||
            !cover.AbsolutePath.StartsWith("/api/media_player_proxy/", StringComparison.Ordinal))
            return;

        try
        {
            using var request = BoseRequest(connection, HttpMethod.Get, cover);
            using var response = await boseClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync();
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.DecodePixelWidth = 128;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            if (!closed && connection == boseConnection)
            {
                BoseCover.Source = bitmap;
                BoseCover.Visibility = Visibility.Visible;
            }
        }
        catch (Exception error) when (IsBoseRequestError(error) || error is NotSupportedException)
        {
            // Track information and playback controls remain available without artwork.
        }
    }

    private static bool IsBoseRequestError(Exception error) => error is HttpRequestException or
        OperationCanceledException or CryptographicException or JsonException or IOException or
        FormatException or InvalidOperationException;

    private static HttpRequestMessage BoseRequest(BoseConnection connection, HttpMethod method, Uri uri)
    {
        string token = WeatherSource.ReadToken(connection.Origin, connection.Token);
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task SendBoseCommandAsync(string action)
    {
        if (boseConnection is not { } connection || boseCommandPending)
            return;
        boseCommandPending = true;
        BoseCommandStatus.Text = "";
        try
        {
            using var request = BoseRequest(connection, HttpMethod.Post,
                new Uri(new Uri(connection.Origin), "/api/services/media_player/" + action));
            request.Content = JsonContent.Create(new { entity_id = BoseEntity });
            using var response = await boseClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }
        catch (Exception error) when (IsBoseRequestError(error))
        {
            if (!closed && connection == boseConnection)
                BoseCommandStatus.Text = "Comando Bose non riuscito.";
        }
        finally
        {
            boseCommandPending = false;
            boseDue = DateTime.MinValue;
        }
    }

    private async void BosePrevious_Click(object sender, RoutedEventArgs e) => await SendBoseCommandAsync("media_previous_track");
    private async void BoseNext_Click(object sender, RoutedEventArgs e) => await SendBoseCommandAsync("media_next_track");
    private async void BoseToggle_Click(object sender, RoutedEventArgs e) =>
        await SendBoseCommandAsync(boseTrack?.Paused == true ? "media_play" : "media_pause");
}
