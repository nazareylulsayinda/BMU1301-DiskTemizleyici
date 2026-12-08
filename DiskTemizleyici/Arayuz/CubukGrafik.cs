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

    private static readonly Color[] Palet =
    {
        Color.FromArgb(14, 124, 134), Color.FromArgb(37, 99, 195), Color.FromArgb(214, 110, 0),
        Color.FromArgb(120, 60, 160), Color.FromArgb(30, 132, 73), Color.FromArgb(192, 40, 40),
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
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        float olcek = DeviceDpi / 96f;
        float ust = 10 * olcek;
        if (Baslik.Length > 0)
        {
            g.DrawString(Baslik, Tema.Kalin, new SolidBrush(Tema.MetinKoyu), 12 * olcek, ust);
            ust += Tema.Kalin.GetHeight(g) + 8 * olcek;
        }
        if (_cubuklar.Count == 0)
        {
            g.DrawString("Henüz veri yok.", Tema.Normal, new SolidBrush(Tema.MetinSoluk), 12 * olcek, ust);
            return;
        }

        float etiketGen = _cubuklar.Max(c => g.MeasureString(c.Etiket, Font).Width) + 20 * olcek;
        float solX = 12 * olcek + etiketGen;
        float sagBosluk = 150 * olcek;
        float alanGen = Math.Max(40, Width - solX - sagBosluk);
        float satirYuk = Math.Min(38 * olcek, (Height - ust - 10 * olcek) / _cubuklar.Count);
        float cubukYuk = satirYuk * 0.6f;
        double enBuyuk = Math.Max(1e-9, _cubuklar.Max(c => c.Deger + c.Sapma));

        using var metinFircasi = new SolidBrush(Tema.MetinKoyu);
        using var solukFirca = new SolidBrush(Tema.MetinSoluk);
        using var cizgi = new Pen(Tema.Cizgi);
        g.DrawLine(cizgi, solX, ust, solX, ust + satirYuk * _cubuklar.Count);

        for (int i = 0; i < _cubuklar.Count; i++)
        {
            var c = _cubuklar[i];
            float y = ust + i * satirYuk;
            float ortaY = y + satirYuk / 2;
            var etiketBoyut = g.MeasureString(c.Etiket, Font);
            g.DrawString(c.Etiket, Font, metinFircasi, solX - etiketBoyut.Width - 8 * olcek, ortaY - etiketBoyut.Height / 2);

            float gen = (float)(c.Deger / enBuyuk * alanGen);
            var renk = c.Renk ?? Palet[i % Palet.Length];
            using (var f = new SolidBrush(renk))
                g.FillRectangle(f, solX, ortaY - cubukYuk / 2, Math.Max(1, gen), cubukYuk);

            // ± standart sapma bıyığı
            if (c.Sapma > 0)
            {
                float x1 = (float)((c.Deger - c.Sapma) / enBuyuk * alanGen) + solX;
                float x2 = (float)((c.Deger + c.Sapma) / enBuyuk * alanGen) + solX;
                using var p = new Pen(Tema.MetinKoyu, 1.5f * olcek);
                g.DrawLine(p, x1, ortaY, x2, ortaY);
                g.DrawLine(p, x1, ortaY - cubukYuk / 3, x1, ortaY + cubukYuk / 3);
                g.DrawLine(p, x2, ortaY - cubukYuk / 3, x2, ortaY + cubukYuk / 3);
            }

            string metin = c.DegerMetni ?? (Bicim.Ondalik(c.Deger) + (c.Sapma > 0 ? " ± " + Bicim.Ondalik(c.Sapma) : "") + " " + Birim);
            float xm = solX + (float)((c.Deger + c.Sapma) / enBuyuk * alanGen) + 8 * olcek;
            g.DrawString(metin, Tema.Kucuk, solukFirca, xm, ortaY - Tema.Kucuk.GetHeight(g) / 2);
        }
    }
}
