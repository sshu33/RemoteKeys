// File: src/RemoteKeys/Input/NativeInput.cs
using System.Runtime.InteropServices;

namespace RemoteKeys.Input;

internal static class NativeInput
{
    private const uint InputKeyboard = 1;
    private const uint KeyeventfExtendedKey = 0x0001;
    private const uint KeyeventfKeyUp = 0x0002;
    private const uint KeyeventfScanCode = 0x0008;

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
        Send(new KeyboardInput { VirtualKey = key.VirtualKey, ScanCode = key.ScanCode, Flags = flags });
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
        Send(new KeyboardInput { ScanCode = scanCode, Flags = flags });
    }

    private static void Send(KeyboardInput keyboard)
    {
        var inputs = new[]
        {
            new Input
            {
                Type = InputKeyboard,
                Data = new InputUnion { Keyboard = keyboard }
            }
        };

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

    // マウス用の構造体は、INPUTの大きさを正しくするために含めている（使うのはステップ4から）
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