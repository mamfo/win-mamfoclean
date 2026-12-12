using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using MamfoClean.Services;

namespace MamfoClean;

public partial class App : Application
{
    private const string SingleInstanceMutex = "Local\\mamfoClean.SingleInstance";

    private ResourceDictionary? _strings;
    private Mutex? _instanceMutex;

    public static string Language { get; private set; } = "pt";

    /// <summary>Disparado depois de os textos da interface mudarem de idioma.</summary>
    public static event Action? LanguageChanged;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Instancia única: se já houver uma cópia aberta, traz-a para a frente e sai.
        _instanceMutex = new Mutex(true, SingleInstanceMutex, out var isFirstInstance);
        if (!isFirstInstance)
        {
            FocusExistingInstance();
            Shutdown();
            return;
        }

        var settings = SettingsService.Load();
        Language = settings.Language == "en" ? "en" : "pt";
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        ApplyLanguage(Language);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    /// <summary>Trás a janela já aberta para a frente (segunda instância).</summary>
    private static void FocusExistingInstance()
    {
        try
        {
            var self = Environment.ProcessId;
            var other = Process.GetProcessesByName("MamfoClean")
                .FirstOrDefault(p => p.Id != self && p.MainWindowHandle != IntPtr.Zero);
            if (other is null) return;

            var hwnd = other.MainWindowHandle;
            ShowWindow(hwnd, SW_RESTORE);
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
        }
        catch
        {
            // nada a fazer: a segunda cópia simplesmente não abre
        }
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    /// <summary>Troca o dicionário de textos. Os recursos DynamicResource atualizam sozinhos.</summary>
    public static void SetLanguage(string lang)
    {
        lang = lang == "en" ? "en" : "pt";
        if (lang == Language) return;

        Language = lang;
        ApplyLanguage(lang);

        var s = SettingsService.Load();
        s.Language = lang;
        SettingsService.Save(s);

        LanguageChanged?.Invoke();
    }

    private static void ApplyLanguage(string lang)
    {
        var dict = new ResourceDictionary
        {
            Source = new Uri($"i18n/Strings.{lang}.xaml", UriKind.Relative)
        };

        var app = (App)Current;
        if (app._strings is not null)
        {
            app.Resources.MergedDictionaries.Remove(app._strings);
        }
        else
        {
            // primeira troca: localiza o dicionário de idioma carregado no App.xaml
            for (int i = app.Resources.MergedDictionaries.Count - 1; i >= 0; i--)
            {
                var d = app.Resources.MergedDictionaries[i];
                if (d.Source?.OriginalString.Contains("Strings.", StringComparison.OrdinalIgnoreCase) == true)
                {
                    app.Resources.MergedDictionaries.RemoveAt(i);
                    break;
                }
            }
        }

        app._strings = dict;
        app.Resources.MergedDictionaries.Add(dict);
    }

    /// <summary>Texto localizado (PT/EN).</summary>
    public static string L(string key) =>
        Current?.TryFindResource(key) as string ?? key;

    /// <summary>Texto localizado com argumentos de formatação.</summary>
    public static string Lf(string key, params object[] args)
    {
        var format = L(key);
        try { return string.Format(format, args); }
        catch (FormatException) { return format; }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogService.Write("erro", e.Exception.ToString());
        MessageBox.Show(
            Lf("Update.Fail") + "\n\n" + e.Exception.Message,
            L("App.Title"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
