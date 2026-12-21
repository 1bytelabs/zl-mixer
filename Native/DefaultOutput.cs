using System;
using System.IO;
using System.Linq;
using NAudio.CoreAudioApi;

namespace ZLMixer.Native;

/// <summary>
/// Padrão do Windows enquanto o mixer está ligado: saída = ZL Mixer - Jogo, entrada = ZL Mixer - Live.
/// Guarda o padrão anterior em arquivo, para restaurar ao parar, ao fechar ou na próxima abertura
/// (se o app tiver fechado de forma inesperada).
/// </summary>
public static class DefaultOutput
{
    public const string JogoName = "ZL Mixer - Jogo";
    public const string LiveName = "ZL Mixer - Live";
    private const string FallbackName = "2nd output";

    private static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer");
    private static string StatePath => Path.Combine(Folder, "default.txt");
    private static string StateInPath => Path.Combine(Folder, "default-in.txt");

    /// <summary>Restaura o padrão salvo, se houver um arquivo de estado de uma execução anterior.</summary>
    public static void RecoverIfNeeded()
    {
        if (File.Exists(StatePath) || File.Exists(StateInPath)) Restore();
    }

    /// <summary>Guarda o padrão atual e define Jogo (saída) e Live (entrada). Devolve false se o Jogo não estiver ativo.</summary>
    public static bool SwitchToJogo(out string message)
    {
        using var en = new MMDeviceEnumerator();
        var jogo = Active(en, DataFlow.Render).FirstOrDefault(d => d.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase));
        if (jogo == null)
        {
            message = ZLMixer.Localization.Loc.T("msg_jogo_off");
            return false;
        }

        string atualOut = DefaultId(en, DataFlow.Render);
        if (atualOut != jogo.ID)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(StatePath, atualOut ?? "");
            PolicyConfig.SetDefault(jogo.ID);
        }

        var live = Active(en, DataFlow.Capture).FirstOrDefault(d => d.FriendlyName.Contains(LiveName, StringComparison.OrdinalIgnoreCase));
        if (live != null && DefaultId(en, DataFlow.Capture) != live.ID)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(StateInPath, DefaultId(en, DataFlow.Capture) ?? "");
            PolicyConfig.SetDefault(live.ID);
        }

        message = ZLMixer.Localization.Loc.T("msg_default");
        return true;
    }

    /// <summary>
    /// Verdadeiro se o Windows trocou o padrão para outro dispositivo enquanto o mixer está ligado.
    /// Devolve os nomes atuais de saída e entrada para mostrar no aviso.
    /// </summary>
    public static bool NeedsFix(out string saidaAtual, out string entradaAtual)
    {
        using var en = new MMDeviceEnumerator();
        var jogo = Active(en, DataFlow.Render).FirstOrDefault(d => d.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase));
        var live = Active(en, DataFlow.Capture).FirstOrDefault(d => d.FriendlyName.Contains(LiveName, StringComparison.OrdinalIgnoreCase));
        saidaAtual = NameOf(en, DataFlow.Render);
        entradaAtual = NameOf(en, DataFlow.Capture);
        bool saidaErrada = jogo != null && DefaultId(en, DataFlow.Render) != jogo.ID;
        bool entradaErrada = live != null && DefaultId(en, DataFlow.Capture) != live.ID;
        return saidaErrada || entradaErrada;
    }

    /// <summary>Define de novo Jogo (saída) e Live (entrada) como padrão. Não mexe no arquivo de restauração.</summary>
    public static void Fix()
    {
        using var en = new MMDeviceEnumerator();
        var jogo = Active(en, DataFlow.Render).FirstOrDefault(d => d.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase));
        var live = Active(en, DataFlow.Capture).FirstOrDefault(d => d.FriendlyName.Contains(LiveName, StringComparison.OrdinalIgnoreCase));
        if (jogo != null) PolicyConfig.SetDefault(jogo.ID);
        if (live != null) PolicyConfig.SetDefault(live.ID);
    }

    /// <summary>Volta ao padrão guardado, se o padrão atual ainda for o do mixer (não desfaz escolhas manuais).</summary>
    public static void Restore()
    {
        using var en = new MMDeviceEnumerator();

        if (File.Exists(StatePath))
        {
            string saved = File.ReadAllText(StatePath).Trim();
            var ativos = Active(en, DataFlow.Render).ToList();
            var atual = DefaultDevice(en, DataFlow.Render);
            if (atual != null && atual.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase))
            {
                var alvo = ativos.FirstOrDefault(d => d.ID == saved)
                           ?? ativos.FirstOrDefault(d => d.FriendlyName.Contains(FallbackName, StringComparison.OrdinalIgnoreCase));
                if (alvo != null) PolicyConfig.SetDefault(alvo.ID);
            }
            File.Delete(StatePath);
        }

        if (File.Exists(StateInPath))
        {
            string saved = File.ReadAllText(StateInPath).Trim();
            var atual = DefaultDevice(en, DataFlow.Capture);
            if (atual != null && atual.FriendlyName.Contains(LiveName, StringComparison.OrdinalIgnoreCase))
            {
                var alvo = Active(en, DataFlow.Capture).FirstOrDefault(d => d.ID == saved);
                if (alvo != null) PolicyConfig.SetDefault(alvo.ID);
            }
            File.Delete(StateInPath);
        }
    }

    private static MMDevice DefaultDevice(MMDeviceEnumerator en, DataFlow flow)
    {
        try { return en.GetDefaultAudioEndpoint(flow, Role.Multimedia); }
        catch (Exception) { return null; }
    }

    private static string DefaultId(MMDeviceEnumerator en, DataFlow flow)
    {
        using var d = DefaultDevice(en, flow);
        return d?.ID;
    }

    private static string NameOf(MMDeviceEnumerator en, DataFlow flow)
    {
        using var d = DefaultDevice(en, flow);
        return d?.FriendlyName ?? "—";
    }

    private static System.Collections.Generic.IEnumerable<MMDevice> Active(MMDeviceEnumerator en, DataFlow flow) =>
        en.EnumerateAudioEndPoints(flow, DeviceState.Active);
}
