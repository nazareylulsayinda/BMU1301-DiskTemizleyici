// =====================================================================================
//  YenidenBaslatmaSilici.cs — B3: kilitli dosyayı "bilgisayar yeniden başlarken" silmeye bırakır.
// -------------------------------------------------------------------------------------
//  MoveFileExW(yol, NULL, MOVEFILE_DELAY_UNTIL_REBOOT):
//    * Dosyaya HEMEN dokunmaz. Windows, PendingFileRenameOperations'a ("\??\yol", "") ekler.
//    * Bir sonraki açılışta smss.exe (Session Manager), daha hiçbir kullanıcı programı
//      çalışmadan bu listeyi uygular → dosyayı tutan process henüz yoktur, silme başarılı olur.
//    * Bu silme KALICIDIR (Geri Dönüşüm Kutusu'na gitmez) → arayüz ayrı ve açık bir onay ister.
//    * HKLM'ye yazdığı için YÖNETİCİ gerekir. Standart kullanıcı (Medium bütünlük) çağırırsa
//      ERROR_ACCESS_DENIED (5) alır — bu, izin modelinin (C3) canlı kanıtıdır.
//
//  Geri alma: yalnız BU ARACIN eklediği girdi kaldırılır; listede başka yazılımların
//  (ör. Windows Update, sürücü kurulumları) girdileri olduğu gibi korunur.
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Kilit;

public readonly record struct IslemSonucu(bool Basarili, int HataKodu, string Mesaj);

public static class YenidenBaslatmaSilici
{
    /// <summary>Arayüzde gösterilen zorunlu uyarı metni.</summary>
    public const string OnayMetni =
        "Bu dosya bilgisayar yeniden başladığında, programlar açılmadan önce kalıcı olarak silinecek. Geri alınamaz.";

    public static IslemSonucu Ekle(string yol)
    {
        string tam = Path.GetFullPath(yol);
        ApiSayaci.Artir("MoveFileExW");
        bool ok = NativeMethods.MoveFileEx(tam, null, NativeMethods.MOVEFILE_DELAY_UNTIL_REBOOT);
        int hata = ok ? 0 : Marshal.GetLastWin32Error();

        if (ok)
        {
            BeklemeKuyrugu.KendiEklediklerimizeYaz(tam);
            Gunlukci.Yaz($"MoveFileEx(DELAY_UNTIL_REBOOT) BAŞARILI: {tam}");
            return new(true, 0, "Dosya yeniden başlatmada silinmek üzere PendingFileRenameOperations kaydına eklendi.");
        }

        Gunlukci.Yaz($"MoveFileEx(DELAY_UNTIL_REBOOT) BAŞARISIZ hata {hata}: {tam}");
        string mesaj = hata == NativeMethods.ERROR_ACCESS_DENIED
            ? "ERROR_ACCESS_DENIED (5): Bu işlem HKLM\\...\\Session Manager anahtarına yazar. " +
              "Bu anahtarın ACL'i yalnız Administrators ve SYSTEM'e yazma izni verir. Program şu an " +
              "standart (Medium bütünlük düzeyi) token ile çalışıyor; UAC, yönetici yetkisini ancak " +
              "kullanıcı onayıyla (yükseltme) verir. Çözüm: 'Yönetici olarak yeniden başlat'."
            : $"Win32 hata {hata}: {new System.ComponentModel.Win32Exception(hata).Message}";
        return new(false, hata, mesaj);
    }

    /// <summary>
    /// Bu aracın eklediği "sil" girdisini PendingFileRenameOperations'tan kaldırır.
    /// Yönetici gerekir. Başka girdilere dokunulmaz; liste boşalırsa değer silinir.
    /// </summary>
    public static IslemSonucu GeriAl(string yol)
    {
        string tam = Path.GetFullPath(yol);
        if (!BeklemeKuyrugu.KendiEklediklerimiz().Contains(tam))
            return new(false, 0, "Bu girdi bu araç tarafından eklenmemiş; dokunulmadı.");

        const string deger = "PendingFileRenameOperations";
        int hata = NativeMethods.RegOpenKeyEx(NativeMethods.HKEY_LOCAL_MACHINE, BeklemeKuyrugu.AnahtarYolu, 0,
            NativeMethods.KEY_QUERY_VALUE | NativeMethods.KEY_SET_VALUE, out IntPtr anahtar);
        if (hata != 0)
            return new(false, hata, hata == NativeMethods.ERROR_ACCESS_DENIED
                ? "ERROR_ACCESS_DENIED (5): geri almak da HKLM'ye yazmak demektir; yönetici gerekir."
                : $"Kayıt anahtarı açılamadı: hata {hata}");
        try
        {
            var ciftler = BeklemeKuyrugu.Cozumle(BeklemeKuyrugu.HamOku(deger));
            int once = ciftler.Count;
            // YALNIZ: kaynağı bizim yolumuz VE hedefi boş (sil) olan girdi. Diğerleri aynen kalır.
            // Kaynak "\??\C:\..." ya da "*1\??\C:\..." biçiminde olabilir; ikisi de Win32 yoluna çevrilip karşılaştırılır.
            int indeks = ciftler.FindIndex(c => KuyrukGirdisi.Win32Yolu(c.Kaynak).Equals(tam, StringComparison.OrdinalIgnoreCase) && c.Hedef.Length == 0);
            if (indeks < 0) { BeklemeKuyrugu.KendiEklediklerimizdenCikar(tam); return new(false, 0, "Girdi kuyrukta bulunamadı (zaten kaldırılmış olabilir)."); }
            ciftler.RemoveAt(indeks);

            if (ciftler.Count == 0)
            {
                hata = NativeMethods.RegDeleteValue(anahtar, deger);
            }
            else
            {
                byte[] veri = BeklemeKuyrugu.Olustur(ciftler);
                ApiSayaci.Artir("RegSetValueExW");
                hata = NativeMethods.RegSetValueEx(anahtar, deger, 0, NativeMethods.REG_MULTI_SZ, veri, veri.Length);
            }
            if (hata != 0) return new(false, hata, $"Kayıt yazılamadı: hata {hata}");

            BeklemeKuyrugu.KendiEklediklerimizdenCikar(tam);
            Gunlukci.Yaz($"Kuyruktan geri alındı: {tam} (girdi sayısı {once} → {ciftler.Count})");
            return new(true, 0, $"Girdi kaldırıldı. Kuyruktaki girdi sayısı {once} → {ciftler.Count}; diğer girdilere dokunulmadı.");
        }
        finally { NativeMethods.RegCloseKey(anahtar); }
    }
}
