// =====================================================================================
//  BeyazListe.cs — GÜVENLİK: araç yalnız bu listedeki yerlere dokunabilir.
// -------------------------------------------------------------------------------------
//  Kural: "Ne silinebilir?" sorusunun cevabı açıkça yazılı bir listedir; listede olmayan
//  her yol REDDEDİLİR (kara liste değil beyaz liste: bilmediğimiz yere dokunmayız).
//
//  Denetimler:
//   1. Yolda ".." parçası varsa reddet (..\ ile beyaz listeden kaçma girişimi).
//   2. Path.GetFullPath ile normalleştir (C:/a/./b → C:\a\b).
//   3. Programın kendi klasörü ve günlük klasörü YASAK (kendini silmesin).
//   4. Bir beyaz liste kökünün içinde mi? (alt klasörlere izin var mı?) ve dosya adı
//      desene uyuyor mu? (ör. yalnız thumbcache_*.db, yalnız *.log)
//  Karşılaştırmalar OrdinalIgnoreCase ile yapılır (Windows yolları büyük/küçük harf
//  duyarsızdır; Türkçe kültüre bağlı karşılaştırma "i/İ" hatası yapar).
// =====================================================================================

using System.IO.Enumeration;

namespace DiskTemizleyici.Tarama;

/// <summary>Beyaz listedeki tek bir kural: hangi klasör, hangi dosya deseni, alt klasörler dahil mi.</summary>
public sealed record BeyazListeKurali(string Klasor, string Desen, bool AltKlasorler);

public sealed class BeyazListe
{
    private readonly List<BeyazListeKurali> _kurallar = new();
    private readonly List<string> _yasakli = new();

    public IReadOnlyList<BeyazListeKurali> Kurallar => _kurallar;

    public BeyazListe(IEnumerable<BeyazListeKurali> kurallar, IEnumerable<string>? yasakliKlasorler = null)
    {
        foreach (var k in kurallar)
            _kurallar.Add(k with { Klasor = Normallestir(k.Klasor) });
        foreach (var y in yasakliKlasorler ?? Enumerable.Empty<string>())
            _yasakli.Add(Normallestir(y));
    }

    /// <summary>Kategorilerden beyaz liste kurar; programın klasörü ve veri klasörü yasaklanır.</summary>
    public static BeyazListe KategorilerdenOlustur(IEnumerable<Kategori> kategoriler) =>
        new(kategoriler.SelectMany(k => k.Kokler).Select(r => new BeyazListeKurali(r.Klasor, r.Desen, r.AltKlasorler)),
            new[] { AppContext.BaseDirectory, Yardimci.Gunlukci.VeriKlasoru });

    /// <summary>Yolu tam ve sondaki '\' olmadan normalleştirir.</summary>
    public static string Normallestir(string yol)
    {
        string tam = Path.GetFullPath(yol);
        return tam.Length > 3 ? tam.TrimEnd('\\', '/') : tam; // "C:\" kökünü bozma
    }

    /// <summary>Yolda ".." parçası var mı? (normalleştirmeden ÖNCE bakılır)</summary>
    public static bool UstKlasorKacisiVar(string yol) =>
        yol.Split('\\', '/').Any(parca => parca == "..");

    /// <summary>a, b'nin içinde mi (ya da aynı mı)?</summary>
    public static bool AltindaMi(string yol, string kok) =>
        yol.Equals(kok, StringComparison.OrdinalIgnoreCase) ||
        yol.StartsWith(kok.EndsWith('\\') ? kok : kok + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Bu dosyaya dokunmak serbest mi? Değilse "neden" doldurulur (arayüzde ve testte gösterilir).
    /// </summary>
    public bool IzinliMi(string yol, out string neden)
    {
        if (string.IsNullOrWhiteSpace(yol)) { neden = "Boş yol"; return false; }
        if (UstKlasorKacisiVar(yol)) { neden = "Yolda '..' var (beyaz listeden kaçış girişimi)"; return false; }

        string tam;
        try { tam = Normallestir(yol); }
        catch (Exception e) { neden = "Geçersiz yol: " + e.Message; return false; }

        foreach (var y in _yasakli)
            if (AltindaMi(tam, y)) { neden = "Programın kendi klasörü"; return false; }

        string? klasor = Path.GetDirectoryName(tam);
        string ad = Path.GetFileName(tam);
        if (klasor is null || ad.Length == 0) { neden = "Kök ya da klasör yolu"; return false; }

        foreach (var k in _kurallar)
        {
            bool klasorUygun = k.AltKlasorler ? AltindaMi(klasor, k.Klasor) : klasor.Equals(k.Klasor, StringComparison.OrdinalIgnoreCase);
            if (klasorUygun && DeseneUyar(ad, k.Desen)) { neden = ""; return true; }
        }
        neden = "Beyaz liste dışında";
        return false;
    }

    /// <summary>"*.log", "thumbcache_*.db" gibi basit joker desen eşleşmesi (büyük/küçük harf duyarsız).</summary>
    public static bool DeseneUyar(string ad, string desen) =>
        desen == "*" || FileSystemName.MatchesSimpleExpression(desen, ad, ignoreCase: true);
}
