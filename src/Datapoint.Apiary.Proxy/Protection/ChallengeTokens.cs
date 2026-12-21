using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Security.Tokens;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ChallengeTokens(IClusterState cluster, TimeProvider time)
{
    public const int Difficulty = 16;
    public const string Field = "__apiary";
    public const string Marker = "__apiary=challenge";
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan PassLifetime = TimeSpan.FromDays(1);
    private readonly byte[] _fallback = RandomNumberGenerator.GetBytes(32);

    public static string CookieName(bool https) => https ? "__Host-apiary-pass" : "apiary-pass";

    public string Issue(string host, IPAddress? address)
    {
        var issued = time.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        return $"{issued}.{nonce}.{Sign($"t|{issued}|{nonce}|{host}|{Network(address)}")}";
    }

    public ChallengeAnswer Check(string token, string? answer, string host, IPAddress? address)
    {
        var parts = token.Split('.');
        if (parts.Length != 3 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var issued)
            || !Matches(parts[2], $"t|{parts[0]}|{parts[1]}|{host}|{Network(address)}"))
        {
            return ChallengeAnswer.Invalid;
        }

        var age = time.GetUtcNow() - DateTimeOffset.FromUnixTimeSeconds(issued);
        if (age > Lifetime || age < TimeSpan.Zero)
        {
            return ChallengeAnswer.Expired;
        }

        if (string.IsNullOrEmpty(answer))
        {
            return age >= Wait ? ChallengeAnswer.Passed : ChallengeAnswer.TooSoon;
        }

        return LeadingZeroBits(SHA256.HashData(Encoding.ASCII.GetBytes($"{token}:{answer}"))) >= Difficulty ? ChallengeAnswer.Passed : ChallengeAnswer.Invalid;
    }

    public string Pass(string host, IPAddress? address)
    {
        var expires = (time.GetUtcNow() + PassLifetime).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"{expires}.{Sign($"p|{expires}|{host}|{Network(address)}")}";
    }

    public bool HasPass(string? cookie, string host, IPAddress? address)
    {
        var dot = cookie?.IndexOf('.') ?? -1;
        if (cookie is null || dot < 1)
        {
            return false;
        }

        var expires = cookie[..dot];
        return long.TryParse(expires, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && DateTimeOffset.FromUnixTimeSeconds(seconds) > time.GetUtcNow()
            && Matches(cookie[(dot + 1)..], $"p|{expires}|{host}|{Network(address)}");
    }

    public static int LeadingZeroBits(ReadOnlySpan<byte> hash)
    {
        var bits = 0;
        foreach (var value in hash)
        {
            if (value != 0)
            {
                return bits + BitOperationsLeadingZeros(value);
            }

            bits += 8;
        }

        return bits;
    }

    private static int BitOperationsLeadingZeros(byte value) => System.Numerics.BitOperations.LeadingZeroCount((uint)value) - 24;

    private static string Network(IPAddress? address) => address is null ? "" : BanNetworks.Wide(address);

    private string Sign(string text) => Base64Url.Encode(HMACSHA256.HashData(Key(), Encoding.UTF8.GetBytes(text)));

    private bool Matches(string signature, string text) =>
        Base64Url.TryDecode(signature) is { } given && CryptographicOperations.FixedTimeEquals(given, HMACSHA256.HashData(Key(), Encoding.UTF8.GetBytes(text)));

    private byte[] Key() => cluster.Current.Protection?.ChallengeKey is { } key ? Convert.FromBase64String(key) : _fallback;
}
