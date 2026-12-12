using System.Runtime.InteropServices;

namespace MamfoClean.Services;

/// <summary>Consulta e esvazia a lixeira do utilizador (shell32.dll).</summary>
public static class RecycleBinService
{
    private const uint SHERB_NOCONFIRMATION = 0x00000001;
    private const uint SHERB_NOPROGRESSUI = 0x00000002;
    private const uint SHERB_NOSOUND = 0x00000004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShQueryRbInfo
    {
        public long CbSize;
        public long I64Size;
        public int I64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? pszRootPath, ref ShQueryRbInfo pShQueryRbInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    /// <summary>Tamanho em bytes e número de itens da lixeira. -1 se falhar.</summary>
    public static (long Bytes, int Items) Query()
    {
        var info = new ShQueryRbInfo { CbSize = Marshal.SizeOf<ShQueryRbInfo>() };
        var hr = SHQueryRecycleBin(null, ref info);
        return hr == 0 ? (info.I64Size, info.I64NumItems) : (-1, 0);
    }

    /// <summary>Esvazia a lixeira sem confirmações nem barra de progresso.</summary>
    public static void Empty()
    {
        var hr = SHEmptyRecycleBin(IntPtr.Zero, null,
            SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);

        if (hr != 0)
        {
            // 0x80070005 = acesso negado por política; 0x80070002 = sem lixeira
            LogService.Write("lixeira", $"SHEmptyRecycleBin devolveu 0x{hr:X8}");
        }
    }
}
