// File: src/RemoteKeys/Logging/FileLog.cs
using System.Text;

namespace RemoteKeys.Logging;

// Console.WriteLine の出力を、時刻付きでファイルにも書く（トレイのアプリにはコンソールがないため）
// 書く内容は今までどおり（仕様7.6）。キーの内容は書かない
public sealed class FileLog : TextWriter
{
    private const long MaxBytes = 1024 * 1024;

    private readonly StreamWriter _file;
    private readonly TextWriter _console;

    private FileLog(StreamWriter file, TextWriter console)
    {
        _file = file;
        _console = console;
    }

    public override Encoding Encoding => Encoding.UTF8;

    // 起動したときに1MBを超えていたら、log.old.txt に移してから新しく書き始める
    public static void Start(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "log.txt");
            var info = new FileInfo(path);
            if (info.Exists && info.Length > MaxBytes)
            {
                File.Move(path, Path.Combine(folder, "log.old.txt"), overwrite: true);
            }

            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var file = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            Console.SetOut(new FileLog(file, Console.Out));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public override void Write(char value)
    {
        _file.Write(value);
        _console.Write(value);
    }

    public override void WriteLine(string? value)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {value}";
        _file.WriteLine(line);
        _console.WriteLine(line);
    }
}