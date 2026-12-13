// =====================================================================================
//  PencereApi.cs — Pencerenin görünümü için Windows API'leri (arayüz katmanı).
// -------------------------------------------------------------------------------------
//  1) Kendi başlık çubuğumuz:  Windows'un standart başlık çubuğunu kaldırıp yerine kendi
//     çizdiğimiz çubuğu koyuyoruz, AMA pencere hâlâ gerçek bir Windows penceresi kalıyor:
//     gölge, köşe yuvarlama, kenardan boyutlandırma, ekranın kenarına yapıştırma (Snap),
//     çift tıklayınca büyütme hepsi Windows'un kendisinden gelir. Bunun için iki mesajı
//     yakalarız:
//       WM_NCCALCSIZE  → "istemci alanın neresi?" sorusuna başlık çubuğu YOKMUŞ gibi cevap
//       WM_NCHITTEST   → "fare şu an neyin üstünde?" sorusuna üst kenar için HTTOP (boyutlandırma)
//       WM_NCLBUTTONDOWN (HTCAPTION) → kendi çubuğumuza basılınca pencereye "başlık çubuğuna
//                        basıldı" deriz; sürükleme ve Snap Windows'un kendi taşıma döngüsünde kalır.
//  2) Görev çubuğu ilerlemesi (ITaskbarList3): Tarama/taşıma sürerken görev çubuğundaki
//     simgenin altında yeşil çubuk dolar. Windows 7'den beri gelen bir COM arayüzüdür.
//  3) DWM: Windows 11'de pencere köşelerinin yuvarlak olmasını açıkça isteriz.
// =====================================================================================

using System.Runtime.InteropServices;

namespace DiskTemizleyici.Native;

public static class PencereApi
{
    public const int WM_NCCALCSIZE = 0x0083;
    public const int WM_NCHITTEST = 0x0084;

    // WM_NCHITTEST cevapları (winuser.h)
    public const int HTTRANSPARENT = -1;
    public const int HTCLIENT = 1;
    public const int HTCAPTION = 2;
    public const int HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14;
    public const int WM_NCLBUTTONDOWN = 0x00A1;

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// Kendi çizdiğimiz başlık çubuğuna basılınca çağrılır: fare yakalamasını bırakıp pencereye
    /// "başlık çubuğuna (ya da üst kenara) basıldı" mesajını yollar. Böylece taşıma, ekran kenarına
    /// yapıştırma (Snap) ve üst kenardan boyutlandırma Windows'un kendi döngüsünde yürür.
    /// </summary>
    public static void PencereyiSurukle(IntPtr formHandle, Point ekranNoktasi, int alan = HTCAPTION)
    {
        ReleaseCapture();
        SendMessage(formHandle, WM_NCLBUTTONDOWN, (IntPtr)alan, (IntPtr)((ekranNoktasi.Y << 16) | (ekranNoktasi.X & 0xFFFF)));
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct NCCALCSIZE_PARAMS
    {
        public RECT rgrc0, rgrc1, rgrc2;
        public IntPtr lppos;
    }

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    public const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_FRAMECHANGED = 0x0020;

    /// <summary>Pencere çerçevesinin yeniden hesaplanmasını ister (WM_NCCALCSIZE tetiklenir).</summary>
    public static void CerceveyiYenile(IntPtr hwnd) =>
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);

    // --- DWM: köşe tercihi (Windows 11, build 22000+) ---
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    /// <summary>Windows 11'de köşeleri yuvarlak ister. Windows 10'da sessizce etkisizdir.</summary>
    public static void KoseleriYuvarla(IntPtr hwnd)
    {
        int v = DWMWCP_ROUND;
        try { DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref v, sizeof(int)); } catch { /* eski Windows */ }
    }
}

// =====================================================================================
//  Görev çubuğu ilerleme çubuğu — ITaskbarList3 (shobjidl_core.h)
// =====================================================================================
public static class GorevCubugu
{
    public enum Durum { Yok = 0, Belirsiz = 0x1, Normal = 0x2, Hata = 0x4, Duraklatildi = 0x8 }

    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        // ITaskbarList
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        // ITaskbarList2
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fFullscreen);
        // ITaskbarList3 (yalnız kullandığımız ilk ikisi; COM'da sıra önemlidir)
        void SetProgressValue(IntPtr hwnd, ulong ullCompleted, ulong ullTotal);
        void SetProgressState(IntPtr hwnd, Durum tbpFlags);
    }

    [ComImport, Guid("56fdf344-fd6d-11d0-958a-006097c9a090"), ClassInterface(ClassInterfaceType.None)]
    private class TaskbarList { }

    private static ITaskbarList3? _liste;
    private static bool _denendi;

    private static ITaskbarList3? Liste()
    {
        if (_denendi) return _liste;
        _denendi = true;
        try { _liste = (ITaskbarList3)new TaskbarList(); _liste.HrInit(); }
        catch { _liste = null; }   // görev çubuğu yoksa (ör. bazı sunucu kurulumları) sessizce geç
        return _liste;
    }

    public static void DurumAyarla(IntPtr hwnd, Durum d)
    {
        try { Liste()?.SetProgressState(hwnd, d); } catch { }
    }

    public static void DegerAyarla(IntPtr hwnd, long tamamlanan, long toplam)
    {
        try { Liste()?.SetProgressValue(hwnd, (ulong)Math.Max(0, tamamlanan), (ulong)Math.Max(1, toplam)); } catch { }
    }
}
