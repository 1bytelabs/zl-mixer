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
    /// <returns>Verdadeiro se o servidor foi iniciado agora (as conexões antigas, se houver, ficaram órfãs).</returns>
    public static bool EnsureRunning()
    {
        if (Process.GetProcessesByName("usbip-prototipo").Any()) return false;

        var psi = new ProcessStartInfo(ServerExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        _server = Process.Start(psi) ?? throw new InvalidOperationException("Não foi possível iniciar o servidor de canais.");

        for (int i = 0; i < 50; i++)
        {
            if (PortOpen()) return true;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("O servidor de canais não respondeu na porta 3240.");
    }

    /// <summary>
    /// Conecta os dispositivos ao Windows, sem nunca duplicar: o que já está conectado fica como está, as
    /// cópias repetidas são removidas e só o que falta é conectado. Duplicar faria o Windows criar
    /// "2- ZL Mixer ..." e dois dispositivos lerem o mesmo canal (cada um recebe metade das amostras = estalos).
    /// Com <paramref name="freshServer"/>, as conexões antigas apontam para um servidor que morreu: são refeitas.
    /// </summary>
    public static void AttachAll(bool freshServer = false)
    {
        if (freshServer) DetachAll();

        var attached = ReadAttached();               // (porta, busid) das conexões do mixer
        var seen = new System.Collections.Generic.HashSet<string>();
        foreach (var (port, busid) in attached)
        {
            if (!seen.Add(busid))
                Run("detach", "-p", port.ToString());   // cópia repetida
        }
        foreach (var b in Busids)
        {
            if (!seen.Contains(b))
                Run("attach", "-r", "127.0.0.1", "-b", b);
        }
    }

    /// <summary>Desconecta os dispositivos do mixer (lendo as portas atuais, para não mexer em outros).</summary>
    public static void DetachAll()
    {
        foreach (var (port, _) in ReadAttached())
            Run("detach", "-p", port.ToString());
    }

    /// <summary>Lê as portas do cliente USB/IP e devolve só as que são deste mixer.</summary>
    private static System.Collections.Generic.List<(int Port, string Busid)> ReadAttached()
    {
        var result = new System.Collections.Generic.List<(int, string)>();
        string[] lines = Run("port").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].TrimStart().StartsWith("Port ", StringComparison.Ordinal)) continue;
            // O endereço do dispositivo vem numas das linhas seguintes ("-> usbip://127.0.0.1:3240/1-1").
            string busid = null;
            for (int j = i + 1; j < lines.Length && j <= i + 6; j++)
            {
                if (lines[j].TrimStart().StartsWith("Port ", StringComparison.Ordinal)) break;
                busid = Busids.FirstOrDefault(b => lines[j].Contains($"usbip://127.0.0.1:{Port}/{b}"));
                if (busid != null) break;
            }
            if (busid == null) continue;
            string number = lines[i].TrimStart().Substring(5).Split(':')[0].Trim();
            if (int.TryParse(number, out int port)) result.Add((port, busid));
        }
        return result;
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
