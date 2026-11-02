// File: src/RemoteKeys/Server/WebSocketEndpoint.cs
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RemoteKeys.Input;

namespace RemoteKeys.Server;

public static class WebSocketEndpoint
{
    public static void Map(WebApplication app, InputQueue queue)
    {
        var stopping = app.Lifetime.ApplicationStopping;

        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);
            var session = new ClientSession(socket, queue);
            await session.RunAsync(cts.Token);
        });
    }
}

internal sealed class ClientSession
{
    private const int MaxMessageBytes = 4096;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan NumLockPollInterval = TimeSpan.FromMilliseconds(200);

    private readonly WebSocket _socket;
    private readonly InputQueue _queue;
    private readonly InputState _state;
    private readonly byte[] _buffer = new byte[MaxMessageBytes];
    // WebSocketは同時に2つ送れないため、送信を1件ずつにする
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private long _lastSeq;

    public ClientSession(WebSocket socket, InputQueue queue)
    {
        _socket = socket;
        _queue = queue;
        _state = new InputState(queue);
    }

    public async Task RunAsync(CancellationToken token)
    {
        Console.WriteLine("Connected");
        using var watchCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        // ステップ5で認証を入れたら、認証が済んでから始める
        var watch = WatchNumLockAsync(watchCts.Token);
        try
        {
            while (_socket.State == WebSocketState.Open)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
                idle.CancelAfter(IdleTimeout);

                var text = await ReceiveTextAsync(idle.Token);
                if (text is null)
                {
                    break;
                }

                await HandleMessageAsync(text);
            }
        }
        catch (OperationCanceledException)
        {
            // 3秒間受信なし、またはアプリの終了
        }
        catch (WebSocketException)
        {
            // 回線の切断
        }
        finally
        {
            watchCts.Cancel();
            _queue.Enqueue(() =>
            {
                _state.ReleaseAll();
                _state.Dispose();
            });
            _socket.Abort();
            await watch;
            Console.WriteLine("Disconnected");
        }
    }

    // PCのNumLockの状態を調べ、接続した直後と、変わったときにスマホへ知らせる
    private async Task WatchNumLockAsync(CancellationToken token)
    {
        bool? last = null;
        try
        {
            while (!token.IsCancellationRequested && _socket.State == WebSocketState.Open)
            {
                var on = Console.NumberLock;
                if (on != last)
                {
                    await SendAsync(new { type = "numlock", on });
                    last = on;
                }
                await Task.Delay(NumLockPollInterval, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private async Task<string?> ReceiveTextAsync(CancellationToken token)
    {
        var count = 0;
        while (true)
        {
            if (count >= _buffer.Length)
            {
                return null;
            }

            var segment = new ArraySegment<byte>(_buffer, count, _buffer.Length - count);
            var result = await _socket.ReceiveAsync(segment, token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            count += result.Count;
            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(_buffer, 0, count);
            }
        }
    }

    private async Task HandleMessageAsync(string text)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            await SendErrorAsync("invalid json");
            return;
        }

        using (doc)
        {
            var root = doc.RootElement;
            switch (GetString(root, "type"))
            {
                case "ping":
                    await SendAsync(new { type = "pong", t = GetLong(root, "t") ?? 0 });
                    break;
                case "key":
                    await HandleKeyAsync(root);
                    break;
                case "hold":
                    await HandleHoldAsync(root);
                    break;
                case "releaseAll":
                    if (AcceptSeq(root))
                    {
                        _queue.Enqueue(_state.ReleaseAll);
                    }
                    break;
                default:
                    await SendErrorAsync("unknown type");
                    break;
            }
        }
    }

    private async Task HandleKeyAsync(JsonElement root)
    {
        var keyId = GetString(root, "key");
        var action = GetString(root, "action");

        if (keyId is null || !KeyMap.Contains(keyId))
        {
            await SendErrorAsync("unknown key");
            return;
        }

        if (action != "down" && action != "up")
        {
            await SendErrorAsync("invalid action");
            return;
        }

        if (!AcceptSeq(root))
        {
            return;
        }

        if (action == "down")
        {
            _queue.Enqueue(() => _state.KeyDown(keyId));
        }
        else
        {
            _queue.Enqueue(() => _state.KeyUp(keyId));
        }
    }

    // hold には seq を付けない（仕様6.2）
    private async Task HandleHoldAsync(JsonElement root)
    {
        var keyId = GetString(root, "key");
        if (keyId is null || !KeyMap.Contains(keyId))
        {
            await SendErrorAsync("unknown key");
            return;
        }

        _queue.Enqueue(() => _state.Hold(keyId));
    }

    private bool AcceptSeq(JsonElement root)
    {
        var seq = GetLong(root, "seq");
        if (seq is null || seq <= _lastSeq)
        {
            return false;
        }

        _lastSeq = seq.Value;
        return true;
    }

    private static string? GetString(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static long? GetLong(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var number)
            ? number
            : null;
    }

    private Task SendErrorAsync(string message)
    {
        return SendAsync(new { type = "error", message });
    }

    private async Task SendAsync(object message)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        await _sendLock.WaitAsync();
        try
        {
            await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        finally
        {
            _sendLock.Release();
        }
    }
}