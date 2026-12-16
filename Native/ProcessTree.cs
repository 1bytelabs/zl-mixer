using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZLMixer.Native;

/// <summary>
/// Processos de host (msedgewebview2, usado por apps WebView2) não são o programa de verdade:
/// quem dá nome e ícone ao som é o processo pai, que é o próprio app. Este helper sobe a árvore até achá-lo.
/// </summary>
public static class ProcessTree
{
    private const string HostName = "msedgewebview2";
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessBasicInformation
    {
        public IntPtr Reserved1;
        public IntPtr PebBaseAddress;
        public IntPtr Reserved2;
        public IntPtr Reserved3;
        public IntPtr UniqueProcessId;
        public IntPtr InheritedFromUniqueProcessId;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr handle, int processInformationClass,
        ref ProcessBasicInformation info, int length, out int returnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    public static bool IsHost(string name) => name.Equals(HostName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sobe pela árvore a partir de um processo de host. Devolve o primeiro ancestral que não é host,
    /// ou o próprio processo se não achar nada.
    /// </summary>
    public static (int Pid, string Name) ResolveOwner(int pid, string name)
    {
        int current = pid;
        string currentName = name;
        for (int depth = 0; depth < 4 && IsHost(currentName); depth++)
        {
            int parent = ParentOf(current);
            if (parent <= 0) break;
            string parentName;
            try
            {
                using var p = Process.GetProcessById(parent);
                parentName = p.ProcessName;
            }
            catch
            {
                break;
            }
            current = parent;
            currentName = parentName;
        }
        return (current, currentName);
    }

    /// <summary>Conta os processos descendentes de um PID (incluindo ele) e quantos são msedgewebview2.</summary>
    public static (int Total, int WebView) CountTree(int root)
    {
        var children = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<int>>();
        var names = new System.Collections.Generic.Dictionary<int, string>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                names[p.Id] = p.ProcessName;
                int parent = ParentOf(p.Id);
                if (!children.TryGetValue(parent, out var list)) children[parent] = list = new();
                list.Add(p.Id);
            }
            catch
            {
                // Processo que morreu no meio da leitura: ignora.
            }
            finally
            {
                p.Dispose();
            }
        }

        int total = 0, webview = 0;
        var queue = new System.Collections.Generic.Queue<int>();
        var seen = new System.Collections.Generic.HashSet<int>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            int id = queue.Dequeue();
            if (!seen.Add(id)) continue;
            total++;
            if (names.TryGetValue(id, out var n) && IsHost(n)) webview++;
            if (children.TryGetValue(id, out var kids))
                foreach (var k in kids) queue.Enqueue(k);
        }
        return (total, webview);
    }

    private static int ParentOf(int pid)
    {
        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return 0;
        try
        {
            var info = new ProcessBasicInformation();
            int status = NtQueryInformationProcess(handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _);
            return status == 0 ? info.InheritedFromUniqueProcessId.ToInt32() : 0;
        }
        finally
        {
            CloseHandle(handle);
        }
    }
}
