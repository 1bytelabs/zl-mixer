using System;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ZLMixer.Audio;

/// <summary>
/// Envia áudio do mixer para o servidor USB/IP (127.0.0.1:3241, só local).
/// id 0 = Live, id 1 = Microfone. Quadro: 1 byte id, 4 bytes big-endian com o tamanho, PCM 16 bits estéreo.
/// Se o servidor não estiver ouvindo, tenta de novo e descarta o áudio enquanto isso.
/// </summary>
public sealed class FeedSender : IDisposable
{
    private const int Port = 3241;
    private const int ChunkSamples = 960;                       // 10 ms estéreo
    private const int MaxSamples = AudioEngine.Rate * 2 * 300 / 1000;

    private readonly RingBuffer[] _rings =
    {
        new RingBuffer(AudioEngine.Rate * 2 * 2),
        new RingBuffer(AudioEngine.Rate * 2 * 2),
    };
    private volatile bool _running;
    private Thread _thread;

    public void Start()
    {
        _running = true;
        _thread = new Thread(Run) { IsBackground = true, Name = "feed-mixer" };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(1000);
    }

    /// <summary>Recebe amostras estéreo float para o dispositivo <paramref name="id"/> (0 = Live, 1 = Microfone).</summary>
    public void Push(int id, float[] stereo, int count)
    {
        var r = _rings[id];
        if (r.Count + count > MaxSamples)
            r.Discard(r.Count + count - MaxSamples);
        r.Write(stereo, 0, count);
    }

    private void Run()
    {
        var samples = new float[ChunkSamples];
        var pcm = new byte[ChunkSamples * 2];
        var header = new byte[5];
        TcpClient tcp = null;
        NetworkStream ns = null;

        while (_running)
        {
            if (ns == null)
            {
                try
                {
                    tcp = new TcpClient();
                    tcp.Connect(IPAddress.Loopback, Port);
                    ns = tcp.GetStream();
                }
                catch
                {
                    tcp?.Dispose();
                    tcp = null;
                    Thread.Sleep(500);
                    continue;
                }
            }

            bool sent = false;
            try
            {
                for (int id = 0; id < _rings.Length; id++)
                {
                    var r = _rings[id];
                    // Sem controle de velocidade aqui, de propósito: este lado puxa o áudio assim que ele chega
                    // (a fila nunca chega ao alvo), então um controle ficaria preso no limite e cortaria
                    // alguns quadros a cada bloco, um estalo ~100 vezes por segundo. O mixer escreve com relógio
                    // exato e o servidor consome pelo mesmo relógio do Windows: não há deriva a compensar.
                    if (r.Count < ChunkSamples) continue;
                    r.Read(samples, 0, ChunkSamples);
                    ToPcm(samples, pcm);
                    header[0] = (byte)id;
                    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(1), pcm.Length);
                    ns.Write(header, 0, header.Length);
                    ns.Write(pcm, 0, pcm.Length);
                    sent = true;
                }
            }
            catch
            {
                ns.Dispose();
                tcp.Dispose();
                ns = null;
                tcp = null;
            }

            if (!sent) Thread.Sleep(2);
        }

        ns?.Dispose();
        tcp?.Dispose();
    }

    private static void ToPcm(float[] src, byte[] dst)
    {
        for (int i = 0; i < src.Length; i++)
        {
            float v = Math.Clamp(src[i], -1f, 1f);
            BinaryPrimitives.WriteInt16LittleEndian(dst.AsSpan(i * 2), (short)(v * 32767f));
        }
    }

    public void Dispose() => Stop();
}
