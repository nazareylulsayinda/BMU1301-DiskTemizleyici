// =====================================================================================
//  Bilesenler.cs — Kendi çizdiğimiz arayüz bileşenleri (dış kütüphane YOK).
// -------------------------------------------------------------------------------------
//  WinForms'un hazır düğme ve panelleri Windows 95'ten kalma köşeli bir görünüme sahiptir.
//  Modern bir görünüm için bu dosyadaki bileşenler kendilerini GDI+ ile çizer:
//
//    Ciz             → ortak çizim yardımcıları (yuvarlak köşeli dikdörtgen, simge)
//    Kart            → beyaz, köşeleri yuvarlak, ince kenarlı panel
//    ModernDugme     → yuvarlak köşeli düğme (ana / ikincil / renkli / hayalet / koyu)
//    Anahtar         → aç/kapa anahtarı (iOS tarzı "switch"); CheckBox'tan türer
//    CipDugme        → süzgeç çipi (Tümü · Seçili · Kilitli ...)
//    AramaKutusu     → büyüteç simgeli, yuvarlak kenarlı arama kutusu
//    InceIlerleme    → 4 piksellik ince ilerleme çubuğu (belirsiz modda kayan parça)
//    IstatistikKarti → simge + etiket + büyük sayı + alt açıklama
//    HalkaGrafik     → kategori dağılımını gösteren halka (tarama sırasında döner)
//    AdimGostergesi  → Seç → Tara → İncele → Taşı adımları
//    MenuOgesi       → sol menüdeki sayfa düğmesi (simge + yazı + rozet)
//    KategoriSatiri  → kategori: renkli simge, ad, bulunan, boyut çubuğu, anahtar
//
//  Ortak kural: her bileşen "çift tamponlu" (DoubleBuffered) çizilir → titreme olmaz.
//  Köşelerin dışı, üstteki kabın (Parent) rengiyle boyanır; böylece yuvarlak görünür.
// =====================================================================================

using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace DiskTemizleyici.Arayuz;

