using System;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace ZLMixer;

public enum UpdateState { Idle, Checking, Available, Latest, Failed }

public sealed class UpdateResult
{
    public UpdateState State { get; init; }
    public string Version { get; init; } = "";
    public string Notes { get; init; } = "";
    /// <summary>Página da última release no GitHub.</summary>
    public string Url { get; init; } = "";
}

/// <summary>
/// Procura versão nova na página de releases do GitHub. Só avisa: nada é baixado nem instalado sozinho; o botão abre a página da última release.
/// A chave "Procurar ao abrir o programa" fica em %LOCALAPPDATA%\ZLMixer\update-check.txt (ligada de início).
/// </summary>
public static class Updater
{
    private const string LatestUrl = "https://api.github.com/repos/1bytelabs/zl-mixer/releases/latest";
    /// <summary>Para onde o botão "Atualizar agora" leva: a página da última release (a pessoa decide baixar ali).</summary>
    public const string ReleasePage = "https://github.com/1bytelabs/zl-mixer/releases/latest";

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZLMixer", "update-check.txt");

    private static readonly HttpClient Http = CreateClient();
    private static bool? _auto;

    /// <summary>Último resultado da busca nesta execução (a tela Sobre mostra de novo ao abrir).</summary>
    public static UpdateResult Last { get; private set; }

    public static string CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";

    public static bool AutoCheck
    {
        get
        {
            if (_auto == null)
            {
                try { _auto = !File.Exists(FilePath) || File.ReadAllText(FilePath).Trim() != "0"; }
                catch { _auto = true; }
            }
            return _auto.Value;
        }
        set
        {
            _auto = value;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, value ? "1" : "0");
            }
            catch { /* sem permissão de escrita: a escolha vale só até fechar */ }
        }
    }

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("ZLMixer-update-check");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static async Task<UpdateResult> CheckAsync()
    {
        UpdateResult result;
        try
        {
            using var resp = await Http.GetAsync(LatestUrl).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
            var root = doc.RootElement;
            string tag = root.GetProperty("tag_name").GetString() ?? "";
            string notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest) || !Version.TryParse(CurrentVersion, out var current))
                throw new FormatException("versão não reconhecida: " + tag);

            result = latest > current
                ? new UpdateResult { State = UpdateState.Available, Version = latest.ToString(3), Notes = ShortNotes(notes), Url = ReleasePage }
                : new UpdateResult { State = UpdateState.Latest, Version = current.ToString(3) };
        }
        catch
        {
            result = new UpdateResult { State = UpdateState.Failed };
        }
        Last = result;
        return result;
    }

    // As notas da release trazem o texto completo; na tela só o começo (a primeira seção) basta.
    private static string ShortNotes(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";
        var lines = body.Replace("\r", "").Split('\n');
        var keep = new System.Collections.Generic.List<string>();
        int headings = 0;
        foreach (var raw in lines)
        {
            string l = raw.TrimEnd();
            if (l.StartsWith("#")) { if (++headings > 1 && keep.Count > 0) break; l = l.TrimStart('#', ' '); }
            if (l.Length > 0) keep.Add(l.StartsWith("- ") ? "• " + l.Substring(2) : l);
            if (keep.Count >= 8) break;
        }
        return string.Join(Environment.NewLine, keep);
    }
}
