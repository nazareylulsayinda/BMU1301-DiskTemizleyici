// =====================================================================================
//  OnayPenceresi.cs — Rıza ilkesi (C5): geri dönüşü zor her işlemden önce açık onay.
// -------------------------------------------------------------------------------------
//  MessageBox yerine kendi penceremiz: büyük ve okunur metin, işlemin rengini taşıyan simge
//  (camgöbeği = Geri Dönüşüm Kutusu'na taşı, kırmızı = kalıcı silme) ve varsayılan düğmenin
//  "Vazgeç" olması (yanlışlıkla Enter'a basılırsa hiçbir şey olmaz).
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public sealed class OnayPenceresi : Form
{
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.GorunumApi.PencereTemasi(Handle, Tema.Karanlik, Tema.Cizgi);   // başlık çubuğu temaya uysun
    }

    private readonly Color _renk;
    private readonly bool _tehlikeli;

    private OnayPenceresi(string baslik, string anaMetin, string ayrinti, string onayDugmesi, Color renk)
    {
        _renk = renk;
        _tehlikeli = renk.ToArgb() == Tema.Kirmizi.ToArgb();
        Text = baslik;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Kart;
        Font = Tema.Normal;
        AutoScaleMode = AutoScaleMode.None;     // boyutlar Tema.O() ile ölçeklenir
        Icon = UygulamaSimgesi.Al();
        int gen = Tema.O(580), sol = Tema.O(96), sag = Tema.O(28);

        var ana = new Label { Text = anaMetin, Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, MaximumSize = new Size(gen - sol - sag, 0), Location = new Point(sol, Tema.O(28)) };
        Controls.Add(ana);
        var detay = new Label { Text = ayrinti, Font = Tema.Normal, ForeColor = Tema.MetinSoluk, AutoSize = true, MaximumSize = new Size(gen - sol - sag, 0) };
        Controls.Add(detay);
        detay.Location = new Point(sol, ana.Bottom + Tema.O(12));

        // Alt şerit: açık gri zemin üzerinde sağa yaslı düğmeler
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Tema.O(68), FlowDirection = FlowDirection.RightToLeft, BackColor = Tema.Zemin2, Padding = Tema.O(0, 16, 20, 0) };
        var vazgec = new ModernDugme("Vazgeç", null, DugmeTuru.Ikincil, null) { DialogResult = DialogResult.Cancel, Margin = new Padding(0) };
        var tamam = new ModernDugme(onayDugmesi, _tehlikeli ? Tema.Simge.Uyari : Tema.Simge.Cop, DugmeTuru.Ana, renk) { DialogResult = DialogResult.OK, Margin = Tema.O(0, 0, 10, 0) };
        alt.Controls.Add(vazgec);
        alt.Controls.Add(tamam);
        Controls.Add(alt);

        ClientSize = new Size(gen, detay.Bottom + Tema.O(28) + alt.Height);
        AcceptButton = vazgec;   // Enter = Vazgeç (güvenli varsayılan)
        CancelButton = vazgec;
        Shown += (_, _) => vazgec.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        // Sol üstte işlemin renginde yuvarlak simge karosu
        var karo = new Rectangle(Tema.O(28), Tema.O(26), Tema.O(48), Tema.O(48));
        Ciz.YuvarlakKutu(e.Graphics, karo, Tema.Of(14), Tema.Acik(_renk, 0.86f));
        Ciz.Simge(e.Graphics, _tehlikeli ? Tema.Simge.Uyari : Tema.Simge.Cop, 16f, _renk, karo);
    }

    /// <summary>Onay penceresini gösterir; kullanıcı onay düğmesine bastıysa true.</summary>
    public static bool Sor(IWin32Window? sahip, string baslik, string anaMetin, string ayrinti, string onayDugmesi, Color? serit = null)
    {
        using var p = new OnayPenceresi(baslik, anaMetin, ayrinti, onayDugmesi, serit ?? Tema.Vurgu);
        return p.ShowDialog(sahip) == DialogResult.OK;
    }
}
