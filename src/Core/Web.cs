using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

namespace Poe2Multitool;

/// <summary>Downloads that try again when the connection fails, but never when a server says to slow down.</summary>
public sealed class Web
{
    readonly HttpClient http;

    /// <param name="handler">A stand-in for the web, for tests.</param>
    public Web(HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? DefaultHandler()) { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("poe2-price-client/1.0");
    }

    // On PCs with half-working IPv6 each dead address costs 21 seconds, so try IPv4 first
    // and give up on an address quickly.
    static SocketsHttpHandler DefaultHandler() => new()
    {
        AutomaticDecompression = DecompressionMethods.All,
        ConnectCallback = async (context, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
            Exception? last = null;
            foreach (var a in addresses.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1))
            {
                var socket = new Socket(a.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(TimeSpan.FromSeconds(5));
                try
                {
                    await socket.ConnectAsync(a, context.DnsEndPoint.Port, limit.Token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception e) when (!ct.IsCancellationRequested) { socket.Dispose(); last = e; }
                catch { socket.Dispose(); throw; }
            }
            throw new HttpRequestException($"Could not connect to {context.DnsEndPoint.Host}.", last);
        }
    };

    public async Task<string> GetText(string url, CancellationToken ct = default)
    {
        using var r = await Send(url, ct: ct);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadAsStringAsync(ct);
    }

    public async Task<HttpResponseMessage> Send(string url, EntityTagHeaderValue? unlessStill = null, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var ask = new HttpRequestMessage(HttpMethod.Get, url);
                if (unlessStill is not null) ask.Headers.IfNoneMatch.Add(unlessStill);
                var r = await http.SendAsync(ask, ct);
                // Being told to slow down is never retried here; the next scheduled run is soon enough.
                if (r.StatusCode == HttpStatusCode.TooManyRequests)
                    throw new InvalidOperationException("The server asked us to slow down. Will try again at the next update.");
                if (r.StatusCode is not (HttpStatusCode.NotModified or HttpStatusCode.NotFound)) r.EnsureSuccessStatusCode();
                return r;
            }
            catch (Exception e) when (attempt < 3 && !ct.IsCancellationRequested &&
                (e is TaskCanceledException || e is HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError }))
            {
                await Task.Delay(TimeSpan.FromSeconds(3 * attempt), ct);
            }
        }
    }

    /// <summary>Saves a large file as it arrives. Fails when it stalls for a minute or is larger than it can be.</summary>
    public async Task Download(string url, string file, long largest, IProgress<int>? percent = null, CancellationToken ct = default)
    {
        using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        r.EnsureSuccessStatusCode();
        await using var from = await r.Content.ReadAsStreamAsync(ct);
        await using var to = File.Create(file);
        var part = new byte[81920];
        long size = 0, total = r.Content.Headers.ContentLength ?? 0;
        while (true)
        {
            using var stalled = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stalled.CancelAfter(TimeSpan.FromMinutes(1));
            var n = await from.ReadAsync(part, stalled.Token);
            if (n == 0) return;
            if ((size += n) > largest) throw new InvalidOperationException("The download is larger than expected.");
            await to.WriteAsync(part.AsMemory(0, n), ct);
            if (total > 0) percent?.Report((int)(100 * size / total));
        }
    }

    public Task<byte[]> GetBytes(string url, CancellationToken ct = default) => http.GetByteArrayAsync(url, ct);
}
