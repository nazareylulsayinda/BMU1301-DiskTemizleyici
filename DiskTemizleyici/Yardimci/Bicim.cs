// =====================================================================================
//  Bicim.cs — Sayıları ve boyutları Türkçe biçimde yazmak için küçük yardımcılar.
// -------------------------------------------------------------------------------------
//  Türkçe yerel ayarda ondalık ayıracı virgül, binlik ayıracı noktadır (1.234,5).
//  Kültür AÇIKÇA verilir; böylece program hangi bilgisayarda çalışırsa çalışsın aynı yazar.
//  Uyarı (bilinen tuzak): dosya yolu / uzantı karşılaştırmasında ASLA kültüre bağlı
//  ToUpper/ToLower kullanılmaz (Türkçe "i" → "İ" sorunu). Orada OrdinalIgnoreCase kullanılır.
// =====================================================================================

using System.Globalization;

namespace DiskTemizleyici.Yardimci;

public static class Bicim
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Bayt değerini okunur hâle getirir: 1536 → "1,5 KB".</summary>
    public static string Boyut(long bayt)
    {
        string isaret = bayt < 0 ? "-" : "";
        double d = Math.Abs((double)bayt);
        string[] birimler = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        while (d >= 1024 && i < birimler.Length - 1) { d /= 1024; i++; }
        return i == 0 ? $"{isaret}{d.ToString("N0", Tr)} B" : $"{isaret}{d.ToString(d >= 100 ? "N0" : "N1", Tr)} {birimler[i]}";
    }

    public static string Sayi(long n) => n.ToString("N0", Tr);
    public static string Ondalik(double d, int basamak = 1) => d.ToString("N" + basamak, Tr);
    public static string Tarih(DateTime t) => t.ToString("dd.MM.yyyy HH:mm", Tr);

    /// <summary>MB cinsinden, onay metinleri için ("12,4 MB").</summary>
    public static string Mb(long bayt) => (bayt / 1024.0 / 1024.0).ToString("N1", Tr) + " MB";
}
