// =====================================================================================
//  BeklemeKuyrugu.cs — B3: PendingFileRenameOperations kaydını OKUR ve ÇÖZÜMLER.
// -------------------------------------------------------------------------------------
//  Konum: HKLM\SYSTEM\CurrentControlSet\Control\Session Manager
//         değerler: PendingFileRenameOperations ve PendingFileRenameOperations2
//  Tür: REG_MULTI_SZ = ardışık, her biri '\0' ile biten Unicode dizeler; liste '\0\0' ile biter.
//  Dizeler İKİŞER İKİŞER okunur:   kaynak , hedef
//     "\??\C:\yol\dosya.tmp" , ""                 → yeniden başlatmada SİL (hedef boş)
//     "\??\C:\a.dll"         , "!\??\C:\b.dll"   → yeniden adlandır; "!" = hedef varsa ÜZERİNE YAZ
//  "\??\" NT nesne ad alanı önekidir (Win32 "C:\" yolu, kernel'de "\??\C:\" olarak görünür).
//
//  NEDEN RegGetValueW + ham bayt?  Hedefi boş olan girdi, dizi içinde BOŞ BİR DİZE demektir.
//  Bazı üst düzey API'ler (ör. .NET Registry.GetValue) REG_MULTI_SZ okurken boş dizeleri
//  atabilir; o zaman çiftler kayar ve "sil" girdisi "yeniden adlandır" gibi görünür.
//  Bu yüzden ham baytları kendimiz '\0' karakterine göre böleriz.
//
//  GÜVENLİK: Bu değere yalnız iki yoldan yazılır: MoveFileExW (Windows'un kendisi yazar)
//  ve yalnız BU ARACIN eklediği girdiyi geri alma. Başka yazılımların girdilerine ASLA dokunulmaz.
// =====================================================================================

using System.Text;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Kilit;

public enum KuyrukIslemi { Sil, YenidenAdlandir, UzerineYazarakYenidenAdlandir }

/// <summary>Kuyruktaki tek bir girdi (bir kaynak-hedef çifti).</summary>
public sealed class KuyrukGirdisi
{
    public string DegerAdi = "";   // PendingFileRenameOperations ya da ...2
    public int Sira;               // listedeki sırası (1'den başlar)
    public string KaynakHam = "";  // "\??\C:\..."
    public string HedefHam = "";   // "" ya da "!\??\..." ya da "\??\..."
    public bool BuAracEkledi;

    public KuyrukIslemi Islem => HedefHam.Length == 0 ? KuyrukIslemi.Sil
        : HedefHam.StartsWith('!') ? KuyrukIslemi.UzerineYazarakYenidenAdlandir : KuyrukIslemi.YenidenAdlandir;

    public string Kaynak => Win32Yolu(KaynakHam);
    public string Hedef => Win32Yolu(HedefHam.TrimStart('!'));

    public string IslemAdi => Islem switch
    {
        KuyrukIslemi.Sil => "Sil",
        KuyrukIslemi.YenidenAdlandir => "Yeniden adlandır",
        _ => "Yeniden adlandır (üzerine yaz)",
    };

    /// <summary>
    /// Kaynağın başındaki "*1", "*2" gibi önek. Bu bilgisayarda (Windows 11) ölçülen girdilerde görüldü
    /// (ör. "*1\??\C:\Program Files\..."). Microsoft bu öneki belgelememiştir; anlamını
    /// UYDURMAYIZ, yalnız ham hâliyle gösteririz ve yol karşılaştırmasında ayıklarız.
    /// </summary>
    public string Onek => OnekAyir(KaynakHam).Onek;

    /// <summary>"*1\??\C:\x" → ("*1", "\??\C:\x")</summary>
    public static (string Onek, string Kalan) OnekAyir(string ham)
    {
        if (ham.Length > 1 && ham[0] == '*')
        {
            int i = 1;
            while (i < ham.Length && char.IsDigit(ham[i])) i++;
            return (ham.Substring(0, i), ham.Substring(i));
        }
        return ("", ham);
    }

    /// <summary>"*1\??\C:\x" ya da "\??\C:\x" → "C:\x"</summary>
    public static string Win32Yolu(string nt)
    {
        string kalan = OnekAyir(nt).Kalan;
        return kalan.StartsWith(@"\??\", StringComparison.Ordinal) ? kalan.Substring(4) : kalan;
    }
}

public static class BeklemeKuyrugu
{
    public const string AnahtarYolu = @"SYSTEM\CurrentControlSet\Control\Session Manager";
    public static readonly string[] DegerAdlari = { "PendingFileRenameOperations", "PendingFileRenameOperations2" };

