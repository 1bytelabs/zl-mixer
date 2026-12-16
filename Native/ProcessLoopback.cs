using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ZLMixer.Audio;

namespace ZLMixer.Native;

// ---------------------------------------------------------------------------
// COM: captura de áudio de UM processo (WASAPI process loopback, Windows 10 2004+).
// Não usa driver nem cabo virtual.
// Todo objeto COM da captura é criado e usado na mesma thread MTA (ver ProcessCapture).
// ---------------------------------------------------------------------------

[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivateAudioInterfaceCompletionHandler
{
    void ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation);
}

[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivateAudioInterfaceAsyncOperation
{
    void GetActivateResult(out int activateResult, out IntPtr activatedInterface);
}

[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioClient
{
    void Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
    void GetBufferSize(out uint bufferFrames);
    void GetStreamLatency(out long latency);
    void GetCurrentPadding(out uint padding);
    void IsFormatSupported(int shareMode, IntPtr format, IntPtr closestMatch);
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle(IntPtr eventHandle);
    void GetService(ref Guid riid, out IntPtr service);
}

[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioCaptureClient
{
    void GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
    void ReleaseBuffer(uint frames);
    void GetNextPacketSize(out uint frames);
}

/// <summary>Recebe o resultado assíncrono da ativação.</summary>
public sealed class ActivationHandler : IActivateAudioInterfaceCompletionHandler
{
    internal readonly TaskCompletionSource<(int hr, IntPtr iface)> Tcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation)
    {
        activateOperation.GetActivateResult(out int hr, out IntPtr iface);
        Tcs.TrySetResult((hr, iface));
    }
}

internal static class ProcessLoopback
{
    private const string VirtualDevice = "VAD\\Process_Loopback";
    private const ushort VT_BLOB = 65;

    [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)]
    private static extern void ActivateAudioInterfaceAsync(
        [MarshalAs(UnmanagedType.LPWStr)] string deviceInterfacePath,
        ref Guid riid,
        IntPtr activationParams,
        IActivateAudioInterfaceCompletionHandler completionHandler,
        out IActivateAudioInterfaceAsyncOperation activationOperation);

    /// <summary>
    /// Ativa um IAudioClient que captura o áudio do processo <paramref name="pid"/>
    /// (e dos processos filhos). Deve ser chamado numa thread MTA.
    /// Devolve o ponteiro COM bruto (já com AddRef) para o chamador liberar.
    /// </summary>
    public static IntPtr ActivateRaw(int pid)
    {
        // AUDIOCLIENT_ACTIVATION_PARAMS: ActivationType (4) + TargetProcessId (4) + Mode (4)
        IntPtr activation = Marshal.AllocHGlobal(16);
        // PROPVARIANT (x64, 24 bytes) com VT_BLOB apontando para os parâmetros
        IntPtr propVar = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.WriteInt32(activation, 0, 1);   // AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK
            Marshal.WriteInt32(activation, 4, pid); // TargetProcessId
            Marshal.WriteInt32(activation, 8, 0);   // PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE
            Marshal.WriteInt32(activation, 12, 0);

            for (int i = 0; i < 24; i++) Marshal.WriteByte(propVar, i, 0);
            Marshal.WriteInt16(propVar, 0, (short)VT_BLOB);
            Marshal.WriteInt32(propVar, 8, 12);            // blob.cbSize
            Marshal.WriteIntPtr(propVar, 16, activation);  // blob.pBlobData

            var handler = new ActivationHandler();
            var iid = typeof(IAudioClient).GUID;
            ActivateAudioInterfaceAsync(VirtualDevice, ref iid, propVar, handler, out _);

            if (!handler.Tcs.Task.Wait(5000))
                throw new TimeoutException("A ativação da captura do processo expirou.");

            var (hr, unk) = handler.Tcs.Task.Result;
            Marshal.ThrowExceptionForHR(hr);
            if (unk == IntPtr.Zero)
                throw new InvalidOperationException("A ativação não retornou interface.");

            // Consulta direta pela IID de IAudioClient (sem a conversão automática do .NET).
            var audioClientIid = typeof(IAudioClient).GUID;
            int qhr = Marshal.QueryInterface(unk, ref audioClientIid, out IntPtr audioClientPtr);
            Marshal.Release(unk);
            if (qhr != 0)
                throw new InvalidOperationException($"QueryInterface(IAudioClient) falhou: 0x{qhr:X8}");
            return audioClientPtr;
        }
        finally
        {
            Marshal.FreeHGlobal(activation);
            Marshal.FreeHGlobal(propVar);
        }
    }
}

