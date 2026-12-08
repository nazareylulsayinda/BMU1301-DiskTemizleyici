// =====================================================================================
//  TasimaSonucFormu.cs — Taşıma bittikten sonra: "Taşınan boyut" ≠ "Diskte açılan alan".
// -------------------------------------------------------------------------------------
//  Bu pencere projenin en önemli derslerinden birini ölçümle gösterir: dosyaları Geri
//  Dönüşüm Kutusu'na taşımak, NTFS'te yalnızca $Recycle.Bin altına YENİDEN ADLANDIRMADIR;
//  veri kümeleri yerinde kalır, boş alan değişmez. Alan ancak kutudan kalıcı silinince açılır.
//  "Bu aracın taşıdıklarını kutudan kalıcı sil" düğmesi bunu ikinci bir ölçümle kanıtlar —
//  kullanıcının kutudaki DİĞER öğelerine dokunmadan.
// =====================================================================================

using DiskTemizleyici.Silme;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed class TasimaSonucFormu : Form
{
    private readonly TasimaRaporu _rapor;
    private readonly Label _kaliciSonuc;
    private readonly ModernDugme _kaliciDugme;

    public TasimaSonucFormu(TasimaRaporu rapor)
    {
        _rapor = rapor;
        Text = rapor.KuruCalistirma ? "Kuru çalıştırma sonucu" : "Taşıma sonucu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Arkaplan; Font = Tema.Normal; AutoScaleMode = AutoScaleMode.None;
        Icon = UygulamaSimgesi.Al();
        ClientSize = Tema.Boyut(820, 570);
        int ic = Tema.O(780);

        var govde = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = Tema.O(20, 18, 20, 10), AutoScroll = true, BackColor = Tema.Arkaplan };

        govde.Controls.Add(new Label
        {
            Text = rapor.KuruCalistirma ? "Kuru çalıştırma: hiçbir dosya taşınmadı" : "Taşıma tamamlandı",
            Font = Tema.Kalin16, ForeColor = Tema.MetinKoyu, AutoSize = true, Margin = new Padding(0),
        });
        govde.Controls.Add(new Label
        {
            Text = rapor.KuruCalistirma ? "Aşağıdaki sayılar 'taşınsaydı' ne olacağını gösterir." : "Dosyalar Geri Dönüşüm Kutusu'nda; oradan geri yüklenebilir.",
            ForeColor = Tema.MetinSoluk, AutoSize = true, Margin = Tema.O(0, 4, 0, 14),
        });

        // Üç büyük kart: taşınan boyut, diskte açılan alan, kutu artışı
        var kartlar = new TableLayoutPanel { Width = ic, Height = Tema.O(96), ColumnCount = 3, Margin = Tema.O(0, 0, 0, 14), BackColor = Tema.Arkaplan };
        for (int i = 0; i < 3; i++) kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        void Ekle(int i, IstatistikKarti k)
        {
            k.Dock = DockStyle.Fill;
            k.Margin = new Padding(i == 0 ? 0 : Tema.O(6), 0, i == 2 ? 0 : Tema.O(6), 0);
            kartlar.Controls.Add(k, i, 0);
        }
        bool iyi = rapor.AcilanAlan > rapor.TasinanBoyut / 2;
        Ekle(0, new IstatistikKarti("Taşınan boyut", Tema.Simge.Cop, Tema.Vurgu) { Deger = Bicim.Boyut(rapor.TasinanBoyut), Alt = $"{Bicim.Sayi(rapor.Tasinan)} dosya" });
        Ekle(1, new IstatistikKarti("Diskte gerçekten açılan", Tema.Simge.Disk, iyi ? Tema.Yesil : Tema.Turuncu)
        {
            Deger = rapor.KuruCalistirma ? "—" : Bicim.Boyut(rapor.AcilanAlan),
            Alt = "C: boş alan farkı (önce → sonra)",
            DegerRengi = rapor.KuruCalistirma ? null : iyi ? Tema.Yesil : Tema.Turuncu,
        });
        Ekle(2, new IstatistikKarti("Geri Dönüşüm Kutusu büyüdü", Tema.Simge.Ekle, Tema.Mavi)
        {
            Deger = rapor.KuruCalistirma ? "—" : Bicim.Boyut(rapor.KutuArtisi),
            Alt = "SHQueryRecycleBinW (önce → sonra)",
        });
        govde.Controls.Add(kartlar);

        var aciklama = new NotKarti(
            "Neden 'taşınan' ile 'açılan' farklı?  Aynı sürücüde Geri Dönüşüm Kutusu'na taşımak, NTFS'te dosyanın " +
            @"C:\$Recycle.Bin\<SID>\$R... adına YENİDEN ADLANDIRILMASIDIR (IRP_MJ_SET_INFORMATION / FileRenameInformation). " +
            "Veri kümeleri yerinden kıpırdamaz; bu yüzden boş alan neredeyse hiç değişmez. Yeni oluşan küçük $I kayıtları " +
            "boş alanı biraz AZALTABİLİR bile. Alan ancak kutudan kalıcı silinince açılır.", Tema.Vurgu)
        { Width = ic, Margin = Tema.O(0, 0, 0, 12) };
        govde.Controls.Add(aciklama);

        string ayrinti =
            $"Kilitli (atlandı): {rapor.Kilitli}   ·   Erişim reddedildi: {rapor.Erisim}   ·   Bulunamadı: {rapor.Bulunamadi}   ·   " +
            $"Değişti (atlandı): {rapor.Degisti}   ·   Hata: {rapor.Hata}\n" +
            $"C: boş alan: {Bicim.Boyut(rapor.BosOnce)} → {Bicim.Boyut(rapor.BosSonra)}   ·   Kutu: {Bicim.Boyut(rapor.KutuOnce)} → {Bicim.Boyut(rapor.KutuSonra)}\n" +
            $"Süre {Bicim.Ondalik(rapor.Olcum.DuvarMs, 0)} ms · kernel {Bicim.Ondalik(rapor.Olcum.KernelMs)} ms · user {Bicim.Ondalik(rapor.Olcum.UserMs)} ms · " +
            $"bağlam değişimi {Bicim.Sayi(rapor.Olcum.BaglamDegisimi)} · API çağrısı {Bicim.Sayi(rapor.Olcum.ToplamApi)}";
        govde.Controls.Add(new Label { Text = ayrinti, AutoSize = true, MaximumSize = new Size(ic, 0), ForeColor = Tema.MetinSoluk, Font = Tema.Kucuk, Margin = Tema.O(2, 0, 0, 14) });

        _kaliciDugme = new ModernDugme($"Bu aracın taşıdığı {rapor.KutuYollari.Count} dosyayı kutudan KALICI sil ve ölç", Tema.Simge.Uyari, DugmeTuru.Renkli, Tema.Kirmizi)
        {
            Margin = new Padding(0),
            Enabled = !rapor.KuruCalistirma && rapor.KutuYollari.Count > 0,
        };
        _kaliciDugme.Click += (_, _) => KaliciSil();
        govde.Controls.Add(_kaliciDugme);
        _kaliciSonuc = new Label { AutoSize = true, MaximumSize = new Size(ic, 0), Font = Tema.Kalin, ForeColor = Tema.Yesil, Margin = Tema.O(2, 8, 0, 6) };
        govde.Controls.Add(_kaliciSonuc);

        var kapat = new ModernDugme("Kapat", null, DugmeTuru.Ana, null) { DialogResult = DialogResult.OK, Margin = new Padding(0) };
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = Tema.O(66), Padding = Tema.O(0, 14, 20, 0), BackColor = Tema.Kart };
        alt.Controls.Add(kapat);
        Controls.Add(govde);
        Controls.Add(alt);
        AcceptButton = kapat;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.GorunumApi.PencereTemasi(Handle, Tema.Karanlik, Tema.Cizgi);   // başlık çubuğu temaya uysun
    }

    private void KaliciSil()
    {
        if (!OnayPenceresi.Sor(this, "Kalıcı silme",
                $"{_rapor.KutuYollari.Count} dosya Geri Dönüşüm Kutusu'ndan KALICI olarak silinecek. Geri alınamaz.",
                "Yalnız bu aracın az önce taşıdığı dosyalar ($R… ve eş $I… kayıtları) silinir. Kutudaki diğer öğelerinize " +
                "dokunulmaz. Sonra C: sürücüsündeki boş alan yeniden ölçülür.",
                "Kalıcı sil", Tema.Kirmizi)) return;

        long once = KutuBilgisi.BosAlan();
        var hatalar = new List<string>();
        int adet = GeriDonusumKutusu.KutudanKaliciSil(_rapor.KutuYollari, hatalar);
        long sonra = KutuBilgisi.BosAlan();
        _kaliciDugme.Enabled = false;
        _kaliciSonuc.Text = $"{adet} dosya kutudan kalıcı silindi. C: boş alan {Bicim.Boyut(once)} → {Bicim.Boyut(sonra)}:  " +
                            $"diskte açılan alan = {Bicim.Boyut(sonra - once)}  (taşınan dosyaların diskte kapladığı: {Bicim.Boyut(_rapor.TasinanDiskte)})" +
                            (hatalar.Count > 0 ? $"\n{hatalar.Count} uyarı: {hatalar[0]}" : "");
        Gunlukci.Yaz($"Kutudan kalıcı silme: {adet} dosya, açılan alan {sonra - once} B");
    }
}
