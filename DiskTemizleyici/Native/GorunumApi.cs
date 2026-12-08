// =====================================================================================
//  GorunumApi.cs — Karanlık tema ve ince kaydırma çubukları için Windows API'leri.
// -------------------------------------------------------------------------------------
//  SetWindowTheme      → yerleşik denetimlerin (liste, metin kutusu) Windows temasını seçer.
//                        "DarkMode_Explorer" = Windows 10/11'in karanlık denetim görünümü.
//  DwmSetWindowAttribute(20) → pencere çerçevesi ve gölgesi karanlık temaya uysun.
//  DwmSetWindowAttribute(34) → Windows 11'de pencerenin 1 piksellik kenar rengi.
//  GetScrollInfo       → bir denetimin kaydırma konumunu okur (kendi ince çubuğumuz için).
//  EM_GETSCROLLPOS / EM_SETSCROLLPOS → zengin metin kutusunu piksel olarak kaydırır.
// =====================================================================================

using System.Runtime.InteropServices;

namespace DiskTemizleyici.Native;

public static class GorunumApi
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    public struct SCROLLINFO
    {
        public uint cbSize, fMask;
        public int nMin, nMax;
        public uint nPage;
        public int nPos, nTrackPos;
    }

    [DllImport("user32.dll")]
    private static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO si);

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, ref Point lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    public static extern IntPtr Gonder(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    public const int SB_VERT = 1;
    public const int EM_GETSCROLLPOS = 0x0400 + 221, EM_SETSCROLLPOS = 0x0400 + 222;

    /// <summary>Yerleşik denetime açık ya da karanlık Windows görünümü verir (kaydırma çubukları dahil).</summary>
    public static void DenetimTemasi(Control c, bool karanlik)
    {
        if (!c.IsHandleCreated) return;
        try { SetWindowTheme(c.Handle, karanlik ? "DarkMode_Explorer" : "Explorer", null); } catch { /* eski Windows: yok say */ }
    }

    /// <summary>Pencere çerçevesini karanlık/açık yapar ve Windows 11'de kenar rengini ayarlar.</summary>
    public static void PencereTemasi(IntPtr hwnd, bool karanlik, Color kenar)
    {
        try
        {
            int d = karanlik ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref d, sizeof(int));              // DWMWA_USE_IMMERSIVE_DARK_MODE
            int renk = kenar.R | (kenar.G << 8) | (kenar.B << 16);          // COLORREF = 0x00BBGGRR
            DwmSetWindowAttribute(hwnd, 34, ref renk, sizeof(int));           // DWMWA_BORDER_COLOR (Windows 11)
        }
        catch { /* Windows 10'da 34 yoktur: yok say */ }
    }

    /// <summary>Dikey kaydırma bilgisi: (en az, en çok, sayfa, konum). Çubuk yoksa false.</summary>
    public static bool DikeyKaydirma(IntPtr hwnd, out SCROLLINFO si)
    {
        si = new SCROLLINFO { cbSize = (uint)Marshal.SizeOf<SCROLLINFO>(), fMask = 0x17 };   // SIF_ALL
        return GetScrollInfo(hwnd, SB_VERT, ref si);
    }
}
