using System;
using System.Linq;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace ZLMixer.Audio;

/// <summary>
/// Captura de uma entrada (microfone) pelo WASAPI compartilhado. Converte para estéreo float 48 kHz
/// e enfileira em <see cref="Ring"/>. Entradas que não estão em 48 kHz não são aceitas.
/// </summary>
public sealed class MicCapture : IDisposable
{
    private const int MaxSamples = AudioEngine.Rate * 2 * 300 / 1000;
    private const int TargetSamples = AudioEngine.Rate * 2 * 60 / 1000;

    private readonly MMDeviceEnumerator _enumerator;
    private readonly MMDevice _device;
    private readonly WasapiCapture _capture;
    private float[] _tmp = Array.Empty<float>();

    public MicCapture(string deviceName)
    {
        _enumerator = new MMDeviceEnumerator();
        _device = _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)
            .FirstOrDefault(d => d.FriendlyName == deviceName)
            ?? throw new InvalidOperationException($"Microfone '{deviceName}' não encontrado.");
        _capture = new WasapiCapture(_device);

        var fmt = _capture.WaveFormat;
        bool supported = fmt.Encoding == WaveFormatEncoding.IeeeFloat ? fmt.BitsPerSample == 32
                       : fmt.Encoding == WaveFormatEncoding.Pcm ? fmt.BitsPerSample == 16 || fmt.BitsPerSample == 32
                       : false;
        if (fmt.SampleRate != AudioEngine.Rate || !supported || fmt.Channels < 1)
        {
            _capture.Dispose();
            _device.Dispose();
            _enumerator.Dispose();
            throw new InvalidOperationException(
                $"O microfone '{deviceName}' está em {fmt.SampleRate} Hz ({fmt.Encoding}, {fmt.BitsPerSample} bits). " +
                "Use 48 kHz em Configurações de som > Entrada > Propriedades do dispositivo > Avançado.");
        }

        Name = _device.FriendlyName;
        Ring = new RingBuffer(AudioEngine.Rate * 2 * 2);
        _capture.DataAvailable += OnData;
        _capture.StartRecording();
    }

    public string Name { get; }
    public RingBuffer Ring { get; }

    private void OnData(object sender, WaveInEventArgs e)
    {
        var fmt = _capture.WaveFormat;
        int ch = fmt.Channels;
        int bps = fmt.BitsPerSample / 8;
        bool isFloat = fmt.Encoding == WaveFormatEncoding.IeeeFloat;
        int frames = e.BytesRecorded / (bps * ch);
        if (frames == 0) return;

        if (_tmp.Length < frames * 2) _tmp = new float[frames * 2];
        for (int f = 0; f < frames; f++)
        {
            float l = ReadSample(e.Buffer, f * ch * bps, isFloat, bps);
            float r = ch > 1 ? ReadSample(e.Buffer, (f * ch + 1) * bps, isFloat, bps) : l;
            _tmp[f * 2] = l;
            _tmp[f * 2 + 1] = r;
        }

        if (Ring.Count > MaxSamples) Ring.Discard(Ring.Count - TargetSamples);
        Ring.Write(_tmp, 0, frames * 2);
    }

    private static float ReadSample(byte[] buf, int off, bool isFloat, int bps)
    {
        if (isFloat) return BitConverter.ToSingle(buf, off);
        if (bps == 2) return BitConverter.ToInt16(buf, off) / 32768f;
        return BitConverter.ToInt32(buf, off) / 2147483648f;
    }

    public void Dispose()
    {
        try { _capture.StopRecording(); } catch { }
        _capture.DataAvailable -= OnData;
        _capture.Dispose();
        _device.Dispose();
        _enumerator.Dispose();
    }
}
