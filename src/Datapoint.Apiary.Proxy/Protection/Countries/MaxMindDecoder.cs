using System.Buffers.Binary;
using System.Text;

namespace Datapoint.Apiary.Proxy.Protection.Countries;

public sealed class MaxMindDecoder(byte[] data, int sectionStart)
{
    private const int MaximumDepth = 16;
    private const int MaximumEntries = 4096;
    private int _depth;

    public object? Decode(int offset, out int next)
    {
        if (++_depth > MaximumDepth)
        {
            throw new InvalidDataException("The MaxMind DB nests data too deeply.");
        }

        try
        {
            return DecodeCore(offset, out next);
        }
        finally
        {
            _depth--;
        }
    }

    private object? DecodeCore(int offset, out int next)
    {
        var control = Byte(offset++);
        var type = control >> 5;
        if (type == 1)
        {
            var target = Pointer(control, offset, out next);
            return Decode(sectionStart + target, out _);
        }

        if (type == 0)
        {
            type = 7 + Byte(offset++);
        }

        var size = Size(control & 0x1f, ref offset);
        return Value(type, size, offset, out next);
    }

    private object? Value(int type, int size, int offset, out int next)
    {
        next = offset + (type is 7 or 11 or 14 ? 0 : size);
        Check(next);
        return type switch
        {
            2 => Encoding.UTF8.GetString(data, offset, size),
            3 when size == 8 => BinaryPrimitives.ReadDoubleBigEndian(data.AsSpan(offset, 8)),
            4 => data.AsSpan(offset, size).ToArray(),
            5 or 6 or 9 => Unsigned(offset, size),
            7 => Map(size, offset, out next),
            8 => (long)(int)Unsigned(offset, size),
            10 => null,
            11 => Array(size, offset, out next),
            14 => size != 0,
            15 when size == 4 => (double)BinaryPrimitives.ReadSingleBigEndian(data.AsSpan(offset, 4)),
            _ => null,
        };
    }

    private Dictionary<string, object?> Map(int size, int offset, out int next)
    {
        Limit(size);
        var map = new Dictionary<string, object?>(size, StringComparer.Ordinal);
        for (var i = 0; i < size; i++)
        {
            var key = Decode(offset, out offset) as string ?? throw new InvalidDataException("A key in the MaxMind DB isn't text.");
            map[key] = Decode(offset, out offset);
        }

        next = offset;
        return map;
    }

    private List<object?> Array(int size, int offset, out int next)
    {
        Limit(size);
        var list = new List<object?>(size);
        for (var i = 0; i < size; i++)
        {
            list.Add(Decode(offset, out offset));
        }

        next = offset;
        return list;
    }

    private long Unsigned(int offset, int size)
    {
        if (size > 8)
        {
            return 0;
        }

        long value = 0;
        for (var i = 0; i < size; i++)
        {
            value = (value << 8) | data[offset + i];
        }

        return value;
    }

    private int Size(int size, ref int offset)
    {
        switch (size)
        {
            case < 29:
                return size;
            case 29:
                return 29 + Byte(offset++);
            case 30:
                var two = (Byte(offset) << 8) | Byte(offset + 1);
                offset += 2;
                return 285 + two;
            default:
                var three = (Byte(offset) << 16) | (Byte(offset + 1) << 8) | Byte(offset + 2);
                offset += 3;
                return 65821 + three;
        }
    }

    private int Pointer(int control, int offset, out int next)
    {
        var length = ((control >> 3) & 0x3) + 1;
        next = offset + length;
        Check(next);
        var value = length == 4 ? 0 : control & 0x7;
        for (var i = 0; i < length; i++)
        {
            value = (value << 8) | data[offset + i];
        }

        return length switch
        {
            2 => value + 2048,
            3 => value + 526336,
            _ => value,
        };
    }

    private int Byte(int offset)
    {
        Check(offset + 1);
        return data[offset];
    }

    private void Check(int end)
    {
        if (end >= 0 && end <= data.Length)
        {
            return;
        }

        throw new InvalidDataException("The MaxMind DB ends in the middle of a value.");
    }

    private static void Limit(int size)
    {
        if (size <= MaximumEntries)
        {
            return;
        }

        throw new InvalidDataException("A map or array in the MaxMind DB is too large.");
    }
}
