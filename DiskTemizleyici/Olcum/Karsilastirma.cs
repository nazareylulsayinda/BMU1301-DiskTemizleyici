// =====================================================================================
//  Karsilastirma.cs — Kontrollü deney: aynı klasörü 3 farklı yöntemle numaralandırmak.
// -------------------------------------------------------------------------------------
//  Yöntemler:
//   A) .NET Directory/DirectoryInfo.EnumerateFiles  (hazır kütüphane; içeride FindFirstFile benzeri
//      NtQueryDirectoryFile kullanır)
//   B) FindFirstFileExW + FindExInfoStandard, ek bayrak yok (klasik yol; 8.3 kısa adı da ister)
//   C) FindFirstFileExW + FindExInfoBasic + FIND_FIRST_EX_LARGE_FETCH (kısa ad yok, büyük tampon)
//
//  Deney düzeni (P5: en az 5 tekrar, ortalama ± std. sapma):
//   * Önce ölçüme KATILMAYAN bir ısınma turu: dosya sistemi önbelleği (cache) dolsun,
//     JIT derlemesi bitsin. Böylece 1. tur haksız yere yavaş çıkmaz ("sıcak önbellek" ölçümü).
//   * Sonra N tur; her turda üç yöntem sırayla çalışır, başlangıç yöntemi her turda kaydırılır
//     (A,B,C → B,C,A → C,A,B ...) → "hep ilk çalışan dezavantajlı" etkisi dağıtılır.
//   * Her yöntem için: duvar süresi, kernel/user CPU, bağlam değişimi, uygulama içi API sayısı.
//  Soğuk önbellek ölçümü (yeniden başlatma ya da RAMMap "Empty Standby List") için OLCUM_REHBERI.md.
// =====================================================================================

using DiskTemizleyici.Native;
using DiskTemizleyici.Tarama;

namespace DiskTemizleyici.Olcum;

public sealed class KarsilastirmaOlcumu
{
    public string Yontem = "";
    public int Tur;              // 0 = ısınma (istatistiğe girmez)
    public long DosyaSayisi;
    public long ToplamBayt;
    public double SureMs, KernelMs, UserMs, KernelYuzde;
    public long BaglamDegisimi;
    public long ApiCagrisi;
}

public sealed class YontemOzeti
{
    public string Yontem = "";
    public int N;
    public double SureOrt, SureSs, KernelOrt, KernelSs, UserOrt, UserSs, BaglamOrt, BaglamSs, ApiOrt;
    public long DosyaSayisi;
}

public static class Karsilastirma
{
    public static readonly string[] Yontemler =
    {
        "A · .NET EnumerateFiles",
        "B · FindFirstFileExW Standard",
        "C · FindFirstFileExW Basic + LARGE_FETCH",
    };

    public static List<KarsilastirmaOlcumu> Calistir(string klasor, int tekrar, IProgress<string>? ilerleme = null, CancellationToken iptal = default)
    {
        var sonuc = new List<KarsilastirmaOlcumu>();
        ilerleme?.Report("Isınma turu (ölçüme katılmaz)...");
        for (int y = 0; y < Yontemler.Length; y++) sonuc.Add(Olc(y, klasor, 0, iptal));

        for (int tur = 1; tur <= tekrar; tur++)
        {
            for (int k = 0; k < Yontemler.Length; k++)
            {
                iptal.ThrowIfCancellationRequested();
                int y = (k + tur - 1) % Yontemler.Length;     // sıra her turda kayar
                ilerleme?.Report($"Tur {tur}/{tekrar} · {Yontemler[y]}");
                sonuc.Add(Olc(y, klasor, tur, iptal));
            }
        }
        return sonuc;
    }

