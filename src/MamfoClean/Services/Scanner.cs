using MamfoClean.Models;

namespace MamfoClean.Services;

public sealed record ScanProgress(string Current, int Done, int Total);

/// <summary>Cálculo do espaço ocupado pelos itens de limpeza.</summary>
public static class Scanner
{
    /// <summary>Analisa os itens selecionados (em background) e atualiza os tamanhos.</summary>
    public static async Task AnalyzeAsync(
        IReadOnlyList<CleanTarget> targets,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        await Task.Run(() =>
        {
            int done = 0;
            foreach (var target in targets)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new ScanProgress(target.Name, done, targets.Count));

                long bytes;
                try
                {
                    bytes = Measure(target);
                }
                catch (Exception ex)
                {
                    LogService.Write("analise", $"{target.Id}: {ex.Message}");
                    bytes = 0;
                }

                target.SizeBytes = bytes;
                done++;
            }

            progress?.Report(new ScanProgress(string.Empty, done, targets.Count));
        }, ct);
    }

    private static long Measure(CleanTarget target)
    {
        switch (target.Kind)
        {
            case CleanKind.RecycleBin:
                return Math.Max(0, RecycleBinService.Query().Bytes);

            case CleanKind.Files:
            {
                long total = 0;
                foreach (var file in target.Resolve())
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        if (fi.Exists) total += fi.Length;
                    }
                    catch
                    {
                        // ficheiro inacessível — ignorado
                    }
                }
                return total;
            }

            default:
            {
                long total = 0;
                foreach (var dir in target.Resolve())
                {
                    total += MeasureDirectory(dir);
                }
                return total;
            }
        }
    }

    /// <summary>Soma o tamanho de todos os ficheiros sob <paramref name="root"/>, sem seguir ligações simbólicas.</summary>
    public static long MeasureDirectory(string root)
    {
        if (!Directory.Exists(root)) return 0;

        long total = 0;
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var dir = pending.Pop();

            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch { continue; }

            foreach (var file in files)
            {
                try
                {
                    var fi = new FileInfo(file);
                    if (fi.Exists) total += fi.Length;
                }
                catch
                {
                    // sem permissões ou ficheiro desaparecido
                }
            }

            string[] subs;
            try { subs = Directory.GetDirectories(dir); }
            catch { continue; }

            foreach (var sub in subs)
            {
                if (IsReparsePoint(sub)) continue;
                pending.Push(sub);
            }
        }

        return total;
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return true;
        }
    }
}
