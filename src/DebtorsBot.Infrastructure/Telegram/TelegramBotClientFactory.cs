using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Telegram.Bot;

namespace DebtorsBot.Infrastructure.Telegram;

public static class TelegramBotClientFactory
{
    public static ITelegramBotClient Create(IOptions<TelegramOptions> options)
    {
        var handler = new SocketsHttpHandler
        {
            // Docker Desktop on macOS often resolves api.telegram.org to IPv6 that times out.
            ConnectCallback = async (context, cancellationToken) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(
                    context.DnsEndPoint.Host,
                    AddressFamily.InterNetwork,
                    cancellationToken);

                if (addresses.Length == 0)
                {
                    throw new InvalidOperationException(
                        $"No IPv4 address found for {context.DnsEndPoint.Host}");
                }

                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };

        var httpClient = new HttpClient(handler)
        {
            // Telegram.Bot manages per-request timeouts; long polling needs >60s.
            Timeout = Timeout.InfiniteTimeSpan
        };

        return new TelegramBotClient(options.Value.BotToken, httpClient);
    }
}
