// =====================================================================================
//  RestartManagerSorgu.cs — B2: "Bu dosyayı hangi process açık tutuyor?"
// -------------------------------------------------------------------------------------
//  Restart Manager (rstrtmgr.dll), kurulum programlarının "şu uygulamaları kapatın"
//  penceresinin arkasındaki Windows bileşenidir. Bir dosya listesi verirsiniz, size o
//  dosyaları kullanan process'leri (PID, ad, tür) döndürür.
//
//  Akış (her dosya için AYRI oturum — bir dosyanın hatası diğerini etkilemesin):
//    RmStartSession      → oturum aç (oturum anahtarı 32 karakter + '\0')
//    RmRegisterResources → "şu dosyayla ilgileniyorum"
//    RmGetList           → önce 0 kapasiteyle çağır: ERROR_MORE_DATA (234) dönerse
//                          gereken sayı kadar dizi ayırıp İKİNCİ kez çağır
//    RmEndSession        → oturumu kapat (finally içinde: hata olsa da kapanır)
//
//  Restart Manager dosyayı tutan process'i yalnız GÖSTERİR; biz process'i KAPATMAYIZ.
//  (Kullanıcının kaydedilmemiş işini kaybettirmemek için: rıza ilkesi.)
// =====================================================================================

using System.Text;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;

namespace DiskTemizleyici.Kilit;

/// <summary>Dosyayı tutan bir process.</summary>
public sealed class TutanProcess
{
    public int Pid;
    public string Ad = "";
    public string ServisAdi = "";
    public NativeMethods.RM_APP_TYPE Tur;
    public string ExeYolu = "";
    public DateTime BaslamaZamani;

    public string TurAdi => Tur switch
    {
        NativeMethods.RM_APP_TYPE.RmMainWindow => "Ana pencereli uygulama",
        NativeMethods.RM_APP_TYPE.RmOtherWindow => "Penceresiz/diğer pencereli uygulama",
        NativeMethods.RM_APP_TYPE.RmService => "Windows hizmeti",
        NativeMethods.RM_APP_TYPE.RmExplorer => "Windows Gezgini (Explorer)",
        NativeMethods.RM_APP_TYPE.RmConsole => "Konsol uygulaması",
        NativeMethods.RM_APP_TYPE.RmCritical => "Kritik sistem process'i",
        _ => "Bilinmiyor",
    };
}

public sealed class RmSonucu
{
    public List<TutanProcess> Processler = new();
    public int HataKodu;              // 0 = başarılı
    public uint YenidenBaslatmaNedeni; // RmRebootReason*
}

public static class RestartManagerSorgu
{
    public static RmSonucu Sorgula(string dosyaYolu)
    {
        var sonuc = new RmSonucu();
        var anahtar = new StringBuilder(NativeMethods.CCH_RM_SESSION_KEY + 1);

        ApiSayaci.Artir("RmStartSession");
        int hata = NativeMethods.RmStartSession(out uint oturum, 0, anahtar);
        if (hata != 0) { sonuc.HataKodu = hata; return sonuc; }

        try
        {
            ApiSayaci.Artir("RmRegisterResources");
            hata = NativeMethods.RmRegisterResources(oturum, 1, new[] { dosyaYolu }, 0, IntPtr.Zero, 0, null);
            if (hata != 0) { sonuc.HataKodu = hata; return sonuc; }

            uint kapasite = 0, neden = 0;
            ApiSayaci.Artir("RmGetList");
            hata = NativeMethods.RmGetList(oturum, out uint gereken, ref kapasite, null, ref neden);

            NativeMethods.RM_PROCESS_INFO[] dizi = Array.Empty<NativeMethods.RM_PROCESS_INFO>();
            if (hata == NativeMethods.ERROR_MORE_DATA)
            {
                // Arada yeni bir process daha dosyayı açabilir: birkaç kez dene.
                for (int deneme = 0; deneme < 3 && hata == NativeMethods.ERROR_MORE_DATA; deneme++)
                {
                    kapasite = gereken;
                    dizi = new NativeMethods.RM_PROCESS_INFO[kapasite];
                    ApiSayaci.Artir("RmGetList");
                    hata = NativeMethods.RmGetList(oturum, out gereken, ref kapasite, dizi, ref neden);
                }
            }
            sonuc.HataKodu = hata;
            sonuc.YenidenBaslatmaNedeni = neden;
            if (hata != 0) return sonuc;

            for (int i = 0; i < kapasite; i++)
            {
                var p = dizi[i];
                sonuc.Processler.Add(new TutanProcess
                {
                    Pid = p.Process.dwProcessId,
                    Ad = p.strAppName,
                    ServisAdi = p.strServiceShortName,
                    Tur = p.ApplicationType,
                    BaslamaZamani = DateTime.FromFileTime(p.Process.ProcessStartTime.ToLong()),
                    ExeYolu = ExeYolu(p.Process.dwProcessId),
                });
            }
        }
        finally
        {
            ApiSayaci.Artir("RmEndSession");
            NativeMethods.RmEndSession(oturum);
        }
        return sonuc;
    }

    /// <summary>PID'den exe yolunu bulur (yalnız "sınırlı sorgu" hakkı ister; başka kullanıcının process'inde boş dönebilir).</summary>
    public static string ExeYolu(int pid)
    {
        IntPtr h = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024); int boyut = sb.Capacity;
            return NativeMethods.QueryFullProcessImageName(h, 0, sb, ref boyut) ? sb.ToString() : "";
        }
        finally { NativeMethods.CloseHandle(h); }
    }
}
