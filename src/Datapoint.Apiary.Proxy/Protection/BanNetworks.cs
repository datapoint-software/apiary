using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Proxy.Protection;

public static class BanNetworks
{
    public static string Of(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6 ? Masked(address, 64) : address.ToString();
    }

    public static string Wide(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6 ? Masked(address, 64) : Masked(address, 24);
    }

    private static string Masked(IPAddress address, int prefix) => $"{new IPNetwork(Base(address, prefix), prefix)}";

    private static IPAddress Base(IPAddress address, int prefix)
    {
        var bytes = address.GetAddressBytes();
        for (var bit = prefix; bit < bytes.Length * 8; bit++)
        {
            bytes[bit / 8] &= (byte)~(0x80 >> (bit % 8));
        }

        return new IPAddress(bytes);
    }
}
