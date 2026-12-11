using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SurfaceFrame;

internal sealed record WeatherSource(string Origin, string Entity, string ProtectedToken)
{
    internal Uri Endpoint => new(new Uri(Origin), Entity.Length == 0 ? "/api/states" : "/api/states/" + Entity);

    internal static WeatherSource? From(FrameSettings settings) =>
        settings.WeatherVisible && settings.DashboardUri is { } uri &&
        (settings.WeatherEntity.Length == 0 || IsWeatherEntity(settings.WeatherEntity)) && !string.IsNullOrEmpty(settings.WeatherTokenProtected)
            ? new(uri.GetLeftPart(UriPartial.Authority), settings.WeatherEntity, settings.WeatherTokenProtected)
            : null;

    internal static bool IsWeatherEntity(string value) =>
        Regex.IsMatch(value, @"\Aweather\.[a-z0-9_]+\z", RegexOptions.CultureInvariant);

    internal static string ProtectToken(Uri uri, string token)
    {
        if (token.Length > 4096 || token.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
            throw new ArgumentException("Incolla il token di accesso a lunga durata di Home Assistant.");
        try
        {
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token),
                Entropy(uri.GetLeftPart(UriPartial.Authority)), DataProtectionScope.CurrentUser));
        }
        catch (CryptographicException)
        {
            throw new ArgumentException("Windows non è riuscito a proteggere il token meteo.");
        }
    }

    internal string ReadToken() => ReadToken(Origin, ProtectedToken);

    internal static string ReadToken(string origin, string protectedToken) => Encoding.UTF8.GetString(
        ProtectedData.Unprotect(Convert.FromBase64String(protectedToken), Entropy(origin), DataProtectionScope.CurrentUser));

    private static byte[] Entropy(string origin) => Encoding.UTF8.GetBytes("SurfaceFrame Weather " + origin);
}

internal sealed record WeatherReading(string Condition, double Temperature, string Unit)
{
    internal string Label => $"{Temperature.ToString("0.#", CultureInfo.CurrentCulture)} {Unit}";

    internal (string Icon, string Description) Appearance => Condition switch
    {
        "sunny" => ("☀", "Sole"),
        "clear-night" => ("☾", "Sereno"),
        "partlycloudy" => ("⛅", "Parzialmente nuvoloso"),
        "cloudy" => ("☁", "Nuvoloso"),
        "rainy" or "pouring" => ("☔", "Pioggia"),
        "snowy" or "snowy-rainy" or "hail" => ("❄", "Precipitazioni gelate"),
        "lightning" or "lightning-rainy" => ("ϟ", "Temporale"),
        "fog" => ("≋", "Nebbia"),
        "windy" or "windy-variant" => ("≋", "Vento"),
        _ => ("", "Temperatura esterna")
    };

    internal static WeatherReading? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Parse(document.RootElement);
    }

    private static WeatherReading? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("state", out var state) || state.ValueKind != JsonValueKind.String ||
            state.GetString() is not { Length: > 0 } condition || condition is "unavailable" or "unknown" ||
            !root.TryGetProperty("attributes", out var attrs) || attrs.ValueKind != JsonValueKind.Object ||
            !attrs.TryGetProperty("temperature", out var temp) || temp.ValueKind != JsonValueKind.Number ||
            !temp.TryGetDouble(out double number) || !double.IsFinite(number) ||
            !attrs.TryGetProperty("temperature_unit", out var unit) || unit.ValueKind != JsonValueKind.String ||
            unit.GetString() is not ("°C" or "°F" or "K"))
            return null;

        return new(condition, number, unit.GetString()!);
    }

    internal static (WeatherReading? Reading, string Status) Discover(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new JsonException();

        var entities = new List<(string Id, WeatherReading? Reading)>();
        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("entity_id", out var id) &&
                id.ValueKind == JsonValueKind.String && id.GetString() is { } entity && WeatherSource.IsWeatherEntity(entity))
                entities.Add((entity, Parse(item)));
        }

        if (entities.Count == 0)
            return (null, "Home Assistant non espone entità weather.*.");
        if (entities.Count > 1)
            return (null, "Scegli un’entità meteo: " + string.Join(", ", entities.Select(item => item.Id).Take(8)));

        var (name, reading) = entities[0];
        return (reading, reading is null ? $"Dati meteo non disponibili per {name}." : $"Meteo collegato: {name}.");
    }
}

internal sealed class FrameWeather : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false,
        UseProxy = false }) { Timeout = TimeSpan.FromSeconds(8), MaxResponseContentBufferSize = 8 * 1024 * 1024 };

    internal async Task<(WeatherReading? Reading, string Status)> ReadAsync(WeatherSource source)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, source.Endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", source.ReadToken());
            using var response = await client.SendAsync(request);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return (null, "Home Assistant ha rifiutato il token meteo.");
            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, "Entità meteo non trovata in Home Assistant.");
            if ((int)response.StatusCode is >= 300 and < 400)
                return (null, "Home Assistant reindirizza la richiesta. Usa l’indirizzo finale della dashboard.");
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            if (source.Entity.Length == 0)
                return WeatherReading.Discover(json);

            var reading = WeatherReading.Parse(json);
            return (reading, reading is null ? $"Dati meteo non disponibili per {source.Entity}." : $"Meteo collegato: {source.Entity}.");
        }
        catch (Exception error) when (error is CryptographicException or FormatException)
        {
            return (null, "Reinserisci il token meteo per questo indirizzo Home Assistant.");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or
            InvalidOperationException or IOException)
        {
            return (null, "Impossibile leggere il meteo. Controlla l’indirizzo e la connessione a Home Assistant.");
        }
    }

    public void Dispose() => client.Dispose();
}
