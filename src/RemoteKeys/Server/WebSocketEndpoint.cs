// File: src/RemoteKeys/Server/WebSocketEndpoint.cs
using System.Net;
using RemoteKeys.Auth;
using RemoteKeys.Input;
using RemoteKeys.Settings;

namespace RemoteKeys.Server;

internal static class WebSocketEndpoint
{
    public static void Map(
        WebApplication app, InputQueue queue, PairingService pairing, SessionRegistry registry, AppSettings settings)
    {
        var stopping = app.Lifetime.ApplicationStopping;

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            // 接続元とOriginの確認（仕様9章）
            var remote = context.Connection.RemoteIpAddress;
            if (!AddressRules.IsAllowedClient(remote))
            {
                Console.WriteLine($"Rejected: address {remote}");
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            if (!IsOwnOrigin(context))
            {
                Console.WriteLine($"Rejected: origin from {remote}");
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            // 登録した端末の名前（ブラウザ名）に使う
            var userAgent = context.Request.Headers.UserAgent.ToString();

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
            var session = new ClientSession(socket, queue, pairing, registry, settings, userAgent);
            await session.RunAsync(cts.Token);
        });
    }

    // Originが、接続を受けたこのPCのアドレスとポートと一致すること
    private static bool IsOwnOrigin(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttp)
        {
            return false;
        }
        if (!IPAddress.TryParse(uri.Host, out var host))
        {
            return false;
        }

        var local = context.Connection.LocalIpAddress;
        if (local is null)
        {
            return false;
        }
        if (local.IsIPv4MappedToIPv6)
        {
            local = local.MapToIPv4();
        }
        return host.Equals(local) && uri.Port == context.Connection.LocalPort;
    }
}

// 操作できる接続は同時に1つだけ。新しい接続が認証されたら、古い接続を切って解放する（仕様7.4）
internal sealed class SessionRegistry
{
    private static readonly TimeSpan ReleaseWait = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private ClientSession? _current;

    // 接続中の端末（トレイのメニューに表示する）。なければ null
    public DeviceInfo? CurrentDevice
    {
        get
        {
            lock (_lock)
            {
                return _current?.Device;
            }
        }
    }

    public async Task ActivateAsync(ClientSession session)
    {
        ClientSession? old;
        lock (_lock)
        {
            old = _current;
            _current = session;
        }
        if (old is null)
        {
            return;
        }

        Console.WriteLine("Replaced previous connection");
        await old.KickAsync("replaced");
        // 古い接続の解放が待ち行列に入るまで待ってから、新しい接続の入力を受け付ける
        try
        {
            await old.Completion.WaitAsync(ReleaseWait);
        }
        catch (TimeoutException)
        {
        }
    }

    // トレイからの切断。スマホは自動の再接続を止め、画面がもう一度表示されたときに再開する
    public Task DisconnectCurrentAsync()
    {
        return KickCurrentAsync(null, "disconnected", "Disconnected from tray");
    }

    // 登録を消した端末がつながっていたら切る。スマホは持っているトークンを消して「未登録」になる
    public Task DisconnectDeviceAsync(string hash)
    {
        return KickCurrentAsync(hash, "unauthorized", "Disconnected removed device");
    }

    public void Remove(ClientSession session)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_current, session))
            {
                _current = null;
            }
        }
    }

    private async Task KickCurrentAsync(string? hash, string message, string log)
    {
        ClientSession? target;
        lock (_lock)
        {
            target = _current;
        }
        if (target is null || (hash is not null && target.Device?.Hash != hash))
        {
            return;
        }
        Console.WriteLine(log);
        await target.KickAsync(message);
    }
}