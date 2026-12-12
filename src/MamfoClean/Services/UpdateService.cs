using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace MamfoClean.Services;

/// <summary>Informação sobre uma versão mais recente encontrada no GitHub.</summary>
public sealed record UpdateInfo(string Version, string DownloadUrl, string AssetName, string? ReleaseNotes);

/// <summary>
/// Verifica e aplica atualizações a partir dos releases públicos do GitHub.
/// Repositório: https://github.com/mamfo/win-mamfoclean
/// </summary>
public static class UpdateService
{
    public const string RepoOwner = "mamfo";
    public const string RepoName = "win-mamfoclean";

    public static string RepositoryUrl => $"https://github.com/{RepoOwner}/{RepoName}";

    public static Version Current { get; } = Normalize(
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0));

    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

    /// <summary>Procura o release mais recente. Devolve null se já estiver atualizado.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var http = CreateClient();

        var url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
        var json = await http.GetStringAsync(url, ct);

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(tag)) return null;

        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var remote)) return null;
        if (Normalize(remote) <= Current) return null;

        string? assetUrl = null;
        string? assetName = null;

        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (name is null || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (!name.Contains("Setup", StringComparison.OrdinalIgnoreCase)) continue;

                assetUrl = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                assetName = name;
                break;
            }
        }

        if (string.IsNullOrEmpty(assetUrl)) return null;

        var notes = root.TryGetProperty("body", out var body) ? body.GetString() : null;
        return new UpdateInfo(tag.TrimStart('v', 'V'), assetUrl, assetName!, notes);
    }

    /// <summary>Descarrega o instalador para a pasta de atualizações e devolve o caminho.</summary>
    public static async Task<string> DownloadAsync(
        UpdateInfo info,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        var dest = Path.Combine(Sys.UpdatesDir, info.AssetName);

        using var http = CreateClient();
        using var response = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1L;

        await using var input = await response.Content.ReadAsStreamAsync(ct);
        await using var output = File.Create(dest);

        var buffer = new byte[81920];
        long read = 0;
        int n;
        while ((n = await input.ReadAsync(buffer, ct)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, n), ct);
            read += n;
            if (total > 0) progress?.Report(read * 100.0 / total);
        }

        progress?.Report(100);
        return dest;
    }

    /// <summary>
    /// Lança o instalador em modo silencioso e fecha a aplicação.
    /// O próprio instalador volta a abrir o mamfo Clean no fim (entrada postinstall).
    /// </summary>
    public static bool InstallAndRestart(string setupPath)
    {
        if (!File.Exists(setupPath)) return false;

        try
        {
            Process.Start(new ProcessStartInfo(setupPath)
            {
                Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART",
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            LogService.Write("atualizacao", "Falha ao lançar o instalador: " + ex.Message);
            return false;
        }
    }

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("mamfo-clean-updater");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
        return http;
    }

    private static Version Normalize(Version v) =>
        new(Math.Max(v.Major, 0), Math.Max(v.Minor, 0),
            Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
}
