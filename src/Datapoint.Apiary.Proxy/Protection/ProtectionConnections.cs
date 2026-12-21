using System.Buffers;
using System.Net;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Proxy.Forwarding;
using Datapoint.Apiary.Proxy.Streams;
using Microsoft.AspNetCore.Connections;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionConnections(IClusterState cluster, ProtectionCounters counters, ProtectionPlans plans, PendingBans pending, TrustedProxies proxies)
{
    private static readonly TimeSpan s_helloTimeout = TimeSpan.FromSeconds(10);

    public ConnectionDelegate Guard(ConnectionDelegate next, bool tls) => async connection =>
    {
        var address = (connection.RemoteEndPoint as IPEndPoint)?.Address;
        var slot = -1;
        if (address is not null && !proxies.Trusts(TrustedProxies.Normalize(address)))
        {
            slot = counters.Connections.Slot(address);
            if (!counters.Connections.TryEnter(slot, Limits().ConnectionsPerAddress))
            {
                connection.Abort();
                return;
            }
        }

        try
        {
            if (tls)
            {
                await CaptureFingerprintAsync(connection);
            }

            await next(connection);
        }
        finally
        {
            if (slot >= 0)
            {
                counters.Connections.Exit(slot);
            }
        }
    };

    public bool IsRefused(IPAddress address)
    {
        var snapshot = plans.Current();
        return snapshot.Deny.Contains(address) || snapshot.Blocked.Contains(address) || snapshot.Bans.Contains(address) || pending.Pending.Contains(address);
    }

    private ConnectionLimits Limits() => cluster.Current.Protection?.Limits ?? ConnectionLimits.Default;

    private static async Task CaptureFingerprintAsync(ConnectionContext connection)
    {
        using var timeout = new CancellationTokenSource(s_helloTimeout);
        var input = connection.Transport.Input;
        try
        {
            while (true)
            {
                var result = await input.ReadAsync(timeout.Token);
                var buffer = result.Buffer;
                var (done, fingerprint) = Read(buffer);
                input.AdvanceTo(buffer.Start, done ? buffer.Start : buffer.End);
                if (fingerprint is not null)
                {
                    connection.Features.Set(new TlsFingerprintFeature(fingerprint));
                }

                if (done || result.IsCompleted)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static (bool Done, string? Fingerprint) Read(ReadOnlySequence<byte> buffer)
    {
        if (buffer.Length < ClientHello.HeaderSize)
        {
            return (false, null);
        }

        Span<byte> header = stackalloc byte[ClientHello.HeaderSize];
        buffer.Slice(0, ClientHello.HeaderSize).CopyTo(header);
        if (ClientHello.RecordLength(header) is not { } length)
        {
            return (true, null);
        }

        if (buffer.Length < ClientHello.HeaderSize + length)
        {
            return (false, null);
        }

        var record = buffer.Slice(ClientHello.HeaderSize, length).ToArray();
        return (true, Ja4.Of(record));
    }
}
