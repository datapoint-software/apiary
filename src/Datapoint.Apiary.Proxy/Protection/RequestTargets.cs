using System.Text.Unicode;

namespace Datapoint.Apiary.Proxy.Protection;

public static class RequestTargets
{
    private const int MaximumChecked = 8192;

    public static bool IsUnsafePath(ReadOnlySpan<char> rawTarget)
    {
        var query = rawTarget.IndexOf('?');
        var path = query < 0 ? rawTarget : rawTarget[..query];
        if (path.Length > MaximumChecked || path.Contains('\\') || path.Contains('\0'))
        {
            return true;
        }

        if (path.Contains("%2f", StringComparison.OrdinalIgnoreCase) || path.Contains("%5c", StringComparison.OrdinalIgnoreCase)
            || path.Contains("%00", StringComparison.Ordinal) || path.Contains("%2e", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return HasDotDotSegment(path) || !IsValidUtf8(path);
    }

    private static bool HasDotDotSegment(ReadOnlySpan<char> path)
    {
        foreach (var range in path.Split('/'))
        {
            if (path[range] is "..")
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidUtf8(ReadOnlySpan<char> path)
    {
        if (!path.Contains('%'))
        {
            return true;
        }

        Span<byte> bytes = stackalloc byte[path.Length];
        var written = 0;
        for (var i = 0; i < path.Length; i++)
        {
            if (path[i] == '%' && i + 2 < path.Length && byte.TryParse(path.Slice(i + 1, 2), System.Globalization.NumberStyles.HexNumber, null, out var value))
            {
                bytes[written++] = value;
                i += 2;
                continue;
            }

            bytes[written++] = path[i] <= 0xff ? (byte)path[i] : (byte)0xff;
        }

        return Utf8.IsValid(bytes[..written]);
    }
}
