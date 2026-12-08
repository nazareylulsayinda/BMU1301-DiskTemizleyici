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
    private ModernListe _alanKategori = null!, _alanDosya = null!;
    private CubukGrafik _alanGrafik = null!;
    private NotKarti _alanBulgu = null!;
    private IstatistikKarti _kartMantiksal = null!, _kartDiskte = null!, _kartNaif = null!, _kartIsraf = null!;
    private AlanRaporu? _sonAlan;

    private Sayfa AlanSayfasi()
    {
        var sayfa = new Sayfa("Alan analizi", "Alan analizi",
            "Bir dosyanın boyutu ile diskte gerçekten kapladığı yer aynı değildir. Fark nereden geliyor?",
            "B4 · Her dosya CreateFileW(FILE_READ_ATTRIBUTES) ile açılır (kilitli dosyada da çalışır) ve GetFileInformationByHandleEx ile okunur: " +
            "FileStandardInfo → EndOfFile (mantıksal), AllocationSize, NumberOfLinks;  FileCompressionInfo → CompressedFileSize. " +
            "Küme boyutu GetDiskFreeSpaceW ile alınır. Küme israfı, NTFS sıkıştırması, seyrek dosya, MFT içinde duran küçük dosya ve " +
            "hard link (silmek alan açmaz) ayrı ayrı sayılır.",
            Tema.Mor);
        var tarananlar = new ModernDugme("Taranan dosyaları analiz et", Tema.Simge.Disk, DugmeTuru.Ana, null) { Margin = Tema.O(0, 0, 8, 0) };
        tarananlar.Click += async (_, _) => await AlanAnalizEt(false);
        var demo = new ModernDugme("Demo klasörü (dosya dosya)", Tema.Simge.Klasor, DugmeTuru.Ikincil, null) { Margin = Tema.O(0, 0, 8, 0) };
        demo.Click += async (_, _) => await AlanAnalizEt(true);
        var csv = new ModernDugme("CSV", Tema.Simge.Kaydet, DugmeTuru.Ikincil, null) { Margin = new Padding(0) };
        csv.Click += (_, _) => AlanCsv();
        new ToolTip().SetToolTip(csv, "Kategori (ve varsa dosya) tablosunu CSV olarak Ölçümler klasörüne yazar.");
        sayfa.SagAlan.Controls.AddRange(new Control[] { tarananlar, demo, csv });

        _kartMantiksal = new IstatistikKarti("Mantıksal boyut", Tema.Simge.Belge, Tema.Mavi) { Alt = "EndOfFile toplamı" };
        _kartDiskte = new IstatistikKarti("Diskte gerçek", Tema.Simge.Disk, Tema.Vurgu) { Alt = "AllocationSize / sıkıştırılmış" };
        _kartNaif = new IstatistikKarti("Naif tahmin", Tema.Simge.Uyari, Tema.Gri) { Alt = "her dosya ≥ 1 küme" };
        _kartIsraf = new IstatistikKarti("Küme israfı", Tema.Simge.Kategori, Tema.Turuncu) { Alt = "son kümenin boş kalan kısmı" };

        _alanKategori = Tema.Liste(("Kategori", 190), ("Dosya", 66), ("Mantıksal", 90), ("Diskte gerçek", 100), ("Naif tahmin", 96),
            ("Küme israfı", 90), ("Sıkıştırma kazancı", 124), ("Seyrek kazancı", 108), ("Özel dosya sayıları", 300));
        // Beş ayrı sayı sütunu (MFT içi, sıkıştırılmış, seyrek, hard link, okunamayan) tek sütunda: dar pencerede de sığar
        for (int i = 1; i < _alanKategori.Columns.Count - 1; i++) _alanKategori.Columns[i].TextAlign = HorizontalAlignment.Right;
        _alanKategori.DaraltmaSirasi = new[] { 8, 0, 6, 7, 4, 5, 3, 2, 1 };
        _alanKategori.EnAzGenislik = new() { [0] = 120, [1] = 56, [2] = 80, [3] = 96, [4] = 88, [5] = 84, [6] = 116, [7] = 104, [8] = 200 };
        _alanKategori.KalinSutun = 0;
        _alanKategori.BosMesaj = "Henüz analiz yapılmadı";
        _alanKategori.BosAciklama = "Sağ üstteki 'Taranan dosyaları analiz et' (önce Temizlik'te tarayın) ya da 'Demo klasörü' ile başlayın.";
        _alanDosya = Tema.Liste(("Dosya", 190), ("Tür", 130), ("Mantıksal", 96), ("AllocationSize", 106), ("Diskte gerçek", 100), ("Naif tahmin", 96), ("Link", 44));
        for (int i = 2; i < _alanDosya.Columns.Count; i++) _alanDosya.Columns[i].TextAlign = HorizontalAlignment.Right;
        _alanDosya.EtiketSutunu = 1;
        _alanDosya.DaraltmaSirasi = new[] { 0, 1, 3, 5 };
        _alanDosya.EnAzGenislik = new() { [0] = 100, [1] = 100, [3] = 96, [5] = 90 };
        _alanDosya.BosMesaj = "Dosya dosya ayrıntı";
        _alanDosya.BosAciklama = "Yalnız demo klasörü analizinde gösterilir.";
        _alanGrafik = new CubukGrafik { Dock = DockStyle.Fill };

        _alanBulgu = new NotKarti("Analizden sonra burada ana bulgu yazılır.", Tema.Vurgu) { Dock = DockStyle.Bottom, Simge = Tema.Simge.Bilgi };

        var altBolme = Bol(ListeKarti(_alanDosya, "Dosya dosya (demo klasörü)"), KartPanel(_alanGrafik, "Toplamlar"), yanYana: true, yuzdeA: 56);
        var bolme = Bol(ListeKarti(_alanKategori, "Kategori bazında"), altBolme, yanYana: false, yuzdeA: 44);

        sayfa.Govde.Controls.Add(bolme);
        sayfa.Govde.Controls.Add(Bosluk(14).Also(p => p.Dock = DockStyle.Bottom));
        sayfa.Govde.Controls.Add(_alanBulgu);
        sayfa.Govde.Controls.Add(Bosluk(14));
        sayfa.Govde.Controls.Add(KartSirasi(_kartMantiksal, _kartDiskte, _kartNaif, _kartIsraf));
        return sayfa;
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
            if (_tumDosyalar.Count == 0) { Bilgi("Alan analizi", "Önce Temizlik sayfasında tarama yapın."); return; }
            dosyalar = _tumDosyalar.Where(d => d.Durum != DosyaDurumu.Tasindi).Select(d => (d.KategoriAdi, d.TamYol, d.Oznitelikler)).ToList();
        }

        _alanBulgu.Metin = $"{Bicim.Sayi(dosyalar.Count)} dosya analiz ediliyor…";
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
                Bicim.Boyut(s.SikistirmaKazanci), Bicim.Boyut(s.SeyrekKazanci),
                $"MFT içi {Bicim.Sayi(s.MftIciAdet)} · sıkıştırılmış {Bicim.Sayi(s.SikistirilmisAdet)} · seyrek {Bicim.Sayi(s.SeyrekAdet)} · " +
                $"hard link {Bicim.Sayi(s.HardLinkAdet)} · okunamayan {Bicim.Sayi(s.OkunamayanAdet)}",
            });
            if (ReferenceEquals(s, r.Toplam)) { it.Font = Tema.Kalin; it.BackColor = Tema.Zemin2; }
            _alanKategori.Items.Add(it);
        }
        _alanKategori.EndUpdate();

        _alanDosya.BeginUpdate(); _alanDosya.Items.Clear();
        foreach (var d in r.Dosyalar.OrderBy(d => d.Bilgi.Tur).ThenBy(d => d.Yol, StringComparer.OrdinalIgnoreCase))
        {
            var b = d.Bilgi;
            var it = new ListViewItem(new[] { Path.GetFileName(d.Yol), b.TurAdi, Bicim.Sayi(b.Mantiksal), Bicim.Sayi(b.AllocationSize), Bicim.Sayi(b.Diskte), Bicim.Sayi(b.NaifTahmin), b.LinkSayisi.ToString() });
            // Tür sütunu renkli etiket: MFT içi mavi, sıkıştırılmış camgöbeği, seyrek mor, hard link turuncu
            it.SubItems[1].Tag = b.Tur switch { AlanTuru.MftIci => Tema.Mavi, AlanTuru.Sikistirilmis => Tema.Vurgu, AlanTuru.Seyrek => Tema.Mor, _ => b.LinkSayisi > 1 ? Tema.Turuncu : Tema.Gri };
            _alanDosya.Items.Add(it);
        }
        _alanDosya.EndUpdate();

        var t = r.Toplam;
        _alanGrafik.Ayarla($"Toplam ({Bicim.Sayi(t.Adet)} dosya, küme {Bicim.Sayi(r.KumeBoyutu)} B)", "", new[]
        {
            new CubukGrafik.Cubuk("Mantıksal boyut", t.Mantiksal, 0, Tema.Mavi, Bicim.Boyut(t.Mantiksal)),
            new CubukGrafik.Cubuk("Naif tahmin", t.Naif, 0, Tema.Gri, Bicim.Boyut(t.Naif)),
            new CubukGrafik.Cubuk("Diskte gerçek", t.Diskte, 0, Tema.Vurgu, Bicim.Boyut(t.Diskte)),
            new CubukGrafik.Cubuk("Küme israfı", t.KumeIsrafi, 0, Tema.Turuncu, Bicim.Boyut(t.KumeIsrafi)),
        });

        _kartMantiksal.Deger = Bicim.Boyut(t.Mantiksal);
        _kartDiskte.Deger = Bicim.Boyut(t.Diskte);
        _kartNaif.Deger = Bicim.Boyut(t.Naif);
        _kartIsraf.Deger = Bicim.Boyut(t.KumeIsrafi);
        _kartMantiksal.Alt = $"{Bicim.Sayi(t.Adet)} dosya · küme {Bicim.Sayi(r.KumeBoyutu)} B";
        foreach (var k in new[] { _kartMantiksal, _kartDiskte, _kartNaif, _kartIsraf }) k.Invalidate();
        long naifFark = t.Naif - t.Diskte;
        _alanBulgu.Metin =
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
