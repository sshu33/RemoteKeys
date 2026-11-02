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

    // スマホの設定画面の設定（仕様8.9）。どのブラウザで開いても同じ設定にするため、PC側に保存する
    public PhoneSettings Phone { get; set; } = new();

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
        settings.Phone ??= new();
        settings.Phone.Normalize();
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

    public PhoneSettings GetPhone()
    {
        lock (SyncRoot)
        {
            return Phone.Clone();
        }
    }

    // 保存できたら保存した値を返す。失敗したら元に戻して null を返す
    public PhoneSettings? SavePhone(PhoneSettings value)
    {
        lock (SyncRoot)
        {
            var old = Phone;
            Phone = value.Clone();
            if (Save())
            {
                return Phone.Clone();
            }
            Phone = old;
            return null;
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

// スマホの設定画面の設定（仕様8.9）。範囲はスマホ側の settings.js と合わせる
public sealed class PhoneSettings
{
    private static readonly string[] Accents =
    {
        "mono", "sage", "terracotta", "amber", "indigo", "rose", "slate", "olive", "teal", "mauve",
    };

    public double Sensitivity { get; set; } = 2.0;
    public double ScrollSpeed { get; set; } = 1.0;
    public bool Vibrate { get; set; } = true;
    public string Accent { get; set; } = "sage";
    // ダークモード。システムの設定には合わせず、ツールで切り替える
    public bool Dark { get; set; } = true;

    public PhoneSettings Clone()
    {
        return (PhoneSettings)MemberwiseClone();
    }

    // 範囲外の値を範囲内に収める（0.1刻み）
    public void Normalize()
    {
        Sensitivity = Math.Round(Math.Clamp(Sensitivity, 1.0, 4.0), 1);
        ScrollSpeed = Math.Round(Math.Clamp(ScrollSpeed, 0.5, 2.0), 1);
        Accent = Accents.Contains(Accent) ? Accent : "sage";
    }

    // スマホから届いた values を読む。形が合わなければ null
    public static PhoneSettings? FromJson(JsonElement values)
    {
        if (values.ValueKind != JsonValueKind.Object
            || !values.TryGetProperty("sensitivity", out var sensitivity) || sensitivity.ValueKind != JsonValueKind.Number
            || !values.TryGetProperty("scrollSpeed", out var scrollSpeed) || scrollSpeed.ValueKind != JsonValueKind.Number
            || !values.TryGetProperty("vibrate", out var vibrate)
            || vibrate.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !values.TryGetProperty("accent", out var accent) || accent.ValueKind != JsonValueKind.String
            || !values.TryGetProperty("dark", out var dark)
            || dark.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        var result = new PhoneSettings
        {
            Sensitivity = sensitivity.GetDouble(),
            ScrollSpeed = scrollSpeed.GetDouble(),
            Vibrate = vibrate.GetBoolean(),
            Accent = accent.GetString() ?? "",
            Dark = dark.GetBoolean(),
        };
        result.Normalize();
        return result;
    }

    // スマホに送るメッセージ（仕様6.3の settings）
    public object ToMessage()
    {
        return new
        {
            type = "settings",
            values = new
            {
                sensitivity = Sensitivity,
                scrollSpeed = ScrollSpeed,
                vibrate = Vibrate,
                accent = Accent,
                dark = Dark,
            },
        };
    }
}