/// <summary>
/// Captura contínua de um processo em float 32 bits, estéreo, na taxa pedida.
/// Uma thread MTA própria faz toda a parte COM (ativar, inicializar, ler, liberar)
/// e escreve as amostras num RingBuffer.
/// </summary>
public sealed class ProcessCapture : IDisposable
{
    private const uint STREAMFLAGS_LOOPBACK = 0x00020000;
    private const uint STREAMFLAGS_EVENTCALLBACK = 0x00040000;
    private const uint STREAMFLAGS_AUTOCONVERTPCM = 0x80000000;
    private const uint STREAMFLAGS_SRC_DEFAULT_QUALITY = 0x08000000;
    private const uint BUFFERFLAGS_SILENT = 0x2;

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormatEx
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    private readonly int _pid;
    private readonly RingBuffer _ring;
    private readonly int _rate;
    private Thread _thread;
    private volatile bool _running;

    public string LastError { get; private set; } = "";
    public long Packets;
    /// <summary>Último instante (TickCount64) em que chegou um pacote de áudio. Usado para detectar captura parada.</summary>
    public long LastPacketMs;

    /// <summary>Maior amplitude recebida desde a última leitura do mixer.</summary>
    public float PeakRaw;

    /// <summary>Thread de captura ainda rodando (falso se morreu com erro ou foi encerrada).</summary>
    public bool IsAlive => _thread != null && _thread.IsAlive;

    public ProcessCapture(int pid, RingBuffer ring, int sampleRate)
    {
        _pid = pid;
        _ring = ring;
        _rate = sampleRate;
    }

    /// <summary>Inicia a captura. Lança exceção se a ativação ou a inicialização falharem.</summary>
    public void Start()
    {
        var ready = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        _running = true;
        _thread = new Thread(() => Run(ready))
        {
            IsBackground = true,
            Name = "loopback-" + _pid,
            Priority = ThreadPriority.Highest
        };
        _thread.SetApartmentState(ApartmentState.MTA);
        Volatile.Write(ref LastPacketMs, Environment.TickCount64);
        _thread.Start();

        // Sem espera infinita: a interface não pode ficar presa se a captura do programa não responder.
        if (!ready.Task.Wait(4000))
        {
            _running = false;
            throw new TimeoutException("A captura do programa não respondeu a tempo.");
        }
        Exception err = ready.Task.Result;
        if (err != null)
        {
            _running = false;
            _thread.Join(1000);
            throw new InvalidOperationException(err.Message, err);
        }
    }

    private void Run(TaskCompletionSource<Exception> ready)
    {
        // Thread de áudio em tempo real (MMCSS "Pro Audio") durante toda a captura.
        IntPtr mm = MmThread.Enter();
        try
        {
            RunCore(ready);
        }
        finally
        {
            MmThread.Leave(mm);
        }
    }

