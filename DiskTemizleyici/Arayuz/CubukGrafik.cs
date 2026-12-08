// =====================================================================================
//  CubukGrafik.cs — Kendi çizdiğimiz yatay çubuk grafik (hata çubuklu).
// -------------------------------------------------------------------------------------
//  .NET 8 WinForms'ta hazır grafik bileşeni (Chart) yoktur; dış kütüphane eklememek için
//  basit bir grafik kontrolünü GDI+ ile kendimiz çiziyoruz. Her çubuk: etiket, değer ve
//  isteğe bağlı ± standart sapma (ince "bıyık" çizgisi). Ölçüm karşılaştırması ve alan
//  analizinde kullanılır.
// =====================================================================================

using System.Drawing.Drawing2D;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed class CubukGrafik : Control
{
    public sealed record Cubuk(string Etiket, double Deger, double Sapma = 0, Color? Renk = null, string? DegerMetni = null);

    private List<Cubuk> _cubuklar = new();
    public string Baslik { get; set; } = "";
    public string Birim { get; set; } = "";
    /// <summary>Hiç çubuk yokken gösterilen yazı.</summary>
    public string BosMesaj { get; set; } = "Henüz veri yok.";

    private static Color[] Palet => new[]
    {
        Tema.Vurgu, Tema.Mavi, Tema.Turuncu, Tema.Mor, Tema.Yesil, Tema.Kirmizi,
    };

    public CubukGrafik()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Tema.Kart;
        Font = Tema.Normal;
    }

    public void Ayarla(string baslik, string birim, IEnumerable<Cubuk> cubuklar)
    {
        Baslik = baslik; Birim = birim; _cubuklar = cubuklar.ToList();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        int ust = Tema.O(4);
        if (Baslik.Length > 0)
        {
            Ciz.Yazi(g, Baslik, Tema.Kalin, Tema.MetinKoyu, new Rectangle(0, ust, Width, Tema.O(22)));
            ust += Tema.O(32);
        }
        if (_cubuklar.Count == 0)
        {
            Ciz.Yazi(g, BosMesaj, Tema.Normal, Tema.MetinSilik, new Rectangle(0, ust, Width, Tema.O(22)));
            return;
        }

        int etiketGen = _cubuklar.Max(c => Ciz.Genislik(c.Etiket, Font)) + Tema.O(14);
        int solX = etiketGen;
        int sagBosluk = Tema.O(130);
        int alanGen = Math.Max(Tema.O(40), Width - solX - sagBosluk);
        float satirYuk = Math.Min(Tema.Of(40), (Height - ust - Tema.O(6)) / (float)_cubuklar.Count);
        float cubukYuk = Math.Min(Tema.Of(22), satirYuk * 0.62f);
        double enBuyuk = Math.Max(1e-9, _cubuklar.Max(c => c.Deger + c.Sapma));

        for (int i = 0; i < _cubuklar.Count; i++)
        {
            var c = _cubuklar[i];
            float y = ust + i * satirYuk;
            float ortaY = y + satirYuk / 2;
            Ciz.Yazi(g, c.Etiket, Font, Tema.MetinKoyu, new Rectangle(0, (int)y, etiketGen - Tema.O(12), (int)satirYuk), TextFormatFlags.Right);

            // Arka iz (gri) + değer çubuğu (yuvarlak köşeli)
            var iz = new RectangleF(solX, ortaY - cubukYuk / 2, alanGen, cubukYuk);
            Ciz.YuvarlakKutu(g, iz, Tema.Of(5), Tema.Zemin2);
            float gen = (float)(c.Deger / enBuyuk * alanGen);
            var renk = c.Renk ?? Palet[i % Palet.Length];
            if (gen > 0) Ciz.YuvarlakKutu(g, new RectangleF(solX, iz.Y, Math.Max(Tema.Of(3), gen), cubukYuk), Tema.Of(5), renk);

            // ± standart sapma bıyığı
            if (c.Sapma > 0)
            {
                float x1 = (float)((c.Deger - c.Sapma) / enBuyuk * alanGen) + solX;
                float x2 = (float)((c.Deger + c.Sapma) / enBuyuk * alanGen) + solX;
                using var p = new Pen(Tema.MetinKoyu, Tema.Of(1.5f));
                g.DrawLine(p, x1, ortaY, x2, ortaY);
                g.DrawLine(p, x1, ortaY - cubukYuk / 3, x1, ortaY + cubukYuk / 3);
                g.DrawLine(p, x2, ortaY - cubukYuk / 3, x2, ortaY + cubukYuk / 3);
            }

            string metin = c.DegerMetni ?? (Bicim.Ondalik(c.Deger) + (c.Sapma > 0 ? " ± " + Bicim.Ondalik(c.Sapma) : "") + " " + Birim);
            int xm = solX + (int)Math.Max(gen, (float)((c.Deger + c.Sapma) / enBuyuk * alanGen)) + Tema.O(8);
            if (xm > solX + alanGen - Tema.O(4)) xm = solX + alanGen + Tema.O(8);
            Ciz.Yazi(g, metin, Tema.KucukKalin, Tema.MetinSoluk, new Rectangle(xm, (int)y, Width - xm, (int)satirYuk));
        }
    }
}
