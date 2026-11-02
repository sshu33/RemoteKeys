// File: src/RemoteKeys/Settings/AppSettings.cs
using System.Text.Json;

namespace RemoteKeys.Settings;

// 今は端末トークンのハッシュだけを保存する。ほかの設定はステップ6で足す
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RemoteKeys", "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public List<string> TokenHashes { get; set; } = new();

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            settings.TokenHashes ??= new();
            return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Console.WriteLine($"Failed to load settings: {e.Message}");
            return new AppSettings();
        }
    }

    // 書きかけで壊れないよう、一時ファイルに書いてから置き換える
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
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