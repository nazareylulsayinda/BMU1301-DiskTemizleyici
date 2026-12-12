// =====================================================================================
//  GeriDonusumKutusu.cs — Dosyaları Geri Dönüşüm Kutusu'na taşır (KALICI SİLME YOK).
// -------------------------------------------------------------------------------------
//  Birinci yol: IFileOperation (Explorer'ın kendi kopyalama motoru, Vista ve sonrası).
//    1. CoCreateInstance(CLSID_FileOperation)                → COM nesnesi
//    2. SetOperationFlags(FOFX_RECYCLEONDELETE | FOF_ALLOWUNDO | FOF_NOCONFIRMATION
//                         | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING)
//       FOF_WANTNUKEWARNING ŞART: dosya kutuya sığmazsa (kutu dolu / çok büyük dosya)
//       Windows onu SESSİZCE KALICI silebilir; bu bayrak o durumda kullanıcıyı uyarır.
//    3. Advise(dinleyici) → öğe başına sonuç PostDeleteItem ile gelir
//    4. Her dosya için SHCreateItemFromParsingName + DeleteItem (kuyruğa alır)
//    5. PerformOperations() → hepsini çalıştırır
//  İkinci yol (yedek): IFileOperation hiç oluşturulamazsa ya da bir öğe kilit dışı bir
//    nedenle başarısız olursa, eski SHFileOperationW(FO_DELETE, FOF_ALLOWUNDO) denenir.
//
//  HRESULT uyarısı (ölçüldü): kilitli dosyada IFileOperation 0x80270027 gibi bir kod
//  döndürebilir. 0x8027xxxx kabuk KOPYALAMA MOTORUNUN kendi kodlarıdır, Win32 hata kodu
//  DEĞİLDİR; "hr & 0xFFFF" alıp 0x27 = 39 diye yorumlamak YANLIŞTIR. Gerçek nedeni
//  KilitSondaci (CreateFileW + DELETE) ile yeniden denetleriz.
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Silme;

/// <summary>Bir dosyanın kutuya taşınma sonucu.</summary>
public sealed class KutuSonucu
{
    public string Yol = "";
    public bool Basarili;
    public int HResult;
    public string? KutudakiYol;   // C:\$Recycle.Bin\S-1-5-...\$Rxxxxxx.tmp
    public string Yontem = "";    // "IFileOperation" ya da "SHFileOperationW"
    public string Aciklama = "";
    public bool KullaniciReddetti; // Windows "kalıcı silinsin mi?" diye sordu ve kullanıcı "Hayır" dedi (Kart 4)
}

/// <summary>
/// IFileOperationProgressSink uygulaması: kopyalama motoru her öğeden sonra bizi çağırır.
/// Yalnız PostDeleteItem önemlidir; diğerleri "S_OK (0) döndür, devam et" der.
/// </summary>
[ComVisible(true)]
[ClassInterface(ClassInterfaceType.None)]
public sealed class SilmeDinleyici : IFileOperationProgressSink
{
    public readonly Dictionary<string, (int Hr, string? KutuYolu)> Sonuclar = new(StringComparer.OrdinalIgnoreCase);

    public int PostDeleteItem(uint dwFlags, IShellItem psiItem, int hrDelete, IShellItem? psiNewlyCreated)
    {
        string? yol = Ad(psiItem);
        string? kutuYolu = psiNewlyCreated != null ? Ad(psiNewlyCreated) : null; // kutudaki yeni ad ($R...)
        if (yol != null) Sonuclar[yol] = (hrDelete, kutuYolu);
        return 0;
    }

    private static string? Ad(IShellItem oge)
    {
        try
        {
            if (oge.GetDisplayName(SIGDN.FILESYSPATH, out IntPtr p) != 0 || p == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(p); }
            finally { Marshal.FreeCoTaskMem(p); }
        }
        catch { return null; }
    }

