// =====================================================================================
//  OlcumTestleri.cs — C katmanı ölçüm altyapısının doğru çalıştığı.
// =====================================================================================

using DiskTemizleyici.Olcum;
using DiskTemizleyici.Tarama;
using Xunit;

namespace DiskTemizleyici.Tests;

public class OlcumTestleri
{
    [Fact]
    public void BaglamDegisimiOkunur()
    {
        long a = BaglamDegisimi.KendiProcessim();
        Thread.Sleep(50);                                // uyumak = en az bir bağlam değişimi
        long b = BaglamDegisimi.KendiProcessim();
        Assert.True(a > 0, "NtQuerySystemInformation okunamadı");
        Assert.True(b >= a);
    }

    [Fact]
    public void ButunlukDuzeyiOkunur()
    {
        var y = YetkiBilgisi.Oku();
        Assert.True(y.ButunlukRid is 0x2000 or 0x3000 or 0x2100 or 0x4000, $"RID 0x{y.ButunlukRid:X}");
        Assert.InRange(y.YukseltmeTuru, 1, 3);
    }

    [Fact]
    public void TaramaApiCagrilariniSayar()
    {
        using var t = new TestKlasoru();
        for (int i = 0; i < 30; i++) t.Dosya($"d{i}.tmp");
        var (kat, liste) = t.Kategori();
        var s = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri());
        var api = s.Olcum.ApiCagrilari.ToDictionary(k => k.Key, k => k.Value);
        Assert.Equal(30, s.Dosyalar.Count);
        Assert.True(api["FindFirstFileExW"] >= 1);
        Assert.True(api["FindNextFileW"] >= 30);                 // her girdi için en az bir çağrı
        Assert.Equal(30, api["CreateFileW"]);                     // alan ölçümü: dosya başına bir açılış
        Assert.Equal(api["CreateFileW"], api["CloseHandle"]);     // açılan her handle kapatıldı (sızıntı yok)
    }

    [Fact]
    public void IstatistikDogru()
    {
        var x = new List<double> { 2, 4, 4, 4, 5, 5, 7, 9 };
        Assert.Equal(5, Istatistik.Ortalama(x), 6);
        Assert.Equal(2.138, Istatistik.StdSapma(x), 3);           // örneklem std. sapması (n-1)
    }

    [Fact]
    public void CsvTurkceBicimliVeNoktaliVirgulAyracli()
    {
        var t = new CsvTablo("Ad", "Değer");
        t.Ekle("a;b", 1234.5);
        string m = t.Metin();
        Assert.Contains("\"a;b\";1234,5", m);
    }
}