// =====================================================================================
//  Çizim yardımcıları
// =====================================================================================
public static class Ciz
{
    /// <summary>Köşeleri yuvarlatılmış dikdörtgen yolu.</summary>
    public static GraphicsPath Yuvarlak(RectangleF r, float yaricap)
    {
        var p = new GraphicsPath();
        float d = Math.Min(yaricap * 2, Math.Min(r.Width, r.Height));
        if (d <= 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Yuvarlak köşeli dikdörtgeni doldurur, istenirse kenar çizer.</summary>
    public static void YuvarlakKutu(Graphics g, RectangleF r, float yaricap, Color dolgu, Color? kenar = null, float kalinlik = 1f)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = Yuvarlak(r, yaricap);
        using (var f = new SolidBrush(dolgu)) g.FillPath(f, yol);
        if (kenar is { } k && k.A > 0) { using var p = new Pen(k, kalinlik); g.DrawPath(p, yol); }
    }

    /// <summary>Simge yazı tipindeki bir karakteri dikdörtgenin ortasına çizer.</summary>
    public static void Simge(Graphics g, string karakter, float punto, Color renk, Rectangle r)
    {
        TextRenderer.DrawText(g, karakter, Tema.SimgeFontu(punto), r, renk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

    /// <summary>Yazı çizer (taşarsa sonuna … koyar).</summary>
    public static void Yazi(Graphics g, string metin, Font f, Color renk, Rectangle r, TextFormatFlags hiza = TextFormatFlags.Left)
    {
        TextRenderer.DrawText(g, metin, f, r, renk,
            hiza | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    /// <summary>Yazının çizildiğinde kaplayacağı genişlik.</summary>
    public static int Genislik(string metin, Font f) =>
        TextRenderer.MeasureText(metin, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + 2;

    /// <summary>Kontrolün arkasını, üstteki kabın rengiyle boyar (yuvarlak köşelerin dışı için).</summary>
    public static void ArkaPlan(Graphics g, Control c)
    {
        var renk = c.Parent?.BackColor ?? Tema.Arkaplan;
        if (renk.A < 255 || renk == Color.Transparent) renk = Tema.Arkaplan;
        g.Clear(renk);
    }
}

/// <summary>Bütün özel bileşenlerin ortak tabanı: çift tampon + kendi çizimi.</summary>
public abstract class CizilenKontrol : Control
{
    protected CizilenKontrol()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Font = Tema.Normal;
        ForeColor = Tema.MetinKoyu;
    }

    protected override void OnPaintBackground(PaintEventArgs e) => Ciz.ArkaPlan(e.Graphics, this);
}

// =====================================================================================
//  Kart: beyaz, yuvarlak köşeli, ince kenarlı panel. İçine başka kontroller konur.
// =====================================================================================
public class Kart : Panel
{
    [DefaultValue(12)] public int Yaricap { get; set; } = 12;
    public Color KenarRengi { get; set; } = Tema.Cizgi;
    public Color KartRengi { get => BackColor; set => BackColor = value; }

    public Kart()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.Kart;
        Padding = Tema.O(16, 14, 16, 14);
    }

    // Çocuk kontrollerin saydam arka planı da bu çizimi gösterir.
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        var dis = Parent?.BackColor ?? Tema.Arkaplan;
        g.Clear(dis);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Ciz.YuvarlakKutu(g, r, Tema.Of(Yaricap), BackColor, KenarRengi);
    }
}

// =====================================================================================
//  ModernDugme
// =====================================================================================
public enum DugmeTuru { Ana, Ikincil, Renkli, Hayalet, Koyu }

public class ModernDugme : Button
{
    private bool _ustunde, _basili;
    public DugmeTuru Tur { get; set; }
    public string? SimgeKarakteri { get; set; }
    public Color? Renk { get; set; }
    public Color? SimgeRengi { get; set; }
    /// <summary>Büyük düğme (ana işlem için): daha yüksek ve kalın yazılı.</summary>
    public bool Buyuk { get; set; }
    /// <summary>Küçük düğme (araç çubuğu, menü kartı).</summary>
    public bool Kucuk { get; set; }

    public ModernDugme() : this("", null, DugmeTuru.Ikincil, null) { }

    public ModernDugme(string metin, string? simge, DugmeTuru tur, Color? renk)
    {
        Text = metin; SimgeKarakteri = simge; Tur = tur; Renk = renk;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = Tema.O(0, 0, 8, 8);
        Font = Tema.Kalin;
    }

    private Font Yazi => Buyuk ? Tema.Bolum : Kucuk ? Tema.Kucuk : (Tur == DugmeTuru.Ana ? Tema.Kalin : Tema.Normal);
    private int Yukseklik => Tema.O(Buyuk ? 46 : Kucuk ? 30 : 36);

    public override Size GetPreferredSize(Size proposedSize)
    {
        int simge = SimgeKarakteri != null ? Tema.O(Buyuk ? 26 : 22) : 0;
        int bosluk = Tema.O(Buyuk ? 22 : Kucuk ? 11 : 15);
        int yazi = Text.Length > 0 ? Ciz.Genislik(Text, Yazi) : 0;
        if (yazi == 0 && simge > 0) return new Size(Yukseklik, Yukseklik);   // yalnız simgeli kare düğme
        return new Size(bosluk * 2 + simge + yazi, Yukseklik);
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; _basili = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _basili = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _basili = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ciz.ArkaPlan(g, this);
        Color renk = Renk ?? Tema.Vurgu;
        Color dolgu, kenar, yazi;
        switch (Tur)
        {
            case DugmeTuru.Ana:
                dolgu = _basili ? Tema.VurguKoyu : _ustunde ? Tema.VurguUstunde : renk;
                if (Renk.HasValue) dolgu = _ustunde ? ControlPaint.Dark(renk, 0.08f) : renk;
                kenar = dolgu; yazi = Color.White; break;
            case DugmeTuru.Renkli:
                dolgu = _basili ? Tema.Acik(renk, 0.80f) : _ustunde ? Tema.Acik(renk, 0.90f) : Tema.Kart;
                kenar = Tema.Acik(renk, 0.55f); yazi = renk; break;
            case DugmeTuru.Hayalet:
                dolgu = _basili ? Tema.Acik(renk, 0.82f) : _ustunde ? Tema.Acik(renk, 0.90f) : Color.Transparent;
                kenar = Color.Transparent; yazi = renk; break;
            case DugmeTuru.Koyu:
                dolgu = _basili ? Tema.MenuCizgi : _ustunde ? Tema.MenuSecili : Tema.MenuKart;
                kenar = Tema.MenuCizgi; yazi = Color.White; break;
            default:
                dolgu = _basili ? Tema.GriAcik : _ustunde ? Tema.Zemin2 : Tema.Kart;
                kenar = _ustunde ? Tema.KenarUstunde : Tema.DugmeKenari; yazi = Tema.MetinKoyu; break;
        }
        if (!Enabled)
        {
            dolgu = Tur == DugmeTuru.Ana ? Tema.PasifDolgu : Tur == DugmeTuru.Koyu ? Tema.MenuKart : Tema.Zemin2;
            yazi = Tur is DugmeTuru.Ana ? Color.White : Tur == DugmeTuru.Koyu ? Tema.MenuSoluk : Tema.MetinSilik;
            kenar = Tur == DugmeTuru.Ana ? dolgu : Tur == DugmeTuru.Koyu ? Tema.MenuCizgi : Tema.Cizgi;
        }

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (dolgu.A > 0 || kenar.A > 0) Ciz.YuvarlakKutu(g, r, Tema.Of(Buyuk ? 11 : 8), dolgu.A > 0 ? dolgu : Parent?.BackColor ?? Tema.Kart, kenar);
        if (Focused && ShowFocusCues)
        {
            using var yol = Ciz.Yuvarlak(new RectangleF(2.5f, 2.5f, Width - 5.5f, Height - 5.5f), Tema.Of(7));
            using var p = new Pen(Tur == DugmeTuru.Ana ? Color.FromArgb(160, 255, 255, 255) : Tema.VurguCizgi, 1.5f);
            g.DrawPath(p, yol);
        }

        // İçerik: simge + yazı, ortalanmış
        int simgeGen = SimgeKarakteri != null ? Tema.O(Buyuk ? 26 : 22) : 0;
        int yaziGen = Text.Length > 0 ? Ciz.Genislik(Text, Yazi) : 0;
        int x = (Width - simgeGen - yaziGen) / 2;
        if (SimgeKarakteri != null)
        {
            var sr = new Rectangle(x, 0, Text.Length > 0 ? simgeGen - Tema.O(6) : simgeGen, Height);
            Ciz.Simge(g, SimgeKarakteri, Buyuk ? 12f : Kucuk ? 9f : 10.5f, Enabled ? SimgeRengi ?? yazi : yazi, sr);
        }
        if (yaziGen > 0)
            Ciz.Yazi(g, Text, Yazi, yazi, new Rectangle(x + simgeGen, 0, yaziGen + 2, Height));
    }
}

// =====================================================================================
//  Anahtar: aç/kapa düğmesi. CheckBox'tan türer → Checked, CheckedChanged, klavye çalışır.
// =====================================================================================
public class Anahtar : CheckBox
{
    /// <summary>Yazının altında küçük gri açıklama satırı (isteğe bağlı).</summary>
    public string Aciklama { get; set; } = "";

    public Anahtar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
        Cursor = Cursors.Hand;
        Font = Tema.Normal;
        Height = Tema.O(40);
        Margin = Tema.O(0, 2, 0, 2);
    }

    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ciz.ArkaPlan(g, this);
        int gen = Tema.O(34), yuk = Tema.O(20);
        var kutu = new RectangleF(Width - gen - 1, (Height - yuk) / 2f, gen, yuk);
        Color dolgu = !Enabled ? Tema.Cizgi : Checked ? Tema.Vurgu : Tema.Kontrol;
        Ciz.YuvarlakKutu(g, kutu, yuk / 2f, dolgu);
        float d = yuk - Tema.Of(6);
        float cx = Checked ? kutu.Right - d - Tema.Of(3) : kutu.X + Tema.Of(3);
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, cx, kutu.Y + Tema.Of(3), d, d);

        var yaziAlani = new Rectangle(0, 0, (int)kutu.X - Tema.O(10), Height);
        var renk = Enabled ? Tema.MetinKoyu : Tema.MetinSilik;
        if (Aciklama.Length == 0) Ciz.Yazi(g, Text, Font, renk, yaziAlani);
        else
        {
            int h = Height / 2;
            Ciz.Yazi(g, Text, Font, renk, new Rectangle(0, Tema.O(2), yaziAlani.Width, h - Tema.O(1)));
            Ciz.Yazi(g, Aciklama, Tema.Kucuk, Tema.MetinSilik, new Rectangle(0, h - Tema.O(1), yaziAlani.Width, h - Tema.O(2)));
        }
        if (Focused && ShowFocusCues) { using var p = new Pen(Tema.VurguCizgi); g.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
    }
}

// =====================================================================================
//  CipDugme: süzgeç çipi. Secili olan vurgu renginde görünür.
// =====================================================================================
public class CipDugme : CizilenKontrol
{
    private bool _secili, _ustunde;
    public bool Secili { get => _secili; set { _secili = value; Invalidate(); } }

