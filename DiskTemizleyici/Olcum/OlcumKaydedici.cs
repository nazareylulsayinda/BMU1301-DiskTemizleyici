// =====================================================================================
//  OlcumKaydedici.cs — Ölçümleri CSV ve JSON olarak diske yazar; istatistik hesaplar.
// -------------------------------------------------------------------------------------
//  CSV biçimi Türkçe Excel'in doğrudan açabileceği şekildedir:
//    * ayraç ';'  (çünkü virgül ondalık ayıracıdır)
//    * sayılar tr-TR biçiminde (12,5)
//    * UTF-8 BOM (Excel Türkçe karakterleri doğru göstersin)
//  Dosya adları zaman damgalıdır: tarama_20261208_153012.csv
// =====================================================================================

using System.Globalization;
using System.Text;
using System.Text.Json;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Olcum;

/// <summary>Basit istatistik: ortalama ve örneklem standart sapması (n-1).</summary>
public static class Istatistik
{
    public static double Ortalama(IReadOnlyList<double> x) => x.Count == 0 ? 0 : x.Average();

    public static double StdSapma(IReadOnlyList<double> x)
    {
        if (x.Count < 2) return 0;
        double ort = x.Average();
        double toplam = x.Sum(v => (v - ort) * (v - ort));
        return Math.Sqrt(toplam / (x.Count - 1));
    }

    public static string OrtSs(IReadOnlyList<double> x, int basamak = 1) =>
        $"{Bicim.Ondalik(Ortalama(x), basamak)} ± {Bicim.Ondalik(StdSapma(x), basamak)}";
}

/// <summary>Bir CSV tablosu: başlık + satırlar. Hücreler nesne olabilir; sayılar tr-TR biçimlenir.</summary>
public sealed class CsvTablo
{
    public List<string> Basliklar { get; } = new();
    public List<object?[]> Satirlar { get; } = new();

    public CsvTablo(params string[] basliklar) => Basliklar.AddRange(basliklar);
    public void Ekle(params object?[] hucreler) => Satirlar.Add(hucreler);

    private static string Hucre(object? h) => h switch
    {
        null => "",
        double d => d.ToString("0.###", Bicim.Tr),
        float f => f.ToString("0.###", Bicim.Tr),
        IFormattable fo => fo.ToString(null, Bicim.Tr),
        _ => h.ToString() ?? "",
    };

    private static string Kacis(string s) =>
        s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    public string Metin()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(';', Basliklar.Select(Kacis)));
        foreach (var s in Satirlar) sb.AppendLine(string.Join(';', s.Select(h => Kacis(Hucre(h)))));
        return sb.ToString();
    }

    /// <summary>UTF-8 BOM ile yazar (Excel için).</summary>
    public void Kaydet(string yol)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
        File.WriteAllText(yol, Metin(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }
}

public static class OlcumKaydedici
{
    /// <summary>Arayüzün ölçümleri yazdığı varsayılan klasör.</summary>
    public static string VarsayilanKlasor => Path.Combine(Gunlukci.VeriKlasoru, "Olcumler");

    public static string ZamanDamgasi() => DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

    public static string CsvYaz(string klasor, string onEk, CsvTablo tablo)
    {
        string yol = Path.Combine(klasor, $"{onEk}_{ZamanDamgasi()}.csv");
        tablo.Kaydet(yol);
        Gunlukci.Yaz($"Ölçüm CSV yazıldı: {yol}");
        return yol;
    }

    public static string JsonYaz(string klasor, string onEk, object veri)
    {
        Directory.CreateDirectory(klasor);
        string yol = Path.Combine(klasor, $"{onEk}_{ZamanDamgasi()}.json");
        var secenek = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, IncludeFields = true };
        File.WriteAllText(yol, JsonSerializer.Serialize(veri, secenek), new UTF8Encoding(true));
        Gunlukci.Yaz($"Ölçüm JSON yazıldı: {yol}");
        return yol;
    }
}
