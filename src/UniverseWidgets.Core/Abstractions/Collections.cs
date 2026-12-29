namespace UniverseWidgets.Core.Abstractions;

public sealed class RingBuffer<T>
{
    private readonly T[] _buffer;
    private int _head;
    private int _count;

    public RingBuffer(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        }

        _buffer = new T[capacity];
    }

    public int Capacity => _buffer.Length;
    public int Count => _count;

    public void Push(T value)
    {
        _buffer[_head] = value;
        _head = (_head + 1) % _buffer.Length;
        if (_count < _buffer.Length)
        {
            _count++;
        }
    }

    public T[] ToArray()
    {
        var result = new T[_count];
        var start = (_head - _count + _buffer.Length) % _buffer.Length;
        for (int i = 0; i < _count; i++)
        {
            result[i] = _buffer[(start + i) % _buffer.Length];
        }

        return result;
    }

    public void Clear()
    {
        Array.Clear(_buffer);
        _head = 0;
        _count = 0;
    }
}

public static class ByteFormatter
{
    private static readonly string[] Suffixes = ["B", "KB", "MB", "GB", "TB"];

    public static string FormatBytes(ulong bytes, int decimals = 1)
    {
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < Suffixes.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{Math.Round(value, decimals).ToString($"F{decimals}", System.Globalization.CultureInfo.CurrentCulture)} {Suffixes[unit]}";
    }

    public static string FormatRate(double bytesPerSecond)
    {
        if (bytesPerSecond < 0)
        {
            bytesPerSecond = 0;
        }

        return $"{FormatBytes((ulong)bytesPerSecond, bytesPerSecond >= 1024 * 1024 ? 2 : 1)}/s";
    }
}
