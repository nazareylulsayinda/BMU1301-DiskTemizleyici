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
    private readonly Button _kaliciDugme;

    public TasimaSonucFormu(TasimaRaporu rapor)
    {
        _rapor = rapor;
        Text = rapor.KuruCalistirma ? "Kuru çalıştırma sonucu" : "Taşıma sonucu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Tema.Arkaplan; Font = Tema.Normal; AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(760, 520);

        var govde = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(18), AutoScroll = true };

        govde.Controls.Add(Tema.Etiket(rapor.KuruCalistirma
            ? "Kuru çalıştırma: hiçbir dosya taşınmadı. Aşağıdaki sayılar 'taşınsaydı' ne olacağını gösterir."
            : "Taşıma tamamlandı.", Tema.Bolum));

        // Üç büyük kart: taşınan boyut, diskte açılan alan, kutu artışı
        var kartlar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 8, 0, 8) };
        kartlar.Controls.Add(Kart("Taşınan boyut", Bicim.Boyut(rapor.TasinanBoyut), $"{Bicim.Sayi(rapor.Tasinan)} dosya", Tema.Vurgu));
        kartlar.Controls.Add(Kart("Diskte gerçekten açılan alan", rapor.KuruCalistirma ? "—" : Bicim.Boyut(rapor.AcilanAlan),
            "C: boş alan (önce → sonra) farkı", rapor.AcilanAlan > rapor.TasinanBoyut / 2 ? Tema.Yesil : Tema.Turuncu));
        kartlar.Controls.Add(Kart("Geri Dönüşüm Kutusu büyüdü", rapor.KuruCalistirma ? "—" : Bicim.Boyut(rapor.KutuArtisi),
            "SHQueryRecycleBinW (önce → sonra)", Tema.Mavi));
        govde.Controls.Add(kartlar);

        var aciklama = new Label
        {
            AutoSize = true, MaximumSize = new Size(710, 0), ForeColor = Tema.MetinKoyu, Margin = new Padding(3, 0, 3, 10),
            Text = "Neden 'taşınan' ile 'açılan' farklı?  Aynı sürücüde Geri Dönüşüm Kutusu'na taşımak, NTFS'te dosyanın " +
                   @"C:\$Recycle.Bin\<SID>\$R... adına YENİDEN ADLANDIRILMASIDIR (IRP_MJ_SET_INFORMATION / FileRenameInformation). " +
                   "Veri kümeleri yerinden kıpırdamaz; bu yüzden boş alan neredeyse hiç değişmez. Yeni oluşan küçük $I kayıtları " +
                   "boş alanı biraz AZALTABİLİR bile. Alan ancak kutudan kalıcı silinince açılır.",
        };
        govde.Controls.Add(aciklama);

        string ayrinti =
            $"Kilitli (atlandı): {rapor.Kilitli}   ·   Erişim reddedildi: {rapor.Erisim}   ·   Bulunamadı: {rapor.Bulunamadi}   ·   " +
            $"Değişti (atlandı): {rapor.Degisti}   ·   Hata: {rapor.Hata}\n" +
            $"C: boş alan: {Bicim.Boyut(rapor.BosOnce)} → {Bicim.Boyut(rapor.BosSonra)}   ·   Kutu: {Bicim.Boyut(rapor.KutuOnce)} → {Bicim.Boyut(rapor.KutuSonra)}\n" +
            $"Süre {Bicim.Ondalik(rapor.Olcum.DuvarMs, 0)} ms · kernel {Bicim.Ondalik(rapor.Olcum.KernelMs)} ms · user {Bicim.Ondalik(rapor.Olcum.UserMs)} ms · " +
            $"bağlam değişimi {Bicim.Sayi(rapor.Olcum.BaglamDegisimi)} · API çağrısı {Bicim.Sayi(rapor.Olcum.ToplamApi)}";
        govde.Controls.Add(new Label { Text = ayrinti, AutoSize = true, MaximumSize = new Size(710, 0), ForeColor = Tema.MetinSoluk, Margin = new Padding(3, 0, 3, 12) });

        _kaliciDugme = Tema.Dugme($"Bu aracın taşıdığı {rapor.KutuYollari.Count} dosyayı kutudan KALICI sil ve ölç", renk: Tema.Kirmizi);
        _kaliciDugme.Enabled = !rapor.KuruCalistirma && rapor.KutuYollari.Count > 0;
        _kaliciDugme.Click += (_, _) => KaliciSil();
        govde.Controls.Add(_kaliciDugme);
        _kaliciSonuc = new Label { AutoSize = true, MaximumSize = new Size(710, 0), Font = Tema.Kalin, ForeColor = Tema.Yesil, Margin = new Padding(3, 6, 3, 6) };
        govde.Controls.Add(_kaliciSonuc);

        var kapat = Tema.Dugme("Kapat", birincil: true);
        kapat.DialogResult = DialogResult.OK;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(12), BackColor = Tema.Kart };
        alt.Controls.Add(kapat);
        Controls.Add(govde);
        Controls.Add(alt);
        AcceptButton = kapat;
    }

    private static Panel Kart(string baslik, string deger, string alt, Color renk)
    {
        var p = new Panel { Size = new Size(228, 108), BackColor = Tema.Kart, Margin = new Padding(0, 0, 10, 0), Padding = new Padding(14, 10, 10, 10) };
        p.Controls.Add(new Label { Text = alt, Dock = DockStyle.Top, Height = 22, ForeColor = Tema.MetinSoluk, Font = Tema.Kucuk });
        p.Controls.Add(new Label { Text = deger, Dock = DockStyle.Top, Height = 44, ForeColor = renk, Font = Tema.BuyukSayi });
        p.Controls.Add(new Label { Text = baslik, Dock = DockStyle.Top, Height = 24, ForeColor = Tema.MetinKoyu, Font = Tema.Kalin });
        p.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 4, BackColor = renk });
        return p;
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
