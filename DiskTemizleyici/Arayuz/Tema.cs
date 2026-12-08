// =====================================================================================
//  Tema.cs — Arayüzün renkleri, yazı tipleri ve sık kullanılan kontrol üreticileri.
// -------------------------------------------------------------------------------------
//  Bütün renkler tek yerde: bir rengi değiştirmek için yalnız burayı değiştirmek yeter.
//  Durum renkleri sabittir: Kilitli = turuncu, Hata = kırmızı, Taşındı = yeşil.
// =====================================================================================

using DiskTemizleyici.Tarama;

namespace DiskTemizleyici.Arayuz;

public static class Tema
{
    // --- Renk paleti ---
    public static readonly Color Lacivert = Color.FromArgb(24, 36, 64);      // üst şerit
    public static readonly Color LacivertAcik = Color.FromArgb(44, 60, 98);
    public static readonly Color Vurgu = Color.FromArgb(14, 124, 134);       // ana düğmeler (camgöbeği)
    public static readonly Color VurguKoyu = Color.FromArgb(10, 96, 104);
    public static readonly Color Arkaplan = Color.FromArgb(244, 246, 250);
    public static readonly Color Kart = Color.White;
    public static readonly Color Cizgi = Color.FromArgb(222, 226, 234);
    public static readonly Color MetinKoyu = Color.FromArgb(30, 34, 44);
    public static readonly Color MetinSoluk = Color.FromArgb(104, 112, 128);
    public static readonly Color Turuncu = Color.FromArgb(214, 110, 0);      // Kilitli
    public static readonly Color TuruncuAcik = Color.FromArgb(255, 241, 224);
    public static readonly Color Kirmizi = Color.FromArgb(192, 40, 40);      // Hata
    public static readonly Color KirmiziAcik = Color.FromArgb(253, 232, 232);
    public static readonly Color Yesil = Color.FromArgb(30, 132, 73);        // Taşındı
    public static readonly Color YesilAcik = Color.FromArgb(230, 246, 236);
    public static readonly Color Mavi = Color.FromArgb(37, 99, 195);
    public static readonly Color MaviAcik = Color.FromArgb(232, 240, 252);
    public static readonly Color Gri = Color.FromArgb(140, 146, 160);
    private static readonly Color _mor = Color.FromArgb(120, 60, 160);
    public static Color Mor() => _mor;                                        // seyrek dosya, alan analizi

    // --- Yazı tipleri ---
    public static readonly Font Normal = new("Segoe UI", 9.75f);
    public static readonly Font Kalin = new("Segoe UI Semibold", 9.75f);
    public static readonly Font Kucuk = new("Segoe UI", 8.75f);
    public static readonly Font Baslik = new("Segoe UI Semibold", 16f);
    public static readonly Font AltBaslik = new("Segoe UI", 9.5f);
    public static readonly Font Bolum = new("Segoe UI Semibold", 11.5f);
    public static readonly Font BuyukSayi = new("Segoe UI Semibold", 20f);
    public static readonly Font Kod = new("Consolas", 9.5f);

    /// <summary>Durumun metin ve arka plan rengi (listede satırı boyamak için).</summary>
    public static (Color On, Color Arka) DurumRengi(DosyaDurumu d) => d switch
    {
        DosyaDurumu.Kilitli => (Turuncu, TuruncuAcik),
        DosyaDurumu.Hata => (Kirmizi, KirmiziAcik),
        DosyaDurumu.ErisimReddedildi => (Kirmizi, KirmiziAcik),
        DosyaDurumu.Tasindi => (Yesil, YesilAcik),
        DosyaDurumu.Bulunamadi or DosyaDurumu.Degisti => (Gri, Color.FromArgb(242, 243, 246)),
        DosyaDurumu.KuruCalistirma => (Mavi, MaviAcik),
        DosyaDurumu.YenidenBaslatmada => (Color.FromArgb(120, 60, 160), Color.FromArgb(244, 236, 250)),
        _ => (MetinKoyu, Kart),
    };

    // ---------------------------------------------------------------------------------
    //  Kontrol üreticileri: her yerde aynı görünüm için.
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// UAC kalkan simgesi: Windows'ta "bu işlem yönetici ister" demenin standart yolu
    /// (Görev Yöneticisi, Denetim Masası düğmelerindeki sarı-mavi kalkan).
    /// </summary>
    public static readonly Bitmap Kalkan = new(SystemIcons.Shield.ToBitmap(), new Size(16, 16));

    /// <summary>Yönetici gerektiren düğme: yanında kalkan simgesi olur.</summary>
    public static Button YoneticiDugmesi(string metin, Color? renk = null)
    {
        var b = Dugme(metin, renk: renk);
        b.Image = Kalkan;
        b.TextImageRelation = TextImageRelation.ImageBeforeText;
        return b;
    }

    /// <summary>Düz (flat) düğme. birincil = vurgu renginde dolu düğme.</summary>
    public static Button Dugme(string metin, bool birincil = false, Color? renk = null)
    {
        var b = new Button
        {
            Text = metin,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Font = birincil ? Kalin : Normal,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(3, 3, 6, 3),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        Color r = renk ?? Vurgu;
        if (birincil)
        {
            b.BackColor = r; b.ForeColor = Color.White;
            b.FlatAppearance.BorderColor = r;
            b.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(r, 0.1f);
        }
        else
        {
            b.BackColor = Kart; b.ForeColor = renk ?? MetinKoyu;
            b.FlatAppearance.BorderColor = Cizgi;
            b.FlatAppearance.MouseOverBackColor = Arkaplan;
        }
        return b;
    }

    public static Label Etiket(string metin, Font? yazi = null, Color? renk = null) => new()
    {
        Text = metin, AutoSize = true, Font = yazi ?? Normal, ForeColor = renk ?? MetinKoyu,
        Margin = new Padding(3, 6, 3, 3), BackColor = Color.Transparent,
    };

    /// <summary>Açıklama kutusu: solda renkli şerit, içinde kaydırılabilir metin (sunumda okunur).</summary>
    public static Panel BilgiKutusu(string metin, Color serit, int yukseklik = 64)
    {
        var p = new Panel { Dock = DockStyle.Top, Height = yukseklik + 14, BackColor = Kart, Padding = new Padding(14, 8, 10, 8), Margin = new Padding(0, 0, 0, 8) };
        var s = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = serit };
        var l = new Label { Dock = DockStyle.Fill, Text = metin, Font = Normal, ForeColor = MetinKoyu, Padding = new Padding(10, 0, 0, 0) };
        p.Controls.Add(l); p.Controls.Add(s);
        return p;
    }

    /// <summary>Yatay düğme sırası.</summary>
    public static FlowLayoutPanel DugmeSirasi(DockStyle dock = DockStyle.Top) => new()
    {
        Dock = dock, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Color.Transparent,
        Padding = new Padding(0, 4, 0, 4),
    };

    /// <summary>Ayrıntı listesi (normal mod ListView) — çift tamponlu, titremesiz.</summary>
    public static HizliListe Liste(params (string Baslik, int Genislik)[] sutunlar)
    {
        var l = new HizliListe { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false, HideSelection = false, Font = Normal, BorderStyle = BorderStyle.None };
        foreach (var (b, g) in sutunlar) l.Columns.Add(b, g);
        return l;
    }
}

/// <summary>Titremeyi önlemek için DoubleBuffered açık ListView.</summary>
public class HizliListe : ListView
{
    public HizliListe()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}
