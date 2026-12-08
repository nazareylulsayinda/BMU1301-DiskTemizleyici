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
    private TabPage _kilitSekmesi = null!;
    private HizliListe _kilitListe = null!;
    private TextBox _kilitMesaj = null!;
    private readonly List<string> _ekKilitDosyalari = new();   // "Dosya ekle" ile eklenenler (yalnız sorgu)

    /// <summary>Kilit listesindeki bir satırın arkasındaki veri.</summary>
    private sealed record KilitSatiri(string Yol, DosyaKaydi? Kayit, TutanProcess? Process);

    private TabPage KilitSekmesi()
    {
        _kilitSekmesi = Sekme("  Kilitli Dosyalar  ");

        var bilgi = Tema.BilgiKutusu(
            "B1 · Başka bir process dosyayı FILE_SHARE_DELETE vermeden açık tutuyorsa, silme isteği kernel'de (IoCheckShareAccess) " +
            "reddedilir: ERROR_SHARING_VIOLATION (32).   B2 · Restart Manager (RmStartSession → RmRegisterResources → RmGetList) " +
            "dosyayı tutan process'i bulur; bu araç process'i KAPATMAZ.   B3 · 'Yeniden başlatmada sil' MoveFileExW(DELAY_UNTIL_REBOOT) " +
            "ile PendingFileRenameOperations kaydına girdi ekler; smss.exe bir sonraki açılışta, programlar başlamadan önce siler.",
            Tema.Turuncu, 84);

        _kilitListe = Tema.Liste(("Dosya", 380), ("Tutan process", 190), ("PID", 70), ("Uygulama türü", 190), ("Exe yolu", 300), ("Durum", 260));
        _kilitListe.MultiSelect = false;

        var dugmeler = Tema.DugmeSirasi();
        var sorgula = Tema.Dugme("Kilitlileri yeniden sorgula", birincil: true); sorgula.Click += async (_, _) => await KilitlileriSorgula();
        var ara = Tema.Dugme("Taranan dosyalarda kilit ara"); ara.Click += async (_, _) => await TaramadaKilitAra();
        var ekle = Tema.Dugme("Dosya ekle…"); ekle.Click += async (_, _) => await DosyaEkle();
        var goster = Tema.Dugme("Process'i göster"); goster.Click += (_, _) => ProcessiGoster();
        var tekrar = Tema.Dugme("Kapatınca tekrar dene"); tekrar.Click += async (_, _) => await TekrarDene();
        var yb = Tema.YoneticiDugmesi("Yeniden başlatmada sil", Tema.Kirmizi); yb.Click += (_, _) => YenidenBaslatmadaSil();
        var geri = Tema.YoneticiDugmesi("Bu aracın eklediği girdiyi geri al"); geri.Click += (_, _) => GirdiyiGeriAl();
        foreach (var b in new[] { sorgula, ara, ekle, goster, tekrar, yb, geri }) dugmeler.Controls.Add(b);

        _kilitMesaj = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Bottom, Height = 120,
            Font = Tema.Kod, BackColor = Color.FromArgb(250, 250, 252), BorderStyle = BorderStyle.FixedSingle,
            Text = "Son işlemin sonucu burada görünür.",
        };

        var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 6) };
        orta.Controls.Add(KartPanel(_kilitListe));
        _kilitSekmesi.Controls.Add(orta);
        _kilitSekmesi.Controls.Add(_kilitMesaj);
        _kilitSekmesi.Controls.Add(dugmeler);
        _kilitSekmesi.Controls.Add(bilgi);
        return _kilitSekmesi;
    }

    private void KilitMesaji(string metin)
    {
        _kilitMesaj.Text = $"[{DateTime.Now:HH:mm:ss}] {metin}";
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
        KilitMesaji($"{satirlar.Count} dosya sorgulandı. {satirlar.Sum(s => s.rm.Processler.Count)} tutan process bulundu (RmGetList).");
    }

    private void SatirEkle(KilitSatiri veri, string yol, string ad, string pid, string tur, string exe, string durum, bool serbest)
    {
        var it = new ListViewItem(new[] { yol, ad, pid, tur, exe, durum }) { Tag = veri, UseItemStyleForSubItems = true };
        it.ForeColor = serbest ? Tema.Yesil : Tema.Turuncu;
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
        if (aday.Count == 0) { Bilgi("Kilit ara", "Önce Temizlik sekmesinde tarama yapın."); return; }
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
        if (sonuc.Basarili) { _sekmeler.SelectedTab = _kuyrukSekmesi; }
    }

    private void GirdiyiGeriAl()
    {
        var s = SeciliKilit(); if (s is null) return;
        var sonuc = YenidenBaslatmaSilici.GeriAl(s.Yol);
        if (sonuc.Basarili && s.Kayit != null) { s.Kayit.Durum = DosyaDurumu.Kilitli; s.Kayit.DurumAciklama = "Kuyruktan geri alındı"; }
        KilitMesaji((sonuc.Basarili ? "GERİ ALINDI: " : "Geri alınamadı: ") + sonuc.Mesaj);
        _liste.Yenile();
    }
}
