using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ZLMixer.Audio;

/// <summary>Equalizador de um canal, como fica salvo.</summary>
public sealed class SavedEq
{
    public bool Enabled { get; set; }
    public double PreDb { get; set; }
    public double[] Hz { get; set; } = Array.Empty<double>();
    public double[] GainDb { get; set; } = Array.Empty<double>();
    public double[] Q { get; set; } = Array.Empty<double>();
    public string PresetName { get; set; } = "";
}

/// <summary>Ganhos, envios e EQ de um canal. Ordem das rotas: Fone, Caixas, Live.</summary>
public sealed class SavedChannel
{
    public float[] Gain { get; set; } = { MixChannel.GainRef, MixChannel.GainRef, MixChannel.GainRef };
    public bool[] Send { get; set; } = { true, true, false };
    public SavedEq Eq { get; set; }
}

/// <summary>Programa da lista de apps, guardado pelo nome (o PID muda a cada abertura).</summary>
public sealed class SavedApp
{
    public string Name { get; set; } = "";
    public int Channel { get; set; }
    /// <summary>Adicionado pela janela Apps: volta ao canal ao abrir, mesmo sem som.</summary>
    public bool Pinned { get; set; }
    /// <summary>Caminho do executável, para mostrar o ícone mesmo com o programa fechado.</summary>
    public string ExePath { get; set; } = "";
}

/// <summary>Tudo que o usuário ajustou e precisa voltar na próxima abertura.</summary>
public sealed class SavedState
{
    public string Fone { get; set; } = "";
    public string Caixas { get; set; } = "";
    public string Mic { get; set; } = "";
    /// <summary>Volume mestre: Fone, Caixas, Live.</summary>
    public float[] MasterOut { get; set; } = { 1f, 1f, 1f };
    /// <summary>Canais 0..3 (Jogo, Chat, Mídia, Auxiliar) e o Microfone por último.</summary>
    public List<SavedChannel> Channels { get; set; } = new();
    public List<SavedApp> Apps { get; set; } = new();
    /// <summary>Escala dos faders: 2 = o 100% do fader é o ganho 1,5 (a partir da 0.1.8). Arquivos antigos não têm o campo.</summary>
    public int GainScale { get; set; }
    public bool MicNoiseOn { get; set; }
    public float MicNoiseAmount { get; set; } = 1f;
}

/// <summary>Guarda o estado em %LOCALAPPDATA%\ZLMixer\state.json.</summary>
public static class AppState
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "state.json");

    public static SavedState Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new SavedState();
            return JsonSerializer.Deserialize<SavedState>(File.ReadAllText(FilePath)) ?? new SavedState();
        }
        catch
        {
            // Arquivo corrompido: começa limpo em vez de travar o app.
            return new SavedState();
        }
    }

    public static string Serialize(SavedState state) =>
        JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });

    public static void Write(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, json);
    }
}
