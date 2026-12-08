// =====================================================================================
//  Bildirim.cs — Sağ altta beliren, kendiliğinden kaybolan bildirim balonları ("toast").
// -------------------------------------------------------------------------------------
//  Klasik MessageBox her bilgi için pencereyi kilitler ve "Tamam"a basmayı bekler. Yalnız
//  BİLGİ veren mesajlar (ör. "CSV yazıldı") artık ana pencerenin sağ alt köşesinde bir balon
//  olarak görünür: yumuşakça yukarı kayarak belirir, birkaç saniye sonra solarak kaybolur.
//  Fare üstündeyken süre durur; tıklayınca kapanır. Birden çok balon üst üste dizilir.
//  ONAY isteyen sorular (taşı, kalıcı sil...) balon OLMAZ; onlar yine modal pencere ile sorulur.
//
//  Teknik: kenarlıksız, etkinleşmeyen (ShowWithoutActivation) ve sahibi ana pencere olan
//  küçük bir Form. Saydamlık için Opacity (katmanlı pencere, WS_EX_LAYERED) kullanılır.
// =====================================================================================

using DiskTemizleyici.Native;

namespace DiskTemizleyici.Arayuz;

public enum BildirimTuru { Bilgi, Basari, Uyari, Hata }

public sealed class Bildirim : Form
{
    private static readonly List<Bildirim> Acik = new();

