// =====================================================================================
//  GuvenlikTestleri.cs — Beyaz liste, ".." kaçışı, junction, yaş filtresi, kuru çalıştırma,
//  tarama ile taşıma arasında değişen/silinen dosya (kırılma testi senaryoları).
// =====================================================================================

using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using Xunit;

namespace DiskTemizleyici.Tests;

public class GuvenlikTestleri
{
    [Fact]
    public void BeyazListeDisindakiYolReddedilir()
    {
        using var t = new TestKlasoru();
        var (_, liste) = t.Kategori();
        Assert.True(liste.IzinliMi(Path.Combine(t.Yol, "a.tmp"), out _));
        Assert.False(liste.IzinliMi(@"C:\Windows\System32\kernel32.dll", out string neden));
        Assert.Equal("Beyaz liste dışında", neden);
        Assert.False(liste.IzinliMi(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\x.docx", out _));
    }

    [Fact]
    public void UstKlasorKacisiReddedilir()
    {
        using var t = new TestKlasoru();
        var (_, liste) = t.Kategori();
        // Metin olarak beyaz liste kökü ile başlıyor ama ..\ ile dışarı kaçıyor:
        string kacis = Path.Combine(t.Yol, @"..\..\..\Windows\win.ini");
        Assert.False(liste.IzinliMi(kacis, out string neden));
        Assert.Contains("..", neden);
        // Kökün içinde kalan ".." bile reddedilir (kural basit ve kesin olsun diye).
        Assert.False(liste.IzinliMi(Path.Combine(t.Yol, @"alt\..\a.tmp"), out _));
    }

    [Fact]
    public void DeseneUymayanDosyaReddedilir()
    {
        using var t = new TestKlasoru();
        var liste = new BeyazListe(new[] { new BeyazListeKurali(t.Yol, "*.log", false) });
        Assert.True(liste.IzinliMi(Path.Combine(t.Yol, "kurulum.LOG"), out _));    // büyük/küçük harf duyarsız
        Assert.False(liste.IzinliMi(Path.Combine(t.Yol, "rapor.docx"), out _));
        Assert.False(liste.IzinliMi(Path.Combine(t.Yol, "alt", "x.log"), out _));  // alt klasörlere izin yok
    }

    [Fact]
    public void ProgramKendiKlasorunuReddeder()
    {
        var liste = new BeyazListe(new[] { new BeyazListeKurali(AppContext.BaseDirectory, "*", true) }, new[] { AppContext.BaseDirectory });
        Assert.False(liste.IzinliMi(Path.Combine(AppContext.BaseDirectory, "DiskTemizleyici.dll"), out string neden));
        Assert.Equal("Programın kendi klasörü", neden);
    }

    [Fact]
    public void JunctionIcineGirilmez()
    {
        using var t = new TestKlasoru();
        string dis = t.DisKlasor();
        File.WriteAllText(Path.Combine(dis, "GIZLI_DIS_DOSYA.txt"), "beyaz liste dışı");
        t.Dosya("normal.tmp");
        string link = t.Junction("baglanti", dis);
        Assert.True(Directory.Exists(link), "junction oluşturulamadı");

        var (kat, liste) = t.Kategori();
        var sonuc = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri { DiskAlaniOlc = false });

        Assert.Contains(sonuc.Dosyalar, d => d.Ad == "normal.tmp");
        Assert.DoesNotContain(sonuc.Dosyalar, d => d.Ad == "GIZLI_DIS_DOSYA.txt");
        Assert.True(sonuc.AtlananReparseKlasor >= 1);

        // Metin olarak beyaz listede görünen ama junction'dan geçen yol, taşıma öncesi denetimde reddedilir.
        string junctionYolu = Path.Combine(link, "GIZLI_DIS_DOSYA.txt");
        Assert.True(Tarayici.YoldaReparseVar(junctionYolu));
        var kayit = new DosyaKaydi { TamYol = junctionYolu, Boyut = new FileInfo(junctionYolu).Length, SonDegisimHam = File.GetLastWriteTime(junctionYolu).ToFileTime() };
        Assert.False(TasimaIslemi.OnDenetim(kayit, liste));
        Assert.True(File.Exists(Path.Combine(dis, "GIZLI_DIS_DOSYA.txt")));
    }

    [Fact]
    public void YasFiltresiYeniDosyalariIsaretsizGetirir()
    {
        using var t = new TestKlasoru();
        t.Dosya("eski.tmp", zaman: DateTime.Now.AddDays(-3));
        t.Dosya("yeni.tmp", zaman: DateTime.Now.AddMinutes(-5));
        var (kat, liste) = t.Kategori();
        var s = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri { YasSaat = 24, DiskAlaniOlc = false });

        var eski = s.Dosyalar.Single(d => d.Ad == "eski.tmp");
        var yeni = s.Dosyalar.Single(d => d.Ad == "yeni.tmp");
        Assert.True(eski.Secili); Assert.False(eski.Yeni);
        Assert.False(yeni.Secili); Assert.True(yeni.Yeni);   // listede var ama işaretsiz

        // Süre değiştirilebilir: 1 saatlik filtrede 5 dakikalık dosya hâlâ yeni, 0 saatte değil.
        var s0 = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri { YasSaat = 0, DiskAlaniOlc = false });
        Assert.True(s0.Dosyalar.Single(d => d.Ad == "yeni.tmp").Secili);
    }

    [Fact]
    public void KuruCalistirmadaHicbirDosyaTasinmaz()
    {
        using var t = new TestKlasoru();
        for (int i = 0; i < 5; i++) t.Dosya($"kuru_{i}.tmp", 2048);
        var (kat, liste) = t.Kategori();
        var s = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri());

        var rapor = TasimaIslemi.Calistir(s.Dosyalar, liste, kuruCalistirma: true);

        Assert.Equal(5, rapor.Tasinan);                       // "taşınacaktı"
        Assert.All(s.Dosyalar, d => Assert.Equal(DosyaDurumu.KuruCalistirma, d.Durum));
        Assert.All(s.Dosyalar, d => Assert.True(File.Exists(d.TamYol)));   // ama hepsi yerinde
        Assert.Empty(rapor.KutuYollari);
    }

    [Fact]
    public void TaramadanSonraDegisenDosyaAtlanir()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("degisecek.tmp", 100);
        var (kat, liste) = t.Kategori();
        var d = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri()).Dosyalar.Single();

        File.AppendAllText(y, "yeni veri");            // başka bir program dosyaya yazdı
        Assert.False(TasimaIslemi.OnDenetim(d, liste));
        Assert.Equal(DosyaDurumu.Degisti, d.Durum);
        Assert.True(File.Exists(y));
    }

    [Fact]
    public void TaramadanSonraSilinenDosyaBulunamadiOlur()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("silinecek.tmp");
        var (kat, liste) = t.Kategori();
        var d = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri()).Dosyalar.Single();

        File.Delete(y);
        Assert.False(TasimaIslemi.OnDenetim(d, liste));
        Assert.Equal(DosyaDurumu.Bulunamadi, d.Durum);
    }

    [Fact]
    public void TasimadaAtlananDosyalarinIsaretiKalkar()
    {
        // Kırılma provasında görüldü: atlanan dosya işaretli kalıyor, özet "işaretli dosya yok" diyordu.
        // İki dosya da ön denetimde elenir; IFileOperation'a hiçbir şey gitmez (kutuya bir şey taşınmaz).
        using var t = new TestKlasoru();
        string a = t.Dosya("degisecek.tmp", 100), b = t.Dosya("silinecek.tmp", 100);
        var (kat, liste) = t.Kategori();
        var dosyalar = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri()).Dosyalar.ToList();
        Assert.All(dosyalar, d => Assert.True(d.Secili));

        File.AppendAllText(a, "yeni veri"); File.Delete(b);
        var rapor = TasimaIslemi.Calistir(dosyalar, liste, kuruCalistirma: false);

        Assert.Equal(0, rapor.Tasinan);
        Assert.All(dosyalar, d => Assert.False(d.Secili));
        Assert.True(File.Exists(a));
    }

    [Fact]
    public void TaramaIptalEdilinceBulunanlarKorunur()
    {
        using var t = new TestKlasoru();
        for (int i = 0; i < 50; i++) t.Dosya($"alt{i % 5}/f{i}.tmp");
        var (kat, liste) = t.Kategori();
        using var iptal = new CancellationTokenSource();
        iptal.Cancel();                                  // daha başlamadan iptal
        var s = new Tarayici(liste).Tara(new[] { kat }, new TaramaSecenekleri(), null, iptal.Token);
        Assert.True(s.IptalEdildi);
        Assert.NotNull(s.Olcum);                          // ölçüm yine de tamamlanır, program çökmez
    }
}
