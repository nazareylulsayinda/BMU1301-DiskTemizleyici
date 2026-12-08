// =====================================================================================
//  AnaForm.Temizlik.cs — ÇEKİRDEK: Tara → önizle → onayla → Geri Dönüşüm Kutusu'na taşı.
// -------------------------------------------------------------------------------------
//  Sol panel : kategori onay kutuları (UAC kalkanı = yönetici gerekir), seçenekler, Tara/İptal.
//  Orta      : sanal dosya listesi (57.000+ satırda donmaz), arama kutusu.
//  Alt       : seçim özeti ve işlem düğmeleri.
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
    // --- Durum (state) ---
    private readonly List<Kategori> _kategoriler = KategoriTanimlari.Hepsi();
    private BeyazListe _beyazListe = null!;
    private TaramaSonucu? _sonTarama;
    private List<DosyaKaydi> _tumDosyalar = new();
    private string? _kategoriSuzgeci;     // null = tümü
    private CancellationTokenSource? _iptal;

    // --- Kontroller ---
    private DosyaListesi _liste = null!;
    private readonly Dictionary<string, CheckBox> _kategoriKutulari = new();
    private readonly Dictionary<string, LinkLabel> _kategoriOzetleri = new();
    private NumericUpDown _yasSaat = null!;
    private CheckBox _kuruCalistirma = null!, _diskAlaniOlc = null!;
    private Button _taraDugme = null!, _iptalDugme = null!, _tasiDugme = null!;
    private ProgressBar _ilerleme = null!;
    private Label _durumEtiketi = null!, _ozetEtiketi = null!, _suzgecEtiketi = null!;
    private TextBox _arama = null!;

    private TabPage TemizlikSekmesi()
    {
        _beyazListe = BeyazListe.KategorilerdenOlustur(_kategoriler);
        var sekme = Sekme("  Temizlik  ");

        // ===== SOL PANEL =====
        var sol = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 310, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Tema.Kart, Padding = new Padding(14, 10, 10, 10) };
        sol.Controls.Add(Tema.Etiket("1 · Ne taranacak?", Tema.Bolum));
        foreach (var k in _kategoriler)
        {
            bool erisilebilir = !k.YoneticiGerekir || _yetki.Yonetici;
            var kutu = new CheckBox
            {
                Text = k.Ad,
                Checked = erisilebilir, Enabled = erisilebilir, AutoSize = true, Font = Tema.Normal, Margin = new Padding(3, 4, 3, 0),
            };
            if (k.YoneticiGerekir)
            {
                // Yönetici gerektiren kategori: UAC kalkanı (Windows'un standart "yönetici gerekir" işareti)
                kutu.Image = Tema.Kalkan;
                kutu.TextImageRelation = TextImageRelation.TextBeforeImage;
                kutu.ImageAlign = ContentAlignment.MiddleRight;
            }
            new ToolTip().SetToolTip(kutu, k.Aciklama + (k.YoneticiGerekir ? "\nYönetici gerekir (ACL standart kullanıcıya izin vermez)." : "") +
                                           "\n" + string.Join("\n", k.Kokler.Select(r => r.Klasor + "\\" + r.Desen)));
            _kategoriKutulari[k.Kimlik] = kutu;
            sol.Controls.Add(kutu);

            var ozet = new LinkLabel { Text = k.Kokler.Count == 0 ? "bu bilgisayarda yok" : "henüz taranmadı", AutoSize = true, Font = Tema.Kucuk, LinkColor = Tema.Vurgu, Margin = new Padding(22, 0, 3, 2), Tag = k.Kimlik };
            ozet.LinkClicked += (_, _) => { _kategoriSuzgeci = (string)ozet.Tag!; ListeyiSuz(); };
            _kategoriOzetleri[k.Kimlik] = ozet;
            sol.Controls.Add(ozet);
        }

        sol.Controls.Add(Tema.Etiket("2 · Seçenekler", Tema.Bolum));
        var yasSatir = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
        yasSatir.Controls.Add(Tema.Etiket("Son"));
        _yasSaat = new NumericUpDown { Minimum = 0, Maximum = 24 * 365, Value = 24, Width = 64, Margin = new Padding(3, 3, 3, 3) };
        yasSatir.Controls.Add(_yasSaat);
        yasSatir.Controls.Add(Tema.Etiket("saatte değişenler işaretsiz"));
        sol.Controls.Add(yasSatir);
        _kuruCalistirma = new CheckBox { Text = "Kuru çalıştırma (hiçbir dosya taşınmaz)", AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
        _diskAlaniOlc = new CheckBox { Text = "Diskte kaplanan alanı ölç (B4)", Checked = true, AutoSize = true, Margin = new Padding(3, 3, 3, 3) };
        new ToolTip().SetToolTip(_diskAlaniOlc, "Her dosya için CreateFileW + GetFileInformationByHandleEx çağrılır (taramayı yavaşlatır, ama gerçek disk alanını verir).");
        sol.Controls.Add(_kuruCalistirma);
        sol.Controls.Add(_diskAlaniOlc);

        sol.Controls.Add(Tema.Etiket("3 · Demo", Tema.Bolum));
        var demo = Tema.Dugme("Demo verisi oluştur");
        demo.Click += async (_, _) => await DemoOlustur();
        var kilitTutucu = Tema.Dugme("Kilit tutucuyu başlat");
        kilitTutucu.Click += (_, _) => KilitTutucuyuBaslat();
        new ToolTip().SetToolTip(kilitTutucu, "Ayrı ve GÖRÜNÜR bir konsol penceresinde KilitTutucu.exe açılır;\nkilitli_demo.tmp dosyasını FileShare.None ile açık tutar.");
        var demoSatir = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        demoSatir.Controls.Add(demo); demoSatir.Controls.Add(kilitTutucu);
        sol.Controls.Add(demoSatir);
        var yalnizDemo = Tema.Dugme("Yalnız demo dosyalarını seç");
        yalnizDemo.Click += (_, _) => YalnizDemoyuSec();
        new ToolTip().SetToolTip(yalnizDemo, "Canlı demo için güvenli seçim: bütün işaretler kaldırılır,\nyalnız %TEMP%\\DiskTemizleyici_Demo altındaki dosyalar işaretlenir ve listelenir.");
        sol.Controls.Add(yalnizDemo);

        sol.Controls.Add(Tema.Etiket("4 · Tara", Tema.Bolum));
        _taraDugme = Tema.Dugme("  Tara  ", birincil: true);
        _taraDugme.Font = Tema.Bolum;
        _taraDugme.Click += async (_, _) => await Tara();
        _iptalDugme = Tema.Dugme("İptal");
        _iptalDugme.Enabled = false;
        _iptalDugme.Click += (_, _) => _iptal?.Cancel();
        var taraSatir = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        taraSatir.Controls.Add(_taraDugme); taraSatir.Controls.Add(_iptalDugme);
        sol.Controls.Add(taraSatir);
        _ilerleme = new ProgressBar { Width = 270, Height = 10, Style = ProgressBarStyle.Continuous, Margin = new Padding(3, 8, 3, 3) };
        sol.Controls.Add(_ilerleme);
        _durumEtiketi = new Label { AutoSize = true, MaximumSize = new Size(275, 0), ForeColor = Tema.MetinSoluk, Font = Tema.Kucuk, Text = "Hazır. Hiçbir dosya onayınız olmadan taşınmaz." };
        sol.Controls.Add(_durumEtiketi);

        // ===== ORTA: ARAÇ ÇUBUĞU + LİSTE =====
        var ust = new TableLayoutPanel { Dock = DockStyle.Top, Height = 42, ColumnCount = 5, Padding = new Padding(10, 6, 4, 4), BackColor = Tema.Arkaplan };
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ust.Controls.Add(Tema.Etiket("Ara:"), 0, 0);
        _arama = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "dosya adı ya da klasör…", Margin = new Padding(3, 4, 3, 3) };
        var aramaZamanlayici = new System.Windows.Forms.Timer { Interval = 300 };
        aramaZamanlayici.Tick += (_, _) => { aramaZamanlayici.Stop(); ListeyiSuz(); };
        _arama.TextChanged += (_, _) => { aramaZamanlayici.Stop(); aramaZamanlayici.Start(); };
        ust.Controls.Add(_arama, 1, 0);
        _suzgecEtiketi = Tema.Etiket("", Tema.Kalin, Tema.Vurgu);
        ust.Controls.Add(_suzgecEtiketi, 2, 0);
        var hepsi = Tema.Dugme("Tümünü seç"); hepsi.Click += (_, _) => _liste.HepsiniAyarla(true);
        var hicbiri = Tema.Dugme("Hiçbirini seçme"); hicbiri.Click += (_, _) => _liste.HepsiniAyarla(false);
        ust.Controls.Add(hepsi, 3, 0); ust.Controls.Add(hicbiri, 4, 0);

        _liste = new DosyaListesi();
        _liste.SecimDegisti += (_, _) => OzetiGuncelle();
        var listeKarti = KartPanel(_liste);
        listeKarti.Padding = new Padding(1);

        // ===== ALT: ÖZET + DÜĞMELER =====
        // İki satır: üstte seçim özeti, altta düğmeler (dar pencerede de taşmaz).
        var alt = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 1, RowCount = 2, BackColor = Tema.Kart, Padding = new Padding(12, 6, 8, 6) };
        _ozetEtiketi = new Label { AutoSize = true, Font = Tema.Kalin, Text = "Henüz tarama yapılmadı.", Margin = new Padding(3, 4, 3, 2) };
        alt.Controls.Add(_ozetEtiketi, 0, 0);
        var dugmeler = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        _tasiDugme = Tema.Dugme("Taşı → Geri Dönüşüm Kutusu", birincil: true);
        _tasiDugme.Click += async (_, _) => await Tasi();
        var kilitli = Tema.Dugme("Kilitli Dosyalar"); kilitli.Click += (_, _) => { _sekmeler.SelectedTab = _kilitSekmesi; _ = KilitlileriSorgula(); };
        var alan = Tema.Dugme("Alan Analizi"); alan.Click += (_, _) => _sekmeler.SelectedTab = _alanSekmesi;
        var kuyruk = Tema.Dugme("Yeniden Başlatma Kuyruğu"); kuyruk.Click += (_, _) => _sekmeler.SelectedTab = _kuyrukSekmesi;
        var disa = Tema.Dugme("Ölçümleri Dışa Aktar"); disa.Click += (_, _) => OlcumleriDisaAktar();
        var gunluk = Tema.Dugme("Günlük"); gunluk.Click += (_, _) => Process.Start(new ProcessStartInfo(Gunlukci.DosyaYolu) { UseShellExecute = true });
        foreach (var b in new[] { _tasiDugme, kilitli, alan, kuyruk, disa, gunluk }) dugmeler.Controls.Add(b);
        alt.Controls.Add(dugmeler, 0, 1);

        var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 8) };
        orta.Controls.Add(listeKarti);
        orta.Controls.Add(ust);

        sekme.Controls.Add(orta);
        sekme.Controls.Add(alt);
        sekme.Controls.Add(sol);
        return sekme;
    }

    // ---------------------------------------------------------------------------------
    //  TARA  (async: arayüz donmaz; CancellationToken ile iptal edilebilir)
    // ---------------------------------------------------------------------------------
    private async Task Tara()
    {
        var secili = _kategoriler.Where(k => _kategoriKutulari[k.Kimlik].Checked).ToList();
        if (secili.Count == 0) { Bilgi("Tarama", "En az bir kategori seçin."); return; }

        var secenek = new TaramaSecenekleri { YasSaat = (double)_yasSaat.Value, DiskAlaniOlc = _diskAlaniOlc.Checked };
        _iptal = new CancellationTokenSource();
        CalisiyorAyarla(true, "Taranıyor…");
        _ilerleme.Style = ProgressBarStyle.Marquee;

        var ilerleme = new Progress<TaramaIlerleme>(i =>
            _durumEtiketi.Text = $"{Bicim.Sayi(i.DosyaSayisi)} dosya · {Bicim.Boyut(i.ToplamBoyut)}\n{KisaYol(i.SuAnkiKlasor)}");
        var tarayici = new Tarayici(_beyazListe);
        var token = _iptal.Token;
        try
        {
            _sonTarama = await Task.Run(() => tarayici.Tara(secili, secenek, ilerleme, token));
        }
        finally
        {
            _ilerleme.Style = ProgressBarStyle.Continuous;
            CalisiyorAyarla(false, "");
        }

        _tumDosyalar = _sonTarama.Dosyalar;
        _kategoriSuzgeci = null;
        foreach (var k in _kategoriler)
        {
            var o = _kategoriOzetleri[k.Kimlik];
            o.Text = _sonTarama.Kategoriler.TryGetValue(k.Kimlik, out var ko)
                ? $"{Bicim.Sayi(ko.Adet)} dosya · {Bicim.Boyut(ko.Boyut)}" + (ko.Adet > 0 ? "  (göster)" : "")
                : (k.Kokler.Count == 0 ? "bu bilgisayarda yok" : "taranmadı");
        }
        ListeyiSuz();

        var o2 = _sonTarama.Olcum;
        _durumEtiketi.Text = (_sonTarama.IptalEdildi ? "İPTAL EDİLDİ — o ana kadar bulunanlar listede.\n" : "Tarama bitti.\n") +
            $"{Bicim.Sayi(_sonTarama.Dosyalar.Count)} dosya · {Bicim.Boyut(_sonTarama.ToplamBoyut)} · {Bicim.Ondalik(o2.DuvarMs / 1000, 2)} sn\n" +
            $"kernel {Bicim.Ondalik(o2.KernelMs, 0)} ms / user {Bicim.Ondalik(o2.UserMs, 0)} ms · API {Bicim.Sayi(o2.ToplamApi)}\n" +
            $"atlanan: junction {_sonTarama.AtlananReparseKlasor} · bulut {_sonTarama.AtlananBulutDosyasi} · erişimsiz klasör {_sonTarama.ErisimReddedilenKlasor}";
        OlcumGoster("Tarama", o2, _sonTarama.Dosyalar.Count);
        UstSeridiGuncelle();
    }

    private void CalisiyorAyarla(bool calisiyor, string durum)
    {
        _taraDugme.Enabled = !calisiyor;
        _tasiDugme.Enabled = !calisiyor;
        _iptalDugme.Enabled = calisiyor;
        if (durum.Length > 0) _durumEtiketi.Text = durum;
        UseWaitCursor = false;
    }

    private static string KisaYol(string y) => y.Length > 60 ? "…" + y[^58..] : y;

    /// <summary>Kategori süzgeci + arama kutusunu uygular, listeyi yeniler.</summary>
    private void ListeyiSuz()
    {
        string ara = _arama.Text.Trim();
        IEnumerable<DosyaKaydi> q = _tumDosyalar;
        if (_kategoriSuzgeci != null) q = q.Where(d => d.KategoriKimlik == _kategoriSuzgeci);
        if (ara.Length > 0) q = q.Where(d => d.TamYol.Contains(ara, StringComparison.OrdinalIgnoreCase));
        _liste.Yukle(q.ToList());
        _suzgecEtiketi.Text = _kategoriSuzgeci == null ? "" :
            "Süzgeç: " + _kategoriler.First(k => k.Kimlik == _kategoriSuzgeci).Ad + "  (✕ temizlemek için tıklayın)";
        _suzgecEtiketi.Cursor = Cursors.Hand;
        _suzgecEtiketi.Click -= SuzgeciTemizle;
        _suzgecEtiketi.Click += SuzgeciTemizle;
        OzetiGuncelle();
    }

    private void SuzgeciTemizle(object? s, EventArgs e) { _kategoriSuzgeci = null; ListeyiSuz(); }

    private void OzetiGuncelle()
    {
        var secili = _tumDosyalar.Where(Tasinabilir).ToList();
        int kilitli = _tumDosyalar.Count(d => d.Durum == DosyaDurumu.Kilitli);
        int tasindi = _tumDosyalar.Count(d => d.Durum == DosyaDurumu.Tasindi);
        _ozetEtiketi.Text = $"Seçili: {Bicim.Sayi(secili.Count)} dosya · {Bicim.Boyut(secili.Sum(d => d.Boyut))}" +
                            $"   |   Listede: {Bicim.Sayi(_liste.Gorunen.Count)} / {Bicim.Sayi(_tumDosyalar.Count)}" +
                            (tasindi > 0 ? $"   |   Taşındı: {Bicim.Sayi(tasindi)}" : "") +
                            (kilitli > 0 ? $"   |   Kilitli: {kilitli}" : "");
    }

    private static bool Tasinabilir(DosyaKaydi d) => d.Secili && d.Durum is DosyaDurumu.Bekliyor or DosyaDurumu.KuruCalistirma;

    // ---------------------------------------------------------------------------------
    //  TAŞI  (onay → yeniden denetim → IFileOperation → sonuç penceresi)
    // ---------------------------------------------------------------------------------
    private async Task Tasi()
    {
        var secilenler = _tumDosyalar.Where(Tasinabilir).ToList();
        if (secilenler.Count == 0) { Bilgi("Taşı", "Listede işaretli dosya yok. Önce tarayın ve dosya seçin."); return; }

        bool kuru = _kuruCalistirma.Checked;
        long boyut = secilenler.Sum(d => d.Boyut);
        if (!kuru && !OnayPenceresi.Sor(this, "Onay",
                $"{Bicim.Sayi(secilenler.Count)} dosya, {Bicim.Mb(boyut)} Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?",
                "Taşımadan hemen önce her dosya yeniden denetlenir: hâlâ var mı, değişti mi, kilitli mi? " +
                "Kilitli dosyalar atlanır ve 'Kilitli Dosyalar' sekmesinde gösterilir. Kalıcı silme YAPILMAZ; " +
                "dosyalar Geri Dönüşüm Kutusu'ndan geri yüklenebilir.",
                "Evet, taşı")) return;

        IntPtr sahip = Handle;
        CalisiyorAyarla(true, kuru ? "Kuru çalıştırma…" : "Taşınıyor…");
        _ilerleme.Maximum = secilenler.Count; _ilerleme.Value = 0;
        var ilerleme = new Progress<int>(n => { _ilerleme.Value = Math.Min(n, _ilerleme.Maximum); _durumEtiketi.Text = $"Denetleniyor {n}/{secilenler.Count}"; });
        TasimaRaporu rapor;
        try
        {
            rapor = await Task.Run(() => TasimaIslemi.Calistir(secilenler, _beyazListe, kuru, sahip, ilerleme));
        }
        finally { CalisiyorAyarla(false, ""); }

        _liste.Yenile();
        OzetiGuncelle();
        UstSeridiGuncelle();
        OlcumGoster(kuru ? "Kuru çalıştırma" : "Taşıma", rapor.Olcum, rapor.Istenen);
        _durumEtiketi.Text = $"{(kuru ? "Kuru çalıştırma" : "Taşıma")} bitti: {rapor.Tasinan} dosya. Kilitli: {rapor.Kilitli}.";
        using (var f = new TasimaSonucFormu(rapor)) f.ShowDialog(this);
        UstSeridiGuncelle();

        if (rapor.Kilitli > 0 && !kuru &&
            MessageBox.Show(this, $"{rapor.Kilitli} dosya başka bir process tarafından açık tutulduğu için taşınamadı.\nKilitli Dosyalar sekmesinde tutan process'leri göstereyim mi?",
                "Kilitli dosyalar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            _sekmeler.SelectedTab = _kilitSekmesi;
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
        _durumEtiketi.Text = "Demo hazır: " + DemoUretici.DemoKlasoru;
        Bilgi("Demo verisi", string.Join("\n", rapor) + "\n\nŞimdi 'Kilit tutucuyu başlat' ve ardından 'Tara'.");
    }

    /// <summary>Canlı demo güvenliği: yalnız demo klasöründeki dosyalar seçili kalır, liste onlara süzülür.</summary>
    private void YalnizDemoyuSec()
    {
        if (_tumDosyalar.Count == 0) { Bilgi("Demo", "Önce 'Tara' ile tarama yapın."); return; }
        foreach (var d in _tumDosyalar)
            d.Secili = d.Durum == DosyaDurumu.Bekliyor && BeyazListe.AltindaMi(d.Klasor, DemoUretici.DemoKlasoru);
        _kategoriSuzgeci = null;
        _arama.Text = "DiskTemizleyici_Demo";   // arama kutusu listeyi süzer (300 ms sonra)
        ListeyiSuz();
    }

    private void KilitTutucuyuBaslat()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "KilitTutucu.exe");
        if (!File.Exists(exe)) { Bilgi("Kilit tutucu", "KilitTutucu.exe bulunamadı:\n" + exe); return; }
        var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        Gunlukci.Yaz($"KilitTutucu başlatıldı, PID {p?.Id}");
        _durumEtiketi.Text = $"KilitTutucu açıldı (PID {p?.Id}). Konsol penceresinde Enter'a basınca kilit bırakılır.";
    }
}
