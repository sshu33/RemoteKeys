// File: src/RemoteKeys/Server/ClientSession.cs
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RemoteKeys.Auth;
using RemoteKeys.Input;
using RemoteKeys.Settings;

namespace RemoteKeys.Server;

internal sealed class ClientSession
{
    private const int MaxMessageBytes = 4096;
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan AuthTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan NumLockPollInterval = TimeSpan.FromMilliseconds(200);

    private readonly WebSocket _socket;
    private readonly InputQueue _queue;
    private readonly PairingService _pairing;
    private readonly SessionRegistry _registry;
    private readonly AppSettings _settings;
    private readonly string _userAgent;
    private readonly InputState _state;
    private readonly InputMessageHandler _handler;
    private readonly byte[] _buffer = new byte[MaxMessageBytes];
    // WebSocketは同時に2つ送れないため、送信を1件ずつにする
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _kickCts = new();
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ClientSession(
        WebSocket socket, InputQueue queue, PairingService pairing, SessionRegistry registry,
        AppSettings settings, string userAgent)
    {
        _socket = socket;
        _queue = queue;
        _pairing = pairing;
        _registry = registry;
        _settings = settings;
        _userAgent = userAgent;
        _state = new InputState(queue);
        _handler = new InputMessageHandler(queue, _state);
    }

    // 切断の後始末（解放を待ち行列に入れる）まで終わったら完了する
    public Task Completion => _completion.Task;

    // 認証が済んだ端末。認証の前は null
    public DeviceInfo? Device { get; private set; }

    // PC側から切るとき。スマホに理由（replaced／disconnected／unauthorized）を知らせてから切る
    // スマホはどれを受けても自動の再接続を止める
    public async Task KickAsync(string message)
    {
        try
        {
            await SendErrorAsync(message).WaitAsync(CloseTimeout);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException
                                    or InvalidOperationException or TimeoutException)
        {
        }
        _kickCts.Cancel();
    }

    public async Task RunAsync(CancellationToken token)
    {
        Console.WriteLine("Connected");
        using var runCts = CancellationTokenSource.CreateLinkedTokenSource(token, _kickCts.Token);
        using var watchCts = CancellationTokenSource.CreateLinkedTokenSource(runCts.Token);
        var watch = Task.CompletedTask;
        try
        {
            if (!await AuthenticateAsync(runCts.Token))
            {
                return;
            }

            await _registry.ActivateAsync(this);
            Console.WriteLine("Authenticated");
            // 認証が済んでから通知を始める（仕様7.7）
            watch = WatchNumLockAsync(watchCts.Token);

            while (_socket.State == WebSocketState.Open)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(runCts.Token);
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
            // 3秒間受信なし、PC側からの切断、またはアプリの終了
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
            _registry.Remove(this);
            Console.WriteLine("Disconnected");
            _completion.TrySetResult();
        }
    }

    // 最初のメッセージは hello。初回は pair → paired の後に hello。5秒以内に済まなければ切断（仕様6.1）
    private async Task<bool> AuthenticateAsync(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(AuthTimeout);
        try
        {
            while (true)
            {
                var text = await ReceiveTextAsync(deadline.Token);
                if (text is null)
                {
                    return false;
                }

                var (type, value) = ReadAuthMessage(text);
                if (type == "hello")
                {
                    var device = value is null ? null : _pairing.FindDevice(value);
                    if (device is null)
                    {
                        return await RejectAsync("unauthorized", "token");
                    }
                    Device = device;
                    await SendAsync(new { type = "welcome", name = Environment.MachineName });
                    // 設定画面の設定（仕様8.9）。welcome の直後に送る
                    await SendAsync(_settings.GetPhone().ToMessage());
                    return true;
                }
                if (type == "pair")
                {
                    var newToken = value is null ? null : _pairing.TryPair(value, PairingService.BrowserName(_userAgent));
                    if (newToken is null)
                    {
                        return await RejectAsync("invalid code", "pairing code");
                    }
                    Console.WriteLine("Paired a new device");
                    await SendAsync(new { type = "paired", token = newToken });
                    continue;
                }
                return await RejectAsync("unauthorized", "first message");
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            Console.WriteLine("Auth failed: timeout");
            return false;
        }
    }

    private static (string? Type, string? Value) ReadAuthMessage(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var type = JsonFields.GetString(root, "type");
            var value = type switch
            {
                "hello" => JsonFields.GetString(root, "token"),
                "pair" => JsonFields.GetString(root, "code"),
                _ => null,
            };
            return (type, value);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    // 理由だけをログに残す（トークンやコードの値は残さない）
    private async Task<bool> RejectAsync(string message, string reason)
    {
        Console.WriteLine($"Auth failed: {reason}");
        try
        {
            await SendErrorAsync(message);
            using var timeout = new CancellationTokenSource(CloseTimeout);
            await _socket.CloseAsync(WebSocketCloseStatus.PolicyViolation, message, timeout.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or InvalidOperationException)
        {
        }
        return false;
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
            var type = JsonFields.GetString(root, "type");
            if (type == "ping")
            {
                await SendAsync(new { type = "pong", t = JsonFields.GetLong(root, "t") ?? 0 });
                return;
            }
            if (type == "saveSettings")
            {
                await SaveSettingsAsync(root);
                return;
            }

            // 入力操作（key、hold、move、button、wheel、releaseAll）
            var error = _handler.Handle(type, root);
            if (error is not null)
            {
                await SendErrorAsync(error);
            }
        }
    }

    // 設定画面の設定を保存し、保存した値を送り返す。入力操作ではないので待ち行列を通さない
    // 保存に失敗したときは今の設定を送り、スマホの表示を元に戻す
    private async Task SaveSettingsAsync(JsonElement root)
    {
        var values = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("values", out var v)
            ? PhoneSettings.FromJson(v)
            : null;
        if (values is null)
        {
            await SendErrorAsync("invalid settings");
            return;
        }

        var saved = _settings.SavePhone(values);
        if (saved is null)
        {
            await SendErrorAsync("save failed");
            await SendAsync(_settings.GetPhone().ToMessage());
            return;
        }
        await SendAsync(saved.ToMessage());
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