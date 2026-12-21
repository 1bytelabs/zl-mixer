using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace ZLMixer.Native;

/// <summary>
/// Espera precisa (timer de alta resolução do Windows 10, ~0,5 ms de erro), usada como relógio do mixer.
/// Sem ela, Thread.Sleep arredonda para o tique do sistema e o ritmo de 10 ms ficaria irregular.
/// </summary>
internal sealed class HighResTimer : IDisposable
{
    private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
    private const uint TIMER_ALL_ACCESS = 0x1F0003;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr arg, bool resume);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    private IntPtr _handle;

    public HighResTimer()
    {
        _handle = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
    }

    /// <summary>Espera o tempo pedido (em milissegundos).</summary>
    public void Wait(double milliseconds)
    {
        if (milliseconds <= 0) return;
        if (_handle == IntPtr.Zero)
        {
            Thread.Sleep((int)Math.Ceiling(milliseconds));
            return;
        }
        long due = -(long)(milliseconds * 10000.0);   // negativo = tempo relativo, em unidades de 100 ns
        if (!SetWaitableTimer(_handle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
        {
            Thread.Sleep((int)Math.Ceiling(milliseconds));
            return;
        }
        WaitForSingleObject(_handle, 1000);
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