    private static KarsilastirmaOlcumu Olc(int yontem, string klasor, int tur, CancellationToken iptal)
    {
        long adet = 0, bayt = 0;
        var once = SurecAnlik.Al();

        if (yontem == 0)
        {
            var secenek = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,   // bizim tarayıcı gibi junction'a girmez
            };
            foreach (var f in new DirectoryInfo(klasor).EnumerateFiles("*", secenek))
            {
                adet++; bayt += f.Length;
                if ((adet & 1023) == 0) iptal.ThrowIfCancellationRequested();
            }
        }
        else
        {
            var s = new TaramaSecenekleri
            {
                BilgiDuzeyi = yontem == 1 ? NativeMethods.FINDEX_INFO_LEVELS.FindExInfoStandard : NativeMethods.FINDEX_INFO_LEVELS.FindExInfoBasic,
                EkBayraklar = yontem == 1 ? 0 : NativeMethods.FIND_FIRST_EX_LARGE_FETCH,
            };
            Tarayici.KlasorAgaciniGez(klasor, true, s, null, iptal, (_, v) =>
            {
                adet++; bayt += ((long)v.nFileSizeHigh << 32) | v.nFileSizeLow;
            });
        }

        var f2 = SurecFarki.Hesapla(once, SurecAnlik.Al());
        return new KarsilastirmaOlcumu
        {
            Yontem = Yontemler[yontem], Tur = tur, DosyaSayisi = adet, ToplamBayt = bayt,
            SureMs = f2.DuvarMs, KernelMs = f2.KernelMs, UserMs = f2.UserMs, KernelYuzde = f2.KernelYuzde,
            BaglamDegisimi = f2.BaglamDegisimi,
            // Ölçüm altyapısının kendi çağrıları (GetProcessTimes vb.) sayılmasın:
            ApiCagrisi = f2.ApiCagrilari.Where(a => a.Key.StartsWith("Find", StringComparison.Ordinal) || a.Key == "GetFileAttributesW").Sum(a => a.Value),
        };
    }

    /// <summary>Isınma turu hariç, yöntem başına ortalama ± standart sapma.</summary>
    public static List<YontemOzeti> Ozetle(IEnumerable<KarsilastirmaOlcumu> olcumler) =>
        olcumler.Where(o => o.Tur > 0).GroupBy(o => o.Yontem).OrderBy(g => g.Key).Select(g =>
        {
            var l = g.ToList();
            IReadOnlyList<double> S(Func<KarsilastirmaOlcumu, double> f) => l.Select(f).ToList();
            return new YontemOzeti
            {
                Yontem = g.Key, N = l.Count, DosyaSayisi = l[0].DosyaSayisi,
                SureOrt = Istatistik.Ortalama(S(o => o.SureMs)), SureSs = Istatistik.StdSapma(S(o => o.SureMs)),
                KernelOrt = Istatistik.Ortalama(S(o => o.KernelMs)), KernelSs = Istatistik.StdSapma(S(o => o.KernelMs)),
                UserOrt = Istatistik.Ortalama(S(o => o.UserMs)), UserSs = Istatistik.StdSapma(S(o => o.UserMs)),
                BaglamOrt = Istatistik.Ortalama(S(o => o.BaglamDegisimi)), BaglamSs = Istatistik.StdSapma(S(o => o.BaglamDegisimi)),
                ApiOrt = Istatistik.Ortalama(S(o => o.ApiCagrisi)),
            };
        }).ToList();

    public static CsvTablo HamCsv(IEnumerable<KarsilastirmaOlcumu> o)
    {
        var t = new CsvTablo("Yöntem", "Tur (0=ısınma)", "Dosya", "Toplam bayt", "Süre ms", "Kernel ms", "User ms", "Kernel %", "Bağlam değişimi", "API çağrısı (uygulama içi)");
        foreach (var x in o) t.Ekle(x.Yontem, x.Tur, x.DosyaSayisi, x.ToplamBayt, x.SureMs, x.KernelMs, x.UserMs, x.KernelYuzde, x.BaglamDegisimi, x.ApiCagrisi);
        return t;
    }

    public static CsvTablo OzetCsv(IEnumerable<YontemOzeti> o)
    {
        var t = new CsvTablo("Yöntem", "n", "Dosya", "Süre ort ms", "Süre ss", "Kernel ort ms", "Kernel ss", "User ort ms", "User ss", "Bağlam ort", "Bağlam ss", "API ort");
        foreach (var x in o) t.Ekle(x.Yontem, x.N, x.DosyaSayisi, x.SureOrt, x.SureSs, x.KernelOrt, x.KernelSs, x.UserOrt, x.UserSs, x.BaglamOrt, x.BaglamSs, x.ApiOrt);
        return t;
    }
}
