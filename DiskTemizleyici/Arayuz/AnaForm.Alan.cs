// =====================================================================================
//  AnaForm.Alan.cs — BÜKÜM B4: mantıksal boyut ile diskte kaplanan alanın karşılaştırması.
// -------------------------------------------------------------------------------------
//  Kategori tablosu + (demo klasörü için) dosya dosya tablo + toplamları gösteren grafik.
//  Ana bulgu: "naif" hesap (her dosya en az bir küme kaplar) MFT içindeki küçük dosyalarda,
//  sıkıştırılmış ve seyrek dosyalarda gerçeği büyük ölçüde YANLIŞ verir.
// =====================================================================================

using DiskTemizleyici.Alan;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Ortak;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private TabPage _alanSekmesi = null!;
    private HizliListe _alanKategori = null!, _alanDosya = null!;
    private CubukGrafik _alanGrafik = null!;
    private Label _alanBulgu = null!;
    private AlanRaporu? _sonAlan;

    private TabPage AlanSekmesi()
    {
        _alanSekmesi = Sekme("  Alan Analizi  ");
        var bilgi = Tema.BilgiKutusu(
            "B4 · Her dosya CreateFileW(FILE_READ_ATTRIBUTES) ile açılır (kilitli dosyada da çalışır) ve GetFileInformationByHandleEx ile okunur: " +
            "FileStandardInfo → EndOfFile (mantıksal), AllocationSize, NumberOfLinks;  FileCompressionInfo → CompressedFileSize. " +
            "Küme boyutu GetDiskFreeSpaceW ile alınır. Küme israfı, NTFS sıkıştırması, seyrek dosya, MFT içinde duran küçük dosya ve " +
            "hard link (silmek alan açmaz) ayrı ayrı sayılır.",
            Tema.Mor(), 84);

        var dugmeler = Tema.DugmeSirasi();
        var tarananlar = Tema.Dugme("Taranan dosyaları analiz et", birincil: true); tarananlar.Click += async (_, _) => await AlanAnalizEt(false);
        var demo = Tema.Dugme("Demo klasörünü analiz et (dosya dosya)"); demo.Click += async (_, _) => await AlanAnalizEt(true);
        var csv = Tema.Dugme("CSV'ye aktar"); csv.Click += (_, _) => AlanCsv();
        dugmeler.Controls.Add(tarananlar); dugmeler.Controls.Add(demo); dugmeler.Controls.Add(csv);

        _alanKategori = Tema.Liste(("Kategori", 200), ("Dosya", 70), ("Mantıksal", 95), ("Diskte gerçek", 105), ("Naif tahmin", 100),
            ("Küme israfı", 95), ("Sıkıştırma kazancı", 125), ("Seyrek kazancı", 110), ("MFT içi", 65), ("Sıkıştırılmış", 90),
            ("Seyrek", 60), ("Hard link'li", 85), ("Okunamayan", 85));
        for (int i = 1; i < _alanKategori.Columns.Count; i++) _alanKategori.Columns[i].TextAlign = HorizontalAlignment.Right;
        _alanDosya = Tema.Liste(("Dosya", 200), ("Tür", 130), ("Mantıksal", 100), ("AllocationSize", 110), ("Diskte gerçek", 105), ("Naif tahmin", 100), ("Link", 45));
        for (int i = 2; i < _alanDosya.Columns.Count; i++) _alanDosya.Columns[i].TextAlign = HorizontalAlignment.Right;
        _alanGrafik = new CubukGrafik { Dock = DockStyle.Fill };

        // Üstte kategori tablosu (%40), altta solda dosya tablosu (%58) + sağda grafik.
        var altBolme = Bol(BaslikliKart("Dosya dosya (demo klasörü)", _alanDosya), BaslikliKart("Toplamlar", _alanGrafik), yanYana: true, yuzdeA: 58);
        var bolme = Bol(BaslikliKart("Kategori bazında", _alanKategori), altBolme, yanYana: false, yuzdeA: 40);

        _alanBulgu = new Label { Dock = DockStyle.Bottom, Height = 58, Font = Tema.Kalin, ForeColor = Tema.MetinKoyu, Padding = new Padding(6, 8, 6, 0), Text = "Henüz analiz yapılmadı." };

        var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
        orta.Controls.Add(bolme);
        _alanSekmesi.Controls.Add(orta);
        _alanSekmesi.Controls.Add(_alanBulgu);
        _alanSekmesi.Controls.Add(dugmeler);
        _alanSekmesi.Controls.Add(bilgi);
        return _alanSekmesi;
    }

    private async Task AlanAnalizEt(bool demo)
    {
        List<(string, string, uint)> dosyalar;
        if (demo)
        {
            if (!Directory.Exists(DemoUretici.DemoKlasoru)) { Bilgi("Alan analizi", "Demo klasörü yok. Temizlik → 'Demo verisi oluştur'."); return; }
            dosyalar = new();
            Tarayici.KlasorAgaciniGez(DemoUretici.DemoKlasoru, false, new TaramaSecenekleri(), null, default,
                (k, v) => dosyalar.Add(("Demo klasörü", Path.Combine(k, v.cFileName), v.dwFileAttributes)));
        }
        else
        {
            if (_tumDosyalar.Count == 0) { Bilgi("Alan analizi", "Önce Temizlik sekmesinde tarama yapın."); return; }
            dosyalar = _tumDosyalar.Where(d => d.Durum != DosyaDurumu.Tasindi).Select(d => (d.KategoriAdi, d.TamYol, d.Oznitelikler)).ToList();
        }

        _alanBulgu.Text = $"{Bicim.Sayi(dosyalar.Count)} dosya analiz ediliyor…";
        _sonAlan = await Task.Run(() => AlanRaporu.Olustur(dosyalar, dosyaSatirlariniTut: demo));
        AlanGoster(_sonAlan);
        OlcumGoster(demo ? "Alan analizi (demo)" : "Alan analizi", _sonAlan.Olcum, dosyalar.Count);
    }

    private void AlanGoster(AlanRaporu r)
    {
        _alanKategori.BeginUpdate(); _alanKategori.Items.Clear();
        foreach (var s in r.Kategoriler.Append(r.Toplam))
        {
            var it = new ListViewItem(new[]
            {
                s.Kategori, Bicim.Sayi(s.Adet), Bicim.Boyut(s.Mantiksal), Bicim.Boyut(s.Diskte), Bicim.Boyut(s.Naif), Bicim.Boyut(s.KumeIsrafi),
                Bicim.Boyut(s.SikistirmaKazanci), Bicim.Boyut(s.SeyrekKazanci), Bicim.Sayi(s.MftIciAdet), Bicim.Sayi(s.SikistirilmisAdet),
                Bicim.Sayi(s.SeyrekAdet), Bicim.Sayi(s.HardLinkAdet), Bicim.Sayi(s.OkunamayanAdet),
            });
            if (ReferenceEquals(s, r.Toplam)) { it.Font = Tema.Kalin; it.BackColor = Tema.Arkaplan; }
            _alanKategori.Items.Add(it);
        }
        _alanKategori.EndUpdate();

        _alanDosya.BeginUpdate(); _alanDosya.Items.Clear();
        foreach (var d in r.Dosyalar.OrderBy(d => d.Bilgi.Tur).ThenBy(d => d.Yol, StringComparer.OrdinalIgnoreCase))
        {
            var b = d.Bilgi;
            var it = new ListViewItem(new[] { Path.GetFileName(d.Yol), b.TurAdi, Bicim.Sayi(b.Mantiksal), Bicim.Sayi(b.AllocationSize), Bicim.Sayi(b.Diskte), Bicim.Sayi(b.NaifTahmin), b.LinkSayisi.ToString() });
            it.ForeColor = b.Tur switch { AlanTuru.MftIci => Tema.Mavi, AlanTuru.Sikistirilmis => Tema.Vurgu, AlanTuru.Seyrek => Tema.Mor(), _ => b.LinkSayisi > 1 ? Tema.Turuncu : Tema.MetinKoyu };
            _alanDosya.Items.Add(it);
        }
        if (r.Dosyalar.Count == 0) _alanDosya.Items.Add(new ListViewItem(new[] { "(Dosya dosya ayrıntı yalnız demo klasörü analizinde gösterilir)", "", "", "", "", "", "" }) { ForeColor = Tema.MetinSoluk });
        _alanDosya.EndUpdate();

        var t = r.Toplam;
        _alanGrafik.Ayarla($"Toplam ({Bicim.Sayi(t.Adet)} dosya, küme {Bicim.Sayi(r.KumeBoyutu)} B)", "", new[]
        {
            new CubukGrafik.Cubuk("Mantıksal boyut", t.Mantiksal, 0, Tema.Mavi, Bicim.Boyut(t.Mantiksal)),
            new CubukGrafik.Cubuk("Naif tahmin", t.Naif, 0, Tema.Gri, Bicim.Boyut(t.Naif)),
            new CubukGrafik.Cubuk("Diskte gerçek", t.Diskte, 0, Tema.Vurgu, Bicim.Boyut(t.Diskte)),
            new CubukGrafik.Cubuk("Küme israfı", t.KumeIsrafi, 0, Tema.Turuncu, Bicim.Boyut(t.KumeIsrafi)),
        });

        long naifFark = t.Naif - t.Diskte;
        _alanBulgu.Text =
            $"Bulgu: diskte gerçek {Bicim.Boyut(t.Diskte)}, mantıksal {Bicim.Boyut(t.Mantiksal)}. Naif 'her dosya ≥ 1 küme' tahmini gerçekten {Bicim.Boyut(naifFark)} " +
            $"{(naifFark >= 0 ? "FAZLA" : "eksik")}. MFT içi {Bicim.Sayi(t.MftIciAdet)} dosya (diskte 0 küme) · sıkıştırma kazancı {Bicim.Boyut(t.SikistirmaKazanci)} · " +
            $"seyrek kazancı {Bicim.Boyut(t.SeyrekKazanci)} · hard link'li {Bicim.Sayi(t.HardLinkAdet)} dosya ({Bicim.Boyut(t.HardLinkDiskte)} — tek adını silmek alan AÇMAZ).";
    }

    private void AlanCsv()
    {
        if (_sonAlan is null) { Bilgi("Alan analizi", "Önce analiz yapın."); return; }
        string k = OlcumKaydedici.VarsayilanKlasor;
        string y1 = OlcumKaydedici.CsvYaz(k, "alan_kategori", _sonAlan.KategoriCsv());
        string mesaj = y1;
        if (_sonAlan.Dosyalar.Count > 0) mesaj += "\n" + OlcumKaydedici.CsvYaz(k, "alan_dosya", _sonAlan.DosyaCsv());
        Bilgi("CSV yazıldı", mesaj);
    }
}