    private void RunCore(TaskCompletionSource<Exception> ready)
    {
        IAudioClient client = null;
        IAudioCaptureClient capture = null;
        AutoResetEvent evt = null;
        bool started = false;
        try
        {
            IntPtr clientPtr = ProcessLoopback.ActivateRaw(_pid);
            try
            {
                client = (IAudioClient)Marshal.GetTypedObjectForIUnknown(clientPtr, typeof(IAudioClient));
            }
            finally
            {
                Marshal.Release(clientPtr);
            }

            var fmt = new WaveFormatEx
            {
                wFormatTag = 3,                 // IEEE float
                nChannels = 2,
                nSamplesPerSec = (uint)_rate,
                wBitsPerSample = 32,
                nBlockAlign = 8,
                nAvgBytesPerSec = (uint)(_rate * 8),
                cbSize = 0
            };
            IntPtr fmtPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WaveFormatEx>());
            try
            {
                Marshal.StructureToPtr(fmt, fmtPtr, false);
                uint flags = STREAMFLAGS_LOOPBACK | STREAMFLAGS_EVENTCALLBACK |
                             STREAMFLAGS_AUTOCONVERTPCM | STREAMFLAGS_SRC_DEFAULT_QUALITY;
                // 200 ms de buffer; periodicidade 0 em modo compartilhado orientado a evento.
                client.Initialize(0, flags, 2_000_000, 0, fmtPtr, IntPtr.Zero);
            }
            finally
            {
                Marshal.FreeHGlobal(fmtPtr);
            }

            evt = new AutoResetEvent(false);
            client.SetEventHandle(evt.SafeWaitHandle.DangerousGetHandle());

            var iid = typeof(IAudioCaptureClient).GUID;
            client.GetService(ref iid, out IntPtr svc);
            if (svc == IntPtr.Zero)
                throw new InvalidOperationException("GetService não retornou o capture client.");
            int qhr = Marshal.QueryInterface(svc, ref iid, out IntPtr capturePtr);
            Marshal.Release(svc);
            if (qhr != 0)
                throw new InvalidOperationException($"QueryInterface(IAudioCaptureClient) falhou: 0x{qhr:X8}");
            try
            {
                capture = (IAudioCaptureClient)Marshal.GetTypedObjectForIUnknown(capturePtr, typeof(IAudioCaptureClient));
            }
            finally
            {
                Marshal.Release(capturePtr);
            }

            client.Start();
            started = true;
            ready.TrySetResult(null);
        }
        catch (Exception ex)
        {
            ready.TrySetResult(ex);
            LastError = ex.Message;
        }

        if (!started)
        {
            ReleaseAll(client, capture, evt, false);
            return;
        }

        try
        {
            Pump(capture, evt);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
        finally
        {
            ReleaseAll(client, capture, evt, true);
        }
    }

    private void Pump(IAudioCaptureClient capture, AutoResetEvent evt)
    {
        float[] tmp = new float[4096];
        while (_running)
        {
            if (!evt.WaitOne(200)) continue;

            while (_running)
            {
                capture.GetNextPacketSize(out uint frames);
                if (frames == 0) break;

                capture.GetBuffer(out IntPtr data, out uint n, out uint bflags, out _, out _);
                int count = (int)n * 2;
                if (tmp.Length < count) tmp = new float[count];

                if ((bflags & BUFFERFLAGS_SILENT) != 0)
                    Array.Clear(tmp, 0, count);
                else
                    Marshal.Copy(data, tmp, 0, count);

                // Maior amplitude desde a última verificação: usada para detectar captura muda (não altera o áudio).
                float peak = PeakRaw;
                for (int i = 0; i < count; i++)
                {
                    float a = tmp[i] < 0 ? -tmp[i] : tmp[i];
                    if (a > peak) peak = a;
                }
                PeakRaw = peak;

                _ring.Write(tmp, 0, count);
                capture.ReleaseBuffer(n);
                Interlocked.Increment(ref Packets);
                Volatile.Write(ref LastPacketMs, Environment.TickCount64);
            }
        }
    }

    private static void ReleaseAll(IAudioClient client, IAudioCaptureClient capture, AutoResetEvent evt, bool stop)
    {
        if (stop && client != null)
        {
            try { client.Stop(); } catch { }
        }
        if (capture != null) Marshal.ReleaseComObject(capture);
        if (client != null) Marshal.ReleaseComObject(client);
        evt?.Dispose();
    }

    public void Dispose()
    {
        _running = false;
        // Espera curta: a thread sai em até ~200 ms; se estiver presa, não congela a interface.
        _thread?.Join(600);
    }
}
