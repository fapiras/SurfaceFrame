using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SurfaceFrame;

internal static class BridgeChecks
{
    internal static void Run()
    {
        if (new FrameSettings().RemoteControl ||
            FrameBridge.Endpoint(new Uri("https://example.org:8443/path")).AbsoluteUri!="wss://example.org:8443/api/websocket")
            throw new Exception("Opt-in o URL");
        var picture=BitmapSource.Create(1200,600,96,96,PixelFormats.Bgr24,null,new byte[1200*600*3],3600);
        picture.Freeze();
        Test(picture).GetAwaiter().GetResult();
        Console.WriteLine("WebSocket HA, JPEG, comando e stato verificati.");
    }

    private static async Task Test(BitmapSource picture)
    {
        using var limit=new CancellationTokenSource(10000);
        var ct=limit.Token;
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        using var client=new TcpClient();
        await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint,ct);
        using var peer=await listener.AcceptTcpClientAsync(ct);
        using var app=WebSocket.CreateFromStream(client.GetStream(),false,null,TimeSpan.FromSeconds(30));
        using var server=WebSocket.CreateFromStream(peer.GetStream(),true,null,TimeSpan.FromSeconds(30));
        async Task Send(object data) => await server.SendAsync(JsonSerializer.SerializeToUtf8Bytes(data).AsMemory(),WebSocketMessageType.Text,true,ct);
        async Task<JsonElement> Read(string type)
        {
            var bytes=new byte[50000];
            int n=0;
            while(true)
            {
                var chunk=await server.ReceiveAsync(bytes.AsMemory(n),ct);
                n+=chunk.Count;
                if(chunk.EndOfMessage) break;
            }
            var msg=JsonSerializer.Deserialize<JsonElement>(bytes.AsSpan(0,n));
            if(msg.GetProperty("type").GetString()!=type) throw new Exception(type);
            return msg;
        }
        var auth=FrameBridge.Authenticate(app,"mock",ct);
        await Send(new { type="auth_required" });
        await Read("auth");
        await Send(new { type="auth_ok" });
        await Read("surface_frame/subscribe");
        await Send(new { type="result",id=1,success=true });
        await auth;
        bool paused=false;
        var bridge=new FrameBridge(()=>new(new { paused },picture,null),e=>paused=e.GetProperty("value").GetBoolean(),_=>{});
        var run=bridge.Exchange(app,ct);
        await Read("surface_frame/state");
        var photo=await Read("surface_frame/image");
        using var stream=new MemoryStream(Convert.FromBase64String(photo.GetProperty("jpeg").GetString()!));
        var jpeg=new JpegBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        if(jpeg.Frames[0].PixelWidth!=800 || jpeg.Frames[0].PixelHeight!=400) throw new Exception("JPEG");
        if((await Read("surface_frame/image")).GetProperty("jpeg").GetString()!="") throw new Exception("Cover");
        await Send(new { type="event",id=1,@event=new { command="pause",value=true } });
        if(!(await Read("surface_frame/state")).GetProperty("data").GetProperty("paused").GetBoolean()) throw new Exception("Pausa");
        limit.Cancel();
        try { await run; } catch(OperationCanceledException) { }
    }
}
