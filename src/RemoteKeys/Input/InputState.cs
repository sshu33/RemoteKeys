// File: src/RemoteKeys/Input/InputState.cs
using System.Diagnostics;

namespace RemoteKeys.Input;

// 接続ごとの押下状態。メソッドは必ず InputQueue のスレッドから呼ぶ
public sealed class InputState : IDisposable
{
    // 長押しで連続入力するキー（仕様7.3）
    private static readonly HashSet<string> RepeatKeys = new()
    {
        "Backspace", "Delete", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Space", "Enter",
    };

    private const long RepeatDelayMs = 400;
    private const long RepeatIntervalMs = 33;
    private const long HoldTimeoutMs = 250;
    private const int TickMs = 10;

    private readonly InputQueue _queue;
    private readonly HashSet<string> _pressedKeys = new();
    private readonly HashSet<MouseButton> _pressedButtons = new();
    private readonly Dictionary<string, long> _lastHold = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Timer _timer;
    private string? _repeatKey;
    private long _nextRepeatAt;
    private int _tickPending;
    private bool _timerRunning;
    private bool _disposed;

    public InputState(InputQueue queue)
    {
        _queue = queue;
        _timer = new Timer(OnTimer, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void KeyDown(string keyId)
    {
        if (_disposed || !KeyMap.TryGet(keyId, out var key))
        {
            return;
        }

        NativeInput.SendKey(key, keyUp: false);
        _pressedKeys.Add(keyId);

        if (RepeatKeys.Contains(keyId))
        {
            var now = _clock.ElapsedMilliseconds;
            _lastHold[keyId] = now;
            _repeatKey = keyId;
            _nextRepeatAt = now + RepeatDelayMs;
            StartTimer();
        }
        else
        {
            // 物理キーボードと同じく、別のキーを押したら連続入力は止まる
            _repeatKey = null;
        }
    }

    public void KeyUp(string keyId)
    {
        if (!_pressedKeys.Remove(keyId))
        {
            return;
        }

        _lastHold.Remove(keyId);
        if (_repeatKey == keyId)
        {
            _repeatKey = null;
        }
        if (_lastHold.Count == 0)
        {
            StopTimer();
        }

        if (KeyMap.TryGet(keyId, out var key))
        {
            NativeInput.SendKey(key, keyUp: true);
        }
    }

    public void Hold(string keyId)
    {
        if (_disposed || !_lastHold.ContainsKey(keyId))
        {
            return;
        }

        _lastHold[keyId] = _clock.ElapsedMilliseconds;
    }

    public void Move(int dx, int dy)
    {
        if (_disposed)
        {
            return;
        }

        NativeInput.SendMouseMove(dx, dy);
    }

    // マウスボタンを押しても、キーの連続入力は止めない（物理キーボードとマウスの組み合わせと同じ）
    public void ButtonDown(MouseButton button)
    {
        // 同じボタンの二重の押下は送らない
        if (_disposed || !_pressedButtons.Add(button))
        {
            return;
        }

        NativeInput.SendMouseButton(button, up: false);
    }

    public void ButtonUp(MouseButton button)
    {
        if (!_pressedButtons.Remove(button))
        {
            return;
        }

        NativeInput.SendMouseButton(button, up: true);
    }

    public void Wheel(int delta)
    {
        if (_disposed)
        {
            return;
        }

        NativeInput.SendWheel(delta);
    }

    public void ReleaseAll()
    {
        foreach (var keyId in _pressedKeys.ToArray())
        {
            KeyUp(keyId);
        }
        foreach (var button in _pressedButtons.ToArray())
        {
            ButtonUp(button);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }

    // タイマーのスレッドで動く。処理は待ち行列に入れ、たまらないように1件までにする
    private void OnTimer(object? _)
    {
        if (Interlocked.Exchange(ref _tickPending, 1) == 0)
        {
            _queue.Enqueue(Tick);
        }
    }

    private void Tick()
    {
        Interlocked.Exchange(ref _tickPending, 0);
        if (_disposed)
        {
            return;
        }

        var now = _clock.ElapsedMilliseconds;

        // hold が途絶えたキーは、連続入力を止めて離す
        foreach (var (keyId, last) in _lastHold.ToArray())
        {
            if (now - last > HoldTimeoutMs)
            {
                KeyUp(keyId);
            }
        }

        if (_repeatKey is not null && now >= _nextRepeatAt && KeyMap.TryGet(_repeatKey, out var key))
        {
            NativeInput.SendKey(key, keyUp: false);
            _nextRepeatAt += RepeatIntervalMs;
            if (_nextRepeatAt <= now)
            {
                _nextRepeatAt = now + RepeatIntervalMs;
            }
        }
    }

    private void StartTimer()
    {
        if (_timerRunning || _disposed)
        {
            return;
        }

        _timerRunning = true;
        _timer.Change(TickMs, TickMs);
    }

    private void StopTimer()
    {
        if (!_timerRunning || _disposed)
        {
            return;
        }

        _timerRunning = false;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }
}