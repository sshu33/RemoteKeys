// File: src/RemoteKeys/Auth/PairingConsole.cs
using System.Text;
using QRCoder;
using RemoteKeys.Server;

namespace RemoteKeys.Auth;

// ステップ5の間だけの仕組み。ステップ6でトレイのQRコード表示に置き換える
public static class PairingConsole
{
    public static void Start(PairingService pairing, int port)
    {
        Console.OutputEncoding = Encoding.UTF8;
        foreach (var ip in AddressRules.GetLocalIPv4Addresses())
        {
            Console.WriteLine($"Open on phone: http://{ip}:{port}/");
        }
        Console.WriteLine("Press Enter to show the pairing QR code.");

        var thread = new Thread(() => ReadLoop(pairing, port))
        {
            IsBackground = true,
            Name = "PairingConsole",
        };
        thread.Start();
    }

    private static void ReadLoop(PairingService pairing, int port)
    {
        while (Console.ReadLine() is not null)
        {
            var address = AddressRules.FindTailscaleAddress();
            if (address is null)
            {
                Console.WriteLine("Tailscale address not found. Is Tailscale running?");
                continue;
            }

            var url = $"http://{address}:{port}/?pair={pairing.CreateCode()}";
            Console.WriteLine();
            Console.Write(RenderQr(url));
            Console.WriteLine(url);
            Console.WriteLine("Valid for 5 minutes, one use only. Press Enter to create a new one.");
        }
    }

    // 暗い背景のコンソール向け。明るいマスを文字で塗り、上下2マスを1文字にまとめる
    private static string RenderQr(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        var matrix = data.ModuleMatrix;
        var size = matrix.Count;
        var sb = new StringBuilder();

        for (var y = 0; y < size; y += 2)
        {
            for (var x = 0; x < size; x++)
            {
                var top = !matrix[y][x];
                var bottom = y + 1 < size && !matrix[y + 1][x];
                sb.Append((top, bottom) switch
                {
                    (true, true) => '█',
                    (true, false) => '▀',
                    (false, true) => '▄',
                    _ => ' ',
                });
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }
}