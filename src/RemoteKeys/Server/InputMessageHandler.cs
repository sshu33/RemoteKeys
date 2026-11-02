// File: src/RemoteKeys/Server/InputMessageHandler.cs
using System.Text.Json;
using RemoteKeys.Input;

namespace RemoteKeys.Server;

// 入力操作のメッセージを確かめて、待ち行列に入れる。接続ごとに作る
internal sealed class InputMessageHandler
{
    // 1回分の移動量・スクロール量の上限。極端な値が届いても、ここで切る
    private const int MaxMove = 2000;
    private const int MaxWheel = 1200;

    private readonly InputQueue _queue;
    private readonly InputState _state;
    private long _lastSeq;

    public InputMessageHandler(InputQueue queue, InputState state)
    {
        _queue = queue;
        _state = state;
    }

    // 問題がなければ null、受け付けられなければエラーの内容を返す
    public string? Handle(string? type, JsonElement root)
    {
        return type switch
        {
            "key" => HandleKey(root),
            "hold" => HandleHold(root),
            "move" => HandleMove(root),
            "button" => HandleButton(root),
            "wheel" => HandleWheel(root),
            "releaseAll" => HandleReleaseAll(root),
            _ => "unknown type",
        };
    }

    private string? HandleKey(JsonElement root)
    {
        var keyId = JsonFields.GetString(root, "key");
        var action = JsonFields.GetString(root, "action");

        if (keyId is null || !KeyMap.Contains(keyId))
        {
            return "unknown key";
        }
        if (action != "down" && action != "up")
        {
            return "invalid action";
        }
        if (!AcceptSeq(root))
        {
            return null;
        }

        if (action == "down")
        {
            _queue.Enqueue(() => _state.KeyDown(keyId));
        }
        else
        {
            _queue.Enqueue(() => _state.KeyUp(keyId));
        }
        return null;
    }

    // hold には seq を付けない（仕様6.2）
    private string? HandleHold(JsonElement root)
    {
        var keyId = JsonFields.GetString(root, "key");
        if (keyId is null || !KeyMap.Contains(keyId))
        {
            return "unknown key";
        }

        _queue.Enqueue(() => _state.Hold(keyId));
        return null;
    }

    private string? HandleMove(JsonElement root)
    {
        var dx = JsonFields.GetLong(root, "dx");
        var dy = JsonFields.GetLong(root, "dy");
        if (dx is null || dy is null)
        {
            return "invalid move";
        }
        if (!AcceptSeq(root))
        {
            return null;
        }

        var x = (int)Math.Clamp(dx.Value, -MaxMove, MaxMove);
        var y = (int)Math.Clamp(dy.Value, -MaxMove, MaxMove);
        if (x != 0 || y != 0)
        {
            _queue.Enqueue(() => _state.Move(x, y));
        }
        return null;
    }

    private string? HandleButton(JsonElement root)
    {
        MouseButton? button = JsonFields.GetString(root, "button") switch
        {
            "left" => MouseButton.Left,
            "middle" => MouseButton.Middle,
            "right" => MouseButton.Right,
            _ => null,
        };
        var action = JsonFields.GetString(root, "action");

        if (button is null)
        {
            return "unknown button";
        }
        if (action != "down" && action != "up")
        {
            return "invalid action";
        }
        if (!AcceptSeq(root))
        {
            return null;
        }

        var b = button.Value;
        if (action == "down")
        {
            _queue.Enqueue(() => _state.ButtonDown(b));
        }
        else
        {
            _queue.Enqueue(() => _state.ButtonUp(b));
        }
        return null;
    }

    // 正の値が上スクロール（仕様6.2）
    private string? HandleWheel(JsonElement root)
    {
        var dy = JsonFields.GetLong(root, "dy");
        if (dy is null)
        {
            return "invalid wheel";
        }
        if (!AcceptSeq(root))
        {
            return null;
        }

        var delta = (int)Math.Clamp(dy.Value, -MaxWheel, MaxWheel);
        if (delta != 0)
        {
            _queue.Enqueue(() => _state.Wheel(delta));
        }
        return null;
    }

    private string? HandleReleaseAll(JsonElement root)
    {
        if (AcceptSeq(root))
        {
            _queue.Enqueue(_state.ReleaseAll);
        }
        return null;
    }

    private bool AcceptSeq(JsonElement root)
    {
        var seq = JsonFields.GetLong(root, "seq");
        if (seq is null || seq <= _lastSeq)
        {
            return false;
        }

        _lastSeq = seq.Value;
        return true;
    }
}

internal static class JsonFields
{
    public static string? GetString(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    public static long? GetLong(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var number)
            ? number
            : null;
    }
}