    // --- Kullanılmayan geri çağrılar: hepsi "devam et" ---
    public int StartOperations() => 0;
    public int FinishOperations(int hrResult) => 0;
    public int PreRenameItem(uint f, IShellItem i, string? n) => 0;
    public int PostRenameItem(uint f, IShellItem i, string? n, int hr, IShellItem? y) => 0;
    public int PreMoveItem(uint f, IShellItem i, IShellItem d, string? n) => 0;
    public int PostMoveItem(uint f, IShellItem i, IShellItem d, string? n, int hr, IShellItem? y) => 0;
    public int PreCopyItem(uint f, IShellItem i, IShellItem d, string? n) => 0;
    public int PostCopyItem(uint f, IShellItem i, IShellItem d, string? n, int hr, IShellItem? y) => 0;
    public int PreDeleteItem(uint f, IShellItem i) => 0;
    public int PreNewItem(uint f, IShellItem d, string? n) => 0;
    public int PostNewItem(uint f, IShellItem d, string? n, string? t, uint a, int hr, IShellItem? y) => 0;
    public int UpdateProgress(uint toplam, uint yapilan) => 0;
    public int ResetTimer() => 0;
    public int PauseTimer() => 0;
    public int ResumeTimer() => 0;
}

public static class GeriDonusumKutusu
{
    /// <summary>
    /// Dosyaları kutuya taşır. Çağıran thread'den bağımsız olarak kalıcı STA işçisinde çalışır.
    /// sahipPencere: FOF_WANTNUKEWARNING uyarısı çıkarsa hangi pencerenin üstünde açılacağı.
    /// </summary>
    public static List<KutuSonucu> Tasi(IReadOnlyList<string> yollar, IntPtr sahipPencere = default)
    {
        if (yollar.Count == 0) return new();
        var sonuclar = StaIsci.Calistir(() => IFileOperationIle(yollar, sahipPencere));

        // Başarısız olanlar: önce gerçek nedeni sonda ile öğren; kilit değilse yedek yolu dene.
        foreach (var s in sonuclar.Where(x => !x.Basarili))
        {
            // Kırılma testi Kart 4: dosya kutuya sığmayınca Windows (FOF_WANTNUKEWARNING) "kalıcı silinsin mi?" diye sorar.
            // Kullanıcı "Hayır" derse bu bir HATA değil, kullanıcının kararıdır: yedek yol DENENMEZ, yoksa aynı soru
            // ikinci kez sorulur (09.12 provasında görüldü). Dosya yerinde kalır.
            if (s.KullaniciReddetti)
            {
                s.Aciklama = "Dosya Geri Dönüşüm Kutusu'na sığmadı; Windows kalıcı silmeyi sordu ve 'Hayır' dendi → dosya yerinde bırakıldı " +
                             $"({HResultAciklama(s.HResult)})";
                continue;
            }
            var sonda = KilitSondaci.Sina(s.Yol);
            if (!sonda.Silinebilir)
            {
                s.Aciklama = $"{HResultAciklama(s.HResult)} → yeniden denetim: {sonda.Aciklama}";
                continue;
            }
            var yedek = StaIsci.Calistir(() => SHFileOperationIle(s.Yol, sahipPencere));
            if (yedek.Basarili) { s.Basarili = true; s.Yontem = yedek.Yontem; s.HResult = 0; s.Aciklama = "Yedek yolla (SHFileOperationW) taşındı"; }
            else s.Aciklama = $"{HResultAciklama(s.HResult)}; yedek yol da başarısız: {yedek.Aciklama}";
        }
        foreach (var s in sonuclar)
            Gunlukci.Yaz($"Kutuya taşıma [{s.Yontem}] {(s.Basarili ? "BAŞARILI" : "BAŞARISIZ")} 0x{s.HResult:X8} {s.Yol} → {s.KutudakiYol ?? "-"} {s.Aciklama}");
        return sonuclar;
    }

