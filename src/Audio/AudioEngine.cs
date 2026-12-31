using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using ZLMixer.Native;

namespace ZLMixer.Audio;

/// <summary>
/// Canal do mixer: ganho próprio para cada saída (Fone, Caixas, Live) e a chave de envio de cada uma.
/// </summary>
public sealed class MixChannel
{
    public MixChannel(string name) { Name = name; }

    public string Name { get; }
    /// <summary>Ganho que vale 100% no fader do canal. O que antes aparecia como 150% é o novo 100%.</summary>
    public const float GainRef = 1.5f;
    public volatile float GainFone = GainRef;
    public volatile float GainCaixas = GainRef;
    public volatile float GainLive = GainRef;
    public volatile bool SendFone = true;
    public volatile bool SendCaixas = true;
    public volatile bool SendLive;
    public volatile float Peak;

    /// <summary>Equalizador do canal (aplicado antes das rotas e dos faders).</summary>
    public ChannelEq Eq { get; } = new();
}

/// <summary>Um programa capturado pelo processo e atribuído a um canal.</summary>
public sealed class AppChannel : IDisposable
{
    public AppChannel(int pid, string name, RingBuffer ring, ProcessCapture capture)
    {
        Pid = pid;
        Name = name;
        Ring = ring;
        Capture = capture;
    }

    public int Pid { get; set; }
    public int ZeroTicks;           // verificações seguidas tocando com pico zero (redirecionamento)
    public string Name { get; }
    public RingBuffer Ring { get; }
    /// <summary>Captura atual do processo (pode ser trocada quando a captura é recriada).</summary>
    public ProcessCapture Capture { get; set; }
    public volatile float Gain = 1f;
    public volatile bool Muted;
    public volatile float Peak;
    public volatile int ChannelIndex;
    /// <summary>Controle de velocidade da leitura: absorve a diferença entre o relógio da captura e o do mixer.</summary>
    public Resampler Rs { get; } = new();
    public long Starved;   // blocos de mistura em que o programa não tinha áudio suficiente
    public bool Primed;    // true quando o buffer do programa já tem pré-carga
    public volatile bool ResetRequested;  // o misturador esvazia o buffer antes de voltar a tocar
    public long LastRestartMs;
    public long WatchWindowStart;   // início da janela de 5 s usada pelo vigia de saúde
    public long WatchStarvedBase;   // contador de faltas no início dessa janela

    public void Dispose() => Capture.Dispose();
}

/// <summary>Uma saída física (fone ou caixas): dispositivo WASAPI alimentado por uma fila de mixagem.</summary>
public sealed class OutputSink : IWaveProvider, IDisposable
{
    private const int PrimeMs = 30;
    private readonly object _lock = new();
    private readonly RingBuffer _ring;
    private readonly int _primeSamples;
    private bool _primed;
    private float[] _tmp = Array.Empty<float>();
    private float[] _outBuf = Array.Empty<float>();
    private MMDeviceEnumerator _enumerator;
    private MMDevice _device;
    private WasapiOut _out;
    private WaveFormat _format;

