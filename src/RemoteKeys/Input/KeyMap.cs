// File: src/RemoteKeys/Input/KeyMap.cs
namespace RemoteKeys.Input;

public readonly record struct KeyCode(ushort ScanCode, bool Extended);

public static class KeyMap
{
    private static readonly Dictionary<string, KeyCode> Map = Build();

    public static bool TryGet(string keyId, out KeyCode code) => Map.TryGetValue(keyId, out code);

    public static bool Contains(string keyId) => Map.ContainsKey(keyId);

    private static Dictionary<string, KeyCode> Build()
    {
        var map = new Dictionary<string, KeyCode>();

        AddLetters(map, "QWERTYUIOP", 0x10);
        AddLetters(map, "ASDFGHJKL", 0x1E);
        AddLetters(map, "ZXCVBNM", 0x2C);

        for (var i = 1; i <= 9; i++)
        {
            map[$"Digit{i}"] = new KeyCode((ushort)(0x01 + i), false);
        }
        map["Digit0"] = new KeyCode(0x0B, false);

        Add(map, "Escape", 0x01);
        Add(map, "Backspace", 0x0E);
        Add(map, "Tab", 0x0F);
        Add(map, "Enter", 0x1C);
        Add(map, "Space", 0x39);
        Add(map, "ShiftLeft", 0x2A);
        Add(map, "ControlLeft", 0x1D);
        Add(map, "AltLeft", 0x38);
        Add(map, "MetaLeft", 0x5B, extended: true);

        for (var i = 1; i <= 10; i++)
        {
            map[$"F{i}"] = new KeyCode((ushort)(0x3A + i), false);
        }
        Add(map, "F11", 0x57);
        Add(map, "F12", 0x58);

        Add(map, "Insert", 0x52, extended: true);
        Add(map, "Delete", 0x53, extended: true);
        Add(map, "Home", 0x47, extended: true);
        Add(map, "End", 0x4F, extended: true);
        Add(map, "PageUp", 0x49, extended: true);
        Add(map, "PageDown", 0x51, extended: true);
        Add(map, "ArrowUp", 0x48, extended: true);
        Add(map, "ArrowDown", 0x50, extended: true);
        Add(map, "ArrowLeft", 0x4B, extended: true);
        Add(map, "ArrowRight", 0x4D, extended: true);

        Add(map, "HankakuZenkaku", 0x29);
        Add(map, "Henkan", 0x79);
        Add(map, "Muhenkan", 0x7B);
        Add(map, "KatakanaHiragana", 0x70);

        Add(map, "Minus", 0x0C);
        Add(map, "Caret", 0x0D);
        Add(map, "Yen", 0x7D);
        Add(map, "At", 0x1A);
        Add(map, "BracketOpen", 0x1B);
        Add(map, "Semicolon", 0x27);
        Add(map, "Colon", 0x28);
        Add(map, "BracketClose", 0x2B);
        Add(map, "Comma", 0x33);
        Add(map, "Period", 0x34);
        Add(map, "Slash", 0x35);
        Add(map, "Ro", 0x73);

        return map;
    }

    private static void AddLetters(Dictionary<string, KeyCode> map, string letters, ushort firstScanCode)
    {
        for (var i = 0; i < letters.Length; i++)
        {
            map[$"Key{letters[i]}"] = new KeyCode((ushort)(firstScanCode + i), false);
        }
    }

    private static void Add(Dictionary<string, KeyCode> map, string keyId, ushort scanCode, bool extended = false)
    {
        map[keyId] = new KeyCode(scanCode, extended);
    }
}