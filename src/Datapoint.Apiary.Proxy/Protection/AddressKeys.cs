using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Proxy.Protection;

public static class AddressKeys
{
    public static int Hash(IPAddress address, int seed)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out var written);
        var length = address.AddressFamily == AddressFamily.InterNetworkV6 ? 8 : written;
        var hash = new HashCode();
        hash.Add(seed);
        hash.AddBytes(bytes[..length]);
        return hash.ToHashCode();
    }
}
