// =====================================================================================
//  TemizlikParcalari.cs — Temizlik sayfasına özel iki büyük kart.
// -------------------------------------------------------------------------------------
//    OzetKarti : solda kategori halkası, ortada "X GB temizlenebilir" başlığı, açıklama
//                ve üç küçük sayı (süre, kernel payı, kilitli); sağda Tara ve demo düğmeleri.
//    AltCubuk  : sayfanın altında seçim özeti ("20 dosya · 20 MB seçili") ve iki ana işlem:
//                Kuru çalıştır / Geri Dönüşüm Kutusu'na taşı.
//  Yazılar kartın kendi OnPaint'inde çizilir (Label yığını yerine): titreme olmaz, düzen
//  her pencere boyutunda aynı kalır.
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public sealed class OzetKarti : Kart
{
    public HalkaGrafik Halka { get; } = new();
    public InceIlerleme Ilerleme { get; } = new() { Visible = false };
    /// <summary>Sağdaki düğme sütunu.</summary>
    public FlowLayoutPanel Dugmeler { get; } = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Tema.Kart, Margin = new Padding(0),
    };

    public string Deger { get; set; } = "";
    public string BaslikMetni { get; set; } = "Tarama bekleniyor";
    public string Aciklama { get; set; } = "";
    public List<(string Deger, string Etiket, Color? Renk)> Sayilar { get; } = new();

    public OzetKarti()
    {
        Height = Tema.O(178);
        Padding = new Padding(0);
        Controls.Add(Halka);
        Controls.Add(Ilerleme);
        Controls.Add(Dugmeler);
        Halka.BackColor = Tema.Kart;
    }

    public void Yenile() => Invalidate();

    private Rectangle MetinAlani()
    {
        int x = Halka.Right + Tema.O(26);
        int sag = Dugmeler.Left - Tema.O(24);
        return new Rectangle(x, Tema.O(26), Math.Max(Tema.O(100), sag - x), Height - Tema.O(40));
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        int s = Height - Tema.O(30);
        Halka.SetBounds(Tema.O(20), Tema.O(15), s, s);
        Dugmeler.Location = new Point(Width - Dugmeler.Width - Tema.O(20), Tema.O(24));
        var m = MetinAlani();
        Ilerleme.SetBounds(m.X, Height - Tema.O(22), m.Width, Tema.O(4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        var m = MetinAlani();

        // Başlık: "4,9 GB" (büyük, vurgu renginde) + " temizlenebilir"
        int x = m.X, y = m.Y;
        if (Deger.Length > 0)
        {
            int w = Ciz.Genislik(Deger, Tema.DevSayi);
            Ciz.Yazi(g, Deger, Tema.DevSayi, Tema.Vurgu, new Rectangle(x - Tema.O(2), y - Tema.O(4), w + 4, Tema.O(40)));
            x += w + Tema.O(6);
        }
        // Yer darsa (küçük pencere) başlık bir boy küçük yazılır
        var bf = Deger.Length > 0 ? Tema.Kalin16 : Tema.DevSayi;
        if (x + Ciz.Genislik(BaslikMetni, bf) > m.Right) bf = Tema.Bolum;
        Ciz.Yazi(g, BaslikMetni, bf, Tema.MetinKoyu, new Rectangle(x, y - Tema.O(2), m.Right - x, Tema.O(38)));

        // Açıklama (en çok iki satır)
        TextRenderer.DrawText(g, Aciklama, Tema.Normal, new Rectangle(m.X, y + Tema.O(40), m.Width, Tema.O(42)), Tema.MetinSoluk,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl);

        // Küçük sayılar
        int sx = m.X, sy = y + Tema.O(86);
        foreach (var (deger, etiket, renk) in Sayilar)
        {
            int w = Math.Max(Ciz.Genislik(deger, Tema.OrtaSayi), Ciz.Genislik(etiket, Tema.Kucuk)) + Tema.O(30);
            if (sx + w - Tema.O(30) > m.Right) break;
            Ciz.Yazi(g, deger, Tema.OrtaSayi, renk ?? Tema.MetinKoyu, new Rectangle(sx, sy, w, Tema.O(24)));
            Ciz.Yazi(g, etiket, Tema.Kucuk, Tema.MetinSilik, new Rectangle(sx, sy + Tema.O(24), w, Tema.O(18)));
            sx += w;
        }
    }
}

public sealed class AltCubuk : Kart
{
    public string Baslik { get; set; } = "Henüz dosya seçilmedi";
    public string Alt { get; set; } = "Kalıcı silme yok · taşımadan hemen önce her dosya yeniden denetlenir";
    public bool Hazir { get; set; }
    public FlowLayoutPanel Dugmeler { get; } = new()
    {
        FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Tema.Kart, Margin = new Padding(0),
    };

    public AltCubuk()
    {
        Dock = DockStyle.Bottom;
        Height = Tema.O(72);
        Padding = new Padding(0);
        Controls.Add(Dugmeler);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        Dugmeler.Location = new Point(Width - Dugmeler.Width - Tema.O(10), (Height - Dugmeler.Height) / 2 + Tema.O(4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        int s = Tema.O(38);
        var karo = new Rectangle(Tema.O(16), (Height - s) / 2, s, s);
        Ciz.YuvarlakKutu(g, karo, Tema.Of(10), Hazir ? Tema.VurguAcik : Tema.GriAcik);
        Ciz.Simge(g, Tema.Simge.Tamam, 11f, Hazir ? Tema.Vurgu : Tema.MetinSilik, karo);
        int x = karo.Right + Tema.O(14), gen = Dugmeler.Left - x - Tema.O(12);
        Ciz.Yazi(g, Baslik, Tema.Bolum, Tema.MetinKoyu, new Rectangle(x, karo.Y - Tema.O(2), gen, Tema.O(22)));
        Ciz.Yazi(g, Alt, Tema.Kucuk, Tema.MetinSoluk, new Rectangle(x, karo.Y + Tema.O(20), gen, Tema.O(18)));
    }
}
