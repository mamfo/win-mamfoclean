using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace MamfoClean.Services;

/// <summary>Utilitários de sistema: pastas, privilégios, processos e formatação.</summary>
public static class Sys
{
    public static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static string RoamingAppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    /// <summary>Pasta própria da aplicação (definições, registos e atualizações).</summary>
    public static string AppDataDir
    {
        get
        {
            var dir = Path.Combine(LocalAppData, "mamfo", "Clean");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string UpdatesDir
    {
        get
        {
            var dir = Path.Combine(AppDataDir, "updates");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string Env(string name, string fallback = "") =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : fallback;

    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Reinicia a aplicação com privilégios de administrador (pede UAC).</summary>
    public static bool RelaunchElevated()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return false;

        try
        {
            Process.Start(new ProcessStartInfo(exe) { Verb = "runas", UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            LogService.Write("elevacao", ex.Message);
            return false;
        }
    }

    /// <summary>True se o processo indicado estiver em execução.</summary>
    public static bool IsProcessRunning(string processName)
    {
        try
        {
            return Process.GetProcessesByName(processName).Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Verifica se uma pasta existe e contém algo (usado para detetar browsers).</summary>
    public static bool DirHasContent(string path) =>
        Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();

    public static string WinDir => Env("SystemRoot", @"C:\Windows");
}

/// <summary>Formatação de tamanhos e números conforme o idioma ativo.</summary>
public static class Format
{
    private static CultureInfo Culture =>
        CultureInfo.GetCultureInfo(App.Language == "pt" ? "pt-PT" : "en-US");

    public static string Bytes(long bytes)
    {
        double b = Math.Max(0, bytes);
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        while (b >= 1024 && i < units.Length - 1)
        {
            b /= 1024;
            i++;
        }

        var c = Culture;
        return i == 0
            ? $"{b:0} {units[i]}"
            : $"{b.ToString(b >= 100 ? "0" : "0.#", c)} {units[i]}";
    }

    public static string Number(int value) => value.ToString("N0", Culture);
}