    public CipDugme(string metin)
    {
        Text = metin; Cursor = Cursors.Hand; Font = Tema.Kucuk;
        Height = Tema.O(30); Margin = Tema.O(0, 0, 6, 0);
        Width = Ciz.Genislik(metin, Tema.KucukKalin) + Tema.O(26);
    }

    protected override void OnTextChanged(EventArgs e) { Width = Ciz.Genislik(Text, Tema.KucukKalin) + Tema.O(26); Invalidate(); base.OnTextChanged(e); }
    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color dolgu = _secili ? Tema.VurguAcik : _ustunde ? Tema.Zemin2 : Tema.Kart;
        Color kenar = _secili ? Tema.VurguCizgi : Tema.Kenar;
        Ciz.YuvarlakKutu(g, r, Height / 2f, dolgu, kenar);
        Ciz.Yazi(g, Text, _secili ? Tema.KucukKalin : Tema.Kucuk, _secili ? Tema.VurguKoyu : Tema.MetinSoluk,
            new Rectangle(0, 0, Width, Height), TextFormatFlags.HorizontalCenter);
    }
}

// =====================================================================================
//  AramaKutusu: büyüteç simgesi + kenarsız TextBox, yuvarlak çerçeve içinde.
// =====================================================================================
public class AramaKutusu : CizilenKontrol
{
    public TextBox Kutu { get; } = new() { BorderStyle = BorderStyle.None, Font = Tema.Normal, BackColor = Tema.Zemin2, ForeColor = Tema.MetinKoyu };

