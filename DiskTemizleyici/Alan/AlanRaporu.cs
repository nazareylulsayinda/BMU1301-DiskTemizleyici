// =====================================================================================
//  AlanRaporu.cs — B4 alan analizini kategori bazında toplar (arayüz tablosu + CSV + rapor).
// -------------------------------------------------------------------------------------
//  Her kategori için: dosya sayısı, mantıksal toplam, diskte gerçek toplam, naif tahmin
//  (her dosya en az 1 küme varsayımı), küme israfı, sıkıştırma/seyreklik kazancı,
//  MFT içi dosya sayısı, hard link'li dosya sayısı ve bunların "silinince açılmayacak" alanı.
// =====================================================================================

using DiskTemizleyici.Olcum;

namespace DiskTemizleyici.Alan;

public sealed class AlanSatiri
{
    public string Kategori = "";
    public long Adet, Mantiksal, Diskte, Naif, KumeIsrafi, SikistirmaKazanci, SeyrekKazanci;
    public long MftIciAdet, SikistirilmisAdet, SeyrekAdet, HardLinkAdet, HardLinkDiskte, OkunamayanAdet;

    public void Ekle(AlanBilgisi a)
    {
        Adet++;
        if (a.Tur == AlanTuru.Hata) { OkunamayanAdet++; return; }
        Mantiksal += a.Mantiksal; Diskte += a.Diskte; Naif += a.NaifTahmin; KumeIsrafi += a.KumeIsrafi;
        switch (a.Tur)
        {
            case AlanTuru.MftIci: MftIciAdet++; break;
            case AlanTuru.Sikistirilmis: SikistirilmisAdet++; SikistirmaKazanci += a.Kazanc; break;
            case AlanTuru.Seyrek: SeyrekAdet++; SeyrekKazanci += a.Kazanc; break;
        }
        if (a.LinkSayisi > 1) { HardLinkAdet++; HardLinkDiskte += a.Diskte; }
    }

    public void Topla(AlanSatiri s)
    {
        Adet += s.Adet; Mantiksal += s.Mantiksal; Diskte += s.Diskte; Naif += s.Naif; KumeIsrafi += s.KumeIsrafi;
        SikistirmaKazanci += s.SikistirmaKazanci; SeyrekKazanci += s.SeyrekKazanci; MftIciAdet += s.MftIciAdet;
        SikistirilmisAdet += s.SikistirilmisAdet; SeyrekAdet += s.SeyrekAdet; HardLinkAdet += s.HardLinkAdet;
        HardLinkDiskte += s.HardLinkDiskte; OkunamayanAdet += s.OkunamayanAdet;
    }
}

/// <summary>Tek dosyanın ayrıntılı satırı (demo klasörü tablosu için).</summary>
public sealed record AlanDosyaSatiri(string Kategori, string Yol, AlanBilgisi Bilgi);

public sealed class AlanRaporu
{
    public long KumeBoyutu;
    public List<AlanSatiri> Kategoriler = new();
    public AlanSatiri Toplam = new() { Kategori = "TOPLAM" };
    public List<AlanDosyaSatiri> Dosyalar = new();
    public SurecFarki Olcum = new();

    /// <summary>(kategori, yol, öznitelik) listesindeki her dosyayı ölçer.</summary>
    public static AlanRaporu Olustur(IEnumerable<(string Kategori, string Yol, uint Oznitelik)> dosyalar, bool dosyaSatirlariniTut,
                                     IProgress<int>? ilerleme = null, CancellationToken iptal = default)
    {
        var r = new AlanRaporu { KumeBoyutu = AlanAnalizcisi.KumeBoyutu("C:\\") };
        var harita = new Dictionary<string, AlanSatiri>();
        var once = SurecAnlik.Al();
        int n = 0;
        foreach (var (kat, yol, oz) in dosyalar)
        {
            if ((++n & 255) == 0) { iptal.ThrowIfCancellationRequested(); ilerleme?.Report(n); }
            long kume = AlanAnalizcisi.KumeBoyutu(yol);
            var a = AlanAnalizcisi.Olc(yol, oz, kume);
            if (!harita.TryGetValue(kat, out var s)) harita[kat] = s = new AlanSatiri { Kategori = kat };
            s.Ekle(a);
            if (dosyaSatirlariniTut) r.Dosyalar.Add(new AlanDosyaSatiri(kat, yol, a));
        }
        r.Kategoriler = harita.Values.OrderByDescending(s => s.Diskte).ToList();
        foreach (var s in r.Kategoriler) r.Toplam.Topla(s);
        r.Olcum = SurecFarki.Hesapla(once, SurecAnlik.Al());
        return r;
    }

    public CsvTablo KategoriCsv()
    {
        var t = new CsvTablo("Kategori", "Dosya", "Mantıksal (B)", "Diskte gerçek (B)", "Naif tahmin (B)", "Küme israfı (B)",
            "Sıkıştırma kazancı (B)", "Seyrek kazancı (B)", "MFT içi dosya", "Sıkıştırılmış dosya", "Seyrek dosya",
            "Hard link'li dosya", "Hard link diskte (B)", "Okunamayan");
        foreach (var s in Kategoriler.Append(Toplam))
            t.Ekle(s.Kategori, s.Adet, s.Mantiksal, s.Diskte, s.Naif, s.KumeIsrafi, s.SikistirmaKazanci, s.SeyrekKazanci,
                   s.MftIciAdet, s.SikistirilmisAdet, s.SeyrekAdet, s.HardLinkAdet, s.HardLinkDiskte, s.OkunamayanAdet);
        return t;
    }

    public CsvTablo DosyaCsv()
    {
        var t = new CsvTablo("Kategori", "Dosya", "Tür", "Mantıksal (B)", "AllocationSize (B)", "CompressedFileSize (B)", "Diskte gerçek (B)", "Naif tahmin (B)", "Küme israfı (B)", "Hard link sayısı");
        foreach (var d in Dosyalar)
            t.Ekle(d.Kategori, Path.GetFileName(d.Yol), d.Bilgi.TurAdi, d.Bilgi.Mantiksal, d.Bilgi.AllocationSize,
                   d.Bilgi.SikistirilmisBoyut, d.Bilgi.Diskte, d.Bilgi.NaifTahmin, d.Bilgi.KumeIsrafi, d.Bilgi.LinkSayisi);
        return t;
    }
}
