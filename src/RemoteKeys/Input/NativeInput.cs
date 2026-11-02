// File: src/RemoteKeys/Input/NativeInput.cs
using System.Runtime.InteropServices;

namespace RemoteKeys.Input;

public enum MouseButton
{
    Left,
    Middle,
    Right,
}

internal static class NativeInput
{
    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;

    private const uint KeyeventfExtendedKey = 0x0001;
    private const uint KeyeventfKeyUp = 0x0002;
    private const uint KeyeventfScanCode = 0x0008;

    private const uint MouseeventfMove = 0x0001;
    private const uint MouseeventfLeftDown = 0x0002;
    private const uint MouseeventfLeftUp = 0x0004;
    private const uint MouseeventfRightDown = 0x0008;
    private const uint MouseeventfRightUp = 0x0010;
    private const uint MouseeventfMiddleDown = 0x0020;
    private const uint MouseeventfMiddleUp = 0x0040;
    private const uint MouseeventfWheel = 0x0800;

    // 仮想キーコードが設定されているキー（NumLockのみ）は、仮想キーコード方式で送る（仕様2.1の例外）
    public static void SendKey(KeyCode key, bool keyUp)
    {
        if (key.VirtualKey == 0)
        {
            SendKey(key.ScanCode, key.Extended, keyUp);
            return;
        }

        var flags = 0u;
        if (key.Extended)
        {
            flags |= KeyeventfExtendedKey;
        }
        if (keyUp)
        {
            flags |= KeyeventfKeyUp;
        }
        SendKeyboard(new KeyboardInput { VirtualKey = key.VirtualKey, ScanCode = key.ScanCode, Flags = flags });
    }

    public static void SendKey(ushort scanCode, bool extended, bool keyUp)
    {
        var flags = KeyeventfScanCode;
        if (extended)
        {
            flags |= KeyeventfExtendedKey;
        }
        if (keyUp)
        {
            flags |= KeyeventfKeyUp;
        }
        SendKeyboard(new KeyboardInput { ScanCode = scanCode, Flags = flags });
    }

    // 相対移動。Windowsの「ポインターの速度」「ポインターの精度を高める」の影響を受ける可能性がある（仕様13章）
    public static void SendMouseMove(int dx, int dy)
    {
        SendMouse(new MouseInput { Dx = dx, Dy = dy, Flags = MouseeventfMove });
    }

    public static void SendMouseButton(MouseButton button, bool up)
    {
        var flags = button switch
        {
            MouseButton.Left => up ? MouseeventfLeftUp : MouseeventfLeftDown,
            MouseButton.Middle => up ? MouseeventfMiddleUp : MouseeventfMiddleDown,
            _ => up ? MouseeventfRightUp : MouseeventfRightDown,
        };
        SendMouse(new MouseInput { Flags = flags });
    }

    // 正の値が上スクロール（1段階＝120）
    public static void SendWheel(int delta)
    {
        SendMouse(new MouseInput { MouseData = unchecked((uint)delta), Flags = MouseeventfWheel });
    }

    private static void SendKeyboard(KeyboardInput keyboard)
    {
        Send(new Input { Type = InputKeyboard, Data = new InputUnion { Keyboard = keyboard } });
    }

    private static void SendMouse(MouseInput mouse)
    {
        Send(new Input { Type = InputMouse, Data = new InputUnion { Mouse = mouse } });
    }

    private static void Send(Input input)
    {
        var inputs = new[] { input };
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (sent != inputs.Length)
        {
            throw new InvalidOperationException($"SendInput failed (error {Marshal.GetLastWin32Error()})");
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, Input[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }
}