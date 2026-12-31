using System;
using System.Runtime.InteropServices;

namespace ZLMixer.Native;

/// <summary>
/// Registra a thread atual no Multimedia Class Scheduler Service (MMCSS) como "Pro Audio".
/// Assim o Windows não reduz a prioridade nem estrangula o callback de áudio quando o sistema está em silêncio.
/// </summary>
public static class MmThread
{
    [DllImport("avrt.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr AvSetMmThreadCharacteristicsW(string taskName, ref uint taskIndex);

    [DllImport("avrt.dll", SetLastError = true)]
    private static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);

    /// <summary>Chamar no início da thread. Devolve o handle para <see cref="Leave"/> (ou zero se falhar).</summary>
    public static IntPtr Enter()
    {
        uint taskIndex = 0;
        try
        {
            return AvSetMmThreadCharacteristicsW("Pro Audio", ref taskIndex);
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    /// <summary>Chamar no fim da thread.</summary>
    public static void Leave(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        try
        {
            AvRevertMmThreadCharacteristics(handle);
        }
        catch
        {
            // Sem efeito se já foi revertido.
        }
    }
}
