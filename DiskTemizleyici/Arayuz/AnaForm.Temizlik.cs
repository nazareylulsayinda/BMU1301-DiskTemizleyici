// =====================================================================================
//  AnaForm.Temizlik.cs — ÇEKİRDEK: Seç → Tara → İncele → Taşı (Geri Dönüşüm Kutusu).
// -------------------------------------------------------------------------------------
//  Sol kart   : "Ne taranacak?" — kategori satırları (renkli simge, bulunan, boyut çubuğu,
//               aç/kapa anahtarı). Yönetici gerektirenler kalkan işaretiyle kapalı gelir.
//               Altında seçenekler: yaş filtresi, diskte kaplanan alanı ölç.
//  Özet kartı : kategori halkası + "X temizlenebilir" + süre / kernel payı / kilitli sayısı,
//               Tara ve demo düğmeleri.
//  İncele     : arama kutusu, süzgeç çipleri (Tümü · Seçili · Kilitli · Yalnız demo) ve
//               sanal dosya listesi (72.000+ satırda donmaz).
//  Alt çubuk  : seçim özeti + Kuru çalıştır / Geri Dönüşüm Kutusu'na taşı.
//  Güvenlik ilkeleri burada uygulanır: onaysız taşıma yok, kuru çalıştırma, yaş filtresi.
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Ortak;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private enum ListeGorunumu { Tumu, Secili, Kilitli }

    // --- Durum (state) ---
    private readonly List<Kategori> _kategoriler = KategoriTanimlari.Hepsi();
    private BeyazListe _beyazListe = null!;
    private TaramaSonucu? _sonTarama;
    private List<DosyaKaydi> _tumDosyalar = new();
    private string? _kategoriSuzgeci;     // null = tümü
    private ListeGorunumu _gorunum = ListeGorunumu.Tumu;
    private CancellationTokenSource? _iptal;

    // --- Kontroller ---
    private DosyaListesi _liste = null!;
    private Panel _kategoriPaneli = null!;
    private readonly Dictionary<string, KategoriSatiri> _kategoriSatirlari = new();
    private NumericUpDown _yasSaat = null!;
    private Anahtar _diskAlaniOlc = null!;
    private ModernDugme _taraDugme = null!, _iptalDugme = null!, _tasiDugme = null!, _kuruDugme = null!;
    private OzetKarti _ozet = null!;
    private AltCubuk _altCubuk = null!;
    private AdimGostergesi _adimlar = null!;
    private AramaKutusu _arama = null!;
    private CipDugme _cipTumu = null!, _cipSecili = null!, _cipKilitli = null!, _cipDemo = null!, _cipKategori = null!;
    private Label _listeBilgi = null!;
    private readonly ToolTip _ozetIpucu = new();

    private Sayfa TemizlikSayfasi()
    {
        _beyazListe = BeyazListe.KategorilerdenOlustur(_kategoriler);
        var sayfa = new Sayfa("Temizlik", "Temizlik", "Gereksiz dosyaları bulun, inceleyin ve onayınızla Geri Dönüşüm Kutusu'na taşıyın.");
        _adimlar = new AdimGostergesi("Seç", "Tara", "İncele", "Taşı") { Margin = Tema.O(0, 6, 0, 0) };
        sayfa.SagAlan.Controls.Add(_adimlar);

        // ================= SOL: NE TARANACAK? =================
        var solKart = new Kart { Dock = DockStyle.Left, Width = Tema.O(296), Padding = Tema.O(10, 10, 10, 10) };

        var solUst = new Panel { Dock = DockStyle.Top, Height = Tema.O(38), BackColor = Tema.Kart };
        solUst.Controls.Add(new Label { Text = "Ne taranacak?", Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, Location = new Point(Tema.O(8), Tema.O(6)) });
        var tumu = new ModernDugme("Tümü", null, DugmeTuru.Hayalet, Tema.Vurgu) { Kucuk = true, Margin = new Padding(0) };
        tumu.Click += (_, _) =>
        {
            // Hepsi açıksa hepsini kapat, değilse (erişilebilir olanların) hepsini aç
            var acik = _kategoriSatirlari.Values.Where(s => s.Enabled).ToList();
            bool yeni = !acik.All(s => s.Secili);
            foreach (var s in acik) s.Secili = yeni;
        };
        solUst.Controls.Add(tumu);
        solUst.Resize += (_, _) => tumu.Location = new Point(solUst.Width - tumu.Width, Tema.O(2));

        var kategoriPaneli = _kategoriPaneli = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Tema.Kart };
        int renkSira = 0;
        var satirlar = new List<KategoriSatiri>();
        foreach (var k in _kategoriler)
        {
            bool erisilebilir = (!k.YoneticiGerekir || _yetki.Yonetici) && k.Kokler.Count > 0;
            var satir = new KategoriSatiri(k.Kimlik, k.Ad, Tema.KategoriRenkleri[renkSira++ % Tema.KategoriRenkleri.Length], k.YoneticiGerekir, erisilebilir)
            {
                Dock = DockStyle.Top,
                Ozet = "henüz taranmadı",
                KapaliNeden = k.YoneticiGerekir && !_yetki.Yonetici ? "yönetici gerekir" : "bu bilgisayarda yok",
            };
            new ToolTip { InitialDelay = 400 }.SetToolTip(satir, k.Aciklama + (k.YoneticiGerekir ? "\nYönetici gerekir (ACL standart kullanıcıya izin vermez)." : "") +
                "\n" + CalismaModu.Gizle(string.Join("\n", k.Kokler.Select(r => r.Klasor + "\\" + r.Desen))) +
                "\n\nAnahtar: taramaya kat / çıkar · Satıra tıklama: listeyi bu kategoriye süz");
            satir.SuzTiklandi += (_, _) => { if (_tumDosyalar.Count > 0) { _kategoriSuzgeci = satir.Kimlik; ListeyiSuz(); } };
            _kategoriSatirlari[k.Kimlik] = satir;
            satirlar.Add(satir);
        }
        // Dock = Top ile en son eklenen en üstte durur → ters sırayla ekle
        for (int i = satirlar.Count - 1; i >= 0; i--) kategoriPaneli.Controls.Add(satirlar[i]);

        // Seçenekler (kartın altı)
        var secenekler = new Panel { Dock = DockStyle.Bottom, Height = Tema.O(96), BackColor = Tema.Kart, Padding = Tema.O(8, 10, 6, 0) };
        secenekler.Paint += (_, e) => { using var p = new Pen(Tema.Cizgi); e.Graphics.DrawLine(p, Tema.O(8), 0, secenekler.Width - Tema.O(8), 0); };
        _diskAlaniOlc = new Anahtar { Text = "Diskte kaplanan alanı ölç", Aciklama = "B4 · her dosya için GetFileInformationByHandleEx", Checked = true, Dock = DockStyle.Top };
        var yasSatir = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Tema.O(36), BackColor = Tema.Kart, WrapContents = false, Margin = new Padding(0) };
        yasSatir.Controls.Add(new Label { Text = "Son", AutoSize = true, ForeColor = Tema.MetinKoyu, Margin = Tema.O(0, 8, 2, 0) });
        _yasSaat = new NumericUpDown { Minimum = 0, Maximum = 24 * 365, Value = 24, Width = Tema.O(58), Margin = Tema.O(2, 4, 2, 0), BorderStyle = BorderStyle.FixedSingle, BackColor = Tema.Zemin2, ForeColor = Tema.MetinKoyu };
        yasSatir.Controls.Add(_yasSaat);
        yasSatir.Controls.Add(new Label { Text = "saatte değişenler işaretsiz", AutoSize = true, ForeColor = Tema.MetinKoyu, Margin = Tema.O(2, 8, 0, 0) });
        new ToolTip().SetToolTip(yasSatir, "Kullanılıyor olabilecek yeni dosyalar listede görünür ama işaretsiz gelir.");
        secenekler.Controls.Add(_diskAlaniOlc);
        secenekler.Controls.Add(yasSatir);

        solKart.Controls.Add(_kategoriKabi = new InceKaydirma(kategoriPaneli));   // ince kaydırma çubuğu
        solKart.Controls.Add(DemoPaneliOlustur());   // demo modunda bunun yerine görünür (bkz. AnaForm.Mod.cs)
        solKart.Controls.Add(secenekler);
        solKart.Controls.Add(solUst);

        // ================= SAĞ ÜST: ÖZET KARTI =================
        _ozet = new OzetKarti { Dock = DockStyle.Top, Aciklama = "Soldan kategorileri seçin ve Tara'ya basın. Tarama yalnız okur; hiçbir dosyaya dokunmaz." };
        _ozet.Halka.Yazilar("bulunan", "—", "tarama yok");
        _taraDugme = new ModernDugme("Tara", Tema.Simge.Ara, DugmeTuru.Ana, null) { Buyuk = true, AutoSize = false, Size = Tema.Boyut(190, 46), Margin = Tema.O(0, 0, 0, 10) };
        _taraDugme.Click += async (_, _) => await Tara();
        _iptalDugme = new ModernDugme("Durdur", Tema.Simge.Durdur, DugmeTuru.Renkli, Tema.Kirmizi) { Buyuk = true, AutoSize = false, Size = Tema.Boyut(190, 46), Margin = Tema.O(0, 0, 0, 10), Visible = false };
        _iptalDugme.Click += (_, _) => _iptal?.Cancel();
        var demo = new ModernDugme("Demo verisi oluştur", Tema.Simge.Ekle, DugmeTuru.Ikincil, null) { AutoSize = false, Size = Tema.Boyut(190, 34), Margin = Tema.O(0, 0, 0, 6) };
        demo.Click += async (_, _) => await DemoOlustur();
        new ToolTip().SetToolTip(demo, "%TEMP%\\DiskTemizleyici_Demo altında zararsız örnek dosyalar oluşturur\n(kilitli, sıkıştırılmış, seyrek, hard link, MFT içi küçük dosyalar).");
        var kilitTutucu = new ModernDugme("Kilit tutucuyu başlat", Tema.Simge.Kilit, DugmeTuru.Ikincil, null) { AutoSize = false, Size = Tema.Boyut(190, 34), Margin = new Padding(0) };
        kilitTutucu.Click += (_, _) => KilitTutucuyuBaslat();
        new ToolTip().SetToolTip(kilitTutucu, "Ayrı ve GÖRÜNÜR bir konsol penceresinde KilitTutucu.exe açılır;\nkilitli_demo.tmp dosyasını FileShare.None ile açık tutar.");
        _ozet.Dugmeler.Controls.AddRange(new Control[] { _taraDugme, _iptalDugme, demo, kilitTutucu });

        // ================= SAĞ ALT: İNCELE =================
        _liste = new DosyaListesi();
        _liste.SecimDegisti += (_, _) => OzetiGuncelle();

        var inceleUst = new Panel { Dock = DockStyle.Top, Height = Tema.O(96), BackColor = Tema.Kart };
        var inceleBaslik = new Label { Text = "İncele", Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, Location = new Point(Tema.O(16), Tema.O(8)) };
        _listeBilgi = new Label { Text = "", Font = Tema.Kucuk, ForeColor = Tema.MetinSoluk, AutoSize = true };
        _arama = new AramaKutusu("Dosya ya da klasör ara…") { Width = Tema.O(300) };
        var aramaZamanlayici = new System.Windows.Forms.Timer { Interval = 300 };
        aramaZamanlayici.Tick += (_, _) => { aramaZamanlayici.Stop(); ListeyiSuz(); };
        _arama.Kutu.TextChanged += (_, _) => { aramaZamanlayici.Stop(); aramaZamanlayici.Start(); };

        var cipler = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Kart, Margin = new Padding(0) };
        _cipTumu = new CipDugme("Tümü") { Secili = true };
        _cipSecili = new CipDugme("Seçili");
        _cipKilitli = new CipDugme("Kilitli");
        _cipDemo = new CipDugme("Yalnız demo");
        _cipKategori = new CipDugme("") { Visible = false };
        _cipTumu.Click += (_, _) => { _gorunum = ListeGorunumu.Tumu; _kategoriSuzgeci = null; if (_arama.Kutu.Text == "DiskTemizleyici_Demo") _arama.Kutu.Text = ""; ListeyiSuz(); };
        _cipSecili.Click += (_, _) => { _gorunum = ListeGorunumu.Secili; ListeyiSuz(); };
        _cipKilitli.Click += (_, _) => { _gorunum = ListeGorunumu.Kilitli; ListeyiSuz(); };
        _cipDemo.Click += (_, _) => YalnizDemoyuSec();
        _cipKategori.Click += (_, _) => { _kategoriSuzgeci = null; ListeyiSuz(); };
        new ToolTip().SetToolTip(_cipDemo, "Canlı demo için güvenli seçim: bütün işaretler kaldırılır,\nyalnız %TEMP%\\DiskTemizleyici_Demo altındaki dosyalar işaretlenir ve listelenir.");
        new ToolTip().SetToolTip(_cipKategori, "Kategori süzgecini kaldırmak için tıklayın");
        cipler.Controls.AddRange(new Control[] { _cipTumu, _cipSecili, _cipKilitli, _cipDemo, _cipKategori });

        var secimDugmeleri = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Kart, Margin = new Padding(0) };
        var hepsi = new ModernDugme("Tümünü işaretle", null, DugmeTuru.Hayalet, Tema.Vurgu) { Kucuk = true, Margin = Tema.O(0, 0, 4, 0) };
        hepsi.Click += (_, _) => _liste.HepsiniAyarla(true);
        var hicbiri = new ModernDugme("İşaretleri kaldır", null, DugmeTuru.Hayalet, Tema.MetinSoluk) { Kucuk = true, Margin = new Padding(0) };
        hicbiri.Click += (_, _) => _liste.HepsiniAyarla(false);
        new ToolTip().SetToolTip(hepsi, "Listede GÖRÜNEN dosyaların hepsini işaretler (süzgeç ve arama uygulanır).");
        secimDugmeleri.Controls.Add(hepsi); secimDugmeleri.Controls.Add(hicbiri);

        inceleUst.Controls.AddRange(new Control[] { inceleBaslik, _listeBilgi, _arama, cipler, secimDugmeleri });
        inceleUst.Resize += (_, _) => InceleUstunuDuzenle();
        void InceleUstunuDuzenle()
        {
            int p = Tema.O(16);
            _listeBilgi.Location = new Point(inceleUst.Width - _listeBilgi.Width - p, Tema.O(12));
            // Arama kutusu çiplere yer bırakacak kadar daralır (küçük pencere)
            _arama.Width = Math.Clamp(inceleUst.Width - cipler.Width - 3 * p, Tema.O(150), Tema.O(300));
            _arama.Location = new Point(p, Tema.O(46));
            cipler.Location = new Point(_arama.Right + Tema.O(12), Tema.O(48));
            secimDugmeleri.Location = new Point(inceleUst.Width - secimDugmeleri.Width - Tema.O(10), Tema.O(48));
            secimDugmeleri.Visible = secimDugmeleri.Left > cipler.Right + Tema.O(8);
        }
        _listeBilgi.SizeChanged += (_, _) => InceleUstunuDuzenle();
        cipler.SizeChanged += (_, _) => InceleUstunuDuzenle();

        var listeKarti = new Kart { Dock = DockStyle.Fill, Padding = new Padding(1, Tema.O(4), 1, Tema.O(8)) };
        _liste.Dock = DockStyle.Fill;
        listeKarti.Controls.Add(new InceKaydirma(_liste));
        listeKarti.Controls.Add(inceleUst);

        var sag = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan, Padding = Tema.O(16, 0, 0, 0) };
        sag.Controls.Add(listeKarti);
        sag.Controls.Add(Bosluk(14));
        sag.Controls.Add(_ozet);

        // ================= ALT ÇUBUK =================
        _altCubuk = new AltCubuk();
        _kuruDugme = new ModernDugme("Kuru çalıştır", Tema.Simge.Belge, DugmeTuru.Ikincil, null) { AutoSize = false, Size = Tema.Boyut(150, 46), Margin = Tema.O(0, 0, 10, 0) };
        _kuruDugme.Click += async (_, _) => await Tasi(kuru: true);
        new ToolTip().SetToolTip(_kuruDugme, "Her şey hesaplanır ve denetlenir, ama hiçbir dosya taşınmaz.");
        _tasiDugme = new ModernDugme("Geri Dönüşüm Kutusu'na taşı", Tema.Simge.Cop, DugmeTuru.Ana, null) { Buyuk = true, Margin = Tema.O(0, 0, 4, 0) };
        _tasiDugme.Click += async (_, _) => await Tasi(kuru: false);
        _altCubuk.Dugmeler.Controls.Add(_kuruDugme);
        _altCubuk.Dugmeler.Controls.Add(_tasiDugme);

        sayfa.Govde.Controls.Add(sag);
        sayfa.Govde.Controls.Add(solKart);
        sayfa.Govde.Controls.Add(Bosluk(14).Also(p => p.Dock = DockStyle.Bottom));
        sayfa.Govde.Controls.Add(_altCubuk);
        sayfa.Govde.Controls.SetChildIndex(_altCubuk, sayfa.Govde.Controls.Count - 1);

        OzetiGuncelle();
        return sayfa;
    }

    // ---------------------------------------------------------------------------------
    //  TARA  (async: arayüz donmaz; CancellationToken ile iptal edilebilir)
    // ---------------------------------------------------------------------------------
    private List<Kategori> SeciliKategoriler() =>
        GorunenKategoriler.Where(k => SatirBul(k.Kimlik).Enabled && SatirBul(k.Kimlik).Secili).ToList();

    private async Task Tara()
    {
        var secili = SeciliKategoriler();
        if (secili.Count == 0) { Bilgi("Tarama", "En az bir kategori seçin."); return; }
        // Demo modunda demo klasörü yoksa önce oluşturulur (araç kendi deneme dosyalarını yazar)
        if (CalismaModu.Demo && !Directory.Exists(DemoUretici.DemoKlasoru)) await DemoOlustur();

        var secenek = new TaramaSecenekleri { YasSaat = (double)_yasSaat.Value, DiskAlaniOlc = _diskAlaniOlc.Checked };
        _iptal = new CancellationTokenSource();
        CalisiyorAyarla(true, "Taranıyor… Tarama yalnız okur, hiçbir dosyaya dokunmaz.");
        _adimlar.Aktif = 1;
        _ozet.Halka.Calisiyor = true;
        _ozet.Ilerleme.Visible = true; _ozet.Ilerleme.Belirsiz = true;
        GorevCubuguBelirsiz();

        var ilerleme = new Progress<TaramaIlerleme>(i =>
        {
            _ozet.Halka.Yazilar("taranıyor", Bicim.Boyut(i.ToplamBoyut), Bicim.Sayi(i.DosyaSayisi) + " dosya");
            _ozet.Aciklama = KisaYol(i.SuAnkiKlasor);
            _ozet.Yenile();
        });
        var tarayici = new Tarayici(_beyazListe);
        var token = _iptal.Token;
        try
        {
            _sonTarama = await Task.Run(() => tarayici.Tara(secili, secenek, ilerleme, token));
        }
        finally
        {
            _ozet.Halka.Calisiyor = false;
            _ozet.Ilerleme.Belirsiz = false; _ozet.Ilerleme.Visible = false;
            GorevCubuguBitti();
            CalisiyorAyarla(false, "");
        }

        _tumDosyalar = _sonTarama.Dosyalar;
        // GÜVENLİK: "Bu bilgisayar" modunda gerçek dosyalar İŞARETSİZ gelir; taşınacakları kullanıcı kendisi seçer.
        // (Demo modunda deneme dosyalarının hepsi işaretlenir: bkz. YalnizDemoyuSec.)
        if (!CalismaModu.Demo) foreach (var d in _tumDosyalar) d.Secili = false;
        _kategoriSuzgeci = null;
        _gorunum = ListeGorunumu.Tumu;

        // Kategori satırları: bulunan sayısı + boyut çubuğu (en büyük kategoriye göre)
        long enBuyuk = Math.Max(1, _sonTarama.Kategoriler.Values.Select(k => k.Boyut).DefaultIfEmpty(0).Max());
        foreach (var k in GorunenKategoriler)
        {
            var s = SatirBul(k.Kimlik);
            if (_sonTarama.Kategoriler.TryGetValue(k.Kimlik, out var ko))
            {
                s.Ozet = $"{Bicim.Sayi(ko.Adet)} dosya · {Bicim.Boyut(ko.Boyut)}";
                s.Oran = (double)ko.Boyut / enBuyuk;
            }
            else if (s.Enabled) { s.Ozet = k.Kokler.Count == 0 ? "bu bilgisayarda yok" : "taranmadı"; s.Oran = 0; }
        }

        // Halka: kategori payları, kategori satırıyla aynı renkte
        var dilimler = GorunenKategoriler.Where(k => _sonTarama.Kategoriler.ContainsKey(k.Kimlik))
            .Select(k => new HalkaGrafik.Dilim(_sonTarama.Kategoriler[k.Kimlik].Boyut, SatirBul(k.Kimlik).Renk));
        _ozet.Halka.Ayarla(dilimler, "bulunan", Bicim.Boyut(_sonTarama.ToplamBoyut), Bicim.Sayi(_sonTarama.Dosyalar.Count) + " dosya");

        var o = _sonTarama.Olcum;
        double cpu = o.KernelMs + o.UserMs;
        _ozet.Sayilar.Clear();
        _ozet.Sayilar.Add((Bicim.Ondalik(o.DuvarMs / 1000, 1) + " sn", "tarama süresi", null));
        _ozet.Sayilar.Add(("%" + Bicim.Ondalik(cpu > 0 ? 100 * o.KernelMs / cpu : 0, 0), "CPU'nun kernel payı", null));
        _ozet.Sayilar.Add(("0", "kilitli dosya", Tema.Turuncu));
        int yeni = _tumDosyalar.Count(d => d.Yeni);
        string atlanan = $"Atlanan: junction {_sonTarama.AtlananReparseKlasor} · bulut {_sonTarama.AtlananBulutDosyasi} · erişimsiz klasör {_sonTarama.ErisimReddedilenKlasor}";
        _ozet.Aciklama = (_sonTarama.IptalEdildi ? "Durduruldu — o ana kadar bulunanlar listede. " : "") +
            (yeni > 0 ? $"Son {_yasSaat.Value} saatte değişen {Bicim.Sayi(yeni)} dosya kullanılıyor olabilir; işaretsiz bırakıldı." : "Tarama bitti. ") +
            (yeni > 0 ? "" : atlanan) +
            (CalismaModu.Demo ? "" : " Bu bilgisayar modunda dosyalar işaretsiz gelir; taşımak istediklerinizi siz seçin.");
        _ozetIpucu.SetToolTip(_ozet, $"{Bicim.Sayi(_sonTarama.Dosyalar.Count)} dosya · {Bicim.Boyut(_sonTarama.ToplamBoyut)} · {Bicim.Ondalik(o.DuvarMs / 1000, 2)} sn\n" +
            $"kernel {Bicim.Ondalik(o.KernelMs, 0)} ms / user {Bicim.Ondalik(o.UserMs, 0)} ms · Win32 çağrısı {Bicim.Sayi(o.ToplamApi)}\n{atlanan}");
        _adimlar.Aktif = 2;
        ListeyiSuz();
        if (CalismaModu.Demo) YalnizDemoyuSec();   // demo: bütün deneme dosyaları işaretli gelsin
        OlcumGoster("Tarama", o, _sonTarama.Dosyalar.Count);
        UstSeridiGuncelle();
    }

    /// <summary>Uzun bir iş (tarama, taşıma) sürüyor mu? (Düğmenin Visible'ına bakılmaz: sayfa gizliyken o da false döner.)</summary>
    private bool _isSuruyor;

    private void CalisiyorAyarla(bool calisiyor, string durum)
    {
        _isSuruyor = calisiyor;
        _taraDugme.Visible = !calisiyor;
        _iptalDugme.Visible = calisiyor;
        _tasiDugme.Enabled = !calisiyor;
        _kuruDugme.Enabled = !calisiyor;
        if (durum.Length > 0) { _ozet.Aciklama = durum; _ozet.Yenile(); }
    }

    private static string KisaYol(string y) { y = CalismaModu.Goster(y); return y.Length > 90 ? "…" + y[^88..] : y; }

    /// <summary>Görünüm çipi + kategori süzgeci + arama kutusunu uygular, listeyi yeniler.</summary>
    private void ListeyiSuz()
    {
        string ara = _arama.Kutu.Text.Trim();
        IEnumerable<DosyaKaydi> q = _tumDosyalar;
        if (_kategoriSuzgeci != null) q = q.Where(d => d.KategoriKimlik == _kategoriSuzgeci);
        if (_gorunum == ListeGorunumu.Secili) q = q.Where(d => d.Secili);
        if (_gorunum == ListeGorunumu.Kilitli) q = q.Where(d => d.Durum is DosyaDurumu.Kilitli or DosyaDurumu.YenidenBaslatmada);
        if (ara.Length > 0) q = q.Where(d => d.TamYol.Contains(ara, StringComparison.OrdinalIgnoreCase));
        _liste.Yukle(q.ToList());

        bool demo = ara == "DiskTemizleyici_Demo";
        _cipTumu.Secili = _gorunum == ListeGorunumu.Tumu && !demo;
        _cipSecili.Secili = _gorunum == ListeGorunumu.Secili;
        _cipKilitli.Secili = _gorunum == ListeGorunumu.Kilitli;
        _cipDemo.Secili = demo;
        _cipKategori.Visible = _kategoriSuzgeci != null;
        if (_kategoriSuzgeci != null)
        {
            // Demo modundaki "Demo klasörü" kategorisi _kategoriler listesinde değil; ikisine de bakılır.
            var kategori = _kategoriler.Append(_demoKategorisi).FirstOrDefault(k => k.Kimlik == _kategoriSuzgeci);
            _cipKategori.Text = (kategori?.Ad ?? _kategoriSuzgeci) + "  ✕";
            _cipKategori.Secili = true;
        }
        foreach (var s in _kategoriSatirlari.Values) s.Invalidate();
        OzetiGuncelle();
    }

    private void OzetiGuncelle()
    {
        var secili = _tumDosyalar.Where(Tasinabilir).ToList();
        int kilitli = _tumDosyalar.Count(d => d.Durum == DosyaDurumu.Kilitli);
        int tasindi = _tumDosyalar.Count(d => d.Durum == DosyaDurumu.Tasindi);
        long seciliBoyut = secili.Sum(d => d.Boyut);

        _cipSecili.Text = secili.Count > 0 ? $"Seçili · {Bicim.Sayi(secili.Count)}" : "Seçili";
        _cipKilitli.Text = kilitli > 0 ? $"Kilitli · {kilitli}" : "Kilitli";
        _listeBilgi.Text = _tumDosyalar.Count == 0 ? "" :
            $"{Bicim.Sayi(_tumDosyalar.Count)} dosyadan {Bicim.Sayi(_liste.Gorunen.Count)} tanesi gösteriliyor";

        if (_tumDosyalar.Count > 0)
        {
            // Hiçbir dosya işaretli değilse (ör. "Bu bilgisayar" modunda tarama sonrası) bulunan toplam gösterilir
            _ozet.Deger = Bicim.Boyut(secili.Count > 0 ? seciliBoyut : _tumDosyalar.Sum(d => d.Boyut));
            _ozet.BaslikMetni = secili.Count > 0 ? "temizlenebilir" : "bulundu";
            if (_ozet.Sayilar.Count == 3) _ozet.Sayilar[2] = (kilitli.ToString(), "kilitli dosya", kilitli > 0 ? Tema.Turuncu : null);
            _ozet.Yenile();
        }

        _altCubuk.Hazir = secili.Count > 0;
        _altCubuk.Baslik = secili.Count > 0 ? $"{Bicim.Sayi(secili.Count)} dosya · {Bicim.Boyut(seciliBoyut)} seçili"
                         : _tumDosyalar.Count == 0 ? "Henüz tarama yapılmadı" : "İşaretli dosya yok";
        _altCubuk.Alt = "Kalıcı silme yok · taşımadan hemen önce her dosya yeniden denetlenir" +
                        (tasindi > 0 ? $" · bu oturumda {Bicim.Sayi(tasindi)} dosya kutuya taşındı" : "");
        _altCubuk.Invalidate();
        if (_kilitMenu != null) _kilitMenu.Rozet = kilitli;
    }

    private static bool Tasinabilir(DosyaKaydi d) => d.Secili && d.Durum is DosyaDurumu.Bekliyor or DosyaDurumu.KuruCalistirma;

    // ---------------------------------------------------------------------------------
    //  TAŞI  (onay → yeniden denetim → IFileOperation → sonuç penceresi)
    // ---------------------------------------------------------------------------------
    private async Task Tasi(bool kuru)
    {
        var secilenler = _tumDosyalar.Where(Tasinabilir).ToList();
        if (secilenler.Count == 0) { Bilgi(kuru ? "Kuru çalıştır" : "Taşı", "Listede işaretli dosya yok. Önce tarayın ve dosya seçin."); return; }

        long boyut = secilenler.Sum(d => d.Boyut);
        if (!kuru && !OnayPenceresi.Sor(this, "Onay",
                $"{Bicim.Sayi(secilenler.Count)} dosya, {Bicim.Mb(boyut)} Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?",
                "Taşımadan hemen önce her dosya yeniden denetlenir: hâlâ var mı, değişti mi, kilitli mi? " +
                "Kilitli dosyalar atlanır ve 'Kilitli dosyalar' sayfasında gösterilir. Kalıcı silme YAPILMAZ; " +
                "dosyalar Geri Dönüşüm Kutusu'ndan geri yüklenebilir.",
                "Evet, taşı")) return;

        IntPtr sahip = Handle;
        CalisiyorAyarla(true, kuru ? "Kuru çalıştırma: denetleniyor, hiçbir dosya taşınmayacak…" : "Taşınıyor…");
        _ozet.Ilerleme.Visible = true; _ozet.Ilerleme.Deger = 0;
        var ilerleme = new Progress<int>(n =>
        {
            _ozet.Ilerleme.Deger = (double)n / secilenler.Count;
            _ozet.Aciklama = $"Denetleniyor ve taşınıyor: {n} / {secilenler.Count}"; _ozet.Yenile();
            GorevCubuguDeger(n, secilenler.Count);
        });
        TasimaRaporu rapor;
        try
        {
            rapor = await Task.Run(() => TasimaIslemi.Calistir(secilenler, _beyazListe, kuru, sahip, ilerleme));
        }
        finally
        {
            CalisiyorAyarla(false, "");
            _ozet.Ilerleme.Visible = false;
            GorevCubuguBitti();
        }

        _liste.Yenile();
        OzetiGuncelle();
        UstSeridiGuncelle();
        OlcumGoster(kuru ? "Kuru çalıştırma" : "Taşıma", rapor.Olcum, rapor.Istenen);
        _ozet.Aciklama = $"{(kuru ? "Kuru çalıştırma" : "Taşıma")} bitti: {rapor.Tasinan} dosya" + (kuru ? " taşınacaktı (hiçbiri taşınmadı)." : " Geri Dönüşüm Kutusu'nda.") +
                         (rapor.Kilitli > 0 ? $" Kilitli: {rapor.Kilitli} (atlandı)." : "");
        _ozet.Yenile();
        if (!kuru && rapor.Tasinan > 0) _adimlar.Aktif = 4;
        using (var f = new TasimaSonucFormu(rapor)) f.ShowDialog(this);
        UstSeridiGuncelle();

        if (rapor.Kilitli > 0 && !kuru &&
            MessageBox.Show(this, $"{rapor.Kilitli} dosya başka bir process tarafından açık tutulduğu için taşınamadı.\n'Kilitli dosyalar' sayfasında tutan process'leri göstereyim mi?",
                "Kilitli dosyalar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            SayfaGoster(_kilitSayfasi);
            await KilitlileriSorgula();
        }
    }

    // ---------------------------------------------------------------------------------
    //  DEMO
    // ---------------------------------------------------------------------------------
    private async Task DemoOlustur()
    {
        CalisiyorAyarla(true, "Demo dosyaları oluşturuluyor…");
        List<string> rapor;
        try { rapor = await Task.Run(() => DemoUretici.Olustur()); }
        finally { CalisiyorAyarla(false, ""); }
        Gunlukci.Yaz("Demo verisi oluşturuldu: " + DemoUretici.DemoKlasoru);
        _ozet.Aciklama = "Demo hazır: " + CalismaModu.Goster(DemoUretici.DemoKlasoru); _ozet.Yenile();
        Bilgi("Demo verisi", string.Join("\n", rapor) + "\n\nŞimdi 'Kilit tutucuyu başlat' ve ardından 'Tara'.");
    }

    /// <summary>Canlı demo güvenliği: yalnız demo klasöründeki dosyalar seçili kalır, liste onlara süzülür.</summary>
    private void YalnizDemoyuSec()
    {
        if (_tumDosyalar.Count == 0) { Bilgi("Demo", "Önce 'Tara' ile tarama yapın."); return; }
        foreach (var d in _tumDosyalar)
            // Kuru çalıştırmadan sonra dosyalar "KuruCalistirma" durumundadır ve hâlâ taşınabilir (bkz. Tasinabilir).
            d.Secili = d.Durum is (DosyaDurumu.Bekliyor or DosyaDurumu.KuruCalistirma) && BeyazListe.AltindaMi(d.Klasor, DemoUretici.DemoKlasoru);
        _kategoriSuzgeci = null;
        _gorunum = ListeGorunumu.Tumu;
        _arama.Kutu.Text = "DiskTemizleyici_Demo";   // arama kutusu listeyi süzer (300 ms sonra)
        ListeyiSuz();
    }

    private void KilitTutucuyuBaslat()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "KilitTutucu.exe");
        if (!File.Exists(exe)) { Bilgi("Kilit tutucu", "KilitTutucu.exe bulunamadı:\n" + exe); return; }
        var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        Gunlukci.Yaz($"KilitTutucu başlatıldı, PID {p?.Id}");
        _ozet.Aciklama = $"KilitTutucu açıldı (PID {p?.Id}). Konsol penceresinde Enter'a basınca kilit bırakılır.";
        _ozet.Yenile();
    }
}

internal static class KontrolUzantilari
{
    /// <summary>Nesne üzerinde bir ayar yapıp nesnenin kendisini döndürür (zincirleme kurulum için).</summary>
    public static T Also<T>(this T nesne, Action<T> ayar) { ayar(nesne); return nesne; }
}
