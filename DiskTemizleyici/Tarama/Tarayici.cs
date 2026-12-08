// =====================================================================================
//  Tarayici.cs — Ana iş: beyaz listedeki klasörleri FindFirstFileExW/FindNextFileW ile tarar.
// -------------------------------------------------------------------------------------
//  Neden .NET'in Directory.EnumerateFiles'ı değil de doğrudan Win32?
//   * Her çağrıyı kendimiz SAYABİLELİM (C1: system call sayısı).
//   * Bilgi düzeyini (FindExInfoBasic: 8.3 kısa adı isteme) ve LARGE_FETCH bayrağını
//     kendimiz seçip karşılaştırabilelim (Karsilastirma.cs).
//   * Reparse point (junction/symlink) ve bulut yer tutucu kararını kendimiz verelim.
//
//  Algoritma: özyineleme yerine açık bir YIĞIN (stack) kullanılır → çok derin klasörlerde
//  çağrı yığını taşmaz. Her klasör için:
//     FindFirstFileExW("klasör\*") → ilk girdi + arama handle'ı
//     FindNextFileW(handle)        → sonraki girdiler, ERROR_NO_MORE_FILES'a kadar
//     FindClose(handle)            → SafeFindHandle "using" ile otomatik
//
//  Güvenlik kararları:
//   * Reparse point KLASÖRLERE girilmez (junction ile beyaz liste dışına kaçılabilir).
//   * Reparse/OFFLINE/RECALL_ON_* DOSYALAR atlanır (OneDrive yer tutucusu: açmak indirmeyi tetikler).
//   * Her bulunan dosya ayrıca BeyazListe.IzinliMi'den geçer.
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Alan;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Tarama;

public sealed class TaramaSecenekleri
{
    /// <summary>Her dosya için diskte kaplanan alanı ölç (CreateFileW + GetFileInformationByHandleEx).</summary>
    public bool DiskAlaniOlc { get; set; } = true;

    /// <summary>Son kaç saatte değişen dosyalar işaretsiz gelsin (yaş filtresi).</summary>
    public double YasSaat { get; set; } = 24;

    public NativeMethods.FINDEX_INFO_LEVELS BilgiDuzeyi { get; set; } = NativeMethods.FINDEX_INFO_LEVELS.FindExInfoBasic;
    public uint EkBayraklar { get; set; } = NativeMethods.FIND_FIRST_EX_LARGE_FETCH;
}

public sealed class TaramaIlerleme
{
    public long DosyaSayisi;
    public long ToplamBoyut;
    public string SuAnkiKlasor = "";
}

public sealed class KategoriOzeti
{
    public string Kimlik = "", Ad = "";
    public long Adet, Boyut, Diskte;
}

public sealed class TaramaSonucu
{
    public List<DosyaKaydi> Dosyalar { get; } = new();
    public Dictionary<string, KategoriOzeti> Kategoriler { get; } = new();
    public long TaranmisKlasor, AtlananReparseKlasor, AtlananBulutDosyasi, AtlananBeyazListeDisi, ErisimReddedilenKlasor;
    public List<string> Hatalar { get; } = new();
    public SurecFarki Olcum { get; set; } = new();
    public bool IptalEdildi { get; set; }
    public long ToplamBoyut => Dosyalar.Sum(d => d.Boyut);
    public long ToplamDiskte => Dosyalar.Sum(d => Math.Max(0, d.DiskteKaplanan));
}

public sealed class Tarayici
{
    private const uint AtlanacakDosyaOznitelikleri =
        NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT | NativeMethods.FILE_ATTRIBUTE_OFFLINE |
        NativeMethods.FILE_ATTRIBUTE_RECALL_ON_OPEN | NativeMethods.FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS;

    private readonly BeyazListe _beyazListe;

    public Tarayici(BeyazListe beyazListe) => _beyazListe = beyazListe;

