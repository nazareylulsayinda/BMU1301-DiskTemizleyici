// =====================================================================================
//  Sayfa.cs — Pencerenin sağındaki içerik sayfası ve kabuk parçaları.
// -------------------------------------------------------------------------------------
//    Sayfa          → her ekranın ortak iskeleti: büyük başlık, bir satırlık açıklama,
//                     sağ üstte işlem alanı (SagAlan), isteğe bağlı "Teknik ayrıntı" notu
//                     ve asıl içerik (Govde).
//    NotKarti       → solunda renkli şerit olan açıklama kutusu (kendi yüksekliğini hesaplar).
//    BaslikCubugu   → kendi başlık çubuğumuz: "Disk Temizleyici › Sayfa" ve pencere düğmeleri.
//                     Boş yerine basılınca pencere sürüklenir (WM_NCLBUTTONDOWN + HTCAPTION).
//    PencereDugmesi → küçült / büyüt / kapat.
//    MenuBasligi    → sol menünün en üstündeki logo ve ad (o da sürüklenebilir alan).
//    SistemKarti    → sol menünün altındaki kart: yetki, C: doluluk, Geri Dönüşüm Kutusu.
// =====================================================================================

using DiskTemizleyici.Native;

namespace DiskTemizleyici.Arayuz;

// =====================================================================================
//  Sayfa
// =====================================================================================
public class Sayfa : Panel
{
    private readonly Panel _ust;
    private readonly Label _baslik, _aciklama;
    private readonly ModernDugme? _notDugmesi;
    private readonly NotKarti? _not;

    /// <summary>Menüde ve başlık çubuğunda görünen ad.</summary>
    public string Ad { get; }
    /// <summary>Sağ üst köşedeki işlem alanı (düğmeler, adım göstergesi).</summary>
    public FlowLayoutPanel SagAlan { get; }
    /// <summary>Sayfanın asıl içeriği buraya konur.</summary>
    public Panel Govde { get; }
    /// <summary>Sayfa her gösterildiğinde çağrılır (ör. kuyruğu yeniden oku).</summary>
    public Action? Gosterildi { get; set; }

    public Sayfa(string ad, string baslik, string aciklama, string? teknikNot = null, Color? notRengi = null)
    {
        Ad = ad;
        Dock = DockStyle.Fill;
        BackColor = Tema.Arkaplan;
        Padding = Tema.O(26, 4, 26, 18);
        DoubleBuffered = true;

        _ust = new Panel { Dock = DockStyle.Top, Height = Tema.O(78), BackColor = Tema.Arkaplan };
        _baslik = new Label { Text = baslik, Font = Tema.SayfaBaslik, ForeColor = Tema.MetinKoyu, AutoSize = true, Location = new Point(-Tema.O(2), Tema.O(2)) };
        _aciklama = new Label { Text = aciklama, Font = Tema.Normal, ForeColor = Tema.MetinSoluk, AutoSize = true, Location = new Point(0, Tema.O(44)) };
        SagAlan = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight, BackColor = Tema.Arkaplan, Margin = new Padding(0),
        };
        _ust.Controls.Add(_baslik);
        _ust.Controls.Add(_aciklama);
        _ust.Controls.Add(SagAlan);

        Govde = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan };

        Controls.Add(Govde);
        if (teknikNot != null)
        {
            // "Teknik ayrıntı" notu varsayılan olarak kapalıdır; meraklısı açar. Arayüz sade kalır.
            _not = new NotKarti(teknikNot, notRengi ?? Tema.Vurgu) { Dock = DockStyle.Top, Visible = false };
            var bosluk = new Panel { Dock = DockStyle.Top, Height = Tema.O(12), BackColor = Tema.Arkaplan, Visible = false };
            Controls.Add(bosluk);
            Controls.Add(_not);
            _notDugmesi = new ModernDugme("Teknik ayrıntı", Tema.Simge.Bilgi, DugmeTuru.Hayalet, Tema.MetinSoluk) { Kucuk = true };
            _notDugmesi.Click += (_, _) =>
            {
                _not.Visible = bosluk.Visible = !_not.Visible;
                _notDugmesi.Text = _not.Visible ? "Ayrıntıyı gizle" : "Teknik ayrıntı";
            };
            _ust.Controls.Add(_notDugmesi);
        }
        Controls.Add(_ust);
        _ust.Resize += (_, _) => UstuDuzenle();
        SagAlan.SizeChanged += (_, _) => UstuDuzenle();
    }

    private void UstuDuzenle()
    {
        SagAlan.Location = new Point(_ust.Width - SagAlan.Width, Tema.O(8));
        if (_notDugmesi != null)
            _notDugmesi.Location = new Point(_aciklama.Right + Tema.O(6), _aciklama.Top + (_aciklama.Height - _notDugmesi.Height) / 2);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) Gosterildi?.Invoke();
    }
}

