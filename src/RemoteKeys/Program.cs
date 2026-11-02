// File: src/RemoteKeys/Program.cs
using RemoteKeys.Auth;
using RemoteKeys.Input;
using RemoteKeys.Server;
using RemoteKeys.Settings;

namespace RemoteKeys;

public static class Program
{
    private const int Port = 8765;

    public static void Main(string[] args)
    {
        var queue = new InputQueue();
        var settings = AppSettings.Load();
        var pairing = new PairingService(settings);

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls($"http://0.0.0.0:{Port}");

        var app = builder.Build();
        app.UseWebSockets();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        WebSocketEndpoint.Map(app, queue, pairing);

        app.Lifetime.ApplicationStarted.Register(() => PairingConsole.Start(pairing, Port));
        app.Run();

        // 終了時：切断で積まれた解放を実行し終えてから終わる
        queue.CompleteAndWait(TimeSpan.FromSeconds(2));
    }
}