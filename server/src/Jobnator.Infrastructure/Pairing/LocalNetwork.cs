using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Jobnator.Infrastructure.Pairing;

public static class LocalNetwork
{
    /// <summary>First private IPv4 address of an active interface, so a phone on the same Wi-Fi can reach a dev server.</summary>
    public static string? FindLanIPv4() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => a.ToString())
            .FirstOrDefault(ip => ip.StartsWith("192.168.") || ip.StartsWith("10.") || IsPrivate172(ip));

    private static bool IsPrivate172(string ip)
    {
        var parts = ip.Split('.');
        return parts[0] == "172" && int.TryParse(parts[1], out var second) && second is >= 16 and <= 31;
    }
}