    private static List<KutuSonucu> IFileOperationIle(IReadOnlyList<string> yollar, IntPtr sahip)
    {
        var sonuclar = yollar.Select(y => new KutuSonucu { Yol = y, Yontem = "IFileOperation" }).ToList();
        IFileOperation? islem = null;
        try
        {
            Type? tur = Type.GetTypeFromCLSID(FileOpBayraklari.CLSID_FileOperation);
            islem = (IFileOperation)Activator.CreateInstance(tur!)!;   // CoCreateInstance
        }
        catch (Exception e)
        {
            foreach (var s in sonuclar) { s.HResult = e.HResult; s.Aciklama = "IFileOperation oluşturulamadı"; }
            return sonuclar;
        }

        try
        {
            islem.SetOperationFlags(FileOpBayraklari.Hepsi);
            if (sahip != IntPtr.Zero) islem.SetOwnerWindow(sahip);
            var dinleyici = new SilmeDinleyici();
            islem.Advise(dinleyici, out uint cerez);

            Guid iid = FileOpBayraklari.IID_IShellItem;
            var kuyruga = new List<KutuSonucu>();
            foreach (var s in sonuclar)
            {
                int hr = NativeMethods.SHCreateItemFromParsingName(s.Yol, IntPtr.Zero, ref iid, out IShellItem oge);
                if (hr != 0) { s.HResult = hr; s.Aciklama = "Kabuk öğesi oluşturulamadı"; continue; }
                hr = islem.DeleteItem(oge, null);
                Marshal.ReleaseComObject(oge);
                if (hr != 0) { s.HResult = hr; s.Aciklama = "DeleteItem kuyruğa alınamadı"; continue; }
                kuyruga.Add(s);
            }

            ApiSayaci.Artir("IFileOperation.PerformOperations");
            int hrGenel = islem.PerformOperations();
            islem.GetAnyOperationsAborted(out bool iptal);
            islem.Unadvise(cerez);

            foreach (var s in kuyruga)
            {
                if (dinleyici.Sonuclar.TryGetValue(s.Yol, out var r)) { s.HResult = r.Hr; s.KutudakiYol = r.KutuYolu; }
                else s.HResult = hrGenel != 0 ? hrGenel : unchecked((int)0x80004005);

                // Asıl doğruluk ölçütü: dosya eski yerinde artık YOK mu?
                s.Basarili = s.HResult >= 0 && !File.Exists(s.Yol);
                if (!s.Basarili && iptal && s.HResult >= 0) s.Aciklama = "İşlem iptal edildi (kullanıcı uyarıyı reddetti)";
                // Kullanıcı kararı: COPYENGINE "başarı" kodları (0x0027xxxx, ör. 0x00270005 USER_IGNORED), kullanıcı iptali
                // (0x80270000 COPYENGINE_E_USER_CANCELLED, 0x800704C7 ERROR_CANCELLED) ya da iptal bayrağı + başarı kodu.
                uint u = unchecked((uint)s.HResult);
                s.KullaniciReddetti = !s.Basarili && ((u & 0xFFFF0000) == 0x00270000 || u == 0x80270000 || u == 0x800704C7 || (iptal && s.HResult >= 0));
            }
        }
        finally
        {
            Marshal.ReleaseComObject(islem);
        }
        return sonuclar;
    }

    /// <summary>Yedek yol: tek dosyayı SHFileOperationW ile kutuya gönderir.</summary>
    private static KutuSonucu SHFileOperationIle(string yol, IntPtr sahip)
    {
        var op = new NativeMethods.SHFILEOPSTRUCTW
        {
            hwnd = sahip,
            wFunc = NativeMethods.FO_DELETE,
            pFrom = yol + "\0\0",          // liste ÇİFT boş karakterle biter
            fFlags = (ushort)(NativeMethods.FOF_ALLOWUNDO | NativeMethods.FOF_NOCONFIRMATION | NativeMethods.FOF_SILENT
                              | NativeMethods.FOF_NOERRORUI | NativeMethods.FOF_WANTNUKEWARNING),
        };
        ApiSayaci.Artir("SHFileOperationW");
        int r = NativeMethods.SHFileOperation(ref op);
        bool ok = r == 0 && !op.fAnyOperationsAborted && !File.Exists(yol);
        return new KutuSonucu { Yol = yol, Basarili = ok, HResult = r, Yontem = "SHFileOperationW", Aciklama = ok ? "" : $"SHFileOperationW dönüş kodu {r}" };
    }

