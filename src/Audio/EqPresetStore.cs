using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace ZLMixer.Audio;

/// <summary>Ajustes de EQ salvos com um nome (frequências, ganhos, Q e ganho antes do fader).</summary>
public sealed class EqPreset
{
    public double PreDb { get; set; }
    public double[] Hz { get; set; } = new double[ChannelEq.Bands];
    public double[] GainDb { get; set; } = new double[ChannelEq.Bands];
    public double[] Q { get; set; } = new double[ChannelEq.Bands];
}

/// <summary>Guarda os presets num arquivo JSON na pasta de dados do usuário (%LOCALAPPDATA%\ZLMixer).</summary>
public static class EqPresetStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "eq-presets.json");

    public static Dictionary<string, EqPreset> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Dictionary<string, EqPreset>();
            return JsonSerializer.Deserialize<Dictionary<string, EqPreset>>(File.ReadAllText(FilePath))
                   ?? new Dictionary<string, EqPreset>();
        }
        catch
        {
            return new Dictionary<string, EqPreset>();
        }
    }

    public static void Save(Dictionary<string, EqPreset> presets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(presets, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string SeedFlagPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "eq-seeded.txt");

    /// <summary>
    /// Presets de microfone que já vêm prontos. Entram uma vez só (na primeira abertura);
    /// depois são como os outros: dá para mudar, renomear ou apagar.
    /// As curvas são aproximações com as 5 bandas do ZL Mixer (60, 250, 1k, 4k, 12k Hz).
    /// </summary>
    public static void EnsureSeeds()
    {
        try
        {
            if (File.Exists(SeedFlagPath)) return;
            var presets = Load();
            foreach (var kv in MicSeeds())
                presets.TryAdd(kv.Key, kv.Value);
            Save(presets);
            File.WriteAllText(SeedFlagPath, "1");
        }
        catch
        {
            // Sem como gravar: o app segue sem os presets prontos.
        }
    }

    private static Dictionary<string, EqPreset> MicSeeds() => new()
    {
        // Broadcast: graves em 60 Hz, presença em 250 Hz, corte suave em 1 kHz, brilho em 4k e 12k.
        ["Broadcast Grave"] = Make(new double[] { 2, 2, -2, 3, 4 }),
        // Voz profunda: graves em 60 Hz, peito em 250 Hz, médios cortados em 1 kHz.
        ["Voz Profunda"] = Make(new double[] { 4, 3, -3, 0, 0 }),
    };

    private static EqPreset Make(double[] gains) => new()
    {
        PreDb = 0,
        Hz = new double[] { 60, 250, 1000, 4000, 12000 },
        GainDb = gains,
        Q = new double[] { 1.1, 1.1, 1.1, 1.1, 1.1 },
    };
}
