using System.Diagnostics;
using MamfoClean.Models;

namespace MamfoClean.Services;

public sealed record CleanProgress(long Freed, string Current);

/// <summary>Executa a limpeza de um item, ignorando com segurança o que estiver em uso.</summary>
public static class Cleaner
{
    /// <summary>
    /// Limpa um item. Nunca lança exceções: ficheiros bloqueados contam como "em uso"
    /// e falta de privilégios conta como "ignorado".
    /// </summary>
    public static CleanResult Clean(CleanTarget target, IProgress<CleanProgress>? progress = null)
    {
        if (target.RequiresAdmin && !Sys.IsElevated)
        {
            LogService.Write("limpeza", $"{target.Id}: ignorado (sem privilégios de administrador)");
            return new CleanResult(0, 0, 0, 1, 0);
        }

        if (target.ProcessNames.Any(Sys.IsProcessRunning))
        {
            return CleanResult.Empty;
        }

        try
        {
            return target.Kind switch
            {
                CleanKind.RecycleBin => CleanRecycleBin(),
                CleanKind.Files => CleanFiles(target, progress),
                _ => CleanDirectories(target, progress)
            };
        }
        catch (Exception ex)
        {
            LogService.Write("limpeza", $"{target.Id}: {ex.Message}");
            return new CleanResult(0, 0, 0, 0, 1);
        }
    }

    // ------------------------------------------------------------- diretórios

    private static CleanResult CleanDirectories(CleanTarget target, IProgress<CleanProgress>? progress)
    {
        long freed = 0;
        int removed = 0, inUse = 0, errors = 0;

        var roots = target.Resolve();

        // O cache do Windows Update costuma estar bloqueado pelo serviço de atualização.
        var stopped = target.Id == "win.update" && Sys.IsElevated && TryStopUpdateServices();
        try
        {
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;

                var visited = new Stack<string>();
                var pending = new Stack<string>();
                pending.Push(root);

                while (pending.Count > 0)
                {
                    var dir = pending.Pop();
                    visited.Push(dir);

                    string[] files;
                    try { files = Directory.GetFiles(dir); }
                    catch { continue; }

                    foreach (var file in files)
                    {
                        try
                        {
                            var fi = new FileInfo(file);
                            var len = fi.Exists ? fi.Length : 0;
                            fi.Delete();
                            freed += len;
                            removed++;
                        }
                        catch (IOException)
                        {
                            inUse++;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            errors++;
                        }
                        catch
                        {
                            errors++;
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

                    if (removed % 25 == 0)
                    {
                        progress?.Report(new CleanProgress(freed, dir));
                    }
                }

                // Remove as subpastas que ficaram vazias (a raiz mantém-se).
                while (visited.Count > 0)
                {
                    var dir = visited.Pop();
                    if (string.Equals(dir, root, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                        {
                            Directory.Delete(dir, false);
                        }
                    }
                    catch
                    {
                        // deixada para a próxima vez
                    }
                }
            }
        }
        finally
        {
            if (stopped) TryStartUpdateServices();
        }

        return new CleanResult(freed, removed, inUse, 0, errors);
    }

    // ----------------------------------------------------------------- ficheiros

    private static CleanResult CleanFiles(CleanTarget target, IProgress<CleanProgress>? progress)
    {
        long freed = 0;
        int removed = 0, inUse = 0, errors = 0;

        foreach (var file in target.Resolve())
        {
            try
            {
                var fi = new FileInfo(file);
                if (!fi.Exists) continue;

                var len = fi.Length;
                fi.Delete();
                freed += len;
                removed++;
            }
            catch (IOException)
            {
                inUse++;
            }
            catch (UnauthorizedAccessException)
            {
                errors++;
            }
            catch
            {
                errors++;
            }

            if (removed % 25 == 0)
            {
                progress?.Report(new CleanProgress(freed, file));
            }
        }

        return new CleanResult(freed, removed, inUse, 0, errors);
    }

    // ----------------------------------------------------------------- lixeira

    private static CleanResult CleanRecycleBin()
    {
        var (bytes, items) = RecycleBinService.Query();
        if (bytes <= 0 || items <= 0) return CleanResult.Empty;

        RecycleBinService.Empty();

        var after = RecycleBinService.Query();
        var freed = after.Bytes >= 0 ? Math.Max(0, bytes - after.Bytes) : bytes;
        var removed = after.Items >= 0 ? Math.Max(0, items - after.Items) : items;

        return new CleanResult(freed, removed, 0, 0, 0);
    }

    // ----------------------------------------------------------------- serviços

    private static bool TryStopUpdateServices() =>
        RunSc("stop wuauserv") && RunSc("stop bits");

    private static void TryStartUpdateServices()
    {
        RunSc("start bits");
        RunSc("start wuauserv");
    }

    private static bool RunSc(string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("sc.exe", arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
            if (p is null) return false;
            return p.WaitForExit(15000) && p.ExitCode == 0;
        }
        catch (Exception ex)
        {
            LogService.Write("servicos", $"{arguments}: {ex.Message}");
            return false;
        }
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
