namespace Datapoint.Apiary.Proxy.Protection;

public static class PercentDecoding
{
    public const int MaximumPasses = 2;

    public static int Decode(ReadOnlySpan<char> source, Span<char> destination)
    {
        var length = DecodeOnce(source, destination);
        for (var pass = 1; pass < MaximumPasses && destination[..length].Contains('%'); pass++)
        {
            length = DecodeOnce(destination[..length], destination);
        }

        return length;
    }

    private static int DecodeOnce(ReadOnlySpan<char> source, Span<char> destination)
    {
        var written = 0;
        for (var i = 0; i < source.Length && written < destination.Length; i++)
        {
            var c = source[i];
            if (c == '+')
            {
                destination[written++] = ' ';
                continue;
            }

            if (c == '%' && i + 2 < source.Length && Hex(source[i + 1]) is var high and >= 0 && Hex(source[i + 2]) is var low and >= 0)
            {
                destination[written++] = (char)((high << 4) | low);
                i += 2;
                continue;
            }

            destination[written++] = c;
        }

        return written;
    }

    private static int Hex(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1,
    };
}
