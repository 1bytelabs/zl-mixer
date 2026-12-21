using System;

namespace ZLMixer.Audio;

/// <summary>
/// Conversão de taxa assíncrona e adaptativa de uma fila de áudio estéreo (ASRC).
///
/// Cada dispositivo de áudio tem o seu próprio relógio (cristal). Dois relógios nunca andam exatamente
/// juntos: a diferença típica é de dezenas de ppm, e ela acumularia (ou esvaziaria) a fila aos poucos.
/// Em vez de descartar ou repetir trechos (cada um vira um estalo), a leitura da fila é feita com uma
/// razão de velocidade levemente diferente de 1, que mantém a fila perto do alvo.
///
/// Como funciona:
///  - O nível da fila é medido a cada leitura e suavizado (média móvel exponencial, ~1 s). O nível
///    instantâneo balança vários milissegundos a cada ciclo; usá-lo direto modularia a velocidade e
///    soaria como rugosidade.
///  - A razão é proporcional ao erro suavizado e limitada a ±0,5%. Com o ganho usado, a fila volta ao
///    alvo em cerca de 1 s e o erro em regime fica abaixo de 1 ms para derivas de até 1000 ppm.
///  - A interpolação é cúbica (Catmull-Rom, 4 pontos): mantém os agudos e distorce bem menos que a linear.
/// O tamanho dos buffers não muda.
/// </summary>
public sealed class Resampler
{
    private const double MaxAdjust = 0.005;      // ±0,5%
    private const double FillTauSeconds = 0.7;   // suavização do nível medido
    private const double LoopTauSeconds = 1.0;   // constante de tempo do controle

    private readonly float[] _in = new float[8192];  // estéreo intercalado, 4096 quadros
    private int _inFrames;                            // quadros válidos em _in
    private double _pos;                              // posição fracionária em _in
    private double _fillAvg;                          // nível suavizado da fila, em quadros
    private bool _fillInit;

    /// <summary>Razão atual (quadros de entrada consumidos por quadro de saída). Só para diagnóstico.</summary>
    public double Ratio { get; private set; } = 1.0;

    public Resampler()
    {
        Reset();
    }

    /// <summary>Amostras já tiradas da fila e ainda não entregues. Conta no nível do buffer.</summary>
    public int PendingSamples => (int)Math.Max(0, (_inFrames - _pos) * 2);

    /// <summary>Descarta o que estiver guardado (usar após uma falta, antes de religar).</summary>
    public void Reset()
    {
        // Um quadro de silêncio antes do início: a interpolação cúbica precisa do quadro anterior.
        _in[0] = 0f;
        _in[1] = 0f;
        _inFrames = 1;
        _pos = 1.0;
        _fillInit = false;
        Ratio = 1.0;
    }

    /// <summary>
    /// Gera 'frames' quadros estéreo em 'dst' a partir de 'ring'. Devolve quantas amostras foram escritas
    /// (frames * 2 quando a fila tinha áudio suficiente).
    /// </summary>
    /// <param name="targetFrames">Nível desejado da fila, em quadros da fila.</param>
    /// <param name="outRate">Taxa de quem consome (Hz); define o tempo de cada chamada.</param>
    /// <param name="nominal">Quadros de entrada por quadro de saída quando as taxas diferem (ex.: 48000/44100).</param>
    /// <param name="adapt">Falso no relógio mestre (quem manda no ritmo): a razão fica fixa no valor nominal.</param>
    public int Produce(RingBuffer ring, float[] dst, int frames, double targetFrames, double outRate, double nominal = 1.0, bool adapt = true)
    {
        // Nível atual da fila (inclui o que já foi retirado dela) e sua média suavizada.
        double fill = ring.Count / 2.0 + (_inFrames - _pos);
        double dt = frames / outRate;
        if (!_fillInit)
        {
            _fillAvg = fill;
            _fillInit = true;
        }
        else
        {
            double a = 1.0 - Math.Exp(-dt / FillTauSeconds);
            _fillAvg += (fill - _fillAvg) * a;
        }

        // Ganho tal que 1 quadro de erro corrija a velocidade em 1/(taxa * constante de tempo).
        double kp = 1.0 / (outRate * LoopTauSeconds);
        double adj = adapt ? Math.Clamp((_fillAvg - targetFrames) * kp, -MaxAdjust, MaxAdjust) : 0.0;
        double step = nominal * (1.0 + adj);
        Ratio = step;

        int produced = 0;
        while (produced < frames)
        {
            int i = (int)_pos;
            // A interpolação usa os quadros i-1, i, i+1 e i+2.
            if (i + 2 >= _inFrames)
            {
                if (!Refill(ring)) break;
                continue;
            }
            double f = _pos - i;
            int p0 = (i - 1) * 2, p1 = i * 2, p2 = (i + 1) * 2, p3 = (i + 2) * 2;
            dst[produced * 2] = Cubic(_in[p0], _in[p1], _in[p2], _in[p3], f);
            dst[produced * 2 + 1] = Cubic(_in[p0 + 1], _in[p1 + 1], _in[p2 + 1], _in[p3 + 1], f);
            produced++;
            _pos += step;
        }

        // Descarta os quadros já percorridos, mantendo um antes da posição para a interpolação.
        int drop = (int)_pos - 1;
        if (drop > 0 && drop <= _inFrames)
        {
            int remain = _inFrames - drop;
            Array.Copy(_in, drop * 2, _in, 0, remain * 2);
            _inFrames = remain;
            _pos -= drop;
        }
        return produced * 2;
    }

    private static float Cubic(float p0, float p1, float p2, float p3, double f)
    {
        double c1 = 0.5 * (p2 - p0);
        double c2 = p0 - 2.5 * p1 + 2.0 * p2 - 0.5 * p3;
        double c3 = 0.5 * (p3 - p0) + 1.5 * (p1 - p2);
        return (float)(((c3 * f + c2) * f + c1) * f + p1);
    }

    private bool Refill(RingBuffer ring)
    {
        int space = (_in.Length / 2) - _inFrames;
        int want = Math.Min(space, 1024) * 2;
        if (want <= 0) return false;
        int n = ring.Read(_in, _inFrames * 2, want);
        if (n <= 0) return false;
        _inFrames += n / 2;
        return true;
    }
}
