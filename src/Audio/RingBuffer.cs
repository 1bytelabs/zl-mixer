namespace ZLMixer.Audio;

/// <summary>
/// Buffer circular de amostras float (intercalado). Escrita e leitura protegidas por lock curto.
/// Se a escrita ultrapassar a capacidade, descarta as amostras mais antigas (mantém a latência limitada).
/// </summary>
public sealed class RingBuffer
{
    private readonly float[] _buf;
    private readonly object _lock = new();
    private int _read;
    private int _write;
    private int _count;
    private long _dropped;

    public RingBuffer(int capacitySamples)
    {
        _buf = new float[capacitySamples];
    }

    public int Capacity => _buf.Length;

    public int Count
    {
        get { lock (_lock) return _count; }
    }

    public long Dropped
    {
        get { lock (_lock) return _dropped; }
    }

    public void Write(float[] src, int offset, int count)
    {
        if (count <= 0) return;
        lock (_lock)
        {
            if (count > _buf.Length)
            {
                offset += count - _buf.Length;
                count = _buf.Length;
            }

            int free = _buf.Length - _count;
            if (count > free)
            {
                int drop = count - free;
                _read = (_read + drop) % _buf.Length;
                _count -= drop;
                _dropped += drop;
            }

            int first = System.Math.Min(count, _buf.Length - _write);
            System.Array.Copy(src, offset, _buf, _write, first);
            System.Array.Copy(src, offset + first, _buf, 0, count - first);
            _write = (_write + count) % _buf.Length;
            _count += count;
        }
    }

    public int Read(float[] dst, int offset, int count)
    {
        lock (_lock)
        {
            int n = System.Math.Min(count, _count);
            if (n <= 0) return 0;
            int first = System.Math.Min(n, _buf.Length - _read);
            System.Array.Copy(_buf, _read, dst, offset, first);
            System.Array.Copy(_buf, 0, dst, offset + first, n - first);
            _read = (_read + n) % _buf.Length;
            _count -= n;
            return n;
        }
    }

    public void Discard(int count)
    {
        lock (_lock)
        {
            int n = System.Math.Min(count, _count);
            if (n <= 0) return;
            _read = (_read + n) % _buf.Length;
            _count -= n;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _read = 0;
            _write = 0;
            _count = 0;
        }
    }
}
