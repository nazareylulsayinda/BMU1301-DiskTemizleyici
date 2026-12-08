// =====================================================================================
//  KilitSondaci.cs — B1: "Bu dosyayı ŞU AN silebilir miyim?" sorusunu, silmeden sorar.
// -------------------------------------------------------------------------------------
//  Windows'ta bir dosyayı açan her process bir PAYLAŞIM KİPİ (share mode) bildirir:
//  "ben açıkken başkaları okuyabilir / yazabilir / silebilir mi?". Bir process dosyayı
//  FILE_SHARE_DELETE vermeden açtıysa, başka bir process'in DELETE hakkı isteyen açılışı
//  kernel'de (I/O Manager, IoCheckShareAccess) reddedilir → ERROR_SHARING_VIOLATION (32).
//
//  Sondamız tam olarak silmenin isteyeceği şeyi ister:
//      CreateFileW(yol, DELETE, FILE_SHARE_READ|WRITE|DELETE, OPEN_EXISTING, OPEN_REPARSE_POINT)
//  Biz başkalarına HER ŞEYİ paylaşıyoruz; o halde açılış reddedilirse suç bizde değil,
//  dosyayı tutan process'in paylaşım kipindedir.
//
//  Neden "GENERIC_READ + paylaşım 0" ile denemiyoruz?  O yöntem, dosyayı silmeye İZİN
//  VEREN açık handle'ları da (ör. FILE_SHARE_DELETE ile açan bir okuyucu) "kilitli" sayar;
//  yani yanlış pozitif üretir. DELETE erişimi tam silmenin yapacağı denetimi yapar.
//
//  Sonra handle hemen kapatılır; dosyaya hiçbir şey yapılmaz.
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Alan;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Tarama;

namespace DiskTemizleyici.Silme;

public static class KilitSondaci
{
    /// <summary>Sonda sonucu: durum ve ham Win32 hata kodu.</summary>
    public readonly record struct SondaSonucu(DosyaDurumu Durum, int HataKodu, string Aciklama)
    {
        public bool Silinebilir => Durum == DosyaDurumu.Bekliyor;
    }

    public static SondaSonucu Sina(string yol)
    {
        ApiSayaci.Artir("CreateFileW");
        using var h = new SafeHandleSayacli(NativeMethods.CreateFile(NativeMethods.UzunYol(yol),
            NativeMethods.DELETE, NativeMethods.FILE_SHARE_ALL, IntPtr.Zero,
            NativeMethods.OPEN_EXISTING, NativeMethods.FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero));

        if (!h.Handle.IsInvalid) return new(DosyaDurumu.Bekliyor, 0, "Silinebilir");

        int hata = Marshal.GetLastWin32Error();
        return HataYorumla(hata);
    }

    /// <summary>Win32 hata kodunu dosya durumuna çevirir (test edilebilir saf fonksiyon).</summary>
    public static SondaSonucu HataYorumla(int hata) => hata switch
    {
        NativeMethods.ERROR_SHARING_VIOLATION => new(DosyaDurumu.Kilitli, hata,
            "Paylaşım ihlali (32): başka bir process dosyayı FILE_SHARE_DELETE vermeden açık tutuyor"),
        NativeMethods.ERROR_LOCK_VIOLATION => new(DosyaDurumu.Kilitli, hata,
            "Kilit ihlali (33): dosyanın bir bölgesi kilitli"),
        NativeMethods.ERROR_ACCESS_DENIED => new(DosyaDurumu.ErisimReddedildi, hata,
            "Erişim reddedildi (5): dosyanın ACL'i bu kullanıcıya silme hakkı vermiyor ya da salt okunur"),
        NativeMethods.ERROR_FILE_NOT_FOUND or NativeMethods.ERROR_PATH_NOT_FOUND => new(DosyaDurumu.Bulunamadi, hata,
            "Dosya artık yok"),
        _ => new(DosyaDurumu.Hata, hata, $"Win32 hata {hata}: {new System.ComponentModel.Win32Exception(hata).Message}"),
    };
}
