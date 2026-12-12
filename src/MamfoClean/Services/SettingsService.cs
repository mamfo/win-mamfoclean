using System.Text.Json;

namespace MamfoClean.Services;

/// <summary>Definições persistentes do utilizador.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = "pt";

    /// <summary>Ids dos itens selecionados pelo utilizador.</summary>
    public List<string> Selected { get; set; } = new();

    /// <summary>Guarda a seleção entre sessões.</summary>
    public bool RememberSelection { get; set; } = true;
}

public static class SettingsService
{
    private static readonly object Gate = new();
    private static AppSettings? _cache;

    private static string FilePath => Path.Combine(Sys.AppDataDir, "settings.json");

    public static AppSettings Load()
    {
        lock (Gate)
        {
            if (_cache is not null) return _cache;

            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    _cache = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                    return _cache;
                }
            }
            catch (Exception ex)
            {
                LogService.Write("definicoes", "Falha ao ler: " + ex.Message);
            }

            _cache = new AppSettings();
            return _cache;
        }
    }

    public static void Save(AppSettings settings)
    {
        lock (Gate)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
                _cache = settings;
            }
            catch (Exception ex)
            {
                LogService.Write("definicoes", "Falha ao guardar: " + ex.Message);
            }
        }
    }
}
