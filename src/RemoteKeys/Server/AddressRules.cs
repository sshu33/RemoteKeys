// File: src/RemoteKeys/Server/AddressRules.cs
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace RemoteKeys.Server;

// 接続を許可するアドレスの判定（仕様9章）
public static class AddressRules
{
    public static bool IsAllowedClient(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        return IsPrivate(address) || IsTailscale(address);
    }

    // 10.0.0.0/8、172.16.0.0/12、192.168.0.0/16
    public static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }
        var b = address.GetAddressBytes();
        return b[0] == 10
            || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            || (b[0] == 192 && b[1] == 168);
    }

    // 100.64.0.0/10（Tailscale）
    public static bool IsTailscale(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }
        var b = address.GetAddressBytes();
        return b[0] == 100 && (b[1] & 0xC0) == 64;
    }

    // このPCのIPv4アドレスのうち、接続を許可する範囲のもの
    public static IEnumerable<IPAddress> GetLocalIPv4Addresses()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => IsPrivate(a) || IsTailscale(a))
            .Distinct();
    }

    public static IPAddress? FindTailscaleAddress()
    {
        return GetLocalIPv4Addresses().FirstOrDefault(IsTailscale);
    }
}