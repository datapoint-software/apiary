using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Datapoint.Apiary.Proxy.Protection;

public static class Ja4
{
    private const byte ClientHelloType = 1;
    private const ushort ServerName = 0x0000;
    private const ushort Alpn = 0x0010;
    private const ushort SignatureAlgorithms = 0x000d;
    private const ushort SupportedVersions = 0x002b;
    private const string NoHash = "000000000000";

    public static string? Of(ReadOnlySpan<byte> handshake)
    {
        var reader = new Reader(handshake);
        if (reader.Byte() != ClientHelloType)
        {
            return null;
        }

        reader.Skip(3);
        var version = reader.UInt16();
        reader.Skip(32);
        reader.Skip(reader.Byte());
        var ciphers = Values(reader.Take(reader.UInt16()));
        reader.Skip(reader.Byte());
        if (reader.Remaining < 2)
        {
            return null;
        }

        var hello = new Hello(version, ciphers);
        var extensions = new Reader(reader.Take(reader.UInt16()));
        while (extensions.Remaining >= 4)
        {
            hello.Add(extensions.UInt16(), extensions.Take(extensions.UInt16()));
        }

        return hello.Fingerprint();
    }

    private static List<ushort> Values(ReadOnlySpan<byte> data)
    {
        var values = new List<ushort>(data.Length / 2);
        for (var i = 0; i + 1 < data.Length; i += 2)
        {
            var value = BinaryPrimitives.ReadUInt16BigEndian(data[i..]);
            if (!IsGrease(value))
            {
                values.Add(value);
            }
        }

        return values;
    }

    private static bool IsGrease(ushort value) => (value & 0x0f0f) == 0x0a0a && (value >> 8) == (value & 0xff);

    private static string Hash(IEnumerable<string> parts, string? suffix = null)
    {
        var text = string.Join(',', parts);
        if (text.Length == 0 && suffix is null)
        {
            return NoHash;
        }

        var input = suffix is null ? text : $"{text}_{suffix}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(input)))[..12];
    }

    private static string Hex(ushort value) => value.ToString("x4", CultureInfo.InvariantCulture);

    private sealed class Hello(ushort legacyVersion, List<ushort> ciphers)
    {
        private readonly List<ushort> _extensions = [];
        private List<ushort> _signatures = [];
        private ushort _version = legacyVersion;
        private bool _sni;
        private string _alpn = "00";

        public void Add(ushort type, ReadOnlySpan<byte> data)
        {
            if (IsGrease(type))
            {
                return;
            }

            _extensions.Add(type);
            switch (type)
            {
                case ServerName:
                    _sni = true;
                    break;
                case Alpn:
                    _alpn = AlpnOf(data);
                    break;
                case SignatureAlgorithms when data.Length >= 2:
                    _signatures = Values(data[2..]);
                    break;
                case SupportedVersions when data.Length >= 1:
                    _version = Values(data[1..]).DefaultIfEmpty(_version).Max();
                    break;
            }
        }

        public string Fingerprint()
        {
            var counts = string.Create(CultureInfo.InvariantCulture, $"{Math.Min(ciphers.Count, 99):D2}{Math.Min(_extensions.Count, 99):D2}");
            var cipherHash = Hash(ciphers.Order().Select(Hex));
            var extensionHash = Hash(
                _extensions.Where(e => e is not ServerName and not Alpn).Order().Select(Hex),
                _signatures.Count == 0 ? null : string.Join(',', _signatures.Select(Hex)));
            return $"t{VersionText(_version)}{(_sni ? 'd' : 'i')}{counts}{_alpn}_{cipherHash}_{extensionHash}";
        }

        private static string VersionText(ushort version) => version switch
        {
            0x0304 => "13",
            0x0303 => "12",
            0x0302 => "11",
            0x0301 => "10",
            0x0300 => "s3",
            _ => "00",
        };

        private static string AlpnOf(ReadOnlySpan<byte> data)
        {
            if (data.Length < 4 || data[2] == 0 || data.Length < 3 + data[2])
            {
                return "00";
            }

            var first = data.Slice(3, data[2]);
            var (a, b) = ((char)first[0], (char)first[^1]);
            if (char.IsAsciiLetterOrDigit(a) && char.IsAsciiLetterOrDigit(b))
            {
                return $"{a}{b}";
            }

            var hex = Convert.ToHexStringLower(first);
            return $"{hex[0]}{hex[^1]}";
        }
    }

    private ref struct Reader(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> _data = data;
        private bool _failed;

        public readonly int Remaining => _failed ? 0 : _data.Length;

        public byte Byte() => Take(1) is [var value] ? value : (byte)0;

        public ushort UInt16() => Take(2) is { Length: 2 } bytes ? BinaryPrimitives.ReadUInt16BigEndian(bytes) : (ushort)0;

        public void Skip(int count) => Take(count);

        public ReadOnlySpan<byte> Take(int count)
        {
            if (_failed || count > _data.Length)
            {
                _failed = true;
                _data = [];
                return [];
            }

            var taken = _data[..count];
            _data = _data[count..];
            return taken;
        }
    }
}
