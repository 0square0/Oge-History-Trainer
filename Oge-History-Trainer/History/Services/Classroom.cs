using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace History.Services;

public static class Classroom
{
    public static string[] Links { get; private set; } = [];

    public static IEnumerable<int> AutomaticPorts()
    {
        yield return 80;
        for (int port = 50; port <= 100; port++)
            if (port != 80) yield return port;
        for (int port = 5197; port <= 5246; port++)
            yield return port;
    }

    public static int Configure(WebApplication app, IEnumerable<int> ports, CancellationToken token)
    {
        var addresses = new List<IPAddress> { IPAddress.Loopback };
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                adapter.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211))
                continue;
            foreach (var item in adapter.GetIPProperties().UnicastAddresses)
                if (Private(item.Address) && !addresses.Contains(item.Address))
                    addresses.Add(item.Address);
        }
        foreach (int port in ports)
        {
            token.ThrowIfCancellationRequested();
            if (!Available(addresses, port)) continue;
            Links = addresses.Skip(1).Select(a => $"http://{a}:{port}").ToArray();
            app.Urls.Clear();
            foreach (var address in addresses) app.Urls.Add($"http://{address}:{port}");
            return port;
        }
        throw new IOException("Нет доступного порта. Выберите другой номер или диапазон.");
    }

    static bool Available(IEnumerable<IPAddress> addresses, int port)
    {
        foreach (var address in addresses)
        {
            using var probe = new TcpListener(address, port);
            try { probe.Start(); }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse
                or SocketError.AccessDenied) { return false; }
        }
        return true;
    }

    public static bool Private(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b.Length == 4
            && (
                b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31
            );
    }

    // Запросы управления разрешены только через локальный адрес компьютера преподавателя.
    public static bool Teacher(HttpContext c)
    {
        var ip = c.Connection.RemoteIpAddress;
        return ip != null
            && IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip)
            && c.Request.Host.Host == "127.0.0.1";
    }
}
