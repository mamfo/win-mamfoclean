using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MamfoClean.ViewModels;

namespace MamfoClean;

public partial class MainWindow : Window
{
    private const uint WM_GETMINMAXINFO = 0x0024;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    private const string GlyphMinimize = "\uE921";
    private const string GlyphMaximize = "\uE922";
    private const string GlyphRestore = "\uE923";

    private readonly MainViewModel _vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;

        SourceInitialized += OnSourceInitialized;
        StateChanged += OnStateChanged;
        Closed += OnClosed;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Verificação silenciosa de atualizações (GitHub Releases).
        _ = _vm.CheckOnStartupAsync();
    }

    private void OnClosed(object? sender, EventArgs e) => _vm.Save();

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;

        // Cantos arredondados no Windows 11
        var round = DWMWCP_ROUND;
        TryDwm(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round);

        // Barra de título escura
        var dark = 1;
        TryDwm(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark);

        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    private static void TryDwm(IntPtr hwnd, int attribute, ref int value)
    {
        try
        {
            DwmSetWindowAttribute(hwnd, attribute, ref value, Marshal.SizeOf<int>());
        }
        catch
        {
            // atributo indisponível nesta versão do Windows
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            // Sem isto, uma janela sem moldura maximiza por cima da barra de tarefas.
            var monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (monitor != IntPtr.Zero)
            {
                var mi = new MonitorInfo { CbSize = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref mi))
                {
                    var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                    mmi.MaxPosition.X = mi.Work.Left - mi.Monitor.Left;
                    mmi.MaxPosition.Y = mi.Work.Top - mi.Monitor.Top;
                    mmi.MaxSize.X = mi.Work.Right - mi.Work.Left;
                    mmi.MaxSize.Y = mi.Work.Bottom - mi.Work.Top;
                    Marshal.StructureToPtr(mmi, lParam, false);
                    handled = true;
                }
            }
        }

        return IntPtr.Zero;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (MaxGlyph is null) return;
        MaxGlyph.Text = WindowState == WindowState.Maximized ? GlyphRestore : GlyphMaximize;
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    /// <summary>O utilizador escolheu o idioma (PT / EN) na barra de título.</summary>
    private void OnLanguageChecked(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (sender is FrameworkElement fe && fe.Tag is string lang)
        {
            _vm.SetLanguage(lang);
        }
    }

    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // ------------------------------------------------------------- interop

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointInt
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public PointInt Reserved;
        public PointInt MaxSize;
        public PointInt MaxPosition;
        public PointInt MinTrackSize;
        public PointInt MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectInt
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int CbSize;
        public RectInt Monitor;
        public RectInt Work;
        public int Flags;
    }
}
