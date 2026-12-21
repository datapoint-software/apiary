using System.Text;
using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection.SignIn;

public static class IdentityHeaders
{
    public const string Email = "X-Apiary-User-Email";
    public const string Name = "X-Apiary-User-Name";
    public const string Groups = "X-Apiary-User-Groups";

    public static void Strip(IHeaderDictionary headers)
    {
        headers.Remove(Email);
        headers.Remove(Name);
        headers.Remove(Groups);
    }

    public static void Set(IHeaderDictionary headers, RouteIdentity identity)
    {
        headers[Email] = Encode(identity.Email);
        headers[Name] = Encode(identity.Name);
        var groups = new StringBuilder();
        foreach (var group in identity.Groups)
        {
            groups.Append(groups.Length == 0 ? "" : ",").Append(Encode(group));
        }

        headers[Groups] = groups.ToString();
    }

    public static string Encode(string text)
    {
        if (IsPlain(text))
        {
            return text;
        }

        var encoded = new StringBuilder(text.Length * 3);
        Span<byte> bytes = stackalloc byte[4];
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is >= 0x20 and < 0x7f and not '%' and not ',')
            {
                encoded.Append((char)rune.Value);
                continue;
            }

            var length = rune.EncodeToUtf8(bytes);
            foreach (var b in bytes[..length])
            {
                encoded.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return encoded.ToString();
    }

    private static bool IsPlain(string text)
    {
        foreach (var c in text)
        {
            if (c is < (char)0x20 or >= (char)0x7f or '%' or ',')
            {
                return false;
            }
        }

        return true;
    }
}
