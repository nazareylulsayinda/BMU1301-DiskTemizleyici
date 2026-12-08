// =====================================================================================
//  AnaForm.Olcum.cs — C1 ve C2: her işlemin işletim sistemi maliyeti.
// -------------------------------------------------------------------------------------
//  Sol üst : son işlemin ölçümleri (süre, kernel/user CPU, kernel %, bağlam değişimi, G/Ç)
//  Sağ üst : en sık çağrılan Win32 API'leri ve kernel'e giden yolları (C1)
//  Alt     : (a) taramayı N kez tekrarla → ortalama ± std. sapma
//            (b) 3 numaralandırma yönteminin kontrollü karşılaştırması (ısınma + N tur) + grafik
//  "Ölçümleri dışa aktar" → CSV (';' ayraçlı, tr-TR, UTF-8 BOM) + JSON
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private ModernListe _olcumListe = null!, _apiListe = null!, _tekrarListe = null!;
    private CubukGrafik _olcumGrafik = null!;
    private TextBox _karsilastirKlasor = null!;
    private NumericUpDown _tekrarSayisi = null!;
    private Label _olcumDurum = null!;
    private IstatistikKarti _kartSure = null!, _kartKernel = null!, _kartUser = null!, _kartBaglam = null!, _kartApi = null!;

    // Son ölçümler (dışa aktarım için saklanır)
    private string _sonOlcumAdi = "";
    private SurecFarki? _sonOlcum;
    private long _sonOlcumAdet;
    private List<KarsilastirmaOlcumu>? _sonKarsilastirma;
    private List<TaramaSonucu>? _sonTekrarlar;

    private Sayfa OlcumSayfasi()
    {
        var sayfa = new Sayfa("Ölçümler", "Ölçümler",
            "Her işlemin işletim sistemine maliyeti: süre, kernel ve user CPU, bağlam değişimi, Win32 çağrıları.",
            "C2 · GetProcessTimes → kernel ve user CPU süresi (çözünürlük ≈ 15,6 ms: küçük işlerde 0 çıkabilir, büyük klasörde ölçün).  " +
            "Bağlam değişimi → NtQuerySystemInformation(SystemProcessInformation) ile bu process'in thread'lerindeki ContextSwitches toplamı.  " +
            "C1 · Uygulama içi sayaçlar her Win32 çağrısını sayar; Process Monitor ise aynı işi kernel tarafında (IRP) görür (OLCUM_REHBERI.md).",
            Tema.Vurgu);
        var disa = new ModernDugme("Ölçümleri dışa aktar", Tema.Simge.Kaydet, DugmeTuru.Ana, null) { Margin = Tema.O(0, 0, 8, 0) };
        disa.Click += (_, _) => OlcumleriDisaAktar();
        var klasor = new ModernDugme("Klasörü aç", Tema.Simge.Klasor, DugmeTuru.Ikincil, null) { Margin = new Padding(0) };
        klasor.Click += (_, _) => KlasoruAc(OlcumKaydedici.VarsayilanKlasor);
        sayfa.SagAlan.Controls.Add(disa); sayfa.SagAlan.Controls.Add(klasor);

        _kartSure = new IstatistikKarti("Duvar saati süresi", Tema.Simge.Saat, Tema.Vurgu) { Alt = "son işlem: —" };
        _kartKernel = new IstatistikKarti("Kernel modu CPU", Tema.Simge.Islem, Tema.Turuncu);
        _kartUser = new IstatistikKarti("User modu CPU", Tema.Simge.Uygulama, Tema.Mavi);
        _kartBaglam = new IstatistikKarti("Bağlam değişimi", Tema.Simge.Yenile, Tema.Mor) { Alt = "thread ContextSwitches" };
        _kartApi = new IstatistikKarti("Win32 çağrısı", Tema.Simge.Link, Tema.Gri) { Alt = "uygulama içi sayaç" };

        _olcumListe = Tema.Liste(("Ölçüm", 175), ("Değer", 110));
        _olcumListe.Columns[1].TextAlign = HorizontalAlignment.Right;
        _olcumListe.BosMesaj = "Henüz ölçüm yok";
        _olcumListe.BosAciklama = "Bir tarama yapın.";
        _apiListe = Tema.Liste(("#", 34), ("Win32 API", 220), ("Çağrı", 86), ("API → ntdll → kernel yolu", 620));
        _apiListe.Columns[2].TextAlign = HorizontalAlignment.Right;
        _apiListe.KalinSutun = 1;
        var ustBolme = Bol(ListeKarti(_olcumListe, "Son işlem"), ListeKarti(_apiListe, "En sık çağrılan API'ler ve kernel'e giden yolu (C1)"), yanYana: true, yuzdeA: 34);

        // --- Deney kontrolleri ---
        var deney = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Tema.Kart, Margin = new Padding(0) };
        deney.Controls.Add(new Label { Text = "Tekrar", AutoSize = true, ForeColor = Tema.MetinSoluk, Margin = Tema.O(0, 8, 4, 0) });
        _tekrarSayisi = new NumericUpDown { Minimum = 1, Maximum = 50, Value = 5, Width = Tema.O(50), Margin = Tema.O(0, 4, 8, 0), BorderStyle = BorderStyle.FixedSingle, BackColor = Tema.Zemin2, ForeColor = Tema.MetinKoyu };
        deney.Controls.Add(_tekrarSayisi);
        var tekrarTara = new ModernDugme("Taramayı N kez tekrarla", Tema.Simge.Oynat, DugmeTuru.Renkli, Tema.Vurgu) { Kucuk = true, Margin = Tema.O(0, 0, 14, 0) };
        tekrarTara.Click += async (_, _) => await TaramayiTekrarla();
        deney.Controls.Add(tekrarTara);
        deney.Controls.Add(new Label { Text = "Klasör", AutoSize = true, ForeColor = Tema.MetinSoluk, Margin = Tema.O(0, 8, 4, 0) });
        _karsilastirKlasor = new TextBox { Width = Tema.O(240), Text = BeyazListe.Normallestir(Path.GetTempPath()), Margin = Tema.O(0, 4, 4, 0), BorderStyle = BorderStyle.FixedSingle, BackColor = Tema.Zemin2, ForeColor = Tema.MetinKoyu };
        deney.Controls.Add(_karsilastirKlasor);
        var sec = new ModernDugme("", Tema.Simge.Klasor, DugmeTuru.Ikincil, null) { Kucuk = true, Margin = Tema.O(0, 0, 6, 0) };
        sec.Click += (_, _) => { using var d = new FolderBrowserDialog { SelectedPath = _karsilastirKlasor.Text }; if (d.ShowDialog(this) == DialogResult.OK) _karsilastirKlasor.Text = d.SelectedPath; };
        deney.Controls.Add(sec);
        var karsilastir = new ModernDugme("3 yöntemi karşılaştır", Tema.Simge.Grafik, DugmeTuru.Renkli, Tema.Vurgu) { Kucuk = true, Margin = new Padding(0) };
        karsilastir.Click += async (_, _) => await Karsilastir();
        deney.Controls.Add(karsilastir);
        new ToolTip().SetToolTip(karsilastir, "FindFirstFileExW · NtQueryDirectoryFile · .NET EnumerateFiles: ısınma turu + N tur, aynı klasörde.");
        _olcumDurum = new Label { AutoSize = true, Font = Tema.Kucuk, ForeColor = Tema.MetinSoluk, Margin = Tema.O(10, 8, 0, 0) };
        deney.Controls.Add(_olcumDurum);

        _tekrarListe = Tema.Liste(("Deney", 300), ("n", 40), ("Dosya", 76), ("Süre (ms)", 130), ("Kernel (ms)", 120), ("User (ms)", 120), ("Kernel %", 90), ("Bağlam değişimi", 130), ("API", 84));
        _tekrarListe.KalinSutun = 0;
        // Dar pencerede önce deney adı ve ikincil sütunlar daralır; süre ve kernel payı okunur kalır
        _tekrarListe.DaraltmaSirasi = new[] { 0, 5, 4, 2, 8, 7, 3 };
        _tekrarListe.EnAzGenislik = new() { [0] = 110, [1] = 36, [2] = 56, [3] = 104, [4] = 70, [5] = 64, [6] = 70, [7] = 76, [8] = 50 };
        _tekrarListe.BosMesaj = "Henüz deney yok";
        _tekrarListe.BosAciklama = "Isınma turu + N tekrar; ortalama ± standart sapma.";
        _olcumGrafik = new CubukGrafik { Dock = DockStyle.Fill };
        var altBolme = Bol(ListeKarti(_tekrarListe), KartPanel(_olcumGrafik), yanYana: true, yuzdeA: 66);
        var deneyKarti = new Kart { Dock = DockStyle.Fill, Padding = Tema.O(16, 12, 16, 12), BackColor = Tema.Kart };
        var deneyUst = new Panel { Dock = DockStyle.Top, Height = Tema.O(42), BackColor = Tema.Kart };
        deneyUst.Controls.Add(new Label { Text = "Deneyler", Font = Tema.Bolum, ForeColor = Tema.MetinKoyu, AutoSize = true, Location = new Point(0, Tema.O(6)) });
        deneyUst.Controls.Add(deney);
        deneyUst.Resize += (_, _) => deney.Location = new Point(Math.Max(Tema.O(100), deneyUst.Width - deney.Width), 0);
        // Deney sonuçları (tablo + grafik) kartın içinde, gri zeminli alt bölmede
        altBolme.BackColor = Tema.Kart;
        foreach (Control c in altBolme.Controls) if (c is Kart k) k.KenarRengi = Tema.Cizgi;
        deneyKarti.Controls.Add(altBolme);
        deneyKarti.Controls.Add(deneyUst);

        var dikey = Bol(ustBolme, deneyKarti, yanYana: false, yuzdeA: 42);
        sayfa.Govde.Controls.Add(dikey);
        sayfa.Govde.Controls.Add(Bosluk(14));
        sayfa.Govde.Controls.Add(KartSirasi(_kartSure, _kartKernel, _kartUser, _kartBaglam, _kartApi));
        return sayfa;
    }

    /// <summary>Herhangi bir işlemin ölçümünü sekmeye yazar (tarama, taşıma, alan analizi...).</summary>
    private void OlcumGoster(string ad, SurecFarki o, long adet)
    {
        _sonOlcumAdi = ad; _sonOlcum = o; _sonOlcumAdet = adet;
        double cpu = o.KernelMs + o.UserMs;
        _kartSure.Deger = Bicim.Ondalik(o.DuvarMs, 0) + " ms";
        _kartSure.Alt = "son işlem: " + ad;
        _kartKernel.Deger = Bicim.Ondalik(o.KernelMs, 0) + " ms";
        _kartKernel.Alt = "CPU'nun %" + Bicim.Ondalik(cpu > 0 ? 100 * o.KernelMs / cpu : 0, 0) + "'i";
        _kartUser.Deger = Bicim.Ondalik(o.UserMs, 0) + " ms";
        _kartUser.Alt = o.DuvarMs > 0 ? "CPU / duvar: %" + Bicim.Ondalik(100 * cpu / o.DuvarMs, 0) : "";
        _kartBaglam.Deger = Bicim.Sayi(o.BaglamDegisimi);
        _kartApi.Deger = Bicim.Sayi(o.ToplamApi);
        _kartApi.Alt = Bicim.Sayi(adet) + " dosya işlendi";
        _olcumListe.BeginUpdate(); _olcumListe.Items.Clear();
        void S(string a, string d) => _olcumListe.Items.Add(new ListViewItem(new[] { a, d }));
        S("İşlenen dosya", Bicim.Sayi(adet));
        S("Duvar saati süresi", Bicim.Ondalik(o.DuvarMs, 1) + " ms");
        S("Kernel modu CPU", Bicim.Ondalik(o.KernelMs, 1) + " ms");
        S("User modu CPU", Bicim.Ondalik(o.UserMs, 1) + " ms");
        S("CPU'nun kernel payı", "% " + Bicim.Ondalik(o.KernelYuzde, 1));
        S("CPU / duvar süresi", o.DuvarMs > 0 ? "% " + Bicim.Ondalik(100 * (o.KernelMs + o.UserMs) / o.DuvarMs, 1) : "—");
        S("Bağlam değişimi", Bicim.Sayi(o.BaglamDegisimi));
        S("Okuma G/Ç işlemi", Bicim.Sayi((long)o.OkumaIslem));
        S("Yazma G/Ç işlemi", Bicim.Sayi((long)o.YazmaIslem));
        S("Diğer G/Ç işlemi", Bicim.Sayi((long)o.DigerIslem));
        S("Toplam Win32 çağrısı (sayılan)", Bicim.Sayi(o.ToplamApi));
        _olcumListe.EndUpdate();

        _apiListe.BeginUpdate(); _apiListe.Items.Clear();
        int i = 0;
        foreach (var (api, n) in o.ApiCagrilari.Take(12))
            _apiListe.Items.Add(new ListViewItem(new[] { (++i).ToString(), api, Bicim.Sayi(n), ApiSayaci.YolunuGetir(api) }) { ForeColor = i <= 10 ? Tema.MetinKoyu : Tema.MetinSoluk, ToolTipText = ApiSayaci.YolunuGetir(api) });
        _apiListe.EndUpdate();
    }

    /// <summary>Seçili kategorileri ısınma + N kez tarar (salt okuma), ortalama ± std. sapma verir.</summary>
    private async Task TaramayiTekrarla()
    {
        var secili = SeciliKategoriler();
        if (secili.Count == 0) { Bilgi("Tekrar", "Temizlik sayfasında en az bir kategori seçin."); return; }
        int n = (int)_tekrarSayisi.Value;
        var secenek = new TaramaSecenekleri { YasSaat = (double)_yasSaat.Value, DiskAlaniOlc = _diskAlaniOlc.Checked };
        var tarayici = new Tarayici(_beyazListe);
        var durum = new Progress<string>(s => _olcumDurum.Text = s);
        _olcumDurum.Text = "Isınma turu…";

        _sonTekrarlar = await Task.Run(() =>
        {
            tarayici.Tara(secili, secenek);                        // ısınma: ölçüme katılmaz
            var l = new List<TaramaSonucu>();
            for (int t = 1; t <= n; t++) { ((IProgress<string>)durum).Report($"Tur {t}/{n}…"); l.Add(tarayici.Tara(secili, secenek)); }
            return l;
        });

        IReadOnlyList<double> L(Func<TaramaSonucu, double> f) => _sonTekrarlar.Select(f).ToList();
        string Os(Func<TaramaSonucu, double> f, int b = 1) => Istatistik.OrtSs(L(f), b);
        _tekrarListe.Items.Add(new ListViewItem(new[]
        {
            $"Tarama ({string.Join(", ", secili.Select(k => k.Kimlik))}){(secenek.DiskAlaniOlc ? " + alan" : "")}", n.ToString(),
            Bicim.Sayi(_sonTekrarlar[0].Dosyalar.Count), Os(s => s.Olcum.DuvarMs, 0), Os(s => s.Olcum.KernelMs), Os(s => s.Olcum.UserMs),
            Os(s => s.Olcum.KernelYuzde), Os(s => s.Olcum.BaglamDegisimi, 0), Bicim.Ondalik(L(s => s.Olcum.ToplamApi).Average(), 0),
        }) { Font = Tema.Kalin });

        _olcumGrafik.Ayarla($"Tarama, n = {n} (ortalama ± std. sapma)", "ms", new[]
        {
            new CubukGrafik.Cubuk("Duvar süresi", Istatistik.Ortalama(L(s => s.Olcum.DuvarMs)), Istatistik.StdSapma(L(s => s.Olcum.DuvarMs)), Tema.Vurgu),
            new CubukGrafik.Cubuk("Kernel CPU", Istatistik.Ortalama(L(s => s.Olcum.KernelMs)), Istatistik.StdSapma(L(s => s.Olcum.KernelMs)), Tema.Turuncu),
            new CubukGrafik.Cubuk("User CPU", Istatistik.Ortalama(L(s => s.Olcum.UserMs)), Istatistik.StdSapma(L(s => s.Olcum.UserMs)), Tema.Mavi),
        });
        OlcumGoster($"Tarama (tekrar {n}/{n})", _sonTekrarlar[^1].Olcum, _sonTekrarlar[^1].Dosyalar.Count);
        _olcumDurum.Text = "Bitti. 'Ölçümleri dışa aktar' ile CSV'ye yazın.";
    }

    private async Task Karsilastir()
    {
        string klasor = Environment.ExpandEnvironmentVariables(_karsilastirKlasor.Text.Trim());   // %TEMP% gibi gizli yazım da çalışsın
        if (!Directory.Exists(klasor)) { Bilgi("Karşılaştırma", "Klasör bulunamadı."); return; }
        int n = (int)_tekrarSayisi.Value;
        var durum = new Progress<string>(s => _olcumDurum.Text = s);
        _sonKarsilastirma = await Task.Run(() => Karsilastirma.Calistir(klasor, n, durum));
        var ozet = Karsilastirma.Ozetle(_sonKarsilastirma);

        foreach (var o in ozet)
            _tekrarListe.Items.Add(new ListViewItem(new[]
            {
                o.Yontem, o.N.ToString(), Bicim.Sayi(o.DosyaSayisi), $"{Bicim.Ondalik(o.SureOrt, 0)} ± {Bicim.Ondalik(o.SureSs, 0)}",
                $"{Bicim.Ondalik(o.KernelOrt)} ± {Bicim.Ondalik(o.KernelSs)}", $"{Bicim.Ondalik(o.UserOrt)} ± {Bicim.Ondalik(o.UserSs)}",
                Bicim.Ondalik(o.KernelOrt + o.UserOrt > 0 ? 100 * o.KernelOrt / (o.KernelOrt + o.UserOrt) : 0),
                $"{Bicim.Ondalik(o.BaglamOrt, 0)} ± {Bicim.Ondalik(o.BaglamSs, 0)}", o.ApiOrt > 0 ? Bicim.Ondalik(o.ApiOrt, 0) : "(sayılmaz)",
            }));
        _olcumGrafik.Ayarla($"Numaralandırma süresi · {Path.GetFileName(klasor)} · n = {n}", "ms",
            ozet.Select(o => new CubukGrafik.Cubuk(o.Yontem, o.SureOrt, o.SureSs)));
        _olcumDurum.Text = "Karşılaştırma bitti (ısınma turu istatistiğe katılmadı).";
    }

    /// <summary>Son ölçümleri CSV + JSON olarak yazar.</summary>
    /// <summary>
    /// Kırılma testi "disk dolu": CSV/JSON yazılamazsa program çökmez, nedenini söyler.
    /// Dosyalara (taşınan/taranan) hiçbir etkisi yoktur; yalnız ölçüm dosyası yazılamamış olur.
    /// </summary>
    private void OlcumleriDisaAktar()
    {
        try { OlcumleriDisaAktarIc(); }
        catch (IOException e)
        {
            int kod = e.HResult & 0xFFFF;   // IOException.HResult = 0x8007xxxx → alttaki 16 bit Win32 kodudur
            string neden = kod is 112 or 39
                ? "Disk dolu (ERROR_DISK_FULL). Ölçüm dosyası yazılamadı; hiçbir dosyanız etkilenmedi. Biraz yer açıp yeniden deneyin."
                : $"Ölçüm dosyası yazılamadı (Win32 kodu {kod}): {e.Message}";
            Gunlukci.Yaz("Dışa aktarma hatası: " + e.Message);
            MessageBox.Show(this, neden, "Ölçümleri dışa aktar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (UnauthorizedAccessException e)
        {
            Gunlukci.Yaz("Dışa aktarma hatası: " + e.Message);
            MessageBox.Show(this, "Ölçüm klasörüne yazma izni yok: " + e.Message, "Ölçümleri dışa aktar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OlcumleriDisaAktarIc()
    {
        string k = OlcumKaydedici.VarsayilanKlasor;
        var yazilan = new List<string>();
        if (_sonOlcum != null)
        {
            var t = new CsvTablo("İşlem", "Dosya", "Süre ms", "Kernel ms", "User ms", "Kernel %", "Bağlam değişimi", "Okuma G/Ç", "Yazma G/Ç", "Diğer G/Ç", "Toplam API");
            t.Ekle(_sonOlcumAdi, _sonOlcumAdet, _sonOlcum.DuvarMs, _sonOlcum.KernelMs, _sonOlcum.UserMs, _sonOlcum.KernelYuzde, _sonOlcum.BaglamDegisimi,
                   _sonOlcum.OkumaIslem, _sonOlcum.YazmaIslem, _sonOlcum.DigerIslem, _sonOlcum.ToplamApi);
            yazilan.Add(OlcumKaydedici.CsvYaz(k, "son_islem", t));
            var a = new CsvTablo("Sıra", "Win32 API", "Çağrı", "Kernel'e giden yol");
            int i = 0; foreach (var (ad, n) in _sonOlcum.ApiCagrilari) a.Ekle(++i, ad, n, ApiSayaci.YolunuGetir(ad));
            yazilan.Add(OlcumKaydedici.CsvYaz(k, "son_islem_api", a));
        }
        if (_sonTekrarlar != null)
        {
            var t = new CsvTablo("Tur", "Dosya", "Süre ms", "Kernel ms", "User ms", "Kernel %", "Bağlam değişimi", "Toplam API");
            int i = 0; foreach (var s in _sonTekrarlar) t.Ekle(++i, s.Dosyalar.Count, s.Olcum.DuvarMs, s.Olcum.KernelMs, s.Olcum.UserMs, s.Olcum.KernelYuzde, s.Olcum.BaglamDegisimi, s.Olcum.ToplamApi);
            yazilan.Add(OlcumKaydedici.CsvYaz(k, "tarama_tekrar", t));
        }
        if (_sonKarsilastirma != null)
        {
            yazilan.Add(OlcumKaydedici.CsvYaz(k, "karsilastir_ham", Karsilastirma.HamCsv(_sonKarsilastirma)));
            yazilan.Add(OlcumKaydedici.CsvYaz(k, "karsilastir_ozet", Karsilastirma.OzetCsv(Karsilastirma.Ozetle(_sonKarsilastirma))));
        }
        if (yazilan.Count == 0) { Bilgi("Dışa aktar", "Henüz ölçüm yok. Önce bir tarama yapın."); return; }
        yazilan.Add(OlcumKaydedici.JsonYaz(k, "olcumler", new
        {
            yetki = new { _yetki.RolAdi, _yetki.ButunlukAdi, _yetki.YukseltmeTuruAdi },
            sonIslem = _sonOlcumAdi, son = _sonOlcum,
            tekrarlar = _sonTekrarlar?.Select(s => s.Olcum),
            karsilastirma = _sonKarsilastirma,
        }));
        Bilgi("Ölçümler dışa aktarıldı", string.Join("\n", yazilan));
        KlasoruAc(k);
    }
}