    /// <summary>Bu aracın MoveFileEx ile eklediği yolların kaydı (geri alma ve "kim ekledi?" için).</summary>
    public static string KendiKayitDosyamiz => Path.Combine(Gunlukci.VeriKlasoru, "kuyruga_eklediklerim.txt");

    // ----------------------------- ÇÖZÜMLEME (saf, test edilebilir) -----------------------------

    /// <summary>
    /// REG_MULTI_SZ ham baytlarını kaynak-hedef çiftlerine böler.
    /// Kaynak hiçbir zaman boş olamaz; bu yüzden boş bir KAYNAK listenin sonu demektir.
    /// Böylece sondaki "\0\0" sonlandırıcısı ve eksik sonlandırıcı da doğru işlenir.
    /// </summary>
    public static List<(string Kaynak, string Hedef)> Cozumle(byte[] ham)
    {
        string metin = Encoding.Unicode.GetString(ham, 0, ham.Length - ham.Length % 2);
        string[] parcalar = metin.Split('\0');
        var ciftler = new List<(string, string)>();
        for (int i = 0; i < parcalar.Length; i += 2)
        {
            string kaynak = parcalar[i];
            if (kaynak.Length == 0) break;                         // liste sonu
            string hedef = i + 1 < parcalar.Length ? parcalar[i + 1] : "";
            ciftler.Add((kaynak, hedef));
        }
        return ciftler;
    }

    /// <summary>Çiftleri yeniden REG_MULTI_SZ baytlarına çevirir (geri alma sırasında yazmak için).</summary>
    public static byte[] Olustur(IEnumerable<(string Kaynak, string Hedef)> ciftler)
    {
        var sb = new StringBuilder();
        foreach (var (k, h) in ciftler) sb.Append(k).Append('\0').Append(h).Append('\0');
        sb.Append('\0');                                           // listenin sonu
        return Encoding.Unicode.GetBytes(sb.ToString());
    }

    // ----------------------------- OKUMA (standart kullanıcı da okuyabilir) -----------------------------

    /// <summary>Değerin ham baytları; değer yoksa boş dizi.</summary>
    public static byte[] HamOku(string degerAdi)
    {
        uint boyut = 0;
        ApiSayaci.Artir("RegGetValueW");
        int hata = NativeMethods.RegGetValue(NativeMethods.HKEY_LOCAL_MACHINE, AnahtarYolu, degerAdi, NativeMethods.RRF_RT_ANY, out _, null, ref boyut);
        if (hata == NativeMethods.ERROR_FILE_NOT_FOUND || boyut == 0) return Array.Empty<byte>();
        for (int deneme = 0; deneme < 3; deneme++)
        {
            var tampon = new byte[boyut];
            ApiSayaci.Artir("RegGetValueW");
            hata = NativeMethods.RegGetValue(NativeMethods.HKEY_LOCAL_MACHINE, AnahtarYolu, degerAdi, NativeMethods.RRF_RT_ANY, out _, tampon, ref boyut);
            if (hata == NativeMethods.ERROR_SUCCESS) return tampon.AsSpan(0, (int)boyut).ToArray();
            if (hata != NativeMethods.ERROR_MORE_DATA) break;      // arada büyüdüyse yeniden dene
        }
        return Array.Empty<byte>();
    }

    /// <summary>İki değerdeki bütün girdileri okur ve "bu araç mı ekledi?" bilgisini işaretler.</summary>
    public static List<KuyrukGirdisi> Oku()
    {
        var bizimkiler = KendiEklediklerimiz();
        var liste = new List<KuyrukGirdisi>();
        foreach (var ad in DegerAdlari)
        {
            int sira = 0;
            foreach (var (k, h) in Cozumle(HamOku(ad)))
            {
                liste.Add(new KuyrukGirdisi
                {
                    DegerAdi = ad, Sira = ++sira, KaynakHam = k, HedefHam = h,
                    BuAracEkledi = h.Length == 0 && bizimkiler.Contains(KuyrukGirdisi.Win32Yolu(k)),
                });
            }
        }
        return liste;
    }

    public static HashSet<string> KendiEklediklerimiz()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { if (File.Exists(KendiKayitDosyamiz)) foreach (var s in File.ReadAllLines(KendiKayitDosyamiz)) if (s.Length > 0) set.Add(s); }
        catch { }
        return set;
    }

    public static void KendiEklediklerimizeYaz(string yol) =>
        File.AppendAllText(KendiKayitDosyamiz, Path.GetFullPath(yol) + Environment.NewLine, Encoding.UTF8);

    public static void KendiEklediklerimizdenCikar(string yol)
    {
        var kalan = KendiEklediklerimiz();
        kalan.Remove(Path.GetFullPath(yol));
        File.WriteAllLines(KendiKayitDosyamiz, kalan, Encoding.UTF8);
    }
}
