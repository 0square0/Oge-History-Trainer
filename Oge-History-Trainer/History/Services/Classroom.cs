using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;

// Сетевые настройки и управление сервером со страницы учителя.
namespace History.Services;

public static class Classroom
{
    public static string[] Links { get; private set; } = [];

    // Пытаемся занять первый свободный порт, начиная с 5197.
    static int FindPort(List<IPAddress> addresses)
    {
        for (int port = 5197; port <= 5246; port++)
        {
            bool free = true;
            foreach (var address in addresses)
            {
                using var probe = new System.Net.Sockets.TcpListener(address, port);
                try
                {
                    probe.Start();
                }
                catch (System.Net.Sockets.SocketException)
                {
                    free = false;
                    break;
                }
            }
            if (free)
                return port;
        }
        throw new IOException("Нет свободного порта в диапазоне 5197–5246.");
    }

    public static bool Private(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return b.Length == 4
            && (
                b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31
            );
    }

    public static void Setup(WebApplication app, bool launch)
    {
        string[] links = [];

        // В автоматическом режиме добавляем адреса активных локальных сетей и адрес самого компьютера.
        if (launch)
        {
            var addresses = new List<IPAddress> { IPAddress.Loopback };
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up)
                        continue;
                    if (
                        adapter.NetworkInterfaceType != NetworkInterfaceType.Ethernet
                        && adapter.NetworkInterfaceType != NetworkInterfaceType.Wireless80211
                    )
                        continue;
                    foreach (var item in adapter.GetIPProperties().UnicastAddresses)
                        if (Private(item.Address) && !addresses.Contains(item.Address))
                            addresses.Add(item.Address);
                }
            }
            catch (NetworkInformationException)
            {
                Console.WriteLine("Не удалось определить все адреса сети.");
            }
            int port = FindPort(addresses);
            string Home = $"http://127.0.0.1:{port}";
            links = addresses.Skip(1).Select(ip => $"http://{ip}:{port}").ToArray();
            Links = links;
            app.Urls.Clear();
            foreach (var address in links.Prepend(Home))
                app.Urls.Add(address);

            // Браузер открывается после того, как сервер начал принимать запросы.
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                Console.WriteLine("Сервер запущен. Оставьте это окно открытым до конца урока.");
                Console.WriteLine("Кабинет учителя  " + Home + "/teacher.html");
                foreach (var link in links)
                    Console.WriteLine("Ученикам  " + link);
                if (Environment.GetEnvironmentVariable("HISTORY_TEST") == "1")
                    return;
                try
                {
                    Process.Start(
                        new ProcessStartInfo(Home + "/teacher.html") { UseShellExecute = true }
                    );
                }
                catch (Exception)
                {
                    Console.WriteLine("Откройте кабинет по адресу выше.");
                }
            });
        }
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
