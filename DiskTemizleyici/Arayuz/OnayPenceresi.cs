// =====================================================================================
//  OnayPenceresi.cs — Rıza ilkesi (C5): geri dönüşü zor her işlemden önce açık onay.
// -------------------------------------------------------------------------------------
//  MessageBox yerine kendi penceremiz: büyük ve okunur metin, renkli uyarı şeridi ve
//  varsayılan düğmenin "Vazgeç" olması (yanlışlıkla Enter'a basılırsa hiçbir şey olmaz).
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public sealed class OnayPenceresi : Form
{
    private OnayPenceresi(string baslik, string anaMetin, string ayrinti, string onayDugmesi, Color serit)
    {
        Text = baslik;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Kart;
        Font = Tema.Normal;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 230);

        var seritPanel = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = serit };
        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 18, 18, 12), ColumnCount = 1, RowCount = 3 };
        govde.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        govde.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        govde.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var ana = new Label { Text = anaMetin, Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 0, 0, 10) };
        var detay = new Label { Text = ayrinti, Font = Tema.Normal, ForeColor = Tema.MetinSoluk, Dock = DockStyle.Fill };

        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
        var vazgec = Tema.Dugme("Vazgeç");
        vazgec.DialogResult = DialogResult.Cancel;
        var tamam = Tema.Dugme(onayDugmesi, birincil: true, renk: serit);
        tamam.DialogResult = DialogResult.OK;
        dugmeler.Controls.Add(vazgec);
        dugmeler.Controls.Add(tamam);

        govde.Controls.Add(ana, 0, 0);
        govde.Controls.Add(detay, 0, 1);
        govde.Controls.Add(dugmeler, 0, 2);
        Controls.Add(govde);
        Controls.Add(seritPanel);

        AcceptButton = vazgec;   // Enter = Vazgeç (güvenli varsayılan)
        CancelButton = vazgec;
    }

    /// <summary>Onay penceresini gösterir; kullanıcı onay düğmesine bastıysa true.</summary>
    public static bool Sor(IWin32Window? sahip, string baslik, string anaMetin, string ayrinti, string onayDugmesi, Color? serit = null)
    {
        using var p = new OnayPenceresi(baslik, anaMetin, ayrinti, onayDugmesi, serit ?? Tema.Vurgu);
        return p.ShowDialog(sahip) == DialogResult.OK;
    }
}