    /// <summary>
    /// Verilen kategorileri tarar. Hiçbir dosyayı DEĞİŞTİRMEZ (yalnız okur).
    /// İptal edilirse o ana kadar bulunanlar döner (IptalEdildi = true).
    /// </summary>
    public TaramaSonucu Tara(IEnumerable<Kategori> kategoriler, TaramaSecenekleri s,
                             IProgress<TaramaIlerleme>? ilerleme = null, CancellationToken iptal = default)
    {
        var sonuc = new TaramaSonucu();
        var once = SurecAnlik.Al();                                   // C2: ölçüm başlangıcı
        DateTime yasSiniri = DateTime.Now.AddHours(-s.YasSaat);
        var ilerlemeBilgisi = new TaramaIlerleme();
        var gorulenYollar = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // aynı dosya iki kategoride sayılmasın

        try
        {
            foreach (var kat in kategoriler)
            {
                var ozet = new KategoriOzeti { Kimlik = kat.Kimlik, Ad = kat.Ad };
                sonuc.Kategoriler[kat.Kimlik] = ozet;

                foreach (var kok in kat.Kokler)
                {
                    iptal.ThrowIfCancellationRequested();
                    long kume = AlanAnalizcisi.KumeBoyutu(kok.Klasor);

                    KlasorAgaciniGez(kok.Klasor, kok.AltKlasorler, s, sonuc, iptal, (klasor, veri) =>
                    {
                        // Kökün hemen altındaki bazı dosyalar başka kategoriye ait (ör. %TEMP%\*.log → Günlükler)
                        if (kok.UstDuzeyHaric is not null &&
                            klasor.Equals(kok.Klasor, StringComparison.OrdinalIgnoreCase) &&
                            BeyazListe.DeseneUyar(veri.cFileName, kok.UstDuzeyHaric)) return;

                        if (!BeyazListe.DeseneUyar(veri.cFileName, kok.Desen)) return;

                        string yol = Path.Combine(klasor, veri.cFileName);
                        if (!_beyazListe.IzinliMi(yol, out _)) { sonuc.AtlananBeyazListeDisi++; return; }
                        if (!gorulenYollar.Add(yol)) return;

                        var kayit = KayitOlustur(kat, yol, veri, yasSiniri);
                        if (s.DiskAlaniOlc)
                        {
                            var alan = AlanAnalizcisi.Olc(yol, veri.dwFileAttributes, kume);
                            kayit.DiskteKaplanan = alan.Diskte;
                            kayit.LinkSayisi = alan.LinkSayisi;
                        }
                        sonuc.Dosyalar.Add(kayit);
                        ozet.Adet++; ozet.Boyut += kayit.Boyut; ozet.Diskte += Math.Max(0, kayit.DiskteKaplanan);

                        ilerlemeBilgisi.DosyaSayisi++;
                        ilerlemeBilgisi.ToplamBoyut += kayit.Boyut;
                        if (ilerlemeBilgisi.DosyaSayisi % 500 == 0)
                        {
                            ilerlemeBilgisi.SuAnkiKlasor = klasor;
                            ilerleme?.Report(new TaramaIlerleme { DosyaSayisi = ilerlemeBilgisi.DosyaSayisi, ToplamBoyut = ilerlemeBilgisi.ToplamBoyut, SuAnkiKlasor = klasor });
                        }
                    });
                }
            }
        }
        catch (OperationCanceledException)
        {
            sonuc.IptalEdildi = true;   // kırılma testi: tarama yarıda iptal → bulunanlar korunur
        }

        sonuc.Olcum = SurecFarki.Hesapla(once, SurecAnlik.Al());      // C2: ölçüm sonu
        ilerleme?.Report(new TaramaIlerleme { DosyaSayisi = sonuc.Dosyalar.Count, ToplamBoyut = sonuc.ToplamBoyut });
        Gunlukci.Yaz($"Tarama bitti: {sonuc.Dosyalar.Count} dosya, {Bicim.Boyut(sonuc.ToplamBoyut)}, " +
                     $"{sonuc.Olcum.DuvarMs:F0} ms, iptal={sonuc.IptalEdildi}");
        return sonuc;
    }

    private static DosyaKaydi KayitOlustur(Kategori kat, string yol, NativeMethods.WIN32_FIND_DATAW v, DateTime yasSiniri)
    {
        long ham = v.ftLastWriteTime.ToLong();
        var degisim = DateTime.FromFileTime(ham);
        bool yeni = degisim > yasSiniri;
        return new DosyaKaydi
        {
            KategoriKimlik = kat.Kimlik,
            KategoriAdi = kat.Ad,
            TamYol = yol,
            Boyut = ((long)v.nFileSizeHigh << 32) | v.nFileSizeLow,
            SonDegisim = degisim,
            SonDegisimHam = ham,
            Oznitelikler = v.dwFileAttributes,
            Yeni = yeni,
            Secili = !yeni,     // yaş filtresi: yeni dosyalar listede görünür ama İŞARETSİZ gelir
        };
    }

