// File: src/RemoteKeys/Server/WebSocketEndpoint.cs
using System.Net;
using RemoteKeys.Auth;
using RemoteKeys.Input;

namespace RemoteKeys.Server;

public static class WebSocketEndpoint
{
    public static void Map(WebApplication app, InputQueue queue, PairingService pairing)
    {
        var stopping = app.Lifetime.ApplicationStopping;
        var registry = new SessionRegistry();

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

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
            var session = new ClientSession(socket, queue, pairing, registry);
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
        await old.KickAsync();
        // 古い接続の解放が待ち行列に入るまで待ってから、新しい接続の入力を受け付ける
        try
        {
            await old.Completion.WaitAsync(ReleaseWait);
        }
        catch (TimeoutException)
        {
        }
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
}