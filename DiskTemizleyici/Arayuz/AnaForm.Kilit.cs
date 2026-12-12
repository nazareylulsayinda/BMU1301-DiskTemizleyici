// =====================================================================================
//  AnaForm.Kilit.cs — BÜKÜM B1, B2, B3: kilitli dosya, tutan process, yeniden başlatmada sil.
// -------------------------------------------------------------------------------------
//  Akış:
//   B1  Taşıma sırasında CreateFileW(DELETE) sondası ERROR_SHARING_VIOLATION (32) aldıysa
//       dosya "Kilitli" olur ve buraya gelir.
//   B2  Restart Manager (RmGetList) ile dosyayı tutan process'ler listelenir: ad, PID, tür.
//       Process KAPATILMAZ; yalnız gösterilir (kullanıcının kaydedilmemiş işi kaybolmasın).
//   B3  "Yeniden başlatmada sil": MoveFileExW(DELAY_UNTIL_REBOOT). Yönetici ister;
//       standart kullanıcıda ERROR_ACCESS_DENIED (5) alınır ve nedeni açıklanır (C3 kanıtı).
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Kilit;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private ModernListe _kilitListe = null!;
    private TextBox _kilitMesaj = null!;
    private IstatistikKarti _kartKilitli = null!, _kartProcess = null!, _kartKuyrukBizim = null!;
    private readonly List<string> _ekKilitDosyalari = new();   // "Dosya ekle" ile eklenenler (yalnız sorgu)

    /// <summary>Kilit listesindeki bir satırın arkasındaki veri.</summary>
    private sealed record KilitSatiri(string Yol, DosyaKaydi? Kayit, TutanProcess? Process);

    private Sayfa KilitSayfasi()
    {
        var sayfa = new Sayfa("Kilitli dosyalar", "Kilitli dosyalar",
            "Başka bir programın açık tuttuğu dosyalar ve onları tutan process'ler. Bu araç process'leri kapatmaz.",
            "B1 · Başka bir process dosyayı FILE_SHARE_DELETE vermeden açık tutuyorsa, silme isteği kernel'de (IoCheckShareAccess) " +
            "reddedilir: ERROR_SHARING_VIOLATION (32).\nB2 · Restart Manager (RmStartSession → RmRegisterResources → RmGetList) " +
            "dosyayı tutan process'i bulur; bu araç process'i KAPATMAZ.\nB3 · 'Yeniden başlatmada sil' MoveFileExW(DELAY_UNTIL_REBOOT) " +
            "ile PendingFileRenameOperations kaydına girdi ekler; smss.exe bir sonraki açılışta, programlar başlamadan önce siler.",
            Tema.Turuncu);
        var sorgula = new ModernDugme("Yeniden sorgula", Tema.Simge.Yenile, DugmeTuru.Ana, null) { Margin = new Padding(0) };
        sorgula.Click += async (_, _) => await KilitlileriSorgula();
        sayfa.SagAlan.Controls.Add(sorgula);

        _kartKilitli = new IstatistikKarti("Kilitli dosya", Tema.Simge.Kilit, Tema.Turuncu) { Alt = "ERROR_SHARING_VIOLATION (32)" };
        _kartProcess = new IstatistikKarti("Tutan process", Tema.Simge.Uygulama, Tema.Mavi) { Alt = "Restart Manager · RmGetList" };
        _kartKuyrukBizim = new IstatistikKarti("Yeniden başlatmada silinecek", Tema.Simge.Yenile, Tema.Mor) { Alt = "bu aracın kuyruk girdileri" };

        _kilitListe = Tema.Liste(("Dosya", 300), ("Tutan process", 170), ("PID", 64), ("Uygulama türü", 170), ("Exe yolu", 280), ("Durum", 220));
        _kilitListe.MultiSelect = false;
        _kilitListe.KalinSutun = 0;
        _kilitListe.EtiketSutunu = 5;
        // Dar pencerede önce exe yolu ve dosya yolu daralır; PID (sunumda konsoldaki PID ile karşılaştırılır) hiç kesilmez
        _kilitListe.DaraltmaSirasi = new[] { 4, 0, 3, 5, 1 };
        _kilitListe.EnAzGenislik = new() { [0] = 160, [1] = 110, [2] = 64, [3] = 110, [4] = 120, [5] = 110 };
        _kilitListe.BosMesaj = "Kilitli dosya yok";
        _kilitListe.BosAciklama = "Demo için: Temizlik → Demo verisi oluştur → Kilit tutucuyu başlat → Tara → Taşı. " +
                                  "Ya da aşağıdaki 'Taranan dosyalarda kilit ara' / 'Dosya ekle…' ile sorgulayın.";

        // Seçili satır için işlemler
        var dugmeler = Tema.DugmeSirasi();
        dugmeler.WrapContents = true;    // dar pencerede düğmeler ikinci satıra geçer (hiçbiri gizlenmez)
        var ara = Tema.Dugme("Taranan dosyalarda kilit ara", simge: Tema.Simge.Ara); ara.Click += async (_, _) => await TaramadaKilitAra();
        var ekle = Tema.Dugme("Dosya ekle…", simge: Tema.Simge.Ekle); ekle.Click += async (_, _) => await DosyaEkle();
        var goster = Tema.Dugme("Process'i göster", simge: Tema.Simge.Uygulama); goster.Click += (_, _) => ProcessiGoster();
        var tekrar = Tema.Dugme("Kapatınca tekrar dene", simge: Tema.Simge.Oynat); tekrar.Click += async (_, _) => await TekrarDene();
        var yb = Tema.YoneticiDugmesi("Yeniden başlatmada sil", Tema.Kirmizi); yb.Click += (_, _) => YenidenBaslatmadaSil();
        var geri = Tema.YoneticiDugmesi("Eklenen girdiyi geri al"); geri.Click += (_, _) => GirdiyiGeriAl();
        new ToolTip().SetToolTip(geri, "Yalnız BU ARACIN eklediği kuyruk girdisini geri alır. Başka yazılımların girdilerine dokunulmaz.");
        foreach (var b in new[] { ara, ekle, goster, tekrar, yb, geri }) { b.Kucuk = true; dugmeler.Controls.Add(b); }

        _kilitMesaj = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
            Font = Tema.Kod, BackColor = Tema.Kart, ForeColor = Tema.MetinKoyu,
            Text = "Son işlemin sonucu burada görünür.",
        };
        var mesajKarti = KartPanel(new InceKaydirma(_kilitMesaj), "Son işlem");
        mesajKarti.Dock = DockStyle.Bottom;
        mesajKarti.Height = Tema.O(140);

        // Kartın üstünde işlem düğmeleri (seçili satıra uygulanır), altında liste
        var listeKarti = ListeKarti(_kilitListe);
        var dugmeSatiri = new Panel { Dock = DockStyle.Top, Height = Tema.O(48), BackColor = Tema.Kart, Padding = Tema.O(14, 6, 14, 0) };
        dugmeler.Dock = DockStyle.Fill;
        dugmeler.AutoSize = false;
        dugmeler.BackColor = Tema.Kart;
        dugmeSatiri.Controls.Add(dugmeler);
        // Satır yüksekliği, düğmelerin kaç satıra sığdığına göre ayarlanır
        bool ayarlaniyor = false;
        void SatirYuksekligi()
        {
            if (ayarlaniyor) return;
            ayarlaniyor = true;
            int gen = dugmeSatiri.ClientSize.Width - dugmeSatiri.Padding.Horizontal;
            dugmeSatiri.Height = dugmeler.GetPreferredSize(new Size(Math.Max(1, gen), 0)).Height + dugmeSatiri.Padding.Vertical + Tema.O(4);
            ayarlaniyor = false;
        }
        dugmeSatiri.Resize += (_, _) => SatirYuksekligi();
        listeKarti.Controls.Add(dugmeSatiri);

        sayfa.Govde.Controls.Add(listeKarti);
        sayfa.Govde.Controls.Add(Bosluk(14).Also(p => p.Dock = DockStyle.Bottom));
        sayfa.Govde.Controls.Add(mesajKarti);
        sayfa.Govde.Controls.Add(Bosluk(14));
        sayfa.Govde.Controls.Add(KartSirasi(_kartKilitli, _kartProcess, _kartKuyrukBizim));
        sayfa.Gosterildi = KilitKartlariniGuncelle;
        return sayfa;
    }

    private void KilitKartlariniGuncelle()
    {
        // Aynı dosya hem taramada "kilitli" bulunmuş hem elle eklenmiş olabilir: yolları tekilleştirerek say
        _kartKilitli.Deger = Bicim.Sayi(_tumDosyalar.Where(d => d.Durum == DosyaDurumu.Kilitli).Select(d => d.TamYol)
            .Concat(_ekKilitDosyalari).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        _kartProcess.Deger = Bicim.Sayi(_kilitListe.Items.Cast<ListViewItem>().Select(i => ((KilitSatiri)i.Tag!).Process?.Pid).Where(p => p != null).Distinct().Count());
        int bizim;
        try { bizim = BeklemeKuyrugu.Oku().Count(g => g.BuAracEkledi); } catch { bizim = -1; }
        _kartKuyrukBizim.Deger = bizim < 0 ? "—" : Bicim.Sayi(bizim);
    }

    private void KilitMesaji(string metin)
    {
        _kilitMesaj.Text = $"[{DateTime.Now:HH:mm:ss}] {CalismaModu.Goster(metin)}";
        Gunlukci.Yaz("Kilitli dosyalar: " + metin.Replace(Environment.NewLine, " | "));
    }

    /// <summary>Kilitli dosyaların her biri için Restart Manager sorgusu (B2).</summary>
    private async Task KilitlileriSorgula()
    {
        var dosyalar = _tumDosyalar.Where(d => d.Durum is DosyaDurumu.Kilitli or DosyaDurumu.YenidenBaslatmada)
                                   .Select(d => (d.TamYol, (DosyaKaydi?)d)).ToList();
        foreach (var e in _ekKilitDosyalari) if (!dosyalar.Any(x => x.TamYol.Equals(e, StringComparison.OrdinalIgnoreCase))) dosyalar.Add((e, null));

        _kilitListe.Items.Clear();
        if (dosyalar.Count == 0)
        {
            KilitKartlariniGuncelle();
            KilitMesaji("Kilitli dosya yok. Demo için: Temizlik → 'Demo verisi oluştur' → 'Kilit tutucuyu başlat' → 'Tara' → 'Taşı'. " +
                        "Ya da 'Taranan dosyalarda kilit ara'.");
            return;
        }

        var satirlar = await Task.Run(() => dosyalar.Select(x =>
        {
            var sonda = KilitSondaci.Sina(x.TamYol);           // B1: hâlâ kilitli mi?
            var rm = RestartManagerSorgu.Sorgula(x.TamYol);     // B2: kim tutuyor?
            return (x.TamYol, x.Item2, sonda, rm);
        }).ToList());

        _kilitListe.BeginUpdate();
        foreach (var (yol, kayit, sonda, rm) in satirlar)
        {
            if (kayit != null && kayit.Durum != DosyaDurumu.YenidenBaslatmada)
            {
                kayit.Durum = sonda.Silinebilir ? DosyaDurumu.Bekliyor : sonda.Durum;
                kayit.DurumAciklama = sonda.Silinebilir ? "Kilit kalktı" : sonda.Aciklama;
            }
            string durum = kayit?.Durum == DosyaDurumu.YenidenBaslatmada ? "Yeniden başlatmada silinecek"
                         : sonda.Silinebilir ? "Serbest (artık silinebilir)" : $"Kilitli ({sonda.HataKodu})";
            if (rm.Processler.Count == 0)
                SatirEkle(new KilitSatiri(yol, kayit, null), yol, rm.HataKodu == 0 ? "(Restart Manager bulamadı)" : $"RM hata {rm.HataKodu}", "", "", "", durum, sonda.Silinebilir);
            foreach (var p in rm.Processler)
                SatirEkle(new KilitSatiri(yol, kayit, p), yol, p.Ad, p.Pid.ToString(), p.TurAdi, p.ExeYolu, durum, sonda.Silinebilir);
        }
        _kilitListe.EndUpdate();
        _liste.Yenile();
        OzetiGuncelle();
        KilitKartlariniGuncelle();
        KilitMesaji($"{satirlar.Count} dosya sorgulandı. {satirlar.Sum(s => s.rm.Processler.Count)} tutan process bulundu (RmGetList).");
    }

    private void SatirEkle(KilitSatiri veri, string yol, string ad, string pid, string tur, string exe, string durum, bool serbest)
    {
        var it = new ListViewItem(new[] { yol, ad, pid, tur, exe, durum }) { Tag = veri, ToolTipText = yol };
        // Durum sütunu renkli etiket olarak çizilir: serbest = yeşil, kuyrukta = mor, kilitli = turuncu
        it.SubItems[5].Tag = serbest ? Tema.Yesil : durum.StartsWith("Yeniden", StringComparison.Ordinal) ? Tema.Mor : Tema.Turuncu;
        _kilitListe.Items.Add(it);
    }

    private KilitSatiri? SeciliKilit()
    {
        if (_kilitListe.SelectedItems.Count == 0) { Bilgi("Kilitli dosyalar", "Önce listeden bir satır seçin."); return null; }
        return (KilitSatiri)_kilitListe.SelectedItems[0].Tag!;
    }

    /// <summary>Taramadaki bütün dosyalara kilit sondası uygular (salt okuma: handle açılıp hemen kapanır).</summary>
    private async Task TaramadaKilitAra()
    {
        var aday = _tumDosyalar.Where(d => d.Durum == DosyaDurumu.Bekliyor).ToList();
        if (aday.Count == 0)
        {
            Bilgi("Kilit ara", _tumDosyalar.Count == 0
                ? "Önce Temizlik sayfasında tarama yapın."
                : "Taranan listede bekleyen dosya kalmadı (hepsi taşındı ya da denetlendi). Yeni bir tarama yapın.");
            return;
        }
        KilitMesaji($"{Bicim.Sayi(aday.Count)} dosyada CreateFileW(DELETE) sondası çalışıyor…");
        int bulunan = await Task.Run(() =>
        {
            int n = 0;
            foreach (var d in aday)
            {
                var s = KilitSondaci.Sina(d.TamYol);
                if (s.Durum == DosyaDurumu.Kilitli) { d.Durum = DosyaDurumu.Kilitli; d.SonHataKodu = s.HataKodu; d.DurumAciklama = s.Aciklama; d.Secili = false; n++; }
            }
            return n;
        });
        await KilitlileriSorgula();
        KilitMesaji($"{Bicim.Sayi(aday.Count)} dosya sınandı, {bulunan} kilitli dosya bulundu (ERROR_SHARING_VIOLATION).");
        OzetiGuncelle();
    }

    private async Task DosyaEkle()
    {
        using var d = new OpenFileDialog { Title = "Kilidini sorgulamak istediğiniz dosya (yalnız sorgu, dosyaya dokunulmaz)", CheckFileExists = true };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (!_ekKilitDosyalari.Contains(d.FileName, StringComparer.OrdinalIgnoreCase)) _ekKilitDosyalari.Add(d.FileName);
        await KilitlileriSorgula();
    }

    /// <summary>Process'i yalnız GÖSTERİR; kapatmaz. İstenirse Görev Yöneticisi açılır.</summary>
    private void ProcessiGoster()
    {
        var s = SeciliKilit(); if (s?.Process is null) { if (s != null) Bilgi("Process", "Bu satırda tutan process yok."); return; }
        var p = s.Process;
        var cevap = MessageBox.Show(this,
            $"Dosya: {s.Yol}\n\nTutan process: {p.Ad}\nPID: {p.Pid}\nTür: {p.TurAdi}\nExe: {(p.ExeYolu.Length > 0 ? p.ExeYolu : "(erişilemedi)")}\n" +
            $"Başlama zamanı: {p.BaslamaZamani:dd.MM.yyyy HH:mm:ss}\n\n" +
            "Bu araç process'leri KAPATMAZ (kaydedilmemiş işiniz kaybolmasın). Kapatmak sizin kararınızdır.\n" +
            "Görev Yöneticisi'ni açayım mı?",
            "Dosyayı tutan process (Restart Manager)", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (cevap == DialogResult.Yes) Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
    }

    /// <summary>Kullanıcı tutan programı kapattıktan sonra: yeniden sına, serbestse onayla ve kutuya taşı.</summary>
    private async Task TekrarDene()
    {
        var s = SeciliKilit(); if (s is null) return;
        var sonda = KilitSondaci.Sina(s.Yol);
        if (!sonda.Silinebilir)
        {
            KilitMesaji($"Hâlâ kilitli → {sonda.Aciklama}\n{s.Yol}");
            return;
        }
        if (s.Kayit is null) { KilitMesaji("Dosya artık serbest. (Bu dosya taramadan gelmediği için taşınmaz; yalnız sorgulandı.)"); await KilitlileriSorgula(); return; }

        if (!OnayPenceresi.Sor(this, "Onay", $"1 dosya, {Bicim.Mb(s.Kayit.Boyut)} Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?",
                "Kilit kalktı (CreateFileW DELETE sondası başarılı). Dosya Geri Dönüşüm Kutusu'na taşınacak.", "Evet, taşı")) return;
        s.Kayit.Durum = DosyaDurumu.Bekliyor;
        var rapor = await Task.Run(() => TasimaIslemi.Calistir(new List<DosyaKaydi> { s.Kayit }, _beyazListe, false, IntPtr.Zero));
        KilitMesaji(rapor.Tasinan == 1 ? $"Taşındı → {s.Kayit.KutudakiYol ?? "Geri Dönüşüm Kutusu"}" : $"Taşınamadı: {s.Kayit.DurumAciklama}");
        await KilitlileriSorgula();
        _liste.Yenile(); OzetiGuncelle(); UstSeridiGuncelle();
    }

    /// <summary>B3: MoveFileExW(path, NULL, MOVEFILE_DELAY_UNTIL_REBOOT). Ayrı ve açık kalıcı-silme onayı ister.</summary>
    private void YenidenBaslatmadaSil()
    {
        var s = SeciliKilit(); if (s is null) return;
        if (!_beyazListe.IzinliMi(s.Yol, out string neden))
        {
            KilitMesaji($"Reddedildi: {neden}. 'Yeniden başlatmada sil' yalnız beyaz listedeki dosyalara uygulanır.\n{s.Yol}");
            return;
        }
        if (!OnayPenceresi.Sor(this, "Yeniden başlatmada KALICI silme", YenidenBaslatmaSilici.OnayMetni,
                $"Dosya: {s.Yol}\n\nBu işlem Geri Dönüşüm Kutusu'nu KULLANMAZ. Yönetici yetkisi gerekir; standart kullanıcıda Windows " +
                "isteği ERROR_ACCESS_DENIED ile reddeder.", "Anladım, kuyruğa ekle", Tema.Kirmizi)) return;

        var sonuc = YenidenBaslatmaSilici.Ekle(s.Yol);
        if (sonuc.Basarili && s.Kayit != null) { s.Kayit.Durum = DosyaDurumu.YenidenBaslatmada; s.Kayit.DurumAciklama = "PendingFileRenameOperations"; s.Kayit.Secili = false; }
        KilitMesaji((sonuc.Basarili ? "BAŞARILI: " : $"BAŞARISIZ (Win32 hata {sonuc.HataKodu}): ") + sonuc.Mesaj +
                    $"\nYetki: {_yetki.RolAdi} · bütünlük {_yetki.ButunlukAdi} · {_yetki.YukseltmeTuruAdi}");
        _liste.Yenile();
        KilitKartlariniGuncelle();
        if (sonuc.Basarili) SayfaGoster(_kuyrukSayfasi);
    }

    private void GirdiyiGeriAl()
    {
        var s = SeciliKilit(); if (s is null) return;
        var sonuc = YenidenBaslatmaSilici.GeriAl(s.Yol);
        if (sonuc.Basarili && s.Kayit != null) { s.Kayit.Durum = DosyaDurumu.Kilitli; s.Kayit.DurumAciklama = "Kuyruktan geri alındı"; }
        KilitMesaji((sonuc.Basarili ? "GERİ ALINDI: " : "Geri alınamadı: ") + sonuc.Mesaj);
        _liste.Yenile();
        KilitKartlariniGuncelle();
    }
}