    public OutputSink(string nameContains, int rate, int targetMs)
    {
        _enumerator = new MMDeviceEnumerator();
        _device = _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .FirstOrDefault(d => d.FriendlyName.Contains(nameContains, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Saída '{nameContains}' não encontrada.");
        Name = _device.FriendlyName;
        var mix = _device.AudioClient.MixFormat;
        _format = WaveFormat.CreateIeeeFloatWaveFormat(mix.SampleRate, mix.Channels);
        _ring = new RingBuffer(rate * 2 * 2);          // 2 s de estéreo
        TargetSamples = rate * 2 * targetMs / 1000;
        _primeSamples = rate * 2 * PrimeMs / 1000;
        _out = new WasapiOut(_device, AudioClientShareMode.Shared, true, 30);
        _out.Init(this);
        _out.Play();
    }

    public string Name { get; }
    public int TargetSamples { get; }
    public long Underruns;
    public WaveFormat WaveFormat => _format;

    // Nível real do buffer: o que está na fila mais o que o controle de velocidade já retirou dela.
    public int Fill => _ring.Count + _rs.PendingSamples;

    /// <summary>Recebe amostras estéreo da mixagem.</summary>
    public void Push(float[] stereo, int count)
    {
        _ring.Write(stereo, 0, count);
    }

    // Controle de velocidade da saída (ver Resampler): mantém a fila perto do alvo.
    private readonly Resampler _rs = new();

    /// <summary>
    /// Saída parada (dispositivo suspenso ou removido): a fila velha não pode voltar como atraso quando
    /// o dispositivo retomar. Só age em situação anormal (fila muito acima do alvo).
    /// </summary>
    public void TrimIfStalled(int maxSamples)
    {
        if (Fill <= maxSamples) return;
        lock (_lock)
        {
            _ring.Clear();
            _rs.Reset();
            _primed = false;
        }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        int ch = _format.Channels;
        int frames = count / (4 * ch);
        int want = frames * 2;
        if (_tmp.Length < want) _tmp = new float[want];
        if (_outBuf.Length < frames * ch) _outBuf = new float[frames * ch];

        int got = 0;
        lock (_lock)
        {
            if (!_primed && _ring.Count >= _primeSamples) _primed = true;
            if (_primed)
            {
                // A fila está em 48 kHz; se o dispositivo usa outra taxa, a razão nominal converte.
                // Toda saída é tratada igual: cada uma segue o próprio relógio e mantém a fila perto do alvo.
                got = _rs.Produce(_ring, _tmp, frames, TargetSamples / 2.0,
                    _format.SampleRate, AudioEngine.Rate / (double)_format.SampleRate);
                if (got < want)
                {
                    Interlocked.Increment(ref Underruns);
                    _primed = false;
                    _rs.Reset();
                }
            }
        }

        for (int f = 0; f < frames; f++)
        {
            float l = f * 2 < got ? _tmp[f * 2] : 0f;
            float r = f * 2 + 1 < got ? _tmp[f * 2 + 1] : 0f;
            int b = f * ch;
            if (ch == 1)
            {
                _outBuf[b] = (l + r) * 0.5f;
            }
            else
            {
                _outBuf[b] = l;
                _outBuf[b + 1] = r;
                for (int c = 2; c < ch; c++) _outBuf[b + c] = 0f;
            }
        }

        int bytes = frames * ch * 4;
        Buffer.BlockCopy(_outBuf, 0, buffer, offset, bytes);
        if (count > bytes) Array.Clear(buffer, offset + bytes, count - bytes);
        return count;
    }

    public void Dispose()
    {
        try { _out?.Stop(); } catch { }
        _out?.Dispose();
        _device?.Dispose();
        _enumerator?.Dispose();
    }
}

/// <summary>
/// Mixer: captura cada app por processo e o microfone, soma por canal e envia cada canal
/// às saídas (Fone, Caixas, Live) com o ganho próprio de cada rota e o volume mestre de cada saída.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    public const int Rate = 48000;
    public const int AppChannelCount = 4;   // Jogo, Chat, Mídia, Auxiliar
    public const int MicIndex = 4;          // canal Microfone
    private const int BlockFrames = 480;   // 10 ms por bloco de mistura
    private const int TargetMs = 30;   // colchão de saída (60 ms antes; 150 ms no início, com atraso visível em vídeo)
    private const int PrimeSamples = Rate * 2 * 100 / 1000;        // 100 ms por programa
    private const int MaxAppSamples = Rate * 2 * 300 / 1000;       // acima de 300 ms, descarta
    private const int TargetAppSamples = Rate * 2 * 30 / 1000;     // captura dos apps: 30 ms (saída segue em 60 ms)
    // Buffer dos programas: pré-carga curta e teto baixo, para o som não ficar atrasado em relação ao vídeo.
    private const int AppPrimeSamples = Rate * 2 * 40 / 1000;      // pré-carga de 40 ms por programa
    private const int AppMaxSamples = Rate * 2 * 80 / 1000;        // acima de 80 ms, descarta até 30 ms
    private const long StallMs = 2000;          // programa tocando e sem pacotes por este tempo = captura parada
    private const long RestartCooldownMs = 3000; // intervalo mínimo entre duas recriações do mesmo programa
    private const long WatchWindowMs = 5000;     // janela do vigia de saúde por programa
    private const long WatchMaxStarves = 3;      // mais faltas que isso na janela = captura recriada

    private readonly object _sync = new();
    private readonly MixChannel[] _channels;
    private AppChannel[] _apps = Array.Empty<AppChannel>();
    private OutputSink _fone;
    private OutputSink _caixas;
    private Thread _thread;
    private volatile bool _running;
    private FeedSender _feed;
    private MicCapture _mic;
    private string _micName = "";
    private bool _micPrimed;
    private readonly Resampler _micRs = new();
    private readonly float[] _micBlock = new float[BlockFrames * 2];
    private readonly float[] _liveBlock = new float[BlockFrames * 2];
    private readonly NoiseSuppressor _noise = new();

    /// <summary>Redução de ruído por IA no microfone, e quanto dela entra na mistura (0..1).</summary>
    public volatile bool MicNoiseOn;
    public volatile float MicNoiseAmount = 1f;

    /// <summary>Volume mestre de cada saída (1 = 100%).</summary>
    public volatile float MasterFone = 1f;
    public volatile float MasterCaixas = 1f;
    public volatile float MasterLive = 1f;

    public AudioEngine()
    {
        _channels = new[]
        {
            new MixChannel("Jogo"),
            new MixChannel("Chat"),
            new MixChannel("Mídia"),
            new MixChannel("Auxiliar"),
            new MixChannel("Microfone") { SendFone = false, SendCaixas = false, SendLive = false },
        };
    }

    public MixChannel[] Channels => _channels;
    public bool IsRunning => _running;
    public OutputSink Fone => _fone;
    public OutputSink Caixas => _caixas;

    public void Start(string foneName, string caixasName)
    {
        lock (_sync)
        {
            if (_running) return;
            var mic = CreateMic(_micName);
            try
            {
                _fone = new OutputSink(foneName, Rate, TargetMs);
                _caixas = string.IsNullOrEmpty(caixasName) ? null : new OutputSink(caixasName, Rate, TargetMs);
            }
            catch
            {
                mic?.Dispose();
                throw;
            }
            _mic = mic;
            _micPrimed = false;
            _feed = new FeedSender();
            _feed.Start();
            _running = true;
            _thread = new Thread(MixLoop) { IsBackground = true, Name = "mixer", Priority = ThreadPriority.Highest };
            _thread.Start();
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (!_running) return;
            _running = false;
            _thread?.Join(600);
            foreach (var a in _apps) a.Capture.Dispose();
            _apps = Array.Empty<AppChannel>();
            _fone?.Dispose();
            _caixas?.Dispose();
            _fone = null;
            _caixas = null;
            _feed?.Dispose();
            _feed = null;
            _mic?.Dispose();
            _mic = null;
        }
    }

    /// <summary>Escolhe a entrada de microfone ("" = nenhuma). Com o mixer ligado, começa a capturar na hora.</summary>
    public void SetMic(string name)
    {
        lock (_sync)
        {
            name ??= "";
            if (!_running)
            {
                _micName = name;
                return;
            }
            var fresh = CreateMic(name);   // se falhar, mantém a entrada anterior
            var old = _mic;
            _mic = fresh;
            _micPrimed = false;
            _micName = name;
            old?.Dispose();
        }
    }

    private static MicCapture CreateMic(string name) =>
        string.IsNullOrEmpty(name) ? null : new MicCapture(name);

    public AppChannel AddApp(int pid, string name, int channelIndex)
    {
        if (!_running) throw new InvalidOperationException("Inicie a saída antes de capturar um app.");
        var ring = new RingBuffer(Rate * 2 * 2);
        var capture = new ProcessCapture(pid, ring, Rate);
        capture.Start();
        var app = new AppChannel(pid, name, ring, capture) { ChannelIndex = channelIndex };
        lock (_sync)
        {
            _apps = _apps.Append(app).ToArray();
        }
        return app;
    }

    /// <summary>
    /// Recria a captura de programas que morreram, ou que estão tocando som e não entregam áudio
    /// (ex.: depois de um longo silêncio). Chamado pela interface a cada scan (~1 s).
    /// </summary>
    public void CheckCaptures(ISet<string> playingNames)
    {
        if (!_running) return;
        long now = Environment.TickCount64;
        foreach (var app in Volatile.Read(ref _apps))
        {
            bool dead = !app.Capture.IsAlive;
            bool stalled = playingNames.Contains(app.Name) &&
                           now - Volatile.Read(ref app.Capture.LastPacketMs) > StallMs;

            // Saúde: se o programa ficar sem áudio mais de 3 vezes em 5 s, recria a captura dele.
            if (now - app.WatchWindowStart > WatchWindowMs)
            {
                app.WatchWindowStart = now;
                app.WatchStarvedBase = Interlocked.Read(ref app.Starved);
            }
            bool unhealthy = Interlocked.Read(ref app.Starved) - app.WatchStarvedBase > WatchMaxStarves;

            // Maior amplitude recebida desde a última verificação. Zero enquanto o programa toca = captura muda.
            float peakNow = app.Capture.PeakRaw;
            app.Capture.PeakRaw = 0;
            bool playingNow = playingNames.Contains(app.Name);
            app.ZeroTicks = playingNow && peakNow == 0f ? app.ZeroTicks + 1 : 0;

            // Tocando, mas a captura só entrega zeros: refaz a captura no PID que realmente toca.
            if (app.ZeroTicks >= 3 && SessionPid.TryGetValue(app.Name, out int sp) && sp > 0 &&
                sp != app.Pid && now - app.LastRestartMs >= RestartCooldownMs)
            {
                app.Pid = sp;
                app.ZeroTicks = 0;
                app.LastRestartMs = now;
                app.WatchWindowStart = now;
                app.WatchStarvedBase = Interlocked.Read(ref app.Starved);
                RestartCapture(app);
                continue;
            }

            if (!dead && !stalled && !unhealthy) continue;
            if (now - app.LastRestartMs < RestartCooldownMs) continue;
            app.LastRestartMs = now;
            app.WatchWindowStart = now;
            app.WatchStarvedBase = Interlocked.Read(ref app.Starved);
            RestartCapture(app);
        }
    }

    private void RestartCapture(AppChannel app)
    {
        // Para a captura antiga (a thread dela não escreve mais no buffer).
        app.Capture.Dispose();
        // Pede ao misturador para esvaziar o buffer antes de tocar de novo: sem isso sobra atraso antigo.
        app.ResetRequested = true;
        var fresh = new ProcessCapture(app.Pid, app.Ring, Rate);
        app.Capture = fresh;
        try
        {
            fresh.Start();
        }
        catch
        {
            // Falhou: LastError fica no programa e a próxima tentativa acontece após o intervalo.
        }
    }

    public void RemoveApp(AppChannel app)
    {
        lock (_sync)
        {
            _apps = _apps.Where(a => a != app).ToArray();
        }
        app.Dispose();
    }

    private void MixLoop()
    {
        IntPtr mm = ZLMixer.Native.MmThread.Enter();
        try
        {
            MixLoopCore();
        }
        finally
        {
            ZLMixer.Native.MmThread.Leave(mm);
        }
    }

    private void MixLoopCore()
    {
        var appBlock = new float[BlockFrames * 2];
        var chanBlock = new float[_channels.Length][];
        for (int c = 0; c < chanBlock.Length; c++) chanBlock[c] = new float[BlockFrames * 2];
        var outBlock = new float[BlockFrames * 2];

        using var timer = new HighResTimer();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const double BlockMs = BlockFrames * 1000.0 / Rate;   // 10 ms
        double next = 0;
        bool started = false;

        while (_running)
        {
            var fone = _fone;
            var caixas = _caixas;
            if (fone == null) { started = false; Thread.Sleep(5); continue; }

            // Relógio próprio do mixer: um bloco de 10 ms a cada 10 ms, em agenda absoluta (sem acumular
            // erro). Nenhuma saída manda no ritmo: Saída 1, Saída 2 e Live recebem o mesmo fluxo, e cada
            // uma se ajusta sozinha ao relógio do seu dispositivo mantendo ~30 ms de fila.
            if (!started)
            {
                // Partida: enche até o alvo de uma vez, para o som sair sem esperar.
                do { ProduceBlock(fone, caixas, appBlock, chanBlock, outBlock); }
                while (fone.Fill < fone.TargetSamples && _running);
                clock.Restart();
                next = BlockMs;
                started = true;
                continue;
            }

            ProduceBlock(fone, caixas, appBlock, chanBlock, outBlock);

            // Saída parada: não deixa a fila velha voltar como atraso depois.
            int stallMax = fone.TargetSamples * 4;
            fone.TrimIfStalled(stallMax);
            caixas?.TrimIfStalled(stallMax);

            double now = clock.Elapsed.TotalMilliseconds;
            double wait = next - now;
            if (wait < -50)
            {
                // Ficou muito para trás (suspensão do PC, travada longa): recomeça a agenda, sem rajada.
                clock.Restart();
                next = BlockMs;
            }
            else
            {
                next += BlockMs;
                if (wait > 0) timer.Wait(wait);
            }
        }
    }

    private void ProduceBlock(OutputSink fone, OutputSink caixas, float[] appBlock, float[][] chanBlock, float[] outBlock)
    {
        // 1) Apps -> canais de programa (0..3).
        foreach (var cb in chanBlock) Array.Clear(cb, 0, cb.Length);
        var apps = Volatile.Read(ref _apps);
        foreach (var app in apps)
        {
            if (app.ResetRequested)
            {
                app.Ring.Clear();
                app.Rs.Reset();
                app.Primed = false;
                app.ResetRequested = false;
            }

            // Pré-carga por programa: só contribui com 100 ms no buffer. Evita o corte
            // brusco do início da captura (que soava como estalo).
            if (!app.Primed)
            {
                if (app.Ring.Count < AppPrimeSamples)
                {
                    app.Peak *= 0.8f;
                    continue;
                }
                app.Primed = true;
                app.Rs.Reset();
            }
            // Rede de segurança contra uma rajada anormal: o controle de velocidade cuida da deriva normal.
            if (app.Ring.Count > AppMaxSamples)
                app.Ring.Discard(app.Ring.Count - TargetAppSamples);

            // A leitura acompanha o relógio da captura: a fila fica perto de 40 ms sem cortes nem repetições.
            int got = app.Rs.Produce(app.Ring, appBlock, BlockFrames, AppPrimeSamples / 2.0, Rate);
            if (got < appBlock.Length)
            {
                // Bloco incompleto (captura parou): silêncio limpo e rearma a pré-carga.
                Interlocked.Increment(ref app.Starved);
                app.Primed = false;
                app.Rs.Reset();
                app.Peak *= 0.8f;
                continue;
            }
            float g = app.Gain;
            float peak = 0f;
            if (!app.Muted && app.ChannelIndex >= 0 && app.ChannelIndex < AppChannelCount)
            {
                var target = chanBlock[app.ChannelIndex];
                for (int i = 0; i < appBlock.Length; i++)
                {
                    float v = appBlock[i] * g;
                    target[i] += v;
                    float a = Math.Abs(v);
                    if (a > peak) peak = a;
                }
            }
            app.Peak = Math.Max(peak, app.Peak * 0.8f);
        }

        // 2) Microfone -> canal 4. O dispositivo "Microfone" recebe o sinal cru.
        ReadMicBlock();
        if (MicNoiseOn) _noise.Process(_micBlock, MicNoiseAmount);
        Array.Copy(_micBlock, chanBlock[MicIndex], _micBlock.Length);
        _feed?.Push(1, _micBlock, _micBlock.Length);

        // 3) Equalizador de cada canal (ganho antes do fader e bandas).
        for (int ci = 0; ci < _channels.Length; ci++)
            _channels[ci].Eq.Process(chanBlock[ci]);

        // 4) Medidores de cada canal.
        for (int ci = 0; ci < _channels.Length; ci++)
        {
            float peak = 0f;
            var src = chanBlock[ci];
            for (int i = 0; i < src.Length; i++)
            {
                float a = Math.Abs(src[i]);
                if (a > peak) peak = a;
            }
            _channels[ci].Peak = Math.Max(peak, _channels[ci].Peak * 0.8f);
        }

        // 5) Saídas. Todo bloco vai para TODAS as saídas: se só uma recebesse, a outra perderia trechos.
        MixTo(chanBlock, 0, outBlock, MasterFone);
        fone.Push(outBlock, outBlock.Length);
        if (caixas != null)
        {
            MixTo(chanBlock, 1, outBlock, MasterCaixas);
            caixas.Push(outBlock, outBlock.Length);
        }
        var feed = _feed;
        if (feed != null)
        {
            MixTo(chanBlock, 2, _liveBlock, MasterLive);
            feed.Push(0, _liveBlock, _liveBlock.Length);
        }
    }

    /// <summary>Soma os canais que enviam para a rota (0 = Fone, 1 = Caixas, 2 = Live), com o ganho da rota e o mestre.</summary>
    private void MixTo(float[][] chanBlock, int route, float[] dst, float master)
    {
        Array.Clear(dst, 0, dst.Length);
        for (int ci = 0; ci < _channels.Length; ci++)
        {
            var ch = _channels[ci];
            bool send;
            float g;
            switch (route)
            {
                case 0: send = ch.SendFone; g = ch.GainFone; break;
                case 1: send = ch.SendCaixas; g = ch.GainCaixas; break;
                default: send = ch.SendLive; g = ch.GainLive; break;
            }
            if (!send) continue;
            var src = chanBlock[ci];
            for (int i = 0; i < dst.Length; i++) dst[i] += src[i] * g;
        }
        if (master != 1f)
            for (int i = 0; i < dst.Length; i++) dst[i] *= master;
    }

    /// <summary>Lê um bloco do microfone (silêncio se faltar dado, com pré-carga de 100 ms).</summary>
    private void ReadMicBlock()
    {
        Array.Clear(_micBlock, 0, _micBlock.Length);
        var mic = _mic;
        if (mic == null) return;
        var ring = mic.Ring;
        // Alvo da fila: os pacotes de captura chegam em rajadas e a fila oscila meio pacote para cada lado;
        // sem folga ela chega a zero entre dois pacotes e um bloco inteiro sai em silêncio.
        // Metade do pacote + 20 ms de folga (nunca menos que a pré-carga de 40 ms dos programas).
        int needSamples = Math.Max(AppPrimeSamples, (mic.PacketFrames / 2 + Rate * 20 / 1000) * 2);
        if (!_micPrimed)
        {
            if (ring.Count < needSamples) return;
            _micPrimed = true;
            _micRs.Reset();   // começa limpo, sem quadros de um microfone anterior
        }
        if (ring.Count > MaxAppSamples) ring.Discard(ring.Count - TargetAppSamples);
        // O microfone tem o seu próprio relógio: mesmo controle de velocidade, sem cortes.
        if (_micRs.Produce(ring, _micBlock, BlockFrames, needSamples / 2.0, Rate) < _micBlock.Length)
        {
            Array.Clear(_micBlock, 0, _micBlock.Length);
            _micPrimed = false;
            _micRs.Reset();
        }
    }

    public void Dispose()
    {
        Stop();
    }

    /// <summary>Lista saídas de reprodução ativas, sem os dispositivos do próprio ZL Mixer.</summary>
    public static List<string> ListOutputs()
    {
        using var en = new MMDeviceEnumerator();
        return en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .Select(d => d.FriendlyName)
            .Where(n => !n.StartsWith("ZL Mixer", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("ZL ", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Lista entradas de microfone ativas, sem os dispositivos do próprio ZL Mixer.</summary>
    public static List<string> ListMicrophones()
    {
        using var en = new MMDeviceEnumerator();
        return en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)
            .Select(d => d.FriendlyName)
            .Where(n => !n.StartsWith("ZL Mixer", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("ZL ", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>PID real da sessão que está tocando, por programa (pode ser um processo filho, ex.: áudio do WebView2).</summary>
    public static readonly ConcurrentDictionary<string, int> SessionPid = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Canal ZL (0..3, ou -1) de cada saída do Windows, por ID. O nome só é lido na primeira vez.</summary>
    private static readonly ConcurrentDictionary<string, int> ZlByDeviceId = new();

    /// <summary>Canal ZL (0..3) da saída em que cada programa tocou por último. Vem da saída escolhida no próprio programa.</summary>
    public static readonly ConcurrentDictionary<string, int> DeviceChannel = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Canal (0 Jogo, 1 Chat, 2 Mídia, 3 Auxiliar) de uma saída "ZL Mixer - ...", ou -1 se não for uma delas.</summary>
    private static int ZlChannelOf(string friendlyName)
    {
        const string key = "ZL Mixer - ";
        int i = friendlyName.LastIndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (i < 0) return -1;
        string s = friendlyName.Substring(i + key.Length).TrimEnd(')', ' ');
        if (s.Equals("Jogo", StringComparison.OrdinalIgnoreCase)) return 0;
        if (s.Equals("Chat", StringComparison.OrdinalIgnoreCase)) return 1;
        if (s.StartsWith("M", StringComparison.OrdinalIgnoreCase)) return 2;   // Mídia (acento varia na codificação)
        if (s.Equals("Auxiliar", StringComparison.OrdinalIgnoreCase)) return 3;
        return -1;
    }

    /// <summary>
    /// Lista programas com sessão de áudio tocando na saída padrão e nas quatro saídas ZL (Jogo, Chat, Mídia e
    /// Auxiliar), sem o próprio ZL Mixer. Anota em DeviceChannel a saída ZL em que cada programa está tocando.
    /// </summary>
    public static Dictionary<string, int> ListAudioApps()
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var en = new MMDeviceEnumerator();
        string defaultId;
        using (var d0 = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) defaultId = d0.ID;

        foreach (var dev in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (dev)
            {
                // Ler o nome de uma saída custa ~90 ms no Windows: lê uma vez por dispositivo e guarda.
                string id = dev.ID;
                int zl = ZlByDeviceId.GetOrAdd(id, _ => ZlChannelOf(dev.FriendlyName));
                if (zl < 0 && id != defaultId) continue;
                try { ScanSessions(dev, zl, result); } catch { /* saída que falhou: tenta de novo no próximo ciclo */ }
            }
        }
        return result;
    }

    private static void ScanSessions(MMDevice dev, int zlChannel, Dictionary<string, int> result)
    {
        dev.AudioSessionManager.RefreshSessions();

        var sessions = dev.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            int pid = (int)sessions[i].GetProcessID;
            if (pid <= 0 || pid == Environment.ProcessId) continue;
            int sessionPid = pid;

            string name;
            try { name = Process.GetProcessById(pid).ProcessName; }
            catch { continue; }

            // Host de WebView2: o som e o nome/ícone são do app dono (o processo pai).
            if (ZLMixer.Native.ProcessTree.IsHost(name))
            {
                var owner = ZLMixer.Native.ProcessTree.ResolveOwner(pid, name);
                if (!IsSystemOrOwn(owner.Name))
                {
                    pid = owner.Pid;
                    name = owner.Name;
                }
            }

            if (IsSystemOrOwn(name)) continue;
            // Só conta o programa que está tocando som agora (sessão ativa com pico acima de zero).
            if (!IsPlaying(sessions[i])) continue;
            SessionPid[name] = sessionPid;
            if (zlChannel >= 0) DeviceChannel[name] = zlChannel;

            if (!result.TryGetValue(name, out int existing) || pid < existing)
                result[name] = pid;
        }
    }

    private static bool IsPlaying(AudioSessionControl session)
    {
        try
        {
            // 1 = AudioSessionStateActive (0 inativa, 2 expirada).
            return (int)session.State == 1
                   && session.AudioMeterInformation.MasterPeakValue > 0.001f;
        }
        catch
        {
            return false;
        }
    }

    // Processos do shell e do sistema nunca são programas de canal. O explorer.exe é o pai dos
    // programas abertos pelo menu Iniciar: a captura da árvore dele pegaria o áudio de todos eles.
    private static readonly string[] SystemNames =
    {
        "ZLMixer", "svchost", "audiodg", "usbip-prototipo",
        "explorer", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "TextInputHost",
        // Host de WebView2 sem app dono encontrado: não é um programa, então não entra na lista.
        "msedgewebview2",
    };

    internal static bool IsSystemOrOwn(string name) =>
        name.StartsWith("ZL Mixer", StringComparison.OrdinalIgnoreCase) ||
        Array.Exists(SystemNames, s => s.Equals(name, StringComparison.OrdinalIgnoreCase));
}
