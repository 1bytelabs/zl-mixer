using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;

namespace ZLMixer.Native;

/// <summary>
/// Liga e desliga o servidor USB/IP dos canais (usbip-prototipo) e conecta/desconecta os dispositivos
/// no Windows pelo cliente do usbip-win2. Os dispositivos ficam disponíveis só enquanto o mixer está ligado.
/// </summary>
public static class UsbIpServer
{
    private const int Port = 3240;
    // 1-1..1-4: reprodução (Jogo, Chat, Mídia, Auxiliar). 1-5 Live e 1-6 Microfone: captura.
    private static readonly string[] Busids = { "1-1", "1-2", "1-3", "1-4", "1-5", "1-6" };
    private static readonly string UsbIpExe = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe");

    private static Process _server;

    /// <summary>Caminho do servidor: ao lado do ZLMixer.exe, ou no build de desenvolvimento.</summary>
    private static string ServerExe
    {
        get
        {
            string local = Path.Combine(AppContext.BaseDirectory, "usbip", "usbip-prototipo.exe");
            if (File.Exists(local)) return local;
            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, @"..\..\..\usbip-prototipo\bin\Release\net8.0-windows10.0.19041.0\usbip-prototipo.exe"));
        }
    }

    /// <summary>Inicia o servidor, se ainda não estiver rodando, e espera a porta abrir.</summary>
    public static void EnsureRunning()
    {
        if (Process.GetProcessesByName("usbip-prototipo").Any()) return;

        var psi = new ProcessStartInfo(ServerExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        _server = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível iniciar o servidor de canais.");

        for (int i = 0; i < 50; i++)
        {
            if (PortOpen()) return;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("O servidor de canais não respondeu na porta 3240.");
    }

    /// <summary>Conecta os quatro dispositivos ao Windows.</summary>
    public static void AttachAll()
    {
        foreach (var b in Busids)
            Run("attach", "-r", "127.0.0.1", "-b", b);
    }

    /// <summary>Desconecta os quatro dispositivos (lendo as portas atuais, para não mexer em outros).</summary>
    public static void DetachAll()
    {
        string output = Run("port");
        string[] lines = output.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].TrimStart().StartsWith("Port ", StringComparison.Ordinal)) continue;
            if (i + 1 >= lines.Length) continue;
            if (!Busids.Any(b => lines[i + 1].Contains($"usbip://127.0.0.1:{Port}/{b}"))) continue;

            string number = lines[i].TrimStart().Substring(5).Split(':')[0].Trim();
            if (int.TryParse(number, out int port))
                Run("detach", "-p", port.ToString());
        }
    }

    /// <summary>Encerra o servidor iniciado por este processo (ou qualquer instância encontrada).</summary>
    public static void Stop()
    {
        try
        {
            if (_server is { HasExited: false }) _server.Kill();
        }
        catch { }
        foreach (var p in Process.GetProcessesByName("usbip-prototipo"))
        {
            try { p.Kill(); } catch { }
        }
        _server = null;
    }

    private static bool PortOpen()
    {
        try
        {
            using var c = new TcpClient();
            var t = c.ConnectAsync("127.0.0.1", Port);
            return t.Wait(200) && c.Connected;
        }
        catch { return false; }
    }

    private static string Run(params string[] args)
    {
        var psi = new ProcessStartInfo(UsbIpExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(10000);
        return output;
    }
}
