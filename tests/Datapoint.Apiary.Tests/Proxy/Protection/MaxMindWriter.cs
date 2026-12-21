using System.Buffers.Binary;
using System.Net;
using System.Text;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

internal static class MaxMindWriter
{
    public static byte[] Countries(int recordSize, params (string Network, string Country)[] networks)
    {
        var data = new List<byte>();
        var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        var nodes = new List<int[]> { new[] { -1, -1 } };
        foreach (var (network, country) in networks)
        {
            if (!offsets.TryGetValue(country, out var offset))
            {
                offset = data.Count;
                offsets[country] = offset;
                data.AddRange(Map(("country", Map(("iso_code", Text(country))))));
            }

            Insert(nodes, Bits(network), offset);
        }

        var count = nodes.Count;
        var tree = new List<byte>();
        foreach (var node in nodes)
        {
            tree.AddRange(Records(recordSize, Value(node[0], count), Value(node[1], count)));
        }

        var metadata = Map(
            ("node_count", Unsigned(6, count)),
            ("record_size", Unsigned(5, recordSize)),
            ("ip_version", Unsigned(5, 6)),
            ("database_type", Text("Test-Country")));
        return [.. tree, .. new byte[16], .. data, 0xAB, 0xCD, 0xEF, .. "MaxMind.com"u8, .. metadata];
    }

    private static int Value(int record, int count) => record switch
    {
        -1 => count,
        <= -2 => count + 16 + (-record - 2),
        _ => record,
    };

    private static void Insert(List<int[]> nodes, List<int> bits, int offset)
    {
        var node = 0;
        for (var i = 0; i < bits.Count - 1; i++)
        {
            if (nodes[node][bits[i]] < 0)
            {
                nodes.Add([-1, -1]);
                nodes[node][bits[i]] = nodes.Count - 1;
            }

            node = nodes[node][bits[i]];
        }

        nodes[node][bits[^1]] = -2 - offset;
    }

    private static List<int> Bits(string network)
    {
        var slash = network.IndexOf('/', StringComparison.Ordinal);
        var address = IPAddress.Parse(network[..slash]);
        var prefix = int.Parse(network[(slash + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        var bytes = address.MapToIPv6().GetAddressBytes();
        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            bytes = [.. new byte[12], .. address.GetAddressBytes()];
            prefix += 96;
        }

        var bits = new List<int>(prefix);
        for (var i = 0; i < prefix; i++)
        {
            bits.Add((bytes[i >> 3] >> (7 - (i & 7))) & 1);
        }

        return bits;
    }

    private static byte[] Records(int recordSize, int left, int right)
    {
        switch (recordSize)
        {
            case 24:
                return [(byte)(left >> 16), (byte)(left >> 8), (byte)left, (byte)(right >> 16), (byte)(right >> 8), (byte)right];
            case 28:
                return [(byte)(left >> 16), (byte)(left >> 8), (byte)left, (byte)(((left >> 20) & 0xF0) | ((right >> 24) & 0x0F)), (byte)(right >> 16), (byte)(right >> 8), (byte)right];
            default:
                var bytes = new byte[8];
                BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)left);
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4), (uint)right);
                return bytes;
        }
    }

    private static byte[] Map(params (string Key, byte[] Value)[] entries)
    {
        var bytes = new List<byte> { (byte)((7 << 5) | entries.Length) };
        foreach (var (key, value) in entries)
        {
            bytes.AddRange(Text(key));
            bytes.AddRange(value);
        }

        return [.. bytes];
    }

    private static byte[] Text(string text)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        return [(byte)((2 << 5) | utf8.Length), .. utf8];
    }

    private static byte[] Unsigned(int type, int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)value);
        return [(byte)((type << 5) | 4), .. bytes];
    }
}
