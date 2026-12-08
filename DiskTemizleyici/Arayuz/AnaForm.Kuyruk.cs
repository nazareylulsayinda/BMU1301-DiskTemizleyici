// =====================================================================================
//  AnaForm.Kuyruk.cs — B3: PendingFileRenameOperations görüntüleyici (salt okuma).
// -------------------------------------------------------------------------------------
//  HKLM\SYSTEM\CurrentControlSet\Control\Session Manager altındaki iki değer okunur,
//  RegGetValueW ile HAM bayt olarak alınıp '\0' karakterine göre çözümlenir.
//  Her girdi için "bu araç mı ekledi, başka yazılım mı?" gösterilir. Başka yazılımların
//  girdilerine dokunulmaz; yalnız bu aracın eklediği girdi geri alınabilir (yönetici).
// =====================================================================================

using DiskTemizleyici.Kilit;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private TabPage _kuyrukSekmesi = null!;
    private HizliListe _kuyrukListe = null!;
    private Label _kuyrukOzet = null!;

    private TabPage KuyrukSekmesi()
    {
        _kuyrukSekmesi = Sekme("  Yeniden Başlatma Kuyruğu  ");
        var bilgi = Tema.BilgiKutusu(
            @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\PendingFileRenameOperations (ve ...2) · REG_MULTI_SZ: dizeler ikişer okunur " +
            "(kaynak, hedef). Hedef boşsa dosya SİLİNİR; '!' öneki 'üzerine yaz' demektir. Açılışta smss.exe bu listeyi programlar başlamadan uygular. " +
            ".NET Registry sınıfı boş dizeleri kaybedebileceği için değer RegGetValueW ile HAM bayt olarak okunur. Bu bilgisayarda görülen '*1' gibi " +
            "önekler Microsoft tarafından belgelenmemiştir; ham hâliyle gösterilir.",
            Tema.Mavi, 84);

        _kuyrukListe = Tema.Liste(("Değer", 220), ("Sıra", 50), ("Önek", 55), ("İşlem", 200), ("Kaynak", 520), ("Hedef", 200), ("Ekleyen", 140));
        var dugmeler = Tema.DugmeSirasi();
        var yenile = Tema.Dugme("Yenile", birincil: true); yenile.Click += (_, _) => KuyruguYenile();
        var geri = Tema.YoneticiDugmesi("Seçili girdiyi geri al (yalnız bu aracınki)"); geri.Click += (_, _) => KuyruktanGeriAl();
        _kuyrukOzet = Tema.Etiket("", Tema.Kalin);
        dugmeler.Controls.Add(yenile); dugmeler.Controls.Add(geri); dugmeler.Controls.Add(_kuyrukOzet);

        var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
        orta.Controls.Add(KartPanel(_kuyrukListe));
        _kuyrukSekmesi.Controls.Add(orta);
        _kuyrukSekmesi.Controls.Add(dugmeler);
        _kuyrukSekmesi.Controls.Add(bilgi);
        return _kuyrukSekmesi;
    }

    private void KuyruguYenile()
    {
        var girdiler = BeklemeKuyrugu.Oku();
        _kuyrukListe.BeginUpdate();
        _kuyrukListe.Items.Clear();
        foreach (var g in girdiler)
        {
            var it = new ListViewItem(new[] { g.DegerAdi, g.Sira.ToString(), g.Onek, g.IslemAdi, g.Kaynak, g.Hedef, g.BuAracEkledi ? "BU ARAÇ" : "başka yazılım" }) { Tag = g };
            if (g.BuAracEkledi) { it.ForeColor = Tema.Kirmizi; it.Font = Tema.Kalin; }
            _kuyrukListe.Items.Add(it);
        }
        _kuyrukListe.EndUpdate();
        int bizim = girdiler.Count(g => g.BuAracEkledi);
        _kuyrukOzet.Text = $"   {girdiler.Count} girdi · bu aracın: {bizim} · başka yazılımların: {girdiler.Count - bizim}";
        Gunlukci.Yaz($"Kuyruk okundu: {girdiler.Count} girdi, bu aracın {bizim}");
    }

    private void KuyruktanGeriAl()
    {
        if (_kuyrukListe.SelectedItems.Count == 0) { Bilgi("Kuyruk", "Önce bir girdi seçin."); return; }
        var g = (KuyrukGirdisi)_kuyrukListe.SelectedItems[0].Tag!;
        if (!g.BuAracEkledi) { Bilgi("Kuyruk", "Bu girdi başka bir yazılıma ait. Bu araç ona dokunmaz."); return; }
        var sonuc = YenidenBaslatmaSilici.GeriAl(g.Kaynak);
        Bilgi("Kuyruk", sonuc.Mesaj);
        var kayit = _tumDosyalar.FirstOrDefault(d => d.TamYol.Equals(g.Kaynak, StringComparison.OrdinalIgnoreCase));
        if (sonuc.Basarili && kayit != null) { kayit.Durum = Tarama.DosyaDurumu.Kilitli; kayit.DurumAciklama = "Kuyruktan geri alındı"; _liste.Yenile(); }
        KuyruguYenile();
    }
}
