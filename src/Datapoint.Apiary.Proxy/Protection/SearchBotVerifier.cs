using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class SearchBotVerifier(Func<IPAddress, CancellationToken, Task<string?>> reverse, Func<string, CancellationToken, Task<IPAddress[]>> forward)
{
    public const int MaximumCached = 10_000;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(5);
    private readonly ConcurrentDictionary<IPAddress, bool> _known = new();
    private readonly ConcurrentDictionary<IPAddress, byte> _checking = new();

    public SearchBotVerifier()
        : this(ReverseAsync, Dns.GetHostAddressesAsync)
    {
    }

    public bool? IsGenuine(IPAddress address, int bot)
    {
        if (_known.TryGetValue(address, out var genuine))
        {
            return genuine;
        }

        if (!_checking.TryAdd(address, 0))
        {
            return null;
        }

        _ = CheckAsync(address, bot);
        return null;
    }

    public async Task CheckAsync(IPAddress address, int bot)
    {
        try
        {
            using var timeout = new CancellationTokenSource(s_timeout);
            var genuine = await LookUpAsync(address, bot, timeout.Token);
            if (_known.Count >= MaximumCached)
            {
                _known.Clear();
            }

            _known[address] = genuine;
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ArgumentException)
        {
            _known[address] = false;
        }
        finally
        {
            _checking.TryRemove(address, out _);
        }
    }

    private async Task<bool> LookUpAsync(IPAddress address, int bot, CancellationToken cancellationToken)
    {
        if (await reverse(address, cancellationToken) is not { } host || !Signatures.IsSearchBotHost(bot, host))
        {
            return false;
        }

        var addresses = await forward(host, cancellationToken);
        return Array.Exists(addresses, a => a.Equals(address) || (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).Equals(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address));
    }

    private static async Task<string?> ReverseAsync(IPAddress address, CancellationToken cancellationToken) =>
        (await Dns.GetHostEntryAsync(address.ToString(), cancellationToken)).HostName;
}
