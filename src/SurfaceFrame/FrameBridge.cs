using System.Net.WebSockets;
using System.Text.Json;
using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace SurfaceFrame;

internal sealed record BridgeSnapshot(object Data, BitmapSource? Photo, BitmapSource? Cover);

internal sealed class FrameBridge(Func<BridgeSnapshot> snapshot, Action<JsonElement> command, Action<string> status)
{
    internal static Uri Endpoint(Uri dashboard) => new UriBuilder(dashboard.Scheme == "https" ? "wss" : "ws",
        dashboard.Host, dashboard.Port, "/api/websocket").Uri;

    internal async Task RunAsync(Uri endpoint, Func<string> token, CancellationToken stop)
    {
        int delay = 3;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                status("Connessione a Home Assistant…");
                using var socket = new ClientWebSocket();
                socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(12);
                using var handshake = CancellationTokenSource.CreateLinkedTokenSource(stop);
                handshake.CancelAfter(TimeSpan.FromSeconds(15));
                using var transport = new System.Net.Http.HttpMessageInvoker(new System.Net.Http.SocketsHttpHandler { AllowAutoRedirect=false });
                await socket.ConnectAsync(endpoint, transport, handshake.Token);
                await Authenticate(socket, token(), handshake.Token);
                status("Connesso · controllo remoto attivo");
                delay = 3;
                await Exchange(socket, stop);
            }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                status(ex is InvalidDataException ? ex.Message : "Collegamento interrotto · " + ex.GetType().Name);
            }
            catch (Exception) when (stop.IsCancellationRequested) { return; }
            await Task.Delay(TimeSpan.FromSeconds(delay),stop);
            delay = Math.Min(60,delay*2);
        }
    }

    private static async Task Send(WebSocket ws, object data, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
        await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(data).AsMemory(),WebSocketMessageType.Text,true,limit.Token);
    }

    private static async Task<JsonElement> Read(WebSocket ws,CancellationToken ct)
    {
        var buffer = new byte[16384];
        int n = 0;
        while (true)
        {
            var part = await ws.ReceiveAsync(buffer.AsMemory(n),ct);
            if (part.MessageType != WebSocketMessageType.Text) throw new IOException();
            n += part.Count;
            if (part.EndOfMessage) return JsonSerializer.Deserialize<JsonElement>(buffer.AsSpan(0,n));
            if (n == buffer.Length) throw new IOException();
        }
    }

    internal static async Task Authenticate(WebSocket ws,string token,CancellationToken ct)
    {
        if ((await Read(ws,ct)).GetProperty("type").GetString() != "auth_required") throw new IOException();
        await Send(ws,new { type="auth", access_token=token },ct);
        if ((await Read(ws,ct)).GetProperty("type").GetString() != "auth_ok")
            throw new InvalidDataException("Token Home Assistant rifiutato.");
        await Send(ws,new { id=1,type="surface_frame/subscribe" },ct);
        var result = await Read(ws,ct);
        if (result.GetProperty("type").GetString() != "result" || result.GetProperty("id").GetInt32()!=1 ||
            !result.GetProperty("success").GetBoolean())
            throw new InvalidDataException("Verifica integrazione Surface Frame, account amministratore e connessioni attive.");
    }

    internal async Task Exchange(WebSocket ws, CancellationToken ct)
    {
        int id = 1;
        string? last = null;
        WeakReference<BitmapSource>? photo = null, cover = null;
        bool first = true;
        var due = DateTime.MinValue;
        var heartbeat = DateTime.MinValue;
        var incoming = Read(ws,ct);
        var lastAck = Environment.TickCount64;
        while (!ct.IsCancellationRequested)
        {
            if (Environment.TickCount64-lastAck > 45000) throw new TimeoutException();
            if (DateTime.UtcNow >= due)
            {
                var state = snapshot();
                string json = JsonSerializer.Serialize(state.Data);
                if (json != last || DateTime.UtcNow >= heartbeat)
                {
                    await Send(ws,new { id=++id,type="surface_frame/state",data=state.Data },ct);
                    heartbeat = DateTime.UtcNow.AddSeconds(15);
                    last = json;
                }
                async Task<WeakReference<BitmapSource>?> Image(string kind, BitmapSource? source, WeakReference<BitmapSource>? old)
                {
                    if (!first && source == null && old == null) return null;
                    if (source != null && old != null && old.TryGetTarget(out var existing) && existing == source) return old;
                    string jpeg = source == null ? "" : Encode(source);
                    await Send(ws,new { id=++id,type="surface_frame/image",kind,jpeg },ct);
                    return source == null ? null : new WeakReference<BitmapSource>(source);
                }
                photo = await Image("photo",state.Photo,photo);
                cover = await Image("cover",state.Cover,cover);
                first = false;
                due = DateTime.UtcNow.AddSeconds(2);
            }
            if (await Task.WhenAny(incoming,Task.Delay(500,ct)) != incoming) continue;
            var msg = await incoming;
            incoming = Read(ws,ct);
            string? type = msg.GetProperty("type").GetString();
            if (type == "result")
            {
                if (!msg.GetProperty("success").GetBoolean())
                    throw new InvalidDataException("Home Assistant ha rifiutato lo stato o l’anteprima. Verifica le versioni.");
                lastAck = Environment.TickCount64;
            }
            if (type == "event" && msg.GetProperty("id").GetInt32()==1)
            {
                command(msg.GetProperty("event"));
                due = DateTime.MinValue;
            }
        }
    }

    internal static string Encode(BitmapSource image)
    {
        double scale = Math.Min(1,800d/Math.Max(image.PixelWidth,image.PixelHeight));
        BitmapSource reduced = scale < 1 ? new TransformedBitmap(image,new ScaleTransform(scale,scale)) : image;
        var jpeg = new JpegBitmapEncoder { QualityLevel=76 };
        jpeg.Frames.Add(BitmapFrame.Create(reduced,null,null,null));
        using var output = new MemoryStream();
        jpeg.Save(output);
        return Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
    }
}
