// =====================================================================================
//  InceKaydirma.cs — Windows'un kalın gri kaydırma çubuğu yerine ince, modern bir çubuk.
// -------------------------------------------------------------------------------------
//  Yöntem ("kırpma hilesi"): içerik (liste, panel, zengin metin) kabından kaydırma çubuğu
//  genişliği kadar GENİŞ (ve yatay çubuk yüksekliği kadar UZUN) yerleştirilir. Kap taşan
//  kısmı kırptığı için Windows'un kendi çubukları görünmez ama ÇALIŞMAYA devam eder:
//  fare tekerleği, klavye, seçimi görünür kılma (EnsureVisible) olduğu gibi işler.
//  Sağ kenara kendi çizdiğimiz ince çubuk konur. Konumu, GetScrollInfo ile Windows'un
//  çubuğundan okunur (60 ms'de bir, yalnız görünürken). Çubuk sürüklenince içerik kaydırılır:
//    ListView     → TopItem (en üstteki satır)
//    Panel        → AutoScrollPosition
//    RichTextBox  → EM_SETSCROLLPOS (piksel)
//    TextBox      → EM_LINESCROLL (satır)
//  Çubuk normalde 4 piksel incedir; fare yaklaşınca 8 piksele genişler.
// =====================================================================================

using DiskTemizleyici.Native;

namespace DiskTemizleyici.Arayuz;