    public AramaKutusu(string ipucu)
    {
        Kutu.PlaceholderText = ipucu;
        Height = Tema.O(34);
        Controls.Add(Kutu);
        Cursor = Cursors.IBeam;
        Click += (_, _) => Kutu.Focus();
        Kutu.GotFocus += (_, _) => Invalidate();
        Kutu.LostFocus += (_, _) => Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int sol = Tema.O(34);
        Kutu.SetBounds(sol, (Height - Kutu.PreferredHeight) / 2 + 1, Math.Max(10, Width - sol - Tema.O(10)), Kutu.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ciz.YuvarlakKutu(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Of(9), Tema.Zemin2,
            Kutu.Focused ? Tema.VurguCizgi : Tema.Kenar, Kutu.Focused ? 1.5f : 1f);
        Ciz.Simge(g, Tema.Simge.Ara, 10f, Tema.MetinSilik, new Rectangle(Tema.O(8), 0, Tema.O(22), Height));
    }
}

// =====================================================================================
//  InceIlerleme: 4 piksellik ilerleme çubuğu. Belirsiz = süresi bilinmeyen iş (kayan parça).
// =====================================================================================
public class InceIlerleme : CizilenKontrol
{
    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 16 };
    private float _kayma;
    private double _deger;
    private bool _belirsiz;

    public double Deger { get => _deger; set { _deger = Math.Clamp(value, 0, 1); Invalidate(); } }
    public bool Belirsiz { get => _belirsiz; set { _belirsiz = value; _zaman.Enabled = value; Invalidate(); } }

