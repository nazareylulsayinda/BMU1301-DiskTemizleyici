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
    private ModernListe _kuyrukListe = null!;
    private IstatistikKarti _kartKuyrukToplam = null!, _kartKuyrukBu = null!, _kartKuyrukBaska = null!;

    private Sayfa KuyrukSayfasi()
    {
        var sayfa = new Sayfa("Yeniden başlatma kuyruğu", "Yeniden başlatma kuyruğu",
            "Windows'un bir sonraki açılışta sileceği ya da taşıyacağı dosyalar. Salt okunur; başka yazılımların girdilerine dokunulmaz.",
            @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\PendingFileRenameOperations (ve ...2) · REG_MULTI_SZ: dizeler ikişer okunur " +
            "(kaynak, hedef). Hedef boşsa dosya SİLİNİR; '!' öneki 'üzerine yaz' demektir. Açılışta smss.exe bu listeyi programlar başlamadan uygular. " +
            ".NET Registry sınıfı boş dizeleri kaybedebileceği için değer RegGetValueW ile HAM bayt olarak okunur. Bu bilgisayarda görülen '*1' gibi " +
            "önekler Microsoft tarafından belgelenmemiştir; ham hâliyle gösterilir.",
            Tema.Mavi);
        var yenile = new ModernDugme("Yenile", Tema.Simge.Yenile, DugmeTuru.Ana, null) { Margin = new Padding(0) };
        yenile.Click += (_, _) => KuyruguYenile();
        sayfa.SagAlan.Controls.Add(yenile);

        _kartKuyrukToplam = new IstatistikKarti("Kuyruktaki girdi", Tema.Simge.Gunluk, Tema.Mavi) { Alt = "PendingFileRenameOperations" };
        _kartKuyrukBu = new IstatistikKarti("Bu aracın eklediği", Tema.Simge.Cop, Tema.Kirmizi) { Alt = "yalnız bunlar geri alınabilir" };
        _kartKuyrukBaska = new IstatistikKarti("Başka yazılımların", Tema.Simge.Kalkan, Tema.Gri) { Alt = "dokunulmaz, yalnız listelenir" };

        _kuyrukListe = Tema.Liste(("Değer", 200), ("Sıra", 46), ("Önek", 52), ("İşlem", 110), ("Kaynak", 420), ("Hedef", 150), ("Ekleyen", 130));
        _kuyrukListe.EtiketSutunu = 6;
        // Dar pencerede önce uzun yol sütunları daralır; Sıra ve Önek (ör. "*1") hiç kesilmez
        _kuyrukListe.DaraltmaSirasi = new[] { 4, 0, 5, 3 };
        _kuyrukListe.EnAzGenislik = new() { [0] = 120, [1] = 46, [2] = 52, [3] = 80, [4] = 200, [5] = 80, [6] = 110 };
        _kuyrukListe.BosMesaj = "Kuyruk boş";
        _kuyrukListe.BosAciklama = "Yeniden başlatmada silinmeyi ya da taşınmayı bekleyen dosya yok.";
        var geri = Tema.YoneticiDugmesi("Seçili girdiyi geri al");
        geri.Kucuk = true;
        geri.Click += (_, _) => KuyruktanGeriAl();
        new ToolTip().SetToolTip(geri, "Yalnız BU ARACIN eklediği girdi geri alınabilir (yönetici gerekir).");

        sayfa.Govde.Controls.Add(ListeKarti(_kuyrukListe, "Girdiler (açılışta sırayla uygulanır)", geri));
        sayfa.Govde.Controls.Add(Bosluk(14));
        sayfa.Govde.Controls.Add(KartSirasi(_kartKuyrukToplam, _kartKuyrukBu, _kartKuyrukBaska));
        sayfa.Gosterildi = KuyruguYenile;
        return sayfa;
    }

    private void KuyruguYenile()
    {
        var girdiler = BeklemeKuyrugu.Oku();
        _kuyrukListe.BeginUpdate();
        _kuyrukListe.Items.Clear();
        foreach (var g in girdiler)
        {
            var it = new ListViewItem(new[] { g.DegerAdi, g.Sira.ToString(), g.Onek, g.IslemAdi, g.Kaynak, g.Hedef, g.BuAracEkledi ? "Bu araç" : "Başka yazılım" }) { Tag = g, ToolTipText = g.Kaynak };
            it.SubItems[6].Tag = g.BuAracEkledi ? Tema.Kirmizi : Tema.Gri;
            if (g.BuAracEkledi) it.Font = Tema.Kalin;
            _kuyrukListe.Items.Add(it);
        }
        _kuyrukListe.EndUpdate();
        int bizim = girdiler.Count(g => g.BuAracEkledi);
        _kartKuyrukToplam.Deger = Bicim.Sayi(girdiler.Count);
        _kartKuyrukBu.Deger = Bicim.Sayi(bizim);
        _kartKuyrukBaska.Deger = Bicim.Sayi(girdiler.Count - bizim);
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