    private readonly Form _sahip;
    private readonly string _baslik, _metin;
    private readonly BildirimTuru _tur;
    private readonly int _sureMs;
    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 30 };
    private int _gecen;
    private bool _ustunde, _kapaniyor;
    private float _kayma = 1;    // 1 = 14 px aşağıda, 0 = yerinde (belirme animasyonu)

    /// <summary>Ana pencerenin sağ altında bir bildirim gösterir.</summary>
    public static void Goster(Form sahip, string baslik, string metin, BildirimTuru tur = BildirimTuru.Bilgi)
    {
        if (sahip.IsDisposed || !sahip.Visible) return;
        var b = new Bildirim(sahip, baslik, CalismaModu.Goster(metin), tur);
        Acik.Insert(0, b);
        b.Show(sahip);
        Diz(sahip);
    }

    private Bildirim(Form sahip, string baslik, string metin, BildirimTuru tur)
    {
        _sahip = sahip; _baslik = baslik; _metin = metin; _tur = tur;
        _sureMs = Math.Clamp(3500 + metin.Length * 35, 4500, 11000);   // uzun mesaj daha uzun kalır
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Tema.Kart;
        DoubleBuffered = true;
        Opacity = 0;
        Font = Tema.Normal;
        Width = Tema.O(380);
        int metinYuk = TextRenderer.MeasureText(metin, Tema.Normal, new Size(Width - Tema.O(84), 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        Height = Tema.O(14 + 24 + 16) + Math.Min(metinYuk, Tema.O(160));
        Cursor = Cursors.Hand;
        _zaman.Tick += (_, _) => Tik();
        _zaman.Start();
        sahip.Move += SahipDegisti;
        sahip.Resize += SahipDegisti;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ClassStyle |= 0x00020000;          // CS_DROPSHADOW: alt gölge
            cp.ExStyle |= 0x08000000;             // WS_EX_NOACTIVATE: tıklanınca bile odak çalmaz
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PencereApi.KoseleriYuvarla(Handle);
        GorunumApi.PencereTemasi(Handle, Tema.Karanlik, Tema.Cizgi);
    }

    private void SahipDegisti(object? s, EventArgs e) => Diz(_sahip);

    /// <summary>Açık balonları sahibin sağ altından yukarı doğru dizer.</summary>
    private static void Diz(Form sahip)
    {
        if (sahip.WindowState == FormWindowState.Minimized) return;
        var alan = sahip.RectangleToScreen(sahip.ClientRectangle);
        int y = alan.Bottom - Tema.O(22);
        foreach (var b in Acik.Where(x => x._sahip == sahip))
        {
            y -= b.Height;
            b.Location = new Point(alan.Right - b.Width - Tema.O(22), y + (int)(Tema.O(14) * b._kayma));
            y -= Tema.O(10);
        }
    }

    private Color Renk => _tur switch
    {
        BildirimTuru.Basari => Tema.Yesil,
        BildirimTuru.Uyari => Tema.Turuncu,
        BildirimTuru.Hata => Tema.Kirmizi,
        _ => Tema.VurguYazi,
    };

    private void Tik()
    {
        if (_kapaniyor)
        {
            Opacity = Math.Max(0, Opacity - 0.12);
            if (Opacity <= 0) Kapat();
            return;
        }
        if (Opacity < 1 || _kayma > 0)
        {
            Opacity = Math.Min(1, Opacity + 0.14);
            _kayma = Math.Max(0, _kayma - 0.14f);
            Diz(_sahip);
        }
        if (!_ustunde) _gecen += _zaman.Interval;
        if (_gecen >= _sureMs) _kapaniyor = true;
        Invalidate(new Rectangle(0, Height - Tema.O(4), Width, Tema.O(4)));
    }

    private void Kapat() => Close();

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        _zaman.Stop();
        Acik.Remove(this);
        _sahip.Move -= SahipDegisti;
        _sahip.Resize -= SahipDegisti;
        Diz(_sahip);
    }

    protected override void OnMouseEnter(EventArgs e) { _ustunde = true; base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _ustunde = false; base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); _kapaniyor = true; }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Tema.Kart);
        using (var p = new Pen(Tema.Cizgi)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        var renk = Renk;

        // Solda renkli daire içinde simge
        var daire = new Rectangle(Tema.O(16), Tema.O(16), Tema.O(32), Tema.O(32));
        Ciz.YuvarlakKutu(g, daire, daire.Width / 2f, Tema.Acik(renk, 0.84f));
        string simge = _tur switch { BildirimTuru.Basari => Tema.Simge.Tamam, BildirimTuru.Uyari or BildirimTuru.Hata => Tema.Simge.Uyari, _ => Tema.Simge.Bilgi };
        Ciz.Simge(g, simge, 11f, renk, daire);

        int x = daire.Right + Tema.O(14), gen = Width - x - Tema.O(36);
        Ciz.Yazi(g, _baslik, Tema.Kalin, Tema.MetinKoyu, new Rectangle(x, Tema.O(14), gen, Tema.O(22)));
        TextRenderer.DrawText(g, _metin, Tema.Normal, new Rectangle(x, Tema.O(38), Width - x - Tema.O(18), Height - Tema.O(38 + 12)),
            Tema.MetinSoluk, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        Ciz.Simge(g, Tema.Simge.Kapat, 7f, Tema.MetinSilik, new Rectangle(Width - Tema.O(32), Tema.O(12), Tema.O(20), Tema.O(20)));

        // Altta kalan süre çizgisi
        float oran = 1 - Math.Min(1f, _gecen / (float)_sureMs);
        using (var b = new SolidBrush(Tema.CizgiAcik)) g.FillRectangle(b, 1, Height - Tema.O(3) - 1, Width - 2, Tema.O(3));
        using (var b = new SolidBrush(renk)) g.FillRectangle(b, 1, Height - Tema.O(3) - 1, (Width - 2) * oran, Tema.O(3));
    }

    protected override void Dispose(bool disposing) { if (disposing) _zaman.Dispose(); base.Dispose(disposing); }
}

/// <summary>Küçük animasyon yardımcısı: verilen sürede 0→1 arası yumuşatılmış (ease-out) değer üretir.</summary>
public static class Animasyon
{
    public static void Baslat(int sureMs, Action<float> adim, Action? bitti = null)
    {
        var saat = System.Diagnostics.Stopwatch.StartNew();
        var t = new System.Windows.Forms.Timer { Interval = 15 };
        t.Tick += (_, _) =>
        {
            float o = Math.Min(1f, saat.ElapsedMilliseconds / (float)sureMs);
            adim(1 - (float)Math.Pow(1 - o, 3));      // ease-out cubic: hızlı başlar, yumuşak durur
            if (o >= 1) { t.Stop(); t.Dispose(); bitti?.Invoke(); }
        };
        adim(0);
        t.Start();
    }
}