    public InceIlerleme()
    {
        Height = Tema.O(4);
        _zaman.Tick += (_, _) => { _kayma = (_kayma + 0.012f) % 1.4f; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ciz.YuvarlakKutu(g, new RectangleF(0, 0, Width, Height), Height / 2f, Tema.GriAcik);
        if (_belirsiz)
        {
            float bas = (_kayma - 0.4f) * Width, uz = Width * 0.4f;
            var r = RectangleF.Intersect(new RectangleF(bas, 0, uz, Height), new RectangleF(0, 0, Width, Height));
            if (r.Width > 0) Ciz.YuvarlakKutu(g, r, Height / 2f, Tema.Vurgu);
        }
        else if (_deger > 0)
            Ciz.YuvarlakKutu(g, new RectangleF(0, 0, (float)(Width * _deger), Height), Height / 2f, Tema.Vurgu);
    }

    protected override void Dispose(bool disposing) { if (disposing) _zaman.Dispose(); base.Dispose(disposing); }
}

// =====================================================================================
//  IstatistikKarti: renkli simge kutusu + küçük etiket + büyük değer + alt açıklama.
// =====================================================================================
public class IstatistikKarti : CizilenKontrol
{
    private string _etiket = "", _deger = "—", _alt = "";
    public string Etiket { get => _etiket; set { _etiket = value; Invalidate(); } }
    public string Deger { get => _deger; set { _deger = value; Invalidate(); } }
    public string Alt { get => _alt; set { _alt = value; Invalidate(); } }
    public Color Renk { get; set; } = Tema.Vurgu;
    public Color? DegerRengi { get; set; }
    public string Simge { get; set; } = Tema.Simge.Bilgi;

    public IstatistikKarti(string etiket, string simge, Color renk)
    {
        _etiket = etiket; Simge = simge; Renk = renk;
        Height = Tema.O(96); Margin = Tema.O(0, 0, 12, 0);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Ciz.YuvarlakKutu(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tema.Of(12), Tema.Kart, Tema.Cizgi);
        int p = Tema.O(16), s = Tema.O(36);
        var kutu = new Rectangle(p, p, s, s);
        Ciz.YuvarlakKutu(g, kutu, Tema.Of(9), Tema.Acik(Renk, 0.87f));
        Ciz.Simge(g, Simge, 12f, Renk, kutu);
        int x = p + s + Tema.O(12), gen = Width - x - Tema.O(10);
        Ciz.Yazi(g, _etiket, Tema.Kucuk, Tema.MetinSoluk, new Rectangle(x, p - Tema.O(2), gen, Tema.O(18)));
        Ciz.Yazi(g, _deger, Tema.BuyukSayi, DegerRengi ?? Tema.MetinKoyu, new Rectangle(x - Tema.O(2), p + Tema.O(14), gen, Tema.O(36)));
        Ciz.Yazi(g, _alt, Tema.Kucuk, Tema.MetinSilik, new Rectangle(x, p + Tema.O(50), gen, Tema.O(18)));
    }
}

// =====================================================================================
//  HalkaGrafik: dilimli halka (donut). Ortada büyük değer. Calisiyor = dönen yay animasyonu.
// =====================================================================================
public class HalkaGrafik : CizilenKontrol
{
    public sealed record Dilim(double Deger, Color Renk);

    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 16 };
    private float _aci;
    private bool _calisiyor;
    private List<Dilim> _dilimler = new();
    private string _ust = "", _orta = "—", _alt = "";

    public bool Calisiyor { get => _calisiyor; set { _calisiyor = value; _zaman.Enabled = value; Invalidate(); } }

    public HalkaGrafik()
    {
        _zaman.Tick += (_, _) => { _aci = (_aci + 6) % 360; Invalidate(); };
    }

    public void Ayarla(IEnumerable<Dilim> dilimler, string ust, string orta, string alt)
    {
        _dilimler = dilimler.Where(d => d.Deger > 0).ToList();
        _ust = ust; _orta = orta; _alt = alt;
        Invalidate();
    }

