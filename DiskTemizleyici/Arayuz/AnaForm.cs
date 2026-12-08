// =====================================================================================
//  AnaForm.cs — Ana pencere: üst şerit + sekmeler. (partial: her sekme ayrı dosyada)
// -------------------------------------------------------------------------------------
//    AnaForm.cs           → pencere iskeleti, üst şerit (yetki, bütünlük düzeyi, boş alan, kutu)
//    AnaForm.Temizlik.cs  → tara → önizle → onayla → kutuya taşı (ÇEKİRDEK)
//    AnaForm.Kilit.cs     → kilitli dosyalar, Restart Manager, yeniden başlatmada sil (B1–B3)
//    AnaForm.Kuyruk.cs    → PendingFileRenameOperations görüntüleyici (B3)
//    AnaForm.Alan.cs      → mantıksal boyut vs diskte kaplanan (B4)
//    AnaForm.Olcum.cs     → kernel/user süresi, bağlam değişimi, API sayaçları, karşılaştırma (C1, C2)
//    AnaForm.Hakkinda.cs  → güvenlik ilkeleri, registry temizliği neden yok (B5), izin modeli (C3)
//
//  Uzun işler (tarama, taşıma, analiz) Task.Run ile ARKA PLANDA çalışır; arayüz thread'i
//  serbest kalır, pencere donmaz. İptal için CancellationToken kullanılır.
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm : Form
{
    private readonly YetkiBilgisi _yetki = YetkiBilgisi.Oku();
    private readonly TabControl _sekmeler = new();
    private Label _ustYetki = null!, _ustButunluk = null!, _ustDisk = null!, _ustKutu = null!;
    private ProgressBar _ustDiskCubuk = null!;

    public AnaForm()
    {
        Text = "Disk Temizleyici — BMU1301 · No 064 · Kilitli Dosya ve Yeniden Başlatmada Silme" + (_yetki.Yonetici ? "  [Yönetici]" : "");
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = Tema.Normal;
        BackColor = Tema.Arkaplan;
        MinimumSize = new Size(1100, 700);
        Size = new Size(1360, 860);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = SystemIcons.Application;

        _sekmeler.Dock = DockStyle.Fill;
        _sekmeler.Font = Tema.Kalin;
        _sekmeler.Padding = new Point(16, 6);
        _sekmeler.TabPages.Add(TemizlikSekmesi());
        _sekmeler.TabPages.Add(KilitSekmesi());
        _sekmeler.TabPages.Add(KuyrukSekmesi());
        _sekmeler.TabPages.Add(AlanSekmesi());
        _sekmeler.TabPages.Add(OlcumSekmesi());
        _sekmeler.TabPages.Add(HakkindaSekmesi());
        _sekmeler.SelectedIndexChanged += (_, _) => { if (_sekmeler.SelectedTab == _kuyrukSekmesi) KuyruguYenile(); };

        Controls.Add(_sekmeler);
        Controls.Add(UstSerit());
        Shown += (_, _) => UstSeridiGuncelle();
    }

    // ---------------------------------------------------------------------------------
    //  ÜST ŞERİT: kim olarak çalışıyorum (C3) + disk durumu
    // ---------------------------------------------------------------------------------
    private Control UstSerit()
    {
        // Sütunlar: başlık (sabit) | 4 bilgi kartı (eşit paylaşır) | yönetici düğmesi (kendi boyu)
        var serit = new TableLayoutPanel { Dock = DockStyle.Top, Height = 88, BackColor = Tema.Lacivert, ColumnCount = 6, RowCount = 1, Padding = new Padding(18, 10, 14, 10) };
        serit.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        for (int i = 0; i < 4; i++) serit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        serit.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var baslik = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, BackColor = Color.Transparent, WrapContents = false };
        baslik.Controls.Add(new Label { Text = "Disk Temizleyici", Font = Tema.Baslik, ForeColor = Color.White, AutoSize = true, Margin = new Padding(0) });
        baslik.Controls.Add(new Label { Text = "BMU1301 · No 064 · Windows", Font = Tema.AltBaslik, ForeColor = Color.FromArgb(190, 200, 220), AutoSize = true, Margin = new Padding(2, 2, 0, 0) });
        serit.Controls.Add(baslik, 0, 0);

        _ustYetki = UstKart(serit, 1, "KULLANICI YETKİSİ");
        _ustButunluk = UstKart(serit, 2, "BÜTÜNLÜK DÜZEYİ");
        _ustDisk = UstKart(serit, 3, "C: BOŞ ALAN");
        _ustDiskCubuk = new ProgressBar { Height = 6, Dock = DockStyle.Bottom, Style = ProgressBarStyle.Continuous };
        _ustDisk.Parent!.Controls.Add(_ustDiskCubuk);
        _ustKutu = UstKart(serit, 4, "GERİ DÖN. KUTUSU");

        var yonetici = Tema.Dugme(_yetki.Yonetici ? "Yönetici olarak çalışıyor" : "Yönetici olarak yeniden başlat", birincil: true, renk: Tema.Turuncu);
        yonetici.Image = Tema.Kalkan;
        yonetici.TextImageRelation = TextImageRelation.ImageBeforeText;
        yonetici.Anchor = AnchorStyles.Right;
        yonetici.Enabled = !_yetki.Yonetici;
        yonetici.Click += (_, _) => YoneticiOlarakYenidenBaslat();
        new ToolTip().SetToolTip(yonetici, "UAC onay penceresi açılır (Verb = \"runas\"). Onay verilirse program High bütünlük düzeyinde yeniden açılır.");
        serit.Controls.Add(yonetici, 5, 0);
        return serit;
    }

    private static Label UstKart(TableLayoutPanel serit, int sutun, string baslik)
    {
        var kart = new Panel { Dock = DockStyle.Fill, BackColor = Tema.LacivertAcik, Margin = new Padding(6, 2, 6, 2), Padding = new Padding(10, 6, 10, 6) };
        var deger = new Label { Dock = DockStyle.Fill, ForeColor = Color.White, Font = Tema.Kalin, Text = "…" };
        kart.Controls.Add(deger);
        kart.Controls.Add(new Label { Dock = DockStyle.Top, Height = 18, Text = baslik, ForeColor = Color.FromArgb(160, 175, 205), Font = Tema.Kucuk });
        serit.Controls.Add(kart, sutun, 0);
        return deger;
    }

    /// <summary>Üst şeritteki değerleri yeniden ölçer (işlemlerden sonra çağrılır).</summary>
    private void UstSeridiGuncelle()
    {
        _ustYetki.Text = _yetki.RolAdi + "\n" + _yetki.KullaniciAdi.Split('\\')[^1];   // "BILGISAYAR\ad" → "ad"
        _ustYetki.ForeColor = _yetki.Yonetici ? Color.FromArgb(255, 200, 120) : Color.White;
        _ustButunluk.Text = _yetki.ButunlukAdi + "\n" + _yetki.YukseltmeTuruAdi.Split(' ')[0];
        long bos = KutuBilgisi.BosAlan(), toplam = KutuBilgisi.ToplamAlan();
        _ustDisk.Text = $"{Bicim.Boyut(bos)} / {Bicim.Boyut(toplam)}";
        if (toplam > 0) _ustDiskCubuk.Value = (int)Math.Clamp(100 - 100.0 * bos / toplam, 0, 100);
        var (kb, ka) = KutuBilgisi.Kutu();
        _ustKutu.Text = kb < 0 ? "okunamadı" : $"{Bicim.Boyut(kb)}\n{Bicim.Sayi(ka)} öğe";
    }

    /// <summary>
    /// C3: UAC ile yükseltme. Program kendisini "runas" fiiliyle yeniden başlatır; Windows
    /// onay penceresini (consent.exe, güvenli masaüstünde) gösterir. Kullanıcı reddederse
    /// ERROR_CANCELLED (1223) gelir ve mevcut pencere açık kalır.
    /// </summary>
    private void YoneticiOlarakYenidenBaslat()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Gunlukci.Yaz("Yönetici olarak yeniden başlatıldı (UAC onaylandı)");
            Close();
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            MessageBox.Show(this, "UAC onayı verilmedi (ERROR_CANCELLED, 1223). Program standart yetkiyle çalışmaya devam ediyor.",
                "Yükseltme iptal edildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ---------------------------------------------------------------------------------
    //  Ortak yardımcılar
    // ---------------------------------------------------------------------------------

    private static TabPage Sekme(string baslik) => new(baslik) { BackColor = Tema.Arkaplan, Padding = new Padding(12), Font = Tema.Normal };

    /// <summary>Beyaz arka planlı, ince kenarlı kart (içine liste vb. konur).</summary>
    private static Panel KartPanel(Control icerik, DockStyle dock = DockStyle.Fill)
    {
        var p = new Panel { Dock = dock, BackColor = Tema.Kart, Padding = new Padding(1) };
        p.Paint += (_, e) => { using var k = new Pen(Tema.Cizgi); e.Graphics.DrawRectangle(k, 0, 0, p.Width - 1, p.Height - 1); };
        icerik.Dock = DockStyle.Fill;
        p.Controls.Add(icerik);
        return p;
    }

    /// <summary>
    /// İki kontrolü yüzde oranıyla yan yana (ya da alt alta) yerleştirir. SplitContainer yerine
    /// TableLayoutPanel kullanılır: oran pencere boyutundan bağımsız olarak hep korunur.
    /// </summary>
    private static TableLayoutPanel Bol(Control a, Control b, bool yanYana, float yuzdeA, int bosluk = 8)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = yanYana ? 2 : 1, RowCount = yanYana ? 1 : 2, BackColor = Tema.Arkaplan, Margin = new Padding(0) };
        if (yanYana)
        {
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, yuzdeA));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - yuzdeA));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        }
        else
        {
            t.RowStyles.Add(new RowStyle(SizeType.Percent, yuzdeA));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100 - yuzdeA));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        }
        a.Dock = b.Dock = DockStyle.Fill;
        a.Margin = yanYana ? new Padding(0, 0, bosluk / 2, 0) : new Padding(0, 0, 0, bosluk / 2);
        b.Margin = yanYana ? new Padding(bosluk / 2, 0, 0, 0) : new Padding(0, bosluk / 2, 0, 0);
        t.Controls.Add(a, 0, 0);
        t.Controls.Add(b, yanYana ? 1 : 0, yanYana ? 0 : 1);
        return t;
    }

    /// <summary>Başlıklı kart: üstte kalın başlık, altında içerik.</summary>
    private static Panel BaslikliKart(string baslik, Control icerik)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Arkaplan };
        p.Controls.Add(KartPanel(icerik));
        p.Controls.Add(new Label { Text = baslik, Font = Tema.Bolum, Dock = DockStyle.Top, Height = 30, ForeColor = Tema.MetinKoyu });
        return p;
    }

    private void Bilgi(string baslik, string metin) => MessageBox.Show(this, metin, baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);

    private static void KlasoruAc(string yol)
    {
        Directory.CreateDirectory(yol);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{yol}\"") { UseShellExecute = true });
    }
}
