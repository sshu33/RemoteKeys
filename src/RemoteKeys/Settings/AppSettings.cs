// File: src/RemoteKeys/Settings/AppSettings.cs
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RemoteKeys.Settings;

// %APPDATA%\RemoteKeys\settings.json に保存する設定（仕様7.5）
public sealed class AppSettings
{
    public const int DefaultPort = 8765;

    public static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RemoteKeys");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // 書き換えと保存は、このロックの中で行う（Webサーバーとトレイの両方から使うため）
    [JsonIgnore]
    public object SyncRoot { get; } = new();

    // 変えると、ブラウザから見て別のサイトになり、全ブラウザで登録し直しになる。そのため画面からは変えられない
    public int Port { get; set; } = DefaultPort;

    public bool AutoStart { get; set; } = true;

    public List<DeviceInfo> Devices { get; set; } = new();

    // ステップ5.5までの形式（ハッシュだけ）。読み込んだら Devices に移す
    public List<string>? TokenHashes { get; set; }

    public static AppSettings Load()
    {
        AppSettings settings;
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }
            settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.WriteLine($"Failed to load settings: {e.Message}");
            return new AppSettings();
        }

        settings.Devices ??= new();
        if (settings.Port is < 1 or > 65535)
        {
            settings.Port = DefaultPort;
        }
        if (settings.TokenHashes is { } hashes)
        {
            for (var i = 0; i < hashes.Count; i++)
            {
                settings.Devices.Add(new DeviceInfo { Hash = hashes[i], Name = $"以前の登録{i + 1}" });
            }
            settings.TokenHashes = null;
            settings.Save();
        }
        return settings;
    }

    // 書きかけで壊れないよう、一時ファイルに書いてから置き換える
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Failed to save settings: {e.Message}");
            return false;
        }
    }
}

// 登録済みの端末（ブラウザ）。PCにはトークンのハッシュだけを保存する
public sealed class DeviceInfo
{
    public string Hash { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime? RegisteredAt { get; set; }

    // トレイのメニューに出す名前。例：「Samsung Internet（11/2 21:05 登録）」
    [JsonIgnore]
    public string Label => RegisteredAt is { } at ? $"{Name}（{at:M/d H:mm} 登録）" : Name;
}