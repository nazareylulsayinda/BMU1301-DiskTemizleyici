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
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public sealed class GecisPerdesi : Form
{
    private readonly Bitmap _goruntu;

    private GecisPerdesi(Bitmap goruntu, Rectangle ekranda)
    {
        _goruntu = goruntu;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Bounds = ekranda;
        BackgroundImage = goruntu;
        BackgroundImageLayout = ImageLayout.None;
        Opacity = 0.999;   // katmanlı pencere
    }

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
        var p = new GecisPerdesi(bm, r);
        p.Show(form);
        p.Update();
        return p;
    }

    /// <summary>Perdeyi verilen sürede saydamlaştırıp kapatır.</summary>
    public void Kaldir(int sureMs = 200)
    {
        Animasyon.Baslat(sureMs, o => { if (!IsDisposed) Opacity = Math.Max(0.0, 0.999 * (1 - o)); }, () => { Close(); Dispose(); });
    }

    protected override void Dispose(bool disposing) { if (disposing) _goruntu.Dispose(); base.Dispose(disposing); }
}