    public void Yazilar(string ust, string orta, string alt) { _ust = ust; _orta = orta; _alt = alt; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float kal = Tema.Of(16);
        float cap = Math.Min(Width, Height) - kal - 2;
        var r = new RectangleF((Width - cap) / 2f, (Height - cap) / 2f, cap, cap);

        using (var zemin = new Pen(Tema.GriAcik, kal)) g.DrawEllipse(zemin, r);
        if (_calisiyor)
        {
            // Süresi bilinmeyen iş: dönen, ucu yuvarlak bir yay
            using var p = new Pen(Tema.Vurgu, kal) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(p, r, _aci - 90, 100);
        }
        else
        {
            double toplam = _dilimler.Sum(d => d.Deger);
            float bas = -90;
            foreach (var d in _dilimler)
            {
                float sup = (float)(360 * d.Deger / toplam);
                using var p = new Pen(d.Renk, kal);
                g.DrawArc(p, r, bas, Math.Max(sup - 0.8f, 0.6f));   // dilimler arasında ince boşluk
                bas += sup;
            }
        }

        int y = (int)(Height / 2f);
        Ciz.Yazi(g, _ust, Tema.Kucuk, Tema.MetinSilik, new Rectangle(0, y - Tema.O(36), Width, Tema.O(18)), TextFormatFlags.HorizontalCenter);
        Ciz.Yazi(g, _orta, Tema.OrtaSayi, Tema.MetinKoyu, new Rectangle(0, y - Tema.O(17), Width, Tema.O(32)), TextFormatFlags.HorizontalCenter);
        Ciz.Yazi(g, _alt, Tema.Kucuk, Tema.MetinSilik, new Rectangle(0, y + Tema.O(15), Width, Tema.O(18)), TextFormatFlags.HorizontalCenter);
    }

    protected override void Dispose(bool disposing) { if (disposing) _zaman.Dispose(); base.Dispose(disposing); }
}

// =====================================================================================
//  AdimGostergesi: ① Seç — ② Tara — ③ İncele — ④ Taşı
// =====================================================================================
public class AdimGostergesi : CizilenKontrol
{
    private readonly string[] _adimlar;
    private int _aktif;
    /// <summary>Şu anki adım (0'dan başlar). Öncekiler ✓ ile tamamlanmış görünür.</summary>
    public int Aktif { get => _aktif; set { _aktif = value; Invalidate(); } }

    public AdimGostergesi(params string[] adimlar)
    {
        _adimlar = adimlar;
        Height = Tema.O(30);
        Width = adimlar.Sum(a => Ciz.Genislik(a, Tema.Kalin)) + adimlar.Length * Tema.O(32) + (adimlar.Length - 1) * Tema.O(34);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = 0, d = Tema.O(22), y = (Height - d) / 2;
        for (int i = 0; i < _adimlar.Length; i++)
        {
            bool bitti = i < _aktif, su = i == _aktif;
            var daire = new Rectangle(x, y, d, d);
            if (bitti)
            {
                using (var b = new SolidBrush(Tema.Vurgu)) g.FillEllipse(b, daire);
                Ciz.Simge(g, Tema.Simge.Tamam, 7.5f, Color.White, daire);
            }
            else
            {
                if (su) using (var h = new SolidBrush(Tema.Acik(Tema.Vurgu, 0.82f))) g.FillEllipse(h, Rectangle.Inflate(daire, Tema.O(3), Tema.O(3)));
                using (var b = new SolidBrush(Tema.Kart)) g.FillEllipse(b, daire);
                using (var p = new Pen(su ? Tema.Vurgu : Tema.Kontrol, Tema.Of(1.5f))) g.DrawEllipse(p, daire);
                Ciz.Yazi(g, (i + 1).ToString(), Tema.KucukKalin, su ? Tema.Vurgu : Tema.MetinSilik, daire, TextFormatFlags.HorizontalCenter);
            }
            x += d + Tema.O(8);
            var f = su ? Tema.Kalin : Tema.Normal;
            int w = Ciz.Genislik(_adimlar[i], f);
            Ciz.Yazi(g, _adimlar[i], f, bitti ? Tema.Vurgu : su ? Tema.MetinKoyu : Tema.MetinSilik, new Rectangle(x, 0, w + 4, Height));
            x += w + Tema.O(8);
            if (i < _adimlar.Length - 1)
            {
                using var p = new Pen(bitti ? Tema.VurguCizgi : Tema.KenarUstunde, Tema.Of(1.5f));
                g.DrawLine(p, x, Height / 2, x + Tema.O(20), Height / 2);
                x += Tema.O(28);
            }
        }
    }
}

