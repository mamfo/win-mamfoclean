using System.Text;

namespace MamfoClean.Services;

/// <summary>Registo simples em ficheiro, para diagnóstico de erros.</summary>
public static class LogService
{
    private static readonly object Gate = new();
    private const long MaxBytes = 1_000_000;

    public static string FilePath => Path.Combine(Sys.AppDataDir, "log.txt");

    public static void Write(string canal, string mensagem)
    {
        try
        {
            lock (Gate)
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > MaxBytes)
                {
                    File.Move(FilePath, FilePath + ".old", overwrite: true);
                }

                var linha = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{canal}] {mensagem}{Environment.NewLine}";
                File.AppendAllText(FilePath, linha, Encoding.UTF8);
            }
        }
        catch
        {
            // o registo nunca deve quebrar a aplicação
        }
    }
}
