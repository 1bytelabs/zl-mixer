using System;
using System.Runtime.InteropServices;

namespace ZLMixer.Audio;

/// <summary>
/// Redução de ruído por IA (RNNoise, BSD-3). Trabalha em quadros de 480 amostras a 48 kHz (10 ms),
/// o mesmo tamanho do bloco do mixer. Entrada e saída são mono; o estéreo é tratado como mono e
/// devolvido nos dois canais.
/// </summary>
public sealed class NoiseSuppressor : IDisposable
{
    public const int Frame = 480;

    [DllImport("rnnoise.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr rnnoise_create(IntPtr model);

    [DllImport("rnnoise.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void rnnoise_destroy(IntPtr state);

    [DllImport("rnnoise.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern float rnnoise_process_frame(IntPtr state, float[] output, float[] input);

    private IntPtr _state;
    private readonly float[] _mono = new float[Frame];
    private readonly float[] _clean = new float[Frame];
    private readonly float[] _in = new float[Frame];

    public NoiseSuppressor()
    {
        _state = rnnoise_create(IntPtr.Zero);
    }

    /// <summary>
    /// Processa um bloco estéreo intercalado (L,R,L,R...) de 480 quadros, no lugar.
    /// amount: 0 = sinal original, 1 = só a versão limpa (mistura linear entre os dois).
    /// </summary>
    public void Process(float[] stereo, float amount)
    {
        if (_state == IntPtr.Zero) return;
        int frames = Math.Min(Frame, stereo.Length / 2);
        if (frames < Frame) return;

        // Mono (média dos canais) na escala de 16 bits que o RNNoise espera.
        for (int i = 0; i < Frame; i++)
        {
            float m = 0.5f * (stereo[2 * i] + stereo[2 * i + 1]);
            _in[i] = m * 32768f;
        }
        rnnoise_process_frame(_state, _clean, _in);

        // Curva do slider: a mistura linear deixava o efeito fraco abaixo de ~80%. Esta curva
        // sobe mais cedo (50% já dá 75% de versão limpa) e chega a 100% no fim do curso.
        float a = Math.Clamp(amount, 0f, 1f);
        float k = 1f - (1f - a) * (1f - a);
        for (int i = 0; i < Frame; i++)
        {
            float dry = 0.5f * (stereo[2 * i] + stereo[2 * i + 1]);
            float wet = _clean[i] / 32768f;
            float mixed = dry * (1f - k) + wet * k;
            stereo[2 * i] = mixed;
            stereo[2 * i + 1] = mixed;
        }
    }

    public void Dispose()
    {
        if (_state == IntPtr.Zero) return;
        rnnoise_destroy(_state);
        _state = IntPtr.Zero;
    }
}