// =====================================================================================
//  NotKarti: solunda renkli şerit, simge ve kaydırmasız çok satırlı açıklama.
// =====================================================================================
public class NotKarti : CizilenKontrol
{
    private string _metin;
    public Color Renk { get; set; }
    public string Simge { get; set; } = Tema.Simge.Bilgi;
    public string Metin { get => _metin; set { _metin = value; YukseklikHesapla(); Invalidate(); } }
    public Font MetinFontu { get; set; } = Tema.Normal;

    public NotKarti(string metin, Color renk)
    {
        _metin = metin; Renk = renk;
        Height = Tema.O(60);
    }

    private const TextFormatFlags Bicim = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private int SolBosluk => Tema.O(50);

    protected override void OnResize(EventArgs e) { base.OnResize(e); YukseklikHesapla(); }

    private void YukseklikHesapla()
    {
        if (Width <= SolBosluk + Tema.O(20)) return;
        var boyut = TextRenderer.MeasureText(_metin, MetinFontu, new Size(Width - SolBosluk - Tema.O(18), int.MaxValue), Bicim);
        int h = Math.Max(Tema.O(48), boyut.Height + Tema.O(26));
        if (h != Height) Height = h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Ciz.YuvarlakKutu(g, r, Tema.Of(10), Tema.Acik(Renk, 0.93f), Tema.Acik(Renk, 0.72f));
        Ciz.Simge(g, Simge, 12f, Renk, new Rectangle(Tema.O(12), Tema.O(12), Tema.O(26), Tema.O(24)));
        TextRenderer.DrawText(g, _metin, MetinFontu, new Rectangle(SolBosluk, Tema.O(13), Width - SolBosluk - Tema.O(18), Height - Tema.O(20)), Tema.MetinKoyu, Bicim);
    }
}

// =====================================================================================
//  BaslikCubugu: "Disk Temizleyici › Temizlik" yazısı + sağda pencere düğmeleri.
// =====================================================================================
public class BaslikCubugu : Panel
{
    private string _konum = "";
    public string Konum { get => _konum; set { _konum = value; Invalidate(); } }

    public BaslikCubugu()
    {
        Dock = DockStyle.Top;
        Height = Tema.O(40);
        BackColor = Tema.Arkaplan;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        int x = Tema.O(26);
        string kok = "Disk Temizleyici";
        Ciz.Yazi(g, kok, Tema.Kucuk, Tema.MetinSilik, new Rectangle(x, 0, Ciz.Genislik(kok, Tema.Kucuk) + 4, Height));
        x += Ciz.Genislik(kok, Tema.Kucuk) + Tema.O(6);
        Ciz.Simge(g, Tema.Simge.Ok, 6.5f, Tema.MetinSilik, new Rectangle(x, 0, Tema.O(14), Height));
        x += Tema.O(18);
        Ciz.Yazi(g, _konum, Tema.KucukKalin, Tema.MetinSoluk, new Rectangle(x, 0, Width / 2, Height));
    }

    // Çubuğun boş yerine basılınca pencere sürüklenir, çift tıklanınca büyür / küçülür.
    // (Önceki sürüm burada HTTRANSPARENT dönüyordu; ama mesaj aradaki panelde kalıyor, forma hiç
    // ulaşmıyordu → pencere sürüklenmiyordu. Düzeltme: 13.12.2026.)
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        BaslikDavranisi.FareBasti(this, e);
    }
}

