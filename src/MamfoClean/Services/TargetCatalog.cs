using MamfoClean.Models;

namespace MamfoClean.Services;

/// <summary>Catálogo de todos os itens de limpeza disponíveis.</summary>
public static class TargetCatalog
{
    public static IReadOnlyList<CleanTarget> Create()
    {
        var list = new List<CleanTarget>();

        // ---------------------------------------------------------- Browsers
        foreach (var browser in BrowserCatalog.All)
        {
            var target = new CleanTarget(
                id: $"browser.{browser.Id}",
                group: TargetGroup.Browsers,
                nameKey: browser.NameKey,
                descKey: browser.NameKey + ".Desc",
                kind: CleanKind.Directories,
                resolve: () => BrowserCatalog.CachePaths(browser),
                processNames: new[] { browser.ProcessName });

            target.IsAvailable = browser.Profiles().Count > 0;
            list.Add(target);
        }

        // Cookies e histórico (opcional: fecha sessões)
        list.Add(new CleanTarget(
            id: "browser.cookies",
            group: TargetGroup.Browsers,
            nameKey: "T.Cookies",
            descKey: "T.Cookies.Desc",
            kind: CleanKind.Files,
            resolve: BrowserCatalog.CookieFiles,
            defaultChecked: false,
            processNames: BrowserCatalog.AllProcessNames));

        // ---------------------------------------------------------- Windows
        list.Add(new CleanTarget(
            id: "win.userTemp",
            group: TargetGroup.Windows,
            nameKey: "T.UserTemp",
            descKey: "T.UserTemp.Desc",
            kind: CleanKind.Directories,
            resolve: UserTempDirs));

        list.Add(new CleanTarget(
            id: "win.temp",
            group: TargetGroup.Windows,
            nameKey: "T.WinTemp",
            descKey: "T.WinTemp.Desc",
            kind: CleanKind.Directories,
            resolve: () => Dirs(Path.Combine(Sys.WinDir, "Temp")),
            requiresAdmin: true));

        list.Add(new CleanTarget(
            id: "win.update",
            group: TargetGroup.Windows,
            nameKey: "T.WinUpdate",
            descKey: "T.WinUpdate.Desc",
            kind: CleanKind.Directories,
            resolve: () => Dirs(Path.Combine(Sys.WinDir, "SoftwareDistribution", "Download")),
            requiresAdmin: true));

        list.Add(new CleanTarget(
            id: "win.thumbs",
            group: TargetGroup.Windows,
            nameKey: "T.Thumbs",
            descKey: "T.Thumbs.Desc",
            kind: CleanKind.Files,
            resolve: ThumbnailFiles));

        list.Add(new CleanTarget(
            id: "win.inetCache",
            group: TargetGroup.Windows,
            nameKey: "T.InetCache",
            descKey: "T.InetCache.Desc",
            kind: CleanKind.Directories,
            resolve: () => Dirs(Path.Combine(Sys.LocalAppData, "Microsoft", "Windows", "INetCache"))));

        list.Add(new CleanTarget(
            id: "win.prefetch",
            group: TargetGroup.Windows,
            nameKey: "T.Prefetch",
            descKey: "T.Prefetch.Desc",
            kind: CleanKind.Directories,
            resolve: () => Dirs(Path.Combine(Sys.WinDir, "Prefetch")),
            requiresAdmin: true,
            defaultChecked: false));

        list.Add(new CleanTarget(
            id: "win.logs",
            group: TargetGroup.Windows,
            nameKey: "T.WinLogs",
            descKey: "T.WinLogs.Desc",
            kind: CleanKind.Directories,
            resolve: () => Dirs(Path.Combine(Sys.WinDir, "Logs")),
            requiresAdmin: true));

        // ---------------------------------------------------------- Lixeira
        list.Add(new CleanTarget(
            id: "recycle.bin",
            group: TargetGroup.RecycleBin,
            nameKey: "T.Recycle",
            descKey: "T.Recycle.Desc",
            kind: CleanKind.RecycleBin,
            resolve: () => Array.Empty<string>()));

        return list;
    }

    // ------------------------------------------------------------- resolução

    private static IReadOnlyList<string> Dirs(params string[] paths) =>
        paths.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static IReadOnlyList<string> UserTempDirs()
    {
        var dirs = new List<string>();
        var temp = Sys.Env("TEMP");
        if (!string.IsNullOrWhiteSpace(temp)) dirs.Add(temp);
        dirs.Add(Path.Combine(Sys.LocalAppData, "Temp"));

        return dirs
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IReadOnlyList<string> ThumbnailFiles()
    {
        var dir = Path.Combine(Sys.LocalAppData, "Microsoft", "Windows", "Explorer");
        if (!Directory.Exists(dir)) return Array.Empty<string>();

        var files = new List<string>();
        foreach (var pattern in new[] { "thumbcache_*.db", "iconcache_*.db" })
        {
            try
            {
                files.AddRange(Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly));
            }
            catch (Exception ex)
            {
                LogService.Write("win", $"Falha ao enumerar '{dir}': {ex.Message}");
            }
        }

        return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
