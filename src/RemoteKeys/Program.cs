// File: src/RemoteKeys/Program.cs
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Extensions.FileProviders;
using RemoteKeys.Auth;
using RemoteKeys.Input;
using RemoteKeys.Logging;
using RemoteKeys.Server;
using RemoteKeys.Settings;
using RemoteKeys.Tray;

namespace RemoteKeys;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // 自動起動のあとに手で起動すると、ポートがぶつかって何も表示されずに終わるため、二重起動を防ぐ
        using var mutex = new Mutex(true, @"Local\RemoteKeys", out var first);
        if (!first)
        {
            MessageBox.Show("RemoteKeys はすでに起動しています。タスクトレイのアイコンから操作してください。", "RemoteKeys");
            return;
        }

        FileLog.Start(AppSettings.Folder);
        Console.WriteLine("Started");

        var settings = AppSettings.Load();
        var dev = IsDevelopment();
        if (!dev)
        {
            AutoStart.Apply(settings.AutoStart);
        }

        var queue = new InputQueue();
        var pairing = new PairingService(settings);
        var registry = new SessionRegistry();
        var app = BuildWebApp(args, settings, dev, queue, pairing, registry);

        try
        {
            app.Start();
        }
        catch (Exception e)
        {
            Console.WriteLine($"Failed to start server: {e.Message}");
            MessageBox.Show($"ポート {settings.Port} で待ち受けできませんでした。\n{e.Message}", "RemoteKeys");
            return;
        }

        using (var tray = new TrayApp(settings, pairing, registry, settings.Port, dev))
        {
            Application.Run(tray);
        }

        // 終了時：接続を閉じ、切断で積まれた解放を実行し終えてから終わる
        app.StopAsync().Wait(TimeSpan.FromSeconds(3));
        queue.CompleteAndWait(TimeSpan.FromSeconds(2));
        Console.WriteLine("Exited");
    }

    private static WebApplication BuildWebApp(
        string[] args, AppSettings settings, bool dev, InputQueue queue, PairingService pairing, SessionRegistry registry)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://0.0.0.0:{settings.Port}");

        var app = builder.Build();
        var files = OpenWebFiles(dev);
        app.UseWebSockets();
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        WebSocketEndpoint.Map(app, queue, pairing, registry, settings);
        return app;
    }

    // 開発中（dotnet run）は、プロジェクトの wwwroot をそのまま使う（スマホのページを更新すれば変更が反映される）
    // 配布した実行ファイルでは、埋め込んだファイルを使う
    private static IFileProvider OpenWebFiles(bool dev)
    {
        return dev
            ? new PhysicalFileProvider(DevWebRoot)
            : new ManifestEmbeddedFileProvider(typeof(Program).Assembly, "wwwroot");
    }

    private static string DevWebRoot => Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

    private static bool IsDevelopment()
    {
        return File.Exists(Path.Combine(DevWebRoot, "index.html"));
    }
}