/// <summary>Başlık çubuğu gibi davranan kontroller (üst çubuk, sol üstteki logo) için ortak fare davranışı.</summary>
internal static class BaslikDavranisi
{
    public static void FareBasti(Control c, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || c.FindForm() is not Form f) return;
        if (e.Clicks >= 2)
        {
            f.WindowState = f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            return;
        }
        var ekran = c.PointToScreen(e.Location);
        var formda = f.PointToClient(ekran);
        int alan = PencereApi.HTCAPTION;
        if (f.WindowState != FormWindowState.Maximized && formda.Y < Tema.O(6))   // üst kenar: boyutlandırma
            alan = formda.X < Tema.O(12) ? PencereApi.HTTOPLEFT : formda.X > f.ClientSize.Width - Tema.O(12) ? PencereApi.HTTOPRIGHT : PencereApi.HTTOP;
        PencereApi.PencereyiSurukle(f.Handle, ekran, alan);
    }
}

public enum PencereIslemi { Tema, Kucult, Buyut, Kapat }

public class PencereDugmesi : CizilenKontrol
{
    private bool _ustunde, _basili;
    public PencereIslemi Islem { get; }

    public PencereDugmesi(PencereIslemi islem)
    {
        Islem = islem;
        Size = Tema.Boyut(46, 40);
        Dock = DockStyle.Right;
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; _basili = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _basili = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _basili = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        var f = FindForm(); if (f == null) return;
        switch (Islem)
        {
            case PencereIslemi.Kucult: f.WindowState = FormWindowState.Minimized; break;
            case PencereIslemi.Buyut: f.WindowState = f.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; break;
            case PencereIslemi.Kapat: f.Close(); break;
            case PencereIslemi.Tema: (f as AnaForm)?.TemaDegistir(); break;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        bool kapat = Islem == PencereIslemi.Kapat;
        if (_ustunde)
            using (var b = new SolidBrush(kapat ? (_basili ? Color.FromArgb(200, 30, 20) : Color.FromArgb(232, 17, 35)) : (_basili ? Tema.Basili : Tema.Ustunde)))
                g.FillRectangle(b, ClientRectangle);
        string simge = Islem switch
        {
            PencereIslemi.Kucult => Tema.Simge.Kucult,
            PencereIslemi.Kapat => Tema.Simge.Kapat,
            PencereIslemi.Tema => Tema.Karanlik ? Tema.Simge.Gunes : Tema.Simge.Ay,
            _ => FindForm()?.WindowState == FormWindowState.Maximized ? Tema.Simge.Geriyukle : Tema.Simge.Buyut,
        };
        Ciz.Simge(g, simge, Islem == PencereIslemi.Tema ? 9.5f : 7.5f, kapat && _ustunde ? Color.White : Tema.MetinKoyu, ClientRectangle);
    }
}

// =====================================================================================
//  MenuBasligi: logo karosu + "Disk Temizleyici" + "BMU1301 · No 064". Sürüklenebilir alan.
// =====================================================================================
public class MenuBasligi : CizilenKontrol
{
    public MenuBasligi()
    {
        Dock = DockStyle.Top;
        Height = Tema.O(92);
        BackColor = Tema.Menu;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(Tema.Menu);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int s = Tema.O(40);
        var karo = new Rectangle(Tema.O(20), Tema.O(26), s, s);
        Logo.Ciz(g, karo);
        int x = karo.Right + Tema.O(12);
        Ciz.Yazi(g, "Disk Temizleyici", Tema.Bolum, Color.White, new Rectangle(x, karo.Y - Tema.O(2), Width - x, Tema.O(24)));
        Ciz.Yazi(g, "BMU1301 · No 064", Tema.Kucuk, Tema.MenuSoluk, new Rectangle(x, karo.Y + Tema.O(21), Width - x, Tema.O(18)));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        BaslikDavranisi.FareBasti(this, e);   // logoya basılınca da pencere sürüklenir
    }
}

/// <summary>Uygulamanın logosu: camgöbeği karo üzerinde beyaz "disk" simgesi. Açılış ekranı da kullanır.</summary>
public static class Logo
{
    public static void Ciz(Graphics g, Rectangle karo)
    {
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var yol = DiskTemizleyici.Arayuz.Ciz.Yuvarlak(karo, karo.Width * 0.27f))
        using (var f = new System.Drawing.Drawing2D.LinearGradientBrush(karo, Color.FromArgb(45, 212, 191), Color.FromArgb(14, 124, 134), 60f))
            g.FillPath(f, yol);
        // Disk gövdesi: yuvarlak köşeli yatay dikdörtgen + sağda küçük ışık
        float w = karo.Width * 0.52f, h = karo.Height * 0.22f;
        var govde = new RectangleF(karo.X + (karo.Width - w) / 2f, karo.Y + (karo.Height - h) / 2f, w, h);
        using (var yol = DiskTemizleyici.Arayuz.Ciz.Yuvarlak(govde, h * 0.35f))
        using (var p = new Pen(Color.White, Math.Max(1.5f, karo.Width / 18f)))
            g.DrawPath(p, yol);
        float d = h * 0.30f;
        using (var b = new SolidBrush(Color.White))
            g.FillEllipse(b, govde.Right - h * 0.55f - d / 2, govde.Y + (h - d) / 2, d, d);
    }
}

