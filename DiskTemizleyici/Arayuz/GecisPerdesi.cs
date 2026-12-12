// =====================================================================================
//  GecisPerdesi.cs — Sayfa ve tema değişirken yumuşak geçiş (çapraz solma, "crossfade").
// -------------------------------------------------------------------------------------
//  1. Değişiklikten ÖNCE, kontrolün ekrandaki görüntüsü alınır (CopyFromScreen).
//  2. Bu görüntü, kontrolün tam üstünde kenarlıksız, tıklamayı geçiren, katmanlı (layered)
//     küçük bir pencerede gösterilir — kullanıcı hâlâ eski görüntüyü görür.
//  3. Altta sayfa/tema değiştirilir.
//  4. Perde ~200 ms içinde saydamlaşır: eski görüntü yenisine yumuşakça dönüşür.
//  Katmanlı pencereyi Windows'un masaüstü birleştiricisi (DWM) karıştırır; yani alttaki
//  GERÇEK yeni sayfanın pikselleriyle karışır (ekran görüntüsü taklidi değildir).
//  Gri flaş düzeltmesi (12.12.2026): perde önce tamamen saydam açılır, görüntü tek seferde
//  (çift tamponla) çizilir, ancak ondan sonra görünür yapılır. Arka plan rengi de Windows'un
//  varsayılan açık grisi yerine sayfanın kendi rengidir; karanlık temada açık gri bir
//  dikdörtgen bir an görünüyordu.
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public sealed class GecisPerdesi : Form
{
    private const double TamGorunur = 0.999;   // 1.0 olursa pencere katmanlı olmaktan çıkar
    private readonly Bitmap _goruntu;

    private GecisPerdesi(Bitmap goruntu, Rectangle ekranda, Color arkaplan)
    {
        _goruntu = goruntu;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Bounds = ekranda;
        BackColor = arkaplan;
        Opacity = 0;       // katmanlı pencere; görüntü çizilene kadar görünmez
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }   // arka planı ayrıca boyama: titremez

    protected override void OnPaint(PaintEventArgs e) => e.Graphics.DrawImageUnscaled(_goruntu, 0, 0);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000020 | 0x00000080;   // NOACTIVATE | TRANSPARENT (tık geçer) | TOOLWINDOW
            return cp;
        }
    }

    /// <summary>
    /// Kontrolün şu anki görüntüsünü üstüne perde olarak koyar. Pencere görünmüyorsa ya da
    /// önde değilse null döner (o zaman geçiş animasyonsuz olur).
    /// </summary>
    public static GecisPerdesi? Ort(Control kontrol)
    {
        var form = kontrol.FindForm();
        if (form == null || !form.Visible || form.WindowState == FormWindowState.Minimized || Form.ActiveForm != form
            || kontrol.Width <= 0 || kontrol.Height <= 0) return null;
        var r = kontrol.RectangleToScreen(kontrol.ClientRectangle);
        var bm = new Bitmap(r.Width, r.Height);
        using (var g = Graphics.FromImage(bm)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        var p = new GecisPerdesi(bm, r, kontrol.BackColor);
        p.Show(form);
        p.Update();              // görüntü saydamken tamamen çizilir
        p.Opacity = TamGorunur;  // ancak şimdi görünür olur: yarım çizilmiş kare yok
        return p;
    }

    /// <summary>Perdeyi verilen sürede saydamlaştırıp kapatır.</summary>
    public void Kaldir(int sureMs = 200)
    {
        Animasyon.Baslat(sureMs, o => { if (!IsDisposed) Opacity = Math.Max(0.0, TamGorunur * (1 - o)); }, () => { Close(); Dispose(); });
    }

    protected override void Dispose(bool disposing) { if (disposing) _goruntu.Dispose(); base.Dispose(disposing); }
}