// =====================================================================================
//  MenuOgesi: sol menüde bir sayfa. Seçili olanın solunda camgöbeği çizgi olur.
// =====================================================================================
public class MenuOgesi : CizilenKontrol
{
    private bool _secili, _ustunde;
    private int _rozet;
    public string Simge { get; }
    public bool Secili { get => _secili; set { _secili = value; Invalidate(); } }
    /// <summary>Sağdaki turuncu sayı (ör. kilitli dosya sayısı). 0 ise görünmez.</summary>
    public int Rozet { get => _rozet; set { _rozet = value; Invalidate(); } }

    public MenuOgesi(string metin, string simge)
    {
        Text = metin; Simge = simge;
        Height = Tema.O(42); Cursor = Cursors.Hand;
        Margin = Tema.O(0, 0, 0, 2);
        Font = Tema.Normal;
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int sol = Tema.O(14);
        if (_secili || _ustunde)
            Ciz.YuvarlakKutu(g, new RectangleF(sol, 1, Width - sol - Tema.O(14), Height - 2), Tema.Of(9), _secili ? Tema.MenuSecili : Tema.MenuUstunde);
        if (_secili)
            Ciz.YuvarlakKutu(g, new RectangleF(0, Tema.Of(10), Tema.Of(4), Height - Tema.Of(20)), Tema.Of(2), Tema.MenuVurgu);
        Ciz.Simge(g, Simge, 11f, _secili ? Tema.MenuVurgu : Color.FromArgb(139, 150, 174), new Rectangle(sol + Tema.O(12), 0, Tema.O(22), Height));
        int x = sol + Tema.O(44);
        int rozetGen = _rozet > 0 ? Tema.O(26) : 0;
        Ciz.Yazi(g, Text, _secili ? Tema.Kalin : Font, _secili ? Color.White : Tema.MenuYazi, new Rectangle(x, 0, Width - x - rozetGen - Tema.O(18), Height));
        if (_rozet > 0)
        {
            string s = _rozet > 99 ? "99+" : _rozet.ToString();
            int w = Math.Max(Tema.O(22), Ciz.Genislik(s, Tema.KucukKalin) + Tema.O(12));
            var r = new Rectangle(Width - Tema.O(24) - w, (Height - Tema.O(20)) / 2, w, Tema.O(20));
            Ciz.YuvarlakKutu(g, r, r.Height / 2f, Color.FromArgb(245, 158, 11));
            Ciz.Yazi(g, s, Tema.KucukKalin, Tema.Menu, r, TextFormatFlags.HorizontalCenter);
        }
    }
}

// =====================================================================================
//  KategoriSatiri: [renkli simge] Ad / "N dosya · boyut" / boyut çubuğu        [anahtar]
//  Anahtara tıklamak kategoriyi seçer/bırakır; satırın geri kalanına tıklamak listeyi o
//  kategoriye süzer (tarama yapıldıysa).
// =====================================================================================
public class KategoriSatiri : CizilenKontrol
{
    private bool _secili, _ustunde;
    private string _ozet = "henüz taranmadı";
    private double _oran;

    public string Kimlik { get; }
    public Color Renk { get; }
    public bool YoneticiGerekir { get; }
    /// <summary>Satır kapalıysa altında yazan neden ("yönetici gerekir", "bu bilgisayarda yok").</summary>
    public string KapaliNeden { get; set; } = "yönetici gerekir";
    public bool Secili { get => _secili; set { if (_secili == value) return; _secili = value; Invalidate(); SecimDegisti?.Invoke(this, EventArgs.Empty); } }
    public string Ozet { get => _ozet; set { _ozet = value; Invalidate(); } }
    /// <summary>Bu kategorinin, en büyük kategoriye göre boyut oranı (0–1): çubuğun dolgusu.</summary>
    public double Oran { get => _oran; set { _oran = Math.Clamp(value, 0, 1); Invalidate(); } }

