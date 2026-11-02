// File: src/RemoteKeys/Input/InputState.cs
namespace RemoteKeys.Input;

// 接続ごとの押下状態。メソッドは必ず InputQueue のスレッドから呼ぶ
public sealed class InputState
{
    private readonly HashSet<string> _pressedKeys = new();

    public void KeyDown(string keyId)
    {
        if (!KeyMap.TryGet(keyId, out var key))
        {
            return;
        }

        NativeInput.SendKey(key.ScanCode, key.Extended, keyUp: false);
        _pressedKeys.Add(keyId);
    }

    public void KeyUp(string keyId)
    {
        if (!_pressedKeys.Remove(keyId))
        {
            return;
        }

        if (KeyMap.TryGet(keyId, out var key))
        {
            NativeInput.SendKey(key.ScanCode, key.Extended, keyUp: true);
        }
    }

    public void ReleaseAll()
    {
        foreach (var keyId in _pressedKeys.ToArray())
        {
            KeyUp(keyId);
        }
    }
}