// =====================================================================================
//  SistemKarti: sol menünün altında, programın kim olarak çalıştığı ve disk durumu (C3).
// =====================================================================================
public class SistemKarti : Panel
{
    public string Rol { get; set; } = "…";
    public string Ayrinti { get; set; } = "";
    public bool Yonetici { get; set; }
    public string BosAlanMetni { get; set; } = "";
    public double Doluluk { get; set; }
    public string KutuMetni { get; set; } = "";
    public ModernDugme Dugme { get; }

    public SistemKarti()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.MenuKart;
        Dock = DockStyle.Bottom;
        Height = Tema.O(166);
        Dugme = new ModernDugme("Yönetici olarak başlat", Tema.Simge.Kalkan, DugmeTuru.Koyu, null)
        {
            Kucuk = true, AutoSize = false, SimgeRengi = Tema.Sari, Margin = new Padding(0),
        };
        Controls.Add(Dugme);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Dugme == null) return;   // kurucu içinde Height atanırken düğme henüz yok
        int p = Tema.O(14);
        Dugme.SetBounds(p, Height - p - Tema.O(32), Width - 2 * p, Tema.O(32));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tema.Menu);
        Ciz.YuvarlakKutu(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Of(12), Tema.MenuKart, Tema.MenuCizgi);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int p = Tema.O(14), gen = Width - 2 * p;
        // Kalkan karosu + rol
        var karo = new Rectangle(p, p, Tema.O(30), Tema.O(30));
        Ciz.YuvarlakKutu(g, karo, Tema.Of(8), Tema.MenuSecili);
        Ciz.Simge(g, Tema.Simge.Kalkan, 10f, Yonetici ? Tema.MenuVurgu : Tema.Sari, karo);
        int x = karo.Right + Tema.O(10);
        Ciz.Yazi(g, Rol, Tema.KucukKalin, Color.White, new Rectangle(x, karo.Y - Tema.O(1), Width - x - p, Tema.O(17)));
        Ciz.Yazi(g, Ayrinti, Tema.Kucuk, Tema.MenuSoluk, new Rectangle(x, karo.Y + Tema.O(15), Width - x - p, Tema.O(16)));

        // C: doluluk çubuğu
        int y = karo.Bottom + Tema.O(12);
        Ciz.Yazi(g, "C: sürücüsü", Tema.Kucuk, Tema.MenuSoluk, new Rectangle(p, y, gen, Tema.O(16)));
        Ciz.Yazi(g, BosAlanMetni, Tema.KucukKalin, Tema.MenuYazi, new Rectangle(p, y, gen, Tema.O(16)), TextFormatFlags.Right);
        y += Tema.O(20);
        var cubuk = new RectangleF(p, y, gen, Tema.O(5));
        Ciz.YuvarlakKutu(g, cubuk, Tema.Of(2.5f), Tema.MenuCizgi);
        if (Doluluk > 0)
        {
            Color renk = Doluluk > 0.9 ? Color.FromArgb(248, 113, 113) : Tema.MenuVurgu;
            Ciz.YuvarlakKutu(g, new RectangleF(p, y, (float)(gen * Math.Clamp(Doluluk, 0, 1)), cubuk.Height), Tema.Of(2.5f), renk);
        }
        y += Tema.O(14);
        Ciz.Yazi(g, "Geri Dönüşüm Kutusu", Tema.Kucuk, Tema.MenuSoluk, new Rectangle(p, y, gen, Tema.O(16)));
        Ciz.Yazi(g, KutuMetni, Tema.KucukKalin, Tema.MenuYazi, new Rectangle(p, y, gen, Tema.O(16)), TextFormatFlags.Right);
    }
}
