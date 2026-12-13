// =====================================================================================
//  AnaForm.cs — Ana pencere: kendi başlık çubuğu + sol menü + sayfalar.
// -------------------------------------------------------------------------------------
//  Pencere düzeni:
//    ┌──────────────┬───────────────────────────────────────────────┐
//    │ logo / ad    │ Disk Temizleyici › Temizlik          –  □  ✕  │  ← BaslikCubugu
//    │ TEMİZLİK     ├───────────────────────────────────────────────┤
//    │  Temizlik    │  Sayfa başlığı                  [işlemler]    │
//    │  Kilitli  ①  │  açıklama                                     │
//    │  Kuyruk      │                                               │
//    │ ANALİZ       │      (sayfanın içeriği)                       │
//    │  Alan        │                                               │
//    │  Ölçümler    │                                               │
//    │  Hakkında    │                                               │
//    │ [sistem kartı]│                                              │
//    └──────────────┴───────────────────────────────────────────────┘
//
//  Dosyalar (partial class — her sayfa ayrı dosyada):
//    AnaForm.cs           → pencere iskeleti, menü, başlık çubuğu, sistem kartı, tema, animasyonlar
//    AnaForm.GenelBakis.cs→ açılış sayfası: disk, kutu, kuyruk, son tarama özeti
//    AnaForm.Temizlik.cs  → tara → önizle → onayla → kutuya taşı (ÇEKİRDEK)
//    AnaForm.Kilit.cs     → kilitli dosyalar, Restart Manager, yeniden başlatmada sil (B1–B3)
//    AnaForm.Kuyruk.cs    → PendingFileRenameOperations görüntüleyici (B3)
//    AnaForm.Alan.cs      → mantıksal boyut vs diskte kaplanan (B4)
//    AnaForm.Olcum.cs     → kernel/user süresi, bağlam değişimi, API sayaçları, karşılaştırma (C1, C2)
//    AnaForm.Hakkinda.cs  → güvenlik ilkeleri, registry temizliği neden yok (B5), izin modeli (C3)
//
//  Uzun işler (tarama, taşıma, analiz) Task.Run ile ARKA PLANDA çalışır; arayüz thread'i
//  serbest kalır, pencere donmaz. İptal için CancellationToken kullanılır.
// =====================================================================================

using System.Diagnostics;
using System.Runtime.InteropServices;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm : Form
{
    private readonly YetkiBilgisi _yetki = YetkiBilgisi.Oku();
    private readonly Panel _icerik = new() { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan };
    private readonly BaslikCubugu _baslikCubugu = new();
    private readonly Dictionary<Sayfa, MenuOgesi> _menu = new();
    private readonly SistemKarti _sistemKarti = new();
    private readonly ToolTip _sistemKartiIpucu = new();
    private PencereDugmesi _buyutDugmesi = null!;
    private Sayfa? _aktifSayfa;

    // Sayfalar (başka sayfalardan geçiş için alan olarak tutulur)
    private Sayfa _temizlikSayfasi = null!, _kilitSayfasi = null!, _kuyrukSayfasi = null!, _alanSayfasi = null!, _olcumSayfasi = null!, _hakkindaSayfasi = null!;
    private MenuOgesi _kilitMenu = null!;

    public AnaForm()
    {
        Text = "Disk Temizleyici" + (_yetki.Yonetici ? " (Yönetici)" : "");
        AutoScaleMode = AutoScaleMode.None;      // ölçekleme Tema.O() ile elle yapılır
        Font = Tema.Normal;
        BackColor = Tema.Arkaplan;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = UygulamaSimgesi.Al();
        // Pencere ekranı kaplamaz: çalışma alanının ~%82'si kadar açılır, etrafında masaüstü görünür.
        // (Büyüt düğmesi, çift tık ya da Aero Snap ile tam ekran yapılabilir.)
        var ekran = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1600, 900);
        MinimumSize = new Size(Math.Min(Tema.O(980), ekran.Width), Math.Min(Tema.O(640), ekran.Height));
        Size = new Size(Math.Max(MinimumSize.Width, Math.Min(Tema.O(1280), (int)(ekran.Width * 0.82))),
                        Math.Max(MinimumSize.Height, Math.Min(Tema.O(780), (int)(ekran.Height * 0.84))));
        DoubleBuffered = true;
        Opacity = 0;    // açılış animasyonu: OnShown'da yumuşakça belirir

        // ---- Sağ taraf: başlık çubuğu + sayfa alanı ----
        _baslikCubugu.Controls.Add(ModAnahtariOlustur());   // [Demo | Bu bilgisayar] — önce eklenen, pencere düğmelerinin solunda durur
        foreach (var islem in new[] { PencereIslemi.Tema, PencereIslemi.Kucult, PencereIslemi.Buyut, PencereIslemi.Kapat })   // Dock=Right: son eklenen en sağda
        {
            var d = new PencereDugmesi(islem);
            if (islem == PencereIslemi.Buyut) _buyutDugmesi = d;
            if (islem == PencereIslemi.Tema) _temaDugmesi = d;
            _baslikCubugu.Controls.Add(d);
        }
        _temaIpucu.SetToolTip(_temaDugmesi, Tema.Karanlik ? "Açık temaya geç" : "Karanlık temaya geç");
        var sag = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan };
        sag.Controls.Add(_icerik);
        sag.Controls.Add(_baslikCubugu);

        // ---- Sayfalar ----
        _genelSayfa = GenelBakisSayfasi();
        _temizlikSayfasi = TemizlikSayfasi();
        _kilitSayfasi = KilitSayfasi();
        _kuyrukSayfasi = KuyrukSayfasi();
        _alanSayfasi = AlanSayfasi();
        _olcumSayfasi = OlcumSayfasi();
        var hakkinda = _hakkindaSayfasi = HakkindaSayfasi();

        // ---- Sol menü ----
        var menu = new Panel { Dock = DockStyle.Left, Width = Tema.O(240), BackColor = Tema.Menu, Padding = Tema.O(0, 0, 0, 0) };
        var ogeler = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Tema.Menu, Padding = Tema.O(0, 4, 0, 0) };
        void Bolum(string ad) => ogeler.Controls.Add(new Label
        {
            Text = ad, Font = Tema.KucukKalin, ForeColor = Tema.MenuBolum, AutoSize = false,
            Size = new Size(Tema.O(240), Tema.O(34)), TextAlign = ContentAlignment.BottomLeft, Padding = Tema.O(26, 0, 0, 6), Margin = new Padding(0),
        });
        MenuOgesi Oge(Sayfa s, string simge)
        {
            var o = new MenuOgesi(s.Ad, simge) { Width = Tema.O(240) };
            o.Click += (_, _) => SayfaGoster(s);
            _menu[s] = o;
            ogeler.Controls.Add(o);
            return o;
        }
        Bolum("GENEL");
        Oge(_genelSayfa, Tema.Simge.Ev);
        Bolum("TEMİZLİK");
        Oge(_temizlikSayfasi, Tema.Simge.Cop);
        _kilitMenu = Oge(_kilitSayfasi, Tema.Simge.Kilit);
        Oge(_kuyrukSayfasi, Tema.Simge.Yenile);
        Bolum("ANALİZ");
        Oge(_alanSayfasi, Tema.Simge.Disk);
        Oge(_olcumSayfasi, Tema.Simge.Grafik);
        Oge(hakkinda, Tema.Simge.Bilgi);

        var kartKabi = new Panel { Dock = DockStyle.Bottom, Height = Tema.O(166 + 18), Padding = Tema.O(14, 0, 14, 18), BackColor = Tema.Menu };
        kartKabi.Controls.Add(_sistemKarti);
        _sistemKarti.Dugme.Click += (_, _) => YoneticiOlarakYenidenBaslat();
        _sistemKarti.Dugme.Enabled = !_yetki.Yonetici;
        if (_yetki.Yonetici) _sistemKarti.Dugme.Text = "Yönetici olarak çalışıyor";
        new ToolTip().SetToolTip(_sistemKarti.Dugme, "UAC onay penceresi açılır (Verb = \"runas\"). Onay verilirse program High bütünlük düzeyinde yeniden açılır.");

        menu.Controls.Add(ogeler);
        menu.Controls.Add(kartKabi);
        menu.Controls.Add(new MenuBasligi());

        foreach (var s in new[] { _genelSayfa, _temizlikSayfasi, _kilitSayfasi, _kuyrukSayfasi, _alanSayfasi, _olcumSayfasi, hakkinda })
        {
            s.Visible = false;
            _icerik.Controls.Add(s);
        }

        Controls.Add(sag);
        Controls.Add(menu);
        ModGorunumunuUygula();
        SayfaGoster(_genelSayfa);
        Shown += (_, _) => { UstSeridiGuncelle(); AcilisAnimasyonu(); };
    }

    /// <summary>Açılış: pencere 18 px aşağıdan yukarı kayarak ve saydamdan opağa geçerek belirir (~300 ms).</summary>
    private void AcilisAnimasyonu()
    {
        int hedefY = Top;
        Top = hedefY + Tema.O(18);
        Animasyon.Baslat(320, o =>
        {
            Opacity = Math.Min(1.0, o * 1.15);
            Top = hedefY + (int)Math.Round(Tema.O(18) * (1 - o));
        }, () => { Opacity = 1; Top = hedefY; });
    }

    // ---------------------------------------------------------------------------------
    //  Açık ↔ karanlık tema (başlık çubuğundaki ay/güneş düğmesi)
    // ---------------------------------------------------------------------------------
    private PencereDugmesi _temaDugmesi = null!;
    private readonly ToolTip _temaIpucu = new();

    /// <summary>Temayı değiştirir: eski görüntü perde olarak kalır, altta renkler çevrilir, perde solar.</summary>
    public void TemaDegistir()
    {
        var perde = GecisPerdesi.Ort(this);
        var eski = Tema.P;
        Tema.Karanlik = !Tema.Karanlik;
        TemaGecisi.Uygula(this, eski, Tema.P);
        foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f != this && f is not GecisPerdesi).ToList())
            TemaGecisi.Uygula(f, eski, Tema.P);   // açık bildirim ve pencereler de yeni temaya geçsin
        HakkindaMetniniYaz();
        GorunumApi.PencereTemasi(Handle, Tema.Karanlik, Tema.Karanlik ? Tema.MenuCizgi : Tema.Cizgi);
        _temaIpucu.SetToolTip(_temaDugmesi, Tema.Karanlik ? "Açık temaya geç" : "Karanlık temaya geç");
        Ayarlar.Kaydet();
        Update();
        perde?.Kaldir(320);
        Gunlukci.Yaz("Tema: " + (Tema.Karanlik ? "karanlık" : "açık"));
    }

    // ---------------------------------------------------------------------------------
    //  Sayfa geçişi
    // ---------------------------------------------------------------------------------
    private void SayfaGoster(Sayfa s)
    {
        if (_aktifSayfa == s) return;
        // Eski sayfanın görüntüsü perde olarak kalır ve yenisinin üstünde solar (bkz. GecisPerdesi.cs)
        var perde = _aktifSayfa != null ? GecisPerdesi.Ort(_icerik) : null;
        _icerik.SuspendLayout();
        s.Visible = true;          // önce yenisi görünür olsun (titreme olmasın)
        s.BringToFront();
        if (_aktifSayfa != null) _aktifSayfa.Visible = false;
        _icerik.ResumeLayout();
        _aktifSayfa = s;
        foreach (var (sayfa, oge) in _menu) oge.Secili = sayfa == s;
        _baslikCubugu.Konum = s.Ad;
        if (perde != null) { _icerik.Update(); perde.Kaldir(180); }
    }

    /// <summary>Sol alttaki sistem kartındaki değerleri yeniden ölçer (işlemlerden sonra çağrılır).</summary>
    private void UstSeridiGuncelle()
    {
        _sistemKarti.Rol = _yetki.RolAdi;
        _sistemKarti.Yonetici = _yetki.Yonetici;
        _sistemKarti.Ayrinti = _yetki.ButunlukAdi + " · " + _yetki.YukseltmeTuruAdi.Split(' ')[0];
        long bos = KutuBilgisi.BosAlan(), toplam = KutuBilgisi.ToplamAlan();
        _sistemKarti.BosAlanMetni = bos < 0 ? "okunamadı" : Bicim.Boyut(bos) + " boş";
        _sistemKarti.Doluluk = toplam > 0 ? 1 - (double)bos / toplam : 0;
        var (kb, ka) = KutuBilgisi.Kutu();
        _sistemKarti.KutuMetni = kb < 0 ? "okunamadı" : Bicim.Boyut(kb);
        _sistemKartiIpucu.SetToolTip(_sistemKarti, kb < 0 ? "" : $"Geri Dönüşüm Kutusu (C:): {Bicim.Boyut(kb)}, {Bicim.Sayi(ka)} öğe · SHQueryRecycleBinW");
        _sistemKarti.Invalidate();
        _kilitMenu.Rozet = _tumDosyalar.Count(d => d.Durum == Tarama.DosyaDurumu.Kilitli);
    }

    /// <summary>
    /// C3: UAC ile yükseltme. Program kendisini "runas" fiiliyle yeniden başlatır; Windows
    /// onay penceresini (consent.exe, güvenli masaüstünde) gösterir. Kullanıcı reddederse
    /// ERROR_CANCELLED (1223) gelir ve mevcut pencere açık kalır.
    /// </summary>
    private void YoneticiOlarakYenidenBaslat()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Gunlukci.Yaz("Yönetici olarak yeniden başlatıldı (UAC onaylandı)");
            Close();
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            Bilgi("Yükseltme iptal edildi", "UAC onayı verilmedi (ERROR_CANCELLED, 1223). Program standart yetkiyle çalışmaya devam ediyor.", BildirimTuru.Uyari);
        }
    }

    // ---------------------------------------------------------------------------------
    //  KENDİ BAŞLIK ÇUBUĞUMUZ (bkz. Native/PencereApi.cs)
    // ---------------------------------------------------------------------------------
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PencereApi.KoseleriYuvarla(Handle);
        GorunumApi.PencereTemasi(Handle, Tema.Karanlik, Tema.Karanlik ? Tema.MenuCizgi : Tema.Cizgi);
        PencereApi.CerceveyiYenile(Handle);      // WM_NCCALCSIZE'ı hemen tetikle
        BeginInvoke(() => TemaGecisi.YerlesikDenetimler(this));   // liste/metin kutularının kaydırma çubukları temaya uysun
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == PencereApi.WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
        {
            // Windows standart çerçeveyi hesaplasın; sonra yalnız ÜST kenarı eski yerine
            // geri koyarız → başlık çubuğu kalkar, yan/alt boyutlandırma kenarları kalır.
            var p = Marshal.PtrToStructure<PencereApi.NCCALCSIZE_PARAMS>(m.LParam);
            int eskiUst = p.rgrc0.Top, eskiSol = p.rgrc0.Left;
            base.WndProc(ref m);
            p = Marshal.PtrToStructure<PencereApi.NCCALCSIZE_PARAMS>(m.LParam);
            // Büyütülmüş pencere ekranın dışına çerçeve kalınlığı kadar taşar; üstten de o
            // kadar içeri al (yoksa üstteki birkaç piksel ekran dışında kalır).
            p.rgrc0.Top = eskiUst + (WindowState == FormWindowState.Maximized ? p.rgrc0.Left - eskiSol : 0);
            Marshal.StructureToPtr(p, m.LParam, false);
            m.Result = IntPtr.Zero;
            return;
        }

        if (m.Msg == PencereApi.WM_NCHITTEST)
        {
            base.WndProc(ref m);
            if ((int)m.Result != PencereApi.HTCLIENT) return;
            var nokta = PointToClient(new Point(unchecked((short)(long)m.LParam), unchecked((short)((long)m.LParam >> 16))));
            if (WindowState != FormWindowState.Maximized && nokta.Y < Tema.O(6))
            {
                // Üst kenar: yukarıdan boyutlandırma (köşelerde çapraz)
                m.Result = (IntPtr)(nokta.X < Tema.O(12) ? PencereApi.HTTOPLEFT : nokta.X > ClientSize.Width - Tema.O(12) ? PencereApi.HTTOPRIGHT : PencereApi.HTTOP);
                return;
            }
            // Formun kendi yüzeyi görünen yerlerde üst şerit de başlık çubuğu sayılır → sürükle
            if (nokta.Y < Tema.O(92)) m.Result = (IntPtr)PencereApi.HTCAPTION;
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _buyutDugmesi?.Invalidate();    // büyüt ↔ geri yükle simgesi
    }

    // ---------------------------------------------------------------------------------
    //  Ortak yardımcılar
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Beyaz, yuvarlak köşeli kart; içine bir kontrol koyar. Başlık verilirse üstte kalın yazı,
    /// sagUst verilirse başlığın sağında (düğmeler vb.). liste = true: içerik kartın kenarına
    /// kadar uzanır (tablolar için), yalnız başlık içeriden başlar.
    /// </summary>
    private static Kart KartPanel(Control icerik, string? baslik = null, Control? sagUst = null, bool liste = false)
    {
        int ic = Tema.O(16);
        var k = new Kart { Dock = DockStyle.Fill, Padding = liste ? new Padding(1, Tema.O(baslik != null || sagUst != null ? 10 : 4), 1, Tema.O(8)) : Tema.O(16, 12, 16, 12) };
        icerik.Dock = DockStyle.Fill;
        k.Controls.Add(icerik);
        if (baslik != null || sagUst != null)
        {
            int x = liste ? ic : 0;
            var ust = new Panel { Dock = DockStyle.Top, Height = Tema.O(42), BackColor = Tema.Kart };
            if (baslik != null) ust.Controls.Add(new Label { Text = baslik, Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, Location = new Point(x, Tema.O(6)) });
            if (sagUst != null)
            {
                ust.Controls.Add(sagUst);
                void Yerlestir() => sagUst.Location = new Point(ust.Width - sagUst.Width - x, Math.Max(0, (ust.Height - Tema.O(8) - sagUst.Height) / 2));
                ust.Resize += (_, _) => Yerlestir();
                sagUst.SizeChanged += (_, _) => Yerlestir();
            }
            k.Controls.Add(ust);
        }
        return k;
    }

    /// <summary>Tablo kartı: liste, ince kaydırma çubuklu bir kaba konur (bkz. InceKaydirma.cs).</summary>
    private static Kart ListeKarti(Control liste, string? baslik = null, Control? sagUst = null) =>
        KartPanel(liste is ListView ? new InceKaydirma(liste) : liste, baslik, sagUst, liste: true);

    /// <summary>
    /// İki kontrolü yüzde oranıyla yan yana (ya da alt alta) yerleştirir. SplitContainer yerine
    /// TableLayoutPanel kullanılır: oran pencere boyutundan bağımsız olarak hep korunur.
    /// </summary>
    private static TableLayoutPanel Bol(Control a, Control b, bool yanYana, float yuzdeA, int bosluk = 14)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = yanYana ? 2 : 1, RowCount = yanYana ? 1 : 2, BackColor = Tema.Arkaplan, Margin = new Padding(0) };
        if (yanYana)
        {
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, yuzdeA));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - yuzdeA));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }
        else
        {
            t.RowStyles.Add(new RowStyle(SizeType.Percent, yuzdeA));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100 - yuzdeA));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        }
        int y = Tema.O(bosluk) / 2;
        a.Dock = b.Dock = DockStyle.Fill;
        a.Margin = yanYana ? new Padding(0, 0, y, 0) : new Padding(0, 0, 0, y);
        b.Margin = yanYana ? new Padding(y, 0, 0, 0) : new Padding(0, y, 0, 0);
        t.Controls.Add(a, 0, 0);
        t.Controls.Add(b, yanYana ? 1 : 0, yanYana ? 0 : 1);
        return t;
    }

    /// <summary>İstatistik kartlarını eşit genişlikte yan yana dizer.</summary>
    private static TableLayoutPanel KartSirasi(params IstatistikKarti[] kartlar)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Top, Height = Tema.O(96), ColumnCount = kartlar.Length, RowCount = 1, BackColor = Tema.Arkaplan, Margin = new Padding(0) };
        for (int i = 0; i < kartlar.Length; i++)
        {
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / kartlar.Length));
            kartlar[i].Dock = DockStyle.Fill;
            kartlar[i].Margin = new Padding(i == 0 ? 0 : Tema.O(6), 0, i == kartlar.Length - 1 ? 0 : Tema.O(6), 0);
            t.Controls.Add(kartlar[i], i, 0);
        }
        return t;
    }

    /// <summary>Dock = Top kontrollerin arasına dikey boşluk.</summary>
    private static Panel Bosluk(int px = 14) => new() { Dock = DockStyle.Top, Height = Tema.O(px), BackColor = Tema.Arkaplan };

    /// <summary>Yalnız bilgi veren mesaj: pencereyi kilitleyen kutu yerine sağ altta bildirim balonu (bkz. Bildirim.cs).</summary>
    private void Bilgi(string baslik, string metin, BildirimTuru tur = BildirimTuru.Bilgi) => Bildirim.Goster(this, baslik, metin, tur);

    private static void KlasoruAc(string yol)
    {
        Directory.CreateDirectory(yol);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{yol}\"") { UseShellExecute = true });
    }

    // ---------------------------------------------------------------------------------
    //  Görev çubuğu ilerlemesi (uzun işler sürerken simgenin altında çubuk dolar)
    // ---------------------------------------------------------------------------------
    private void GorevCubuguBelirsiz() => GorevCubugu.DurumAyarla(Handle, GorevCubugu.Durum.Belirsiz);
    private void GorevCubuguDeger(long n, long toplam) { GorevCubugu.DurumAyarla(Handle, GorevCubugu.Durum.Normal); GorevCubugu.DegerAyarla(Handle, n, toplam); }
    private void GorevCubuguBitti() => GorevCubugu.DurumAyarla(Handle, GorevCubugu.Durum.Yok);
}
