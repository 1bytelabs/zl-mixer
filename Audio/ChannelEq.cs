using System;
using System.Globalization;

namespace ZLMixer.Audio;

/// <summary>
/// Equalizador de 5 bandas (filtro peaking, RBJ) mais "ganho antes do fader", aplicado a um canal
/// estéreo entrelaçado. Os ajustes são escritos pela tela (thread da interface) e reconstruídos com
/// <see cref="Rebuild"/>; o áudio lê os coeficientes já prontos, sem travar.
/// </summary>
public sealed class ChannelEq
{
    public const int Bands = 5;

    /// <summary>Ajustes (lidos e escritos pela tela).</summary>
    public bool Enabled;
    public double PreDb;
    /// <summary>Preset escolhido por último (vazio = flat/padrão). Fica salvo para voltar ao abrir.</summary>
    public string PresetName = "";
    public readonly double[] Hz = { 60, 250, 1000, 4000, 12000 };
    public readonly double[] GainDb = new double[Bands];
    public readonly double[] Q = { 1.1, 1.1, 1.1, 1.1, 1.1 };

    private sealed class Coef { public double B0, B1, B2, A1, A2; }

    private volatile Coef[] _coef = new Coef[Bands];   // null = banda neutra
    private volatile float _pre = 1f;
    private volatile bool _active;

    // Estado do filtro por banda e canal (L = 0, R = 1). Só a thread de mistura mexe nisso.
    private readonly double[,] _x1 = new double[Bands, 2];
    private readonly double[,] _x2 = new double[Bands, 2];
    private readonly double[,] _y1 = new double[Bands, 2];
    private readonly double[,] _y2 = new double[Bands, 2];

    /// <summary>Recalcula os coeficientes a partir dos ajustes atuais. Chamar sempre que um ajuste mudar.</summary>
    public void Rebuild()
    {
        var coefs = new Coef[Bands];
        for (int b = 0; b < Bands; b++)
        {
            if (Math.Abs(GainDb[b]) < 0.05) continue;
            coefs[b] = Peaking(Hz[b], GainDb[b], Q[b]);
        }
        _pre = (float)Math.Pow(10, PreDb / 20.0);
        _coef = coefs;
        _active = Enabled;
    }

    private static Coef Peaking(double f, double dB, double q)
    {
        f = Math.Clamp(f, 20, 20000);
        q = Math.Clamp(q, 0.1, 10);
        double a = Math.Pow(10, dB / 40.0);
        double w0 = 2 * Math.PI * f / AudioEngine.Rate;
        double alpha = Math.Sin(w0) / (2 * q);
        double cos = Math.Cos(w0);
        double a0 = 1 + alpha / a;
        return new Coef
        {
            B0 = (1 + alpha * a) / a0,
            B1 = -2 * cos / a0,
            B2 = (1 - alpha * a) / a0,
            A1 = -2 * cos / a0,
            A2 = (1 - alpha / a) / a0,
        };
    }

    /// <summary>Processa um bloco estéreo entrelaçado (L, R, L, R...) no lugar.</summary>
    public void Process(float[] buf)
    {
        if (!_active) return;
        var coef = _coef;
        double pre = _pre;
        for (int i = 0; i < buf.Length; i += 2)
        {
            for (int ch = 0; ch < 2; ch++)
            {
                double x = buf[i + ch] * pre;
                for (int b = 0; b < Bands; b++)
                {
                    var c = coef[b];
                    if (c == null) continue;
                    double y = c.B0 * x + c.B1 * _x1[b, ch] + c.B2 * _x2[b, ch]
                             - c.A1 * _y1[b, ch] - c.A2 * _y2[b, ch];
                    _x2[b, ch] = _x1[b, ch];
                    _x1[b, ch] = x;
                    _y2[b, ch] = _y1[b, ch];
                    _y1[b, ch] = y;
                    x = y;
                }
                buf[i + ch] = (float)Math.Clamp(x, -2.0, 2.0);
            }
        }
    }

    /// <summary>Ganho (dB) da soma das bandas na frequência <paramref name="f"/>, para desenhar a curva.</summary>
    public double ResponseDb(double f)
    {
        double total = 0;
        double w = 2 * Math.PI * f / AudioEngine.Rate;
        double c1 = Math.Cos(w), s1 = -Math.Sin(w);           // z^-1
        double c2 = Math.Cos(2 * w), s2 = -Math.Sin(2 * w);   // z^-2
        for (int b = 0; b < Bands; b++)
        {
            if (Math.Abs(GainDb[b]) < 0.05) continue;
            var c = Peaking(Hz[b], GainDb[b], Q[b]);
            double nr = c.B0 + c.B1 * c1 + c.B2 * c2, ni = c.B1 * s1 + c.B2 * s2;
            double dr = 1 + c.A1 * c1 + c.A2 * c2, di = c.A1 * s1 + c.A2 * s2;
            double mag = Math.Sqrt(nr * nr + ni * ni) / Math.Sqrt(dr * dr + di * di);
            total += 20 * Math.Log10(Math.Max(mag, 1e-9));
        }
        return total;
    }

    /// <summary>Lê um número digitado (aceita vírgula decimal, como em "1,10").</summary>
    public static bool TryNumber(string text, out double value)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.GetCultureInfo("pt-BR"), out value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
