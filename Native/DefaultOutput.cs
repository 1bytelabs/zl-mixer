using System;
using System.IO;
using System.Linq;
using NAudio.CoreAudioApi;

namespace ZLMixer.Native;

/// <summary>
/// Padrão do Windows enquanto o mixer está ligado: ZL Mixer - Jogo.
/// Guarda o padrão anterior em arquivo, para restaurar ao parar, ao fechar ou na próxima abertura
/// (se o app tiver fechado de forma inesperada).
/// </summary>
public static class DefaultOutput
{
    public const string JogoName = "ZL Mixer - Jogo";
    private const string FallbackName = "2nd output";

    private static string StatePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "default.txt");

    /// <summary>Restaura o padrão salvo, se houver um arquivo de estado de uma execução anterior.</summary>
    public static void RecoverIfNeeded()
    {
        if (File.Exists(StatePath)) Restore();
    }

    /// <summary>Guarda o padrão atual e define o ZL Mixer - Jogo. Devolve false se o Jogo não estiver ativo.</summary>
    public static bool SwitchToJogo(out string message)
    {
        using var en = new MMDeviceEnumerator();
        var jogo = Active(en).FirstOrDefault(d => d.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase));
        if (jogo == null)
        {
            message = ZLMixer.Localization.Loc.T("msg_jogo_off");
            return false;
        }

        using var atual = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        if (atual.ID != jogo.ID)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatePath));
            File.WriteAllText(StatePath, atual.ID);
            PolicyConfig.SetDefault(jogo.ID);
        }
        message = ZLMixer.Localization.Loc.T("msg_default");
        return true;
    }

    /// <summary>Volta ao padrão guardado, se o padrão atual ainda for o Jogo (não desfaz escolhas manuais).</summary>
    public static void Restore()
    {
        if (!File.Exists(StatePath)) return;
        string saved = File.ReadAllText(StatePath).Trim();

        using var en = new MMDeviceEnumerator();
        var ativos = Active(en).ToList();
        using (var atual = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
        {
            bool estaNoJogo = atual.FriendlyName.Contains(JogoName, StringComparison.OrdinalIgnoreCase);
            if (estaNoJogo)
            {
                var alvo = ativos.FirstOrDefault(d => d.ID == saved)
                           ?? ativos.FirstOrDefault(d => d.FriendlyName.Contains(FallbackName, StringComparison.OrdinalIgnoreCase));
                if (alvo != null) PolicyConfig.SetDefault(alvo.ID);
            }
        }
        File.Delete(StatePath);
    }

    private static System.Collections.Generic.IEnumerable<MMDevice> Active(MMDeviceEnumerator en) =>
        en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
}