public sealed class InceKaydirma : Panel
{
    public Control Icerik { get; }
    private readonly Cubuk _cubuk;
    private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 60 };
    private bool _paneldeCubukVar;

    /// <summary>İçeriğin gerçekten görünen genişliği (ince çubuk hariç). Liste sütunları buna sığdırılır.</summary>
    public int GorunurGenislik => ClientSize.Width - Tema.O(12);

    public InceKaydirma(Control icerik)
    {
        Icerik = icerik;
        Dock = DockStyle.Fill;
        BackColor = icerik.BackColor;
        icerik.Dock = DockStyle.None;
        icerik.Location = Point.Empty;
        _cubuk = new Cubuk(this);
        Controls.Add(icerik);
        Controls.Add(_cubuk);
        _cubuk.BringToFront();
        _zaman.Tick += (_, _) =>
        {
            if (Icerik is ScrollableControl sc && sc.VerticalScroll.Visible != _paneldeCubukVar) PerformLayout();
            _cubuk.Guncelle();
        };
        VisibleChanged += (_, _) => _zaman.Enabled = Visible;
        BackColorChanged += (_, _) => _cubuk.Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        // Liste ve zengin metinde Windows çubuğu hep vardır (sağa taşırılıp gizlenir). Panelde ise
        // çubuk yalnız gerektiğinde çıkar; yoksa içerik kaba tam oturur (satırların sağı kırpılmasın).
        _paneldeCubukVar = Icerik is ScrollableControl sc && sc.VerticalScroll.Visible;
        // İnce çubuk içeriğin sağ kenarının üstünde durur: panelde çubuk varken satırlar ona yer
        // bıraksın (yoksa kategori satırlarının sağındaki anahtarlar çubuğun altında kalıyordu).
        if (Icerik is Panel pnl)
        {
            int sag = _paneldeCubukVar ? Tema.O(12) : 0;
            if (pnl.Padding.Right != sag) pnl.Padding = new Padding(pnl.Padding.Left, pnl.Padding.Top, sag, pnl.Padding.Bottom);
        }
        int ek = Icerik is ListView or TextBoxBase || _paneldeCubukVar ? SystemInformation.VerticalScrollBarWidth : 0;
        Icerik.Bounds = new Rectangle(0, 0, ClientSize.Width + ek,
                                      ClientSize.Height + (Icerik is ListView ? SystemInformation.HorizontalScrollBarHeight : 0));
        _cubuk.Bounds = new Rectangle(ClientSize.Width - Tema.O(12), 0, Tema.O(12), ClientSize.Height);
        _cubuk.Guncelle();
    }

    protected override void Dispose(bool disposing) { if (disposing) _zaman.Dispose(); base.Dispose(disposing); }

    /// <summary>Kaydırma konumunu 0..1 oranına göre ayarlar.</summary>
    private void Kaydir(double oran, GorunumApi.SCROLLINFO si)
    {
        oran = Math.Clamp(oran, 0, 1);
        switch (Icerik)
        {
            case ListView lv when lv.Items.Count > 0:
                int gorunen = Math.Max(1, (int)si.nPage);
                int ilk = (int)Math.Round(oran * Math.Max(0, lv.Items.Count - gorunen));
                try { lv.TopItem = lv.Items[Math.Clamp(ilk, 0, lv.Items.Count - 1)]; } catch { /* sanal liste vb. */ }
                break;
            case RichTextBox rtb:
                var p = new Point(0, (int)Math.Round(oran * Math.Max(0, si.nMax - (int)si.nPage + 1)));
                GorunumApi.SendMessage(rtb.Handle, GorunumApi.EM_SETSCROLLPOS, IntPtr.Zero, ref p);
                break;
            case TextBox tb:
                // Düz metin kutusunda birim satırdır: ilk görünen satırla hedef arasındaki fark kadar kaydır
                int hedefSatir = (int)Math.Round(oran * Math.Max(0, si.nMax - (int)si.nPage + 1));
                int ilkSatir = (int)GorunumApi.Gonder(tb.Handle, 0x00CE, IntPtr.Zero, IntPtr.Zero);          // EM_GETFIRSTVISIBLELINE
                GorunumApi.Gonder(tb.Handle, 0x00B6, IntPtr.Zero, (IntPtr)(hedefSatir - ilkSatir));          // EM_LINESCROLL
                break;
            case ScrollableControl sc:
                int y = (int)Math.Round(oran * Math.Max(0, si.nMax - (int)si.nPage + 1));
                sc.AutoScrollPosition = new Point(0, y);
                break;
        }
        _cubuk.Guncelle();
    }

    // ---------------------------------------------------------------------------------
    //  Kendi çizdiğimiz ince çubuk
    // ---------------------------------------------------------------------------------
    private sealed class Cubuk : CizilenKontrol
    {
        private readonly InceKaydirma _kap;
        private GorunumApi.SCROLLINFO _si;
        private bool _var, _ustunde, _surukleniyor;
        private int _tutmaFarki;
        private float _gen;   // 0 = ince, 1 = geniş (animasyonlu)
        private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };

        public Cubuk(InceKaydirma kap)
        {
            _kap = kap;
            Cursor = Cursors.Default;
            _anim.Tick += (_, _) =>
            {
                float hedef = _ustunde || _surukleniyor ? 1 : 0;
                _gen += Math.Sign(hedef - _gen) * 0.2f;
                if (Math.Abs(hedef - _gen) < 0.2f) { _gen = hedef; _anim.Stop(); }
                Invalidate();
            };
        }

        protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.Clear(_kap.BackColor);

        public void Guncelle()
        {
            if (!_kap.Icerik.IsHandleCreated) return;
            bool var = GorunumApi.DikeyKaydirma(_kap.Icerik.Handle, out var si) && si.nPage > 0 && si.nMax - si.nMin + 1 > si.nPage;
            if (var == _var && si.nPos == _si.nPos && si.nMax == _si.nMax && si.nPage == _si.nPage) return;
            _var = var; _si = si;
            Invalidate();
        }

        private RectangleF Tutamac()
        {
            int aralik = _si.nMax - _si.nMin + 1;
            float yuk = Math.Max(Tema.O(28), Height * (float)_si.nPage / aralik);
            float kaydirilabilir = Math.Max(1, aralik - (int)_si.nPage);
            float y = (Height - yuk) * (_si.nPos - _si.nMin) / kaydirilabilir;
            float gen = Tema.Of(4 + 4 * _gen);
            return new RectangleF(Width - gen - Tema.Of(3), y + Tema.Of(3), gen, yuk - Tema.Of(6));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!_var) return;
            var g = e.Graphics;
            if (_gen > 0)
            {
                var iz = new RectangleF(Width - Tema.Of(11), Tema.Of(2), Tema.Of(8), Height - Tema.Of(4));
                Ciz.YuvarlakKutu(g, iz, Tema.Of(4), Color.FromArgb((int)(70 * _gen), Tema.Kontrol));
            }
            var t = Tutamac();
            var renk = _surukleniyor ? Tema.MetinSoluk : _ustunde ? Tema.MetinSilik : Tema.Kontrol;
            Ciz.YuvarlakKutu(g, t, t.Width / 2, renk);
        }

        protected override void OnMouseEnter(EventArgs e) { _ustunde = true; _anim.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _ustunde = false; _anim.Start(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!_var || e.Button != MouseButtons.Left) return;
            var t = Tutamac();
            if (e.Y >= t.Top && e.Y <= t.Bottom) _tutmaFarki = (int)(e.Y - t.Top);
            else { _tutmaFarki = (int)(t.Height / 2); Surukle(e.Y); }   // boş yere tık: oraya atla
            _surukleniyor = true; Capture = true; Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_surukleniyor) Surukle(e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _surukleniyor = false; Capture = false; _anim.Start(); Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            // Tekerlek çubuğun üstündeyken de içerik kaysın: mesajı içeriğe ilet
            var ekran = PointToScreen(e.Location);
            GorunumApi.Gonder(_kap.Icerik.Handle, 0x020A, (IntPtr)((e.Delta & 0xFFFF) << 16), (IntPtr)((ekran.Y << 16) | (ekran.X & 0xFFFF)));
        }

        private void Surukle(int fareY)
        {
            var t = Tutamac();
            float bosluk = Math.Max(1, Height - t.Height - Tema.Of(6));
            _kap.Kaydir((fareY - _tutmaFarki - Tema.Of(3)) / bosluk, _si);
        }

        protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }
    }
}
