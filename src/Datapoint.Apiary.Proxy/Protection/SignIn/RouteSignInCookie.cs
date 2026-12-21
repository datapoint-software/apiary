using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Security.Tokens;

namespace Datapoint.Apiary.Proxy.Protection.SignIn;

public static class RouteSignInCookie
{
    public const string Prefix = "__Host-apiary-sso-";
    public const string FlowName = Prefix + "flow";
    public const int MaximumGroups = 20;
    /// <summary>How long a sign-in counts before Apiary asks the provider again, silently while the person is still signed in there.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    /// <summary>How long the browser keeps the cookie, past its lifetime, so Apiary knows to try a silent sign-in.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromDays(7);

    public static string Name(Guid routeId) => Prefix + routeId.ToString("N");

    public static string Create(SignInGate gate, RouteIdentity identity)
    {
        var payload = Base64Url.Encode(JsonSerializer.SerializeToUtf8Bytes(identity, RouteSignInJsonContext.Default.RouteIdentity));
        return payload + "." + Sign(gate, payload);
    }

    public static RouteIdentity? Read(SignInGate gate, Guid routeId, string host, string? value, DateTimeOffset now)
    {
        var dot = value?.IndexOf('.', StringComparison.Ordinal) ?? -1;
        if (value is null || dot <= 0 || !Matches(Sign(gate, value[..dot]), value[(dot + 1)..]) || Base64Url.TryDecode(value[..dot]) is not { } json)
        {
            return null;
        }

        var identity = Parse(json);
        return identity is not null && IsValid(gate, identity, routeId, host, now) ? identity : null;
    }

    private static bool IsValid(SignInGate gate, RouteIdentity identity, Guid routeId, string host, DateTimeOffset now) =>
        identity.RouteId == routeId && string.Equals(identity.Host, host, StringComparison.OrdinalIgnoreCase)
        && identity.Expires > now.ToUnixTimeSeconds() && IsMember(gate, identity.Groups);

    public static bool IsMember(SignInGate gate, IReadOnlyList<string> groups)
    {
        if (gate.Groups.Count == 0)
        {
            return true;
        }

        foreach (var group in groups)
        {
            if (Contains(gate.Groups, group))
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<string> Kept(SignInGate gate, IReadOnlyList<string> groups)
    {
        var kept = new List<string>(Math.Min(groups.Count, MaximumGroups));
        foreach (var group in groups)
        {
            if (kept.Count < MaximumGroups && (gate.Groups.Count == 0 || Contains(gate.Groups, group)))
            {
                kept.Add(group);
            }
        }

        return kept;
    }

    private static bool Contains(IReadOnlyList<string> groups, string group)
    {
        foreach (var allowed in groups)
        {
            if (string.Equals(allowed, group, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static RouteIdentity? Parse(byte[] json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, RouteSignInJsonContext.Default.RouteIdentity);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Sign(SignInGate gate, string payload) =>
        Base64Url.Encode(HMACSHA256.HashData(Key(gate), Encoding.ASCII.GetBytes(payload)));

    private static byte[] Key(SignInGate gate)
    {
        var key = new byte[gate.CookieKey.Length];
        return Convert.TryFromBase64String(gate.CookieKey, key, out var written) && written >= 16 ? key[..written] : Encoding.UTF8.GetBytes(gate.CookieKey);
    }

    private static bool Matches(string expected, string actual) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(actual));
}