    /// <summary>HRESULT'u insan diliyle açıklar; Win32 kökenli olanı kabuk motoru kodundan ayırır.</summary>
    public static string HResultAciklama(int hr)
    {
        uint u = unchecked((uint)hr);
        if (u == 0) return "Başarılı";
        if ((u & 0xFFFF0000) == 0x80070000)   // FACILITY_WIN32: alt 16 bit gerçekten Win32 kodudur
            return $"0x{u:X8} (Win32 hata {u & 0xFFFF})";
        if (u == 0x00270005) return "0x00270005 (COPYENGINE_S_USER_IGNORED: kullanıcı işlemi reddetti)";
        if ((u & 0xFFFF0000) == 0x80270000)   // FACILITY 0x27: kabuk kopyalama motoru (COPYENGINE)
            return $"0x{u:X8} (kabuk kopyalama motoru kodu; Win32 kodu DEĞİL)";
        return $"0x{u:X8}";
    }

    // ---------------------------------------------------------------------------------
    //  KUTUDAN KALICI SİLME (yalnız bu aracın taşıdıkları)
    //  Bütün kutuyu boşaltmak kullanıcının daha önce sildiği başka dosyaları da yok ederdi.
    //  Bu yüzden yalnız bizim taşıdığımız $R dosyalarını ve eş $I kayıtlarını sileriz.
    // ---------------------------------------------------------------------------------

    /// <summary>Yol gerçekten X:\$Recycle.Bin\...\$R... biçiminde mi? (başka dosyayı yanlışlıkla silmeyelim)</summary>
    public static bool KutuYoluMu(string yol)
    {
        try
        {
            string tam = Path.GetFullPath(yol);
            string kok = Path.GetPathRoot(tam) ?? "";
            return tam.StartsWith(kok + "$Recycle.Bin\\", StringComparison.OrdinalIgnoreCase)
                   && Path.GetFileName(tam).StartsWith("$R", StringComparison.OrdinalIgnoreCase)
                   && !BeyazListe_UstKacis(yol);
        }
        catch { return false; }
    }

    private static bool BeyazListe_UstKacis(string yol) => Tarama.BeyazListe.UstKlasorKacisiVar(yol);

    /// <summary>Bu aracın kutuya taşıdığı dosyaları kutudan kalıcı siler. Silinen ($R) sayısını döndürür.</summary>
    public static int KutudanKaliciSil(IEnumerable<string> kutuYollari, List<string> hatalar)
    {
        int adet = 0;
        foreach (var r in kutuYollari)
        {
            if (!KutuYoluMu(r)) { hatalar.Add("Kutu yolu değil, atlandı: " + r); continue; }
            string i = Path.Combine(Path.GetDirectoryName(r)!, "$I" + Path.GetFileName(r).Substring(2));
            ApiSayaci.Artir("DeleteFileW");
            if (NativeMethods.DeleteFile(NativeMethods.UzunYol(r))) adet++;
            else hatalar.Add($"Silinemedi (hata {Marshal.GetLastWin32Error()}): {r}");
            ApiSayaci.Artir("DeleteFileW");
            NativeMethods.DeleteFile(NativeMethods.UzunYol(i)); // $I yoksa sorun değil
            Gunlukci.Yaz($"Kutudan kalıcı silindi: {r}");
        }
        return adet;
    }
}