    /// <summary>
    /// Bir kökten başlayarak klasör ağacını gezer; her DOSYA için geri çağrı yapar.
    /// Hem tarayıcı hem karşılaştırmalı ölçüm (Karsilastirma.cs) bunu kullanır.
    /// </summary>
    public static void KlasorAgaciniGez(string kok, bool altKlasorler, TaramaSecenekleri s, TaramaSonucu? istatistik,
                                        CancellationToken iptal, Action<string, NativeMethods.WIN32_FIND_DATAW> dosyaBulundu)
    {
        // Kökün kendisi yoksa ya da bir reparse point ise hiç girilmez.
        ApiSayaci.Artir("GetFileAttributesW");
        uint kokOz = NativeMethods.GetFileAttributes(NativeMethods.UzunYol(kok));
        if (kokOz == NativeMethods.INVALID_FILE_ATTRIBUTES || (kokOz & NativeMethods.FILE_ATTRIBUTE_DIRECTORY) == 0) return;
        if ((kokOz & NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT) != 0) { if (istatistik != null) istatistik.AtlananReparseKlasor++; return; }

        var yigin = new Stack<string>();
        yigin.Push(kok);

        while (yigin.Count > 0)
        {
            iptal.ThrowIfCancellationRequested();
            string klasor = yigin.Pop();
            if (istatistik != null) istatistik.TaranmisKlasor++;

            ApiSayaci.Artir("FindFirstFileExW");
            using SafeFindHandle h = NativeMethods.FindFirstFileEx(
                NativeMethods.UzunYol(Path.Combine(klasor, "*")), s.BilgiDuzeyi, out var veri,
                NativeMethods.FINDEX_SEARCH_OPS.FindExSearchNameMatch, IntPtr.Zero, s.EkBayraklar);

            if (h.IsInvalid)
            {
                int hata = Marshal.GetLastWin32Error();
                if (hata == NativeMethods.ERROR_ACCESS_DENIED && istatistik != null)
                {
                    istatistik.ErisimReddedilenKlasor++;
                    if (istatistik.Hatalar.Count < 50) istatistik.Hatalar.Add($"Erişim reddedildi (5): {klasor}");
                }
                continue; // klasör silinmiş (2/3) ya da boş: devam
            }

            do
            {
                string ad = veri.cFileName;
                if (ad == "." || ad == "..") continue;

                if ((veri.dwFileAttributes & NativeMethods.FILE_ATTRIBUTE_DIRECTORY) != 0)
                {
                    // Junction / symlink klasör: İÇİNE GİRME (beyaz listeden kaçış yolu olabilir).
                    if ((veri.dwFileAttributes & NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                    {
                        if (istatistik != null) istatistik.AtlananReparseKlasor++;
                        continue;
                    }
                    if (altKlasorler) yigin.Push(Path.Combine(klasor, ad));
                    continue;
                }

                // Bulut yer tutucu / symlink dosya: atla (açmak OneDrive indirmesini tetikleyebilir).
                if ((veri.dwFileAttributes & AtlanacakDosyaOznitelikleri) != 0)
                {
                    if (istatistik != null) istatistik.AtlananBulutDosyasi++;
                    continue;
                }

                dosyaBulundu(klasor, veri);
            }
            while (SonrakiDosya(h, out veri));
        }
    }

    private static bool SonrakiDosya(SafeFindHandle h, out NativeMethods.WIN32_FIND_DATAW veri)
    {
        ApiSayaci.Artir("FindNextFileW");
        return NativeMethods.FindNextFile(h, out veri);
    }

    /// <summary>
    /// Tek bir dosyanın GÜNCEL bilgisini okur (taşımadan hemen önce "hâlâ aynı mı?" denetimi).
    /// Joker karakter olmadan FindFirstFileExW çağrılır. Dosya yoksa false.
    /// </summary>
    public static bool GuncelBilgi(string yol, out NativeMethods.WIN32_FIND_DATAW veri, out int hata)
    {
        ApiSayaci.Artir("FindFirstFileExW");
        using var h = NativeMethods.FindFirstFileEx(NativeMethods.UzunYol(yol), NativeMethods.FINDEX_INFO_LEVELS.FindExInfoBasic,
            out veri, NativeMethods.FINDEX_SEARCH_OPS.FindExSearchNameMatch, IntPtr.Zero, 0);
        hata = h.IsInvalid ? Marshal.GetLastWin32Error() : 0;
        return !h.IsInvalid;
    }

    /// <summary>
    /// Yolun herhangi bir üst klasörü reparse point (junction/symlink) mi? Öyleyse dosya
    /// metin olarak beyaz listede görünse bile GERÇEKTE başka yerdedir → dokunulmaz.
    /// </summary>
    public static bool YoldaReparseVar(string yol, string? durulacakKok = null)
    {
        string? k = Path.GetDirectoryName(Path.GetFullPath(yol));
        while (!string.IsNullOrEmpty(k))
        {
            ApiSayaci.Artir("GetFileAttributesW");
            uint oz = NativeMethods.GetFileAttributes(NativeMethods.UzunYol(k));
            if (oz != NativeMethods.INVALID_FILE_ATTRIBUTES && (oz & NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT) != 0) return true;
            if (durulacakKok != null && k.Equals(durulacakKok, StringComparison.OrdinalIgnoreCase)) break;
            k = Path.GetDirectoryName(k);
        }
        return false;
    }
}
