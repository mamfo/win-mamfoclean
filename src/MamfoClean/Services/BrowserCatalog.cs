namespace MamfoClean.Services;

/// <summary>Um browser instalado e a forma de encontrar os seus perfis.</summary>
public sealed record Browser(
    string Id,
    string NameKey,
    string ProcessName,
    Func<IReadOnlyList<string>> Profiles);

/// <summary>
/// Deteção de browsers instalados e resolução dos caminhos de cache/histórico.
/// Tudo é resolvido em tempo de execução: instalar um browser depois de instalar
/// o mamfo Clean não exige reinstalação.
/// </summary>
public static class BrowserCatalog
{
    private static readonly string[] ChromiumCacheDirs =
    {
        "Cache",
        Path.Combine("Network", "Cache"),
        "Code Cache",
        "GPUCache",
        "DawnCache",
        "DawnGraphiteCache",
        "GrShaderCache",
        Path.Combine("Service Worker", "CacheStorage"),
        Path.Combine("Service Worker", "ScriptCache")
    };

    private static readonly string[] FirefoxCacheDirs =
    {
        "cache2",
        "offlinecache",
        "thumbnails",
        "startupCache",
        "shadercache"
    };

    /// <summary>Ficheiros de cookies/histórico (o utilizador só limpa se pedir).</summary>
    private static readonly string[] ChromiumCookieFiles =
    {
        "Cookies",
        "Cookies-journal",
        Path.Combine("Network", "Cookies"),
        Path.Combine("Network", "Cookies-journal"),
        "History",
        "History-journal"
    };

    private static readonly string[] FirefoxCookieFiles =
    {
        "cookies.sqlite",
        "cookies.sqlite-wal",
        "cookies.sqlite-shm",
        "formhistory.sqlite"
    };

    public static IReadOnlyList<Browser> All { get; } = new List<Browser>
    {
        new("chrome", "T.Chrome", "chrome",
            () => ChromiumProfiles(Path.Combine(Sys.LocalAppData, "Google", "Chrome", "User Data"))),

        new("edge", "T.Edge", "msedge",
            () => ChromiumProfiles(Path.Combine(Sys.LocalAppData, "Microsoft", "Edge", "User Data"))),

        new("firefox", "T.Firefox", "firefox",
            FirefoxProfiles),

        new("brave", "T.Brave", "brave",
            () => ChromiumProfiles(Path.Combine(Sys.LocalAppData, "BraveSoftware", "Brave-Browser", "User Data"))),

        new("opera", "T.Opera", "opera",
            OperaProfiles),

        new("vivaldi", "T.Vivaldi", "vivaldi",
            () => ChromiumProfiles(Path.Combine(Sys.LocalAppData, "Vivaldi", "User Data")))
    };

    /// <summary>Processos de todos os browsers (usado pelo item "cookies e histórico").</summary>
    public static IReadOnlyList<string> AllProcessNames { get; } =
        All.Select(b => b.ProcessName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>True se algum browser estiver instalado.</summary>
    public static bool AnyInstalled => All.Any(b => b.Profiles().Count > 0);

    // ---------------------------------------------------------------- perfis

    private static List<string> ChromiumProfiles(string userData)
    {
        var list = new List<string>();
        if (!Directory.Exists(userData)) return list;

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(userData))
            {
                var nome = Path.GetFileName(dir);
                if (nome.Equals("System Profile", StringComparison.OrdinalIgnoreCase)) continue;

                var isProfile = nome.Equals("Default", StringComparison.OrdinalIgnoreCase)
                                || nome.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase)
                                || File.Exists(Path.Combine(dir, "Preferences"));

                if (isProfile) list.Add(dir);
            }
        }
        catch (Exception ex)
        {
            LogService.Write("browsers", $"Falha ao enumerar '{userData}': {ex.Message}");
        }

        return list;
    }

    private static List<string> OperaProfiles()
    {
        var list = new List<string>();
        var bases = new[]
        {
            Path.Combine(Sys.RoamingAppData, "Opera Software"),
            Path.Combine(Sys.LocalAppData, "Opera Software")
        };

        foreach (var baseDir in bases)
        {
            if (!Directory.Exists(baseDir)) continue;
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(baseDir))
                {
                    if (File.Exists(Path.Combine(dir, "Preferences"))
                        || Path.GetFileName(dir).Contains("Stable", StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(dir);
                    }
                }
            }
            catch (Exception ex)
            {
                LogService.Write("browsers", $"Falha ao enumerar '{baseDir}': {ex.Message}");
            }
        }

        return list;
    }

    private static List<string> FirefoxProfiles()
    {
        var list = new List<string>();
        var profilesDir = Path.Combine(Sys.RoamingAppData, "Mozilla", "Firefox", "Profiles");
        if (!Directory.Exists(profilesDir)) return list;

        try
        {
            foreach (var dir in Directory.EnumerateDirectories(profilesDir))
            {
                if (File.Exists(Path.Combine(dir, "prefs.js"))) list.Add(dir);
            }
        }
        catch (Exception ex)
        {
            LogService.Write("browsers", $"Falha ao enumerar '{profilesDir}': {ex.Message}");
        }

        return list;
    }

    // --------------------------------------------------------------- caminhos

    /// <summary>Pastas de cache temporária de todos os perfis do browser.</summary>
    public static IReadOnlyList<string> CachePaths(Browser browser)
    {
        var result = new List<string>();
        foreach (var profile in browser.Profiles())
        {
            var dirs = browser.Id == "firefox" ? FirefoxCacheDirs : ChromiumCacheDirs;
            foreach (var rel in dirs)
            {
                var path = Path.Combine(profile, rel);
                if (Directory.Exists(path)) result.Add(path);
            }
        }
        return Dedup(result);
    }

    /// <summary>Ficheiros de cookies e histórico de todos os perfis.</summary>
    public static IReadOnlyList<string> CookieFiles()
    {
        var result = new List<string>();
        foreach (var browser in All)
        {
            foreach (var profile in browser.Profiles())
            {
                var files = browser.Id == "firefox" ? FirefoxCookieFiles : ChromiumCookieFiles;
                foreach (var rel in files)
                {
                    var path = Path.Combine(profile, rel);
                    if (File.Exists(path)) result.Add(path);
                }
            }
        }
        return Dedup(result);
    }

    private static IReadOnlyList<string> Dedup(List<string> paths) =>
        paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
