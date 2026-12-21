using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;

namespace Datapoint.Apiary.Proxy.Protection.Countries;

public sealed class MaxMindDatabase
{
    private const int MaximumMetadata = 128 * 1024;
    private const int Separator = 16;
    private static readonly byte[] s_marker = [0xAB, 0xCD, 0xEF, .. "MaxMind.com"u8];
    private readonly byte[] _data;
    private readonly int _nodeCount;
    private readonly int _recordSize;
    private readonly int _dataStart;
    private readonly int _ipv4Start;
    private readonly int _ipVersion;
    private readonly ConcurrentDictionary<int, string?> _countries = new();

    private MaxMindDatabase(byte[] data, int nodeCount, int recordSize, int ipVersion)
    {
        _data = data;
        _nodeCount = nodeCount;
        _recordSize = recordSize;
        _ipVersion = ipVersion;
        _dataStart = (recordSize * 2 / 8 * nodeCount) + Separator;
        _ipv4Start = ipVersion == 6 ? Ipv4Start() : 0;
    }

    public static MaxMindDatabase Open(byte[] data)
    {
        var at = data.AsSpan(Math.Max(0, data.Length - MaximumMetadata)).LastIndexOf(s_marker);
        if (at < 0)
        {
            throw new InvalidDataException("The file isn't a MaxMind DB: its metadata marker is missing.");
        }

        var start = Math.Max(0, data.Length - MaximumMetadata) + at + s_marker.Length;
        var decoder = new MaxMindDecoder(data, start);
        var metadata = decoder.Decode(start, out _) as Dictionary<string, object?>;
        var nodeCount = metadata is null ? null : Number(metadata, "node_count");
        var recordSize = metadata is null ? null : Number(metadata, "record_size");
        var ipVersion = metadata is null ? null : Number(metadata, "ip_version");
        if (nodeCount is not (> 0 and < int.MaxValue / 8) || recordSize is not (24 or 28 or 32) || ipVersion is not (4 or 6)
            || (recordSize.Value * 2 / 8 * nodeCount.Value) + Separator > start)
        {
            throw new InvalidDataException("The file isn't a MaxMind DB that Apiary can read: its metadata is incomplete.");
        }

        return new MaxMindDatabase(data, (int)nodeCount.Value, (int)recordSize.Value, (int)ipVersion.Value);
    }

    public string? CountryOf(IPAddress address)
    {
        var record = Find(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
        return record < 0 ? null : _countries.GetOrAdd(record, CountryAt);
    }

    private int Find(IPAddress address)
    {
        Span<byte> bytes = stackalloc byte[16];
        if (!address.TryWriteBytes(bytes, out var written) || (written == 16 && _ipVersion == 4))
        {
            return -1;
        }

        var node = written == 4 ? _ipv4Start : 0;
        for (var bit = 0; bit < written * 8 && node < _nodeCount; bit++)
        {
            node = Record(node, (bytes[bit >> 3] >> (7 - (bit & 7))) & 1);
        }

        return node > _nodeCount ? node - _nodeCount - Separator : -1;
    }

    private int Ipv4Start()
    {
        var node = 0;
        for (var bit = 0; bit < 96 && node < _nodeCount; bit++)
        {
            node = Record(node, 0);
        }

        return node;
    }

    private int Record(int node, int right)
    {
        var span = _data.AsSpan();
        switch (_recordSize)
        {
            case 24:
                var at24 = (node * 6) + (right * 3);
                return (span[at24] << 16) | (span[at24 + 1] << 8) | span[at24 + 2];
            case 28:
                var at28 = node * 7;
                var middle = span[at28 + 3];
                return right == 0
                    ? ((middle & 0xF0) << 20) | (span[at28] << 16) | (span[at28 + 1] << 8) | span[at28 + 2]
                    : ((middle & 0x0F) << 24) | (span[at28 + 4] << 16) | (span[at28 + 5] << 8) | span[at28 + 6];
            default:
                return (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(span[((node * 8) + (right * 4))..]), int.MaxValue);
        }
    }

    private string? CountryAt(int offset)
    {
        var decoder = new MaxMindDecoder(_data, _dataStart);
        if (_dataStart + offset >= _data.Length || decoder.Decode(_dataStart + offset, out _) is not Dictionary<string, object?> record)
        {
            return null;
        }

        return Code(record, "country") ?? Code(record, "registered_country") ?? Valid(record.GetValueOrDefault("country_code") as string);
    }

    private static string? Code(Dictionary<string, object?> record, string key) =>
        record.GetValueOrDefault(key) is Dictionary<string, object?> country ? Valid(country.GetValueOrDefault("iso_code") as string) : null;

    private static string? Valid(string? code) =>
        code is { Length: 2 } && char.IsAsciiLetter(code[0]) && char.IsAsciiLetter(code[1]) ? code.ToUpperInvariant() : null;

    private static long? Number(Dictionary<string, object?> metadata, string key) => metadata.GetValueOrDefault(key) switch
    {
        long value => value,
        ulong value when value <= long.MaxValue => (long)value,
        _ => null,
    };
}
