// File: src/RemoteKeys/Program.cs
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using RemoteKeys.Input;
using RemoteKeys.Server;

namespace RemoteKeys;

public static class Program
{
    private const int Port = 8765;

    public static void Main(string[] args)
    {
        var queue = new InputQueue();

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls($"http://0.0.0.0:{Port}");

        var app = builder.Build();
        app.UseWebSockets();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        WebSocketEndpoint.Map(app, queue);

        app.Lifetime.ApplicationStarted.Register(PrintUrls);
        app.Run();

        // 終了時：切断で積まれた解放を実行し終えてから終わる
        queue.CompleteAndWait(TimeSpan.FromSeconds(2));
    }

    private static void PrintUrls()
    {
        foreach (var ip in GetPrivateIPv4Addresses())
        {
            Console.WriteLine($"Open on phone: http://{ip}:{Port}/");
        }
    }

    private static IEnumerable<string> GetPrivateIPv4Addresses()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && IsPrivate(a))
            .Select(a => a.ToString())
            .Distinct();
    }

    private static bool IsPrivate(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168);
    }
}