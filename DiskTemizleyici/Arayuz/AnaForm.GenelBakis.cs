// =====================================================================================
//  AnaForm.GenelBakis.cs — Açılışta görünen "Genel bakış" sayfası.
// -------------------------------------------------------------------------------------
//  Tek bakışta: C: sürücüsünün doluluğu, Geri Dönüşüm Kutusu, yeniden başlatma kuyruğu ve
//  son taramanın özeti. Her değer sayfa her açıldığında GERÇEKTEN yeniden okunur:
//    GetDiskFreeSpaceExW        → boş / toplam alan
//    GetDiskFreeSpaceW          → küme (cluster) boyutu
//    SHQueryRecycleBinW         → kutudaki boyut ve öğe sayısı
//    PendingFileRenameOperations→ kuyruk girdileri (YALNIZ OKUNUR, hiçbirine dokunulmaz)
//  Son tarama yoksa sayfa bunu açıkça söyler; tahmini ya da örnek değer gösterilmez.
// =====================================================================================

using DiskTemizleyici.Alan;
using DiskTemizleyici.Kilit;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private Sayfa _genelSayfa = null!;
    private IstatistikKarti _gbBos = null!, _gbKutu = null!, _gbKuyruk = null!, _gbTarama = null!;
    private DiskHalkasi _gbDisk = null!;
    private CubukGrafik _gbKategoriler = null!;

    private Sayfa GenelBakisSayfasi()
    {
        var sayfa = new Sayfa("Genel bakış", "Genel bakış", "Bu bilgisayardaki disk ve temizlik durumu — değerler şu an ölçüldü.",
            "Sayfa her açıldığında değerler yeniden okunur: boş/toplam alan GetDiskFreeSpaceExW, küme boyutu GetDiskFreeSpaceW, " +
            "Geri Dönüşüm Kutusu SHQueryRecycleBinW, yeniden başlatma kuyruğu HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager " +
            "\\PendingFileRenameOperations (yalnız okunur). Tahmini ya da örnek değer yoktur.");

        var yenile = new ModernDugme("Yenile", Tema.Simge.Yenile, DugmeTuru.Ikincil, null) { Margin = Tema.O(0, 0, 8, 0) };
        yenile.Click += (_, _) => { GenelBakisiGuncelle(); Bilgi("Genel bakış", "Değerler yeniden okundu.", BildirimTuru.Basari); };
        var tara = new ModernDugme("Taramayı başlat", Tema.Simge.Ara, DugmeTuru.Ana, null) { Margin = new Padding(0) };
        tara.Click += async (_, _) => { SayfaGoster(_temizlikSayfasi); await Tara(); };
        sayfa.SagAlan.Controls.Add(yenile);
        sayfa.SagAlan.Controls.Add(tara);

        _gbBos = new IstatistikKarti("C: boş alan", Tema.Simge.Disk, Tema.Vurgu);
        _gbKutu = new IstatistikKarti("Geri Dönüşüm Kutusu", Tema.Simge.Cop, Tema.Mavi);
        _gbKuyruk = new IstatistikKarti("Yeniden başlatma", Tema.Simge.Geri, Tema.Mor);
        _gbTarama = new IstatistikKarti("Son tarama", Tema.Simge.Ara, Tema.Turuncu);

        // Sol: disk halkası
        _gbDisk = new DiskHalkasi();
        var diskKarti = KartPanel(_gbDisk, "C: sürücüsü");

        // Sağ üst: hızlı işlemler (2×2)
        var izgara = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, BackColor = Tema.Kart, Margin = new Padding(0) };
        izgara.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); izgara.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); izgara.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        void Islem(int i, string simge, string baslik, string aciklama, Color renk, Action tik)
        {
            var h = new HizliIslem(simge, baslik, aciklama, renk) { Dock = DockStyle.Fill, Margin = Tema.O(i % 2 == 0 ? 0 : 5, i < 2 ? 0 : 5, i % 2 == 0 ? 5 : 0, i < 2 ? 5 : 0) };
            h.Click += (_, _) => tik();
            izgara.Controls.Add(h, i % 2, i / 2);
        }
        Islem(0, Tema.Simge.Cop, "Tara ve temizle", "Geçici dosyaları bul, önizle, kutuya taşı", Tema.Vurgu, () => SayfaGoster(_temizlikSayfasi));
        Islem(1, Tema.Simge.Kilit, "Kilitli dosyalar", "Dosyayı hangi process tutuyor?", Tema.Turuncu, () => SayfaGoster(_kilitSayfasi));
        Islem(2, Tema.Simge.Geri, "Yeniden başlatma kuyruğu", "Açılışta silinecek dosyalar", Tema.Mor, () => SayfaGoster(_kuyrukSayfasi));
        Islem(3, Tema.Simge.Disk, "Alan analizi", "Mantıksal boyut ↔ diskte kaplanan", Tema.Mavi, () => SayfaGoster(_alanSayfasi));
        var islemKarti = KartPanel(izgara, "Hızlı işlemler");

        // Sağ alt: son taramadaki kategoriler
        _gbKategoriler = new CubukGrafik { BosMesaj = "Henüz tarama yapılmadı. 'Taramayı başlat' ile başlayın." };
        var kategoriKarti = KartPanel(_gbKategoriler, "Son taramada bulunanlar (kategoriye göre)");

        var sag = Bol(islemKarti, kategoriKarti, yanYana: false, yuzdeA: 46);
        var alt = Bol(diskKarti, sag, yanYana: true, yuzdeA: 38);
        sayfa.Govde.Controls.Add(alt);
        sayfa.Govde.Controls.Add(Bosluk());
        sayfa.Govde.Controls.Add(KartSirasi(_gbBos, _gbKutu, _gbKuyruk, _gbTarama));
        sayfa.Govde.Controls.Add(Bosluk());
        sayfa.Govde.Controls.Add(GenelModNotuOlustur());   // en üstte: hangi moddayız (bkz. AnaForm.Mod.cs)

        sayfa.Gosterildi = GenelBakisiGuncelle;
        return sayfa;
    }

    /// <summary>Genel bakıştaki bütün değerleri yeniden okur.</summary>
    private void GenelBakisiGuncelle()
    {
        if (_gbBos == null) return;
        long bos = KutuBilgisi.BosAlan(), toplam = KutuBilgisi.ToplamAlan();
        _gbBos.Deger = bos < 0 ? "okunamadı" : Bicim.Boyut(bos);
        _gbBos.Alt = toplam > 0 ? $"toplam {Bicim.Boyut(toplam)} · %{100.0 * (toplam - bos) / toplam:0} dolu" : "";

        var (kb, ka) = KutuBilgisi.Kutu();
        _gbKutu.Deger = kb < 0 ? "okunamadı" : Bicim.Boyut(kb);
        _gbKutu.Alt = kb < 0 ? "" : $"{Bicim.Sayi(ka)} öğe";

        try
        {
            var g = BeklemeKuyrugu.Oku();
            int bizim = g.Count(x => x.BuAracEkledi);
            _gbKuyruk.Deger = $"{g.Count} girdi";
            _gbKuyruk.Alt = bizim == 0 ? "hiçbiri bu aracın değil" : $"{bizim} tanesi bu aracın";
        }
        catch { _gbKuyruk.Deger = "okunamadı"; _gbKuyruk.Alt = ""; }

        if (_sonTarama == null)
        {
            _gbTarama.Deger = "—";
            _gbTarama.Alt = "henüz tarama yapılmadı";
            _gbKategoriler.Ayarla("", "", Array.Empty<CubukGrafik.Cubuk>());
        }
        else
        {
            _gbTarama.Deger = Bicim.Boyut(_sonTarama.ToplamBoyut);
            _gbTarama.Alt = $"{Bicim.Sayi(_sonTarama.Dosyalar.Count)} dosya · {Bicim.Ondalik(_sonTarama.Olcum.DuvarMs, 0)} ms";
            var renkler = _kategoriler.Select((k, i) => (k.Kimlik, Renk: Tema.KategoriRenkleri[i % Tema.KategoriRenkleri.Length])).ToDictionary(x => x.Kimlik, x => x.Renk);
            _gbKategoriler.Ayarla("", "MB", _sonTarama.Kategoriler.Values.Where(k => k.Adet > 0).OrderByDescending(k => k.Boyut).Take(6)
                .Select(k => new CubukGrafik.Cubuk(k.Ad, k.Boyut / 1048576.0, 0, renkler.GetValueOrDefault(k.Kimlik, Tema.Vurgu),
                    $"{Bicim.Boyut(k.Boyut)} · {Bicim.Sayi(k.Adet)} dosya")));
        }

        string fs = "?", kume = "?";
        try { fs = new DriveInfo("C").DriveFormat; kume = Bicim.Boyut(AlanAnalizcisi.KumeBoyutu(@"C:\")); } catch { /* okunamazsa "?" */ }
        _gbDisk.Ayarla(toplam, bos, kb, fs, kume);
    }
}

// =====================================================================================
//  DiskHalkasi: C: sürücüsünün dolu/boş oranı (halka) + açıklama satırları.
// =====================================================================================
public sealed class DiskHalkasi : CizilenKontrol
{
    private long _toplam = -1, _bos, _kutu;
    private string _fs = "", _kume = "";
    private float _canli;   // halkanın animasyonlu doluluk oranı

    public void Ayarla(long toplam, long bos, long kutu, string fs, string kume)
    {
        _toplam = toplam; _bos = bos; _kutu = kutu; _fs = fs; _kume = kume;
        float hedef = toplam > 0 ? (float)(1 - (double)bos / toplam) : 0;
        float bas = _canli;
        Animasyon.Baslat(650, o => { _canli = bas + (hedef - bas) * o; Invalidate(); });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (_toplam <= 0) { Ciz.Yazi(g, "Okunuyor…", Tema.Normal, Tema.MetinSilik, ClientRectangle, TextFormatFlags.HorizontalCenter); return; }

        // Halka: üstte ortada
        int cap = Math.Min(Width - Tema.O(40), Math.Max(Tema.O(90), Height - Tema.O(150)));
        cap = Math.Min(cap, Tema.O(190));
        var r = new RectangleF((Width - cap) / 2f, Tema.O(6), cap, cap);
        float kalin = Tema.Of(16);
        var ic = RectangleF.Inflate(r, -kalin / 2, -kalin / 2);
        Color renk = _canli > 0.9f ? Tema.Kirmizi : _canli > 0.75f ? Tema.Turuncu : Tema.Vurgu;
        using (var p = new Pen(Tema.CizgiAcik, kalin)) g.DrawEllipse(p, ic);
        using (var p = new Pen(renk, kalin) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            if (_canli > 0.005f) g.DrawArc(p, ic, -90, 360 * _canli);
        Ciz.Yazi(g, $"%{_canli * 100:0}", Tema.DevSayi, Tema.MetinKoyu, new Rectangle((int)r.X, (int)(r.Y + r.Height / 2 - Tema.O(26)), (int)r.Width, Tema.O(36)), TextFormatFlags.HorizontalCenter);
        Ciz.Yazi(g, "dolu", Tema.Kucuk, Tema.MetinSoluk, new Rectangle((int)r.X, (int)(r.Y + r.Height / 2 + Tema.O(10)), (int)r.Width, Tema.O(18)), TextFormatFlags.HorizontalCenter);

        // Açıklama satırları
        int y = (int)r.Bottom + Tema.O(14), satir = Tema.O(24);
        void Satir(Color? nokta, string ad, string deger)
        {
            int x = 0;
            if (nokta is { } n) { Ciz.YuvarlakKutu(g, new RectangleF(x, y + satir / 2f - Tema.Of(4), Tema.Of(8), Tema.Of(8)), Tema.Of(4), n); x += Tema.O(16); }
            Ciz.Yazi(g, ad, Tema.Normal, Tema.MetinSoluk, new Rectangle(x, y, Width / 2, satir));
            Ciz.Yazi(g, deger, Tema.Kalin, Tema.MetinKoyu, new Rectangle(Width / 2, y, Width / 2, satir), TextFormatFlags.Right);
            y += satir;
        }
        Satir(renk, "Dolu", Bicim.Boyut(_toplam - _bos));
        Satir(Tema.CizgiAcik, "Boş", Bicim.Boyut(_bos));
        Satir(null, "Toplam", Bicim.Boyut(_toplam));
        Satir(null, "Dosya sistemi · küme", $"{_fs} · {_kume}");
        if (_kutu >= 0) Satir(null, "Geri Dönüşüm Kutusu", Bicim.Boyut(_kutu));
    }
}

// =====================================================================================
//  HizliIslem: simgeli büyük kutucuk (genel bakıştaki kısayollar).
// =====================================================================================
public sealed class HizliIslem : CizilenKontrol
{
    private readonly string _simge, _baslik, _aciklama;
    private Color _renk;
    private float _ustunde;    // 0..1 animasyonlu
    private bool _fareUstunde;
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };

    public HizliIslem(string simge, string baslik, string aciklama, Color renk)
    {
        _simge = simge; _baslik = baslik; _aciklama = aciklama; _renk = renk;
        Cursor = Cursors.Hand;
        _anim.Tick += (_, _) =>
        {
            float hedef = _fareUstunde ? 1 : 0;
            _ustunde += Math.Sign(hedef - _ustunde) * 0.16f;
            if (Math.Abs(hedef - _ustunde) < 0.16f) { _ustunde = hedef; _anim.Stop(); }
            Invalidate();
        };
    }

    protected override void OnMouseEnter(EventArgs e) { _fareUstunde = true; _anim.Start(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _fareUstunde = false; _anim.Start(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Ciz.YuvarlakKutu(g, r, Tema.Of(10), Tema.Karisim(Tema.Zemin2, Tema.Acik(_renk, 0.9f), _ustunde),
            Tema.Karisim(Tema.Cizgi, Tema.Acik(_renk, 0.55f), _ustunde));
        // Yatay düzen: solda renkli karo, ortada başlık + açıklama, sağda ok
        int p = Tema.O(14), k = Tema.O(38);
        var karo = new Rectangle(p, (Height - k) / 2, k, k);
        Ciz.YuvarlakKutu(g, karo, Tema.Of(10), Tema.Acik(_renk, 0.82f));
        Ciz.Simge(g, _simge, 12f, _renk, karo);
        int x = karo.Right + Tema.O(12), gen = Width - x - Tema.O(36), orta = Height / 2;
        Ciz.Yazi(g, _baslik, Tema.Kalin, Tema.MetinKoyu, new Rectangle(x, orta - Tema.O(21), gen, Tema.O(21)));
        Ciz.Yazi(g, _aciklama, Tema.Kucuk, Tema.MetinSoluk, new Rectangle(x, orta + Tema.O(1), gen, Tema.O(18)));
        // Sağda ok: fare gelince hafif sağa kayar
        Ciz.Simge(g, Tema.Simge.Ok, 8f, Tema.Karisim(Tema.MetinSilik, _renk, _ustunde),
            new Rectangle(Width - Tema.O(32) + (int)(Tema.O(4) * _ustunde), orta - Tema.O(10), Tema.O(20), Tema.O(20)));
    }

    protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }
}