    public event EventHandler? SecimDegisti;
    public event EventHandler? SuzTiklandi;

    public KategoriSatiri(string kimlik, string ad, Color renk, bool yoneticiGerekir, bool etkin)
    {
        Kimlik = kimlik; Text = ad; Renk = renk; YoneticiGerekir = yoneticiGerekir; Enabled = etkin;
        Height = Tema.O(58); Margin = new Padding(0);
        Cursor = Cursors.Hand;
        _secili = etkin;
    }

    private Rectangle AnahtarAlani => new(Width - Tema.O(46), 0, Tema.O(46), Height);

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!Enabled) return;
        if (AnahtarAlani.Contains(e.Location)) Secili = !Secili;
        else SuzTiklandi?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_ustunde && Enabled)
            Ciz.YuvarlakKutu(g, new RectangleF(0, 1, Width, Height - 2), Tema.Of(9), Tema.Zemin2);

        // Simge kutusu
        int s = Tema.O(36), p = Tema.O(8);
        var kutu = new Rectangle(p, (Height - s) / 2, s, s);
        Color renk = Enabled ? Renk : Tema.MetinSilik;
        Ciz.YuvarlakKutu(g, kutu, Tema.Of(9), Enabled ? Tema.Acik(Renk, 0.88f) : Tema.GriAcik);
        Ciz.Simge(g, YoneticiGerekir && !Enabled ? Tema.Simge.Islem : Tema.KategoriSimgesi(Kimlik), 11f, renk, kutu);

        // Ad, özet, çubuk
        int x = kutu.Right + Tema.O(12), gen = AnahtarAlani.X - x - Tema.O(8);
        Ciz.Yazi(g, Text, Tema.Kalin, Enabled ? Tema.MetinKoyu : Tema.MetinSilik, new Rectangle(x, Tema.O(7), gen, Tema.O(20)));
        if (!Enabled)
        {
            if (YoneticiGerekir)
            {
                Ciz.Simge(g, Tema.Simge.Kalkan, 8f, Tema.KalkanRengi, new Rectangle(x, Tema.O(28), Tema.O(14), Tema.O(18)));
                Ciz.Yazi(g, KapaliNeden, Tema.Kucuk, Tema.Turuncu, new Rectangle(x + Tema.O(16), Tema.O(28), gen, Tema.O(18)));
            }
            else Ciz.Yazi(g, KapaliNeden, Tema.Kucuk, Tema.MetinSilik, new Rectangle(x, Tema.O(28), gen, Tema.O(18)));
        }
        else
        {
            Ciz.Yazi(g, _ozet, Tema.Kucuk, Tema.MetinSoluk, new Rectangle(x, Tema.O(26), gen, Tema.O(18)));
            var cubuk = new RectangleF(x, Tema.O(46), gen, Tema.O(4));
            Ciz.YuvarlakKutu(g, cubuk, Tema.Of(2), Tema.GriAcik);
            if (_oran > 0) Ciz.YuvarlakKutu(g, new RectangleF(x, cubuk.Y, Math.Max(Tema.Of(4), (float)(gen * _oran)), cubuk.Height), Tema.Of(2), Renk);
        }

        // Anahtar (switch)
        int aw = Tema.O(34), ah = Tema.O(20);
        var a = new RectangleF(Width - aw - Tema.O(6), (Height - ah) / 2f, aw, ah);
        Ciz.YuvarlakKutu(g, a, ah / 2f, !Enabled ? Tema.Cizgi : _secili ? Tema.Vurgu : Tema.Kontrol);
        float d = ah - Tema.Of(6);
        float cx = _secili ? a.Right - d - Tema.Of(3) : a.X + Tema.Of(3);
        using var b = new SolidBrush(Color.White);
        g.FillEllipse(b, cx, a.Y + Tema.Of(3), d, d);
    }
}
