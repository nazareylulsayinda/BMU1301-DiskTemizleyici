// =====================================================================================
//  KomutSatiri.cs — Arayüzsüz mod: rapor tabloları için tekrarlanabilir ölçümler.
// -------------------------------------------------------------------------------------
//  Gerçek dosyalarınızı TAŞIMAZ / SİLMEZ. İstisnalar yalnızca DEMO klasöründedir:
//   * --bukum      : KilitTutucu'nun demo dosyasında MoveFileEx dener (standart kullanıcıda
//                    zaten reddedilir, yöneticide eklenen girdi hemen geri alınır).
//   * --tasima-olc : %TEMP%\DiskTemizleyici_Demo içindeki demo_XX.tmp dosyalarını (programın
//                    KENDİ ürettiği 20 × 1 MB) Geri Dönüşüm Kutusu'na taşır, sonra YALNIZ bu
//                    dosyaları kutudan kalıcı siler ve boş alan farkını ölçer.
//
//    DiskTemizleyici.exe --tara [--tekrar 5] [--cikti <klasör>]
//    DiskTemizleyici.exe --bukum [--cikti <klasör>]
//    DiskTemizleyici.exe --karsilastir <klasör> [--tekrar 5] [--cikti <klasör>]
//    DiskTemizleyici.exe --alan <klasör> [--cikti <klasör>]
//    DiskTemizleyici.exe --tasima-olc [--tekrar 5] [--cikti <klasör>]
//
//  Program bir WinExe (pencereli uygulama) olduğu için konsolu yoktur; çalıştıran terminale
//  AttachConsole(ATTACH_PARENT_PROCESS) ile bağlanır. PowerShell'de çıktının sırayla gelmesi
//  ve terminalin beklemesi için şöyle çalıştırın:   .\DiskTemizleyici.exe --tara | Out-Host
// =====================================================================================

using System.Diagnostics;
using System.Text;
using DiskTemizleyici.Alan;
using DiskTemizleyici.Kilit;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Ortak;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.KomutSatiri;

public static class KomutSatiri
{
    public static int Calistir(string[] args)
    {
        NativeMethods.AttachConsole(NativeMethods.ATTACH_PARENT_PROCESS);
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        string komut = args[0];
        int tekrar = SecenekSayi(args, "--tekrar", 5);
        string cikti = Secenek(args, "--cikti") ?? Path.Combine(Environment.CurrentDirectory, "Olcumler");
        Gunlukci.Yaz($"Komut satırı modu: {string.Join(' ', args)}");

        try
        {
            switch (komut)
            {
                case "--tara": return Tara(tekrar, cikti);
                case "--bukum": return Bukum(cikti);
                case "--karsilastir":
                    if (args.Length < 2 || args[1].StartsWith("--")) { Console.WriteLine("Kullanım: --karsilastir <klasör> [--tekrar 5]"); return 2; }
                    return KarsilastirKomutu(args[1], tekrar, cikti);
                case "--alan":
                    return AlanKomutu(args.Length > 1 && !args[1].StartsWith("--") ? args[1] : DemoUretici.DemoKlasoru, cikti);
                case "--tasima-olc": return TasimaOlc(tekrar, cikti);
                default:
                    Yardim(); return 2;
            }
        }
        catch (IOException e) when ((e.HResult & 0xFFFF) is 112 or 39)
        {
            // Kırılma testi "disk dolu" (Kart 6): ölçüm dosyası yazılamaz → program çökmez, nedenini söyler.
            // 112 = ERROR_DISK_FULL, 39 = ERROR_HANDLE_DISK_FULL. Taranan/taşınan dosyalara hiçbir etkisi yoktur.
            Console.WriteLine($"Disk dolu (ERROR_DISK_FULL, Win32 kodu {e.HResult & 0xFFFF}). Ölçüm dosyası '{cikti}' klasörüne yazılamadı; " +
                              "hiçbir dosyanız etkilenmedi. Biraz yer açıp ya da --cikti ile başka bir klasör verip yeniden deneyin.");
            Gunlukci.Yaz("Komut satırı: disk dolu, ölçüm yazılamadı: " + e.Message);
            return 3;
        }
        catch (Exception e)
        {
            Console.WriteLine("HATA: " + e);
            Gunlukci.Yaz("Komut satırı hatası: " + e);
            return 1;
        }
    }

    private static void Yardim()
    {
        Console.WriteLine("Disk Temizleyici — komut satırı modu (hiçbir dosyayı silmez)");
        Console.WriteLine("  --tara [--tekrar 5] [--cikti <klasör>]          Salt okuma tarama ölçümü");
        Console.WriteLine("  --bukum [--cikti <klasör>]                      B1–B5 gösterimi (KilitTutucu ile)");
        Console.WriteLine("  --karsilastir <klasör> [--tekrar 5]             3 numaralandırma yöntemi karşılaştırması");
        Console.WriteLine("  --alan [<klasör>]                               B4 alan analizi (varsayılan: demo klasörü)");
        Console.WriteLine("  --tasima-olc [--tekrar 5]                       YALNIZ demo dosyalarıyla kutuya taşıma ölçümü");
    }

    // ------------------------------------------------------------------------------------------
    //  --tara : C1 + C2 ölçümü. Gerçek kategoriler, salt okuma, ısınma + N tekrar.
    // ------------------------------------------------------------------------------------------
    private static int Tara(int tekrar, string cikti)
    {
        var yetki = YetkiBilgisi.Oku();
        var kategoriler = KategoriTanimlari.Hepsi().Where(k => !k.YoneticiGerekir || yetki.Yonetici).ToList();
        var beyaz = BeyazListe.KategorilerdenOlustur(KategoriTanimlari.Hepsi());
        var tarayici = new Tarayici(beyaz);
        var secenek = new TaramaSecenekleri();

        Console.WriteLine($"Yetki: {yetki.RolAdi} · bütünlük {yetki.ButunlukAdi} · {yetki.YukseltmeTuruAdi}");
        Console.WriteLine($"Kategoriler: {string.Join(", ", kategoriler.Select(k => k.Ad))}");
        Console.WriteLine("Isınma turu (ölçüme katılmaz)...");
        tarayici.Tara(kategoriler, secenek);

        var tablo = new CsvTablo("Tur", "Dosya", "Mantıksal (B)", "Diskte (B)", "Süre ms", "Kernel ms", "User ms", "Kernel %",
                                 "Bağlam değişimi", "Toplam API", "Okuma G/Ç", "Diğer G/Ç", "Atlanan reparse klasör", "Atlanan bulut dosyası", "Erişim reddedilen klasör");
        var turlar = new List<TaramaSonucu>();
        for (int t = 1; t <= tekrar; t++)
        {
            var s = tarayici.Tara(kategoriler, secenek);
            turlar.Add(s);
            var o = s.Olcum;
            Console.WriteLine($"Tur {t}: {Bicim.Sayi(s.Dosyalar.Count)} dosya, {Bicim.Boyut(s.ToplamBoyut)}, {o.DuvarMs:F0} ms, " +
                              $"kernel {o.KernelMs:F1} ms / user {o.UserMs:F1} ms (%{o.KernelYuzde:F1} kernel), bağlam değişimi {o.BaglamDegisimi}, API {o.ToplamApi}");
            tablo.Ekle(t, s.Dosyalar.Count, s.ToplamBoyut, s.ToplamDiskte, o.DuvarMs, o.KernelMs, o.UserMs, o.KernelYuzde,
                       o.BaglamDegisimi, o.ToplamApi, o.OkumaIslem, o.DigerIslem, s.AtlananReparseKlasor, s.AtlananBulutDosyasi, s.ErisimReddedilenKlasor);
        }

        IReadOnlyList<double> L(Func<TaramaSonucu, double> f) => turlar.Select(f).ToList();
        Console.WriteLine();
        Console.WriteLine($"ÖZET (n={tekrar}): süre {Istatistik.OrtSs(L(s => s.Olcum.DuvarMs), 0)} ms · kernel {Istatistik.OrtSs(L(s => s.Olcum.KernelMs))} ms · " +
                          $"user {Istatistik.OrtSs(L(s => s.Olcum.UserMs))} ms · kernel % {Istatistik.OrtSs(L(s => s.Olcum.KernelYuzde))} · " +
                          $"bağlam değişimi {Istatistik.OrtSs(L(s => s.Olcum.BaglamDegisimi), 0)}");

        // En sık 10 API (son tur) + kernel'e giden yolu
        var son = turlar[^1];
        var api = new CsvTablo("Sıra", "Win32 API", "Çağrı sayısı", "Kernel'e giden yol");
        Console.WriteLine("\nEn sık çağrılan 10 API (son tur):");
        int sira = 0;
        foreach (var (ad, adet) in son.Olcum.ApiCagrilari.Take(10))
        {
            api.Ekle(++sira, ad, adet, ApiSayaci.YolunuGetir(ad));
            Console.WriteLine($"{sira,2}. {ad,-30} {adet,10:N0}   {ApiSayaci.YolunuGetir(ad)}");
        }
        var kat = new CsvTablo("Kategori", "Dosya", "Mantıksal (B)", "Diskte (B)");
        foreach (var k in son.Kategoriler.Values) kat.Ekle(k.Ad, k.Adet, k.Boyut, k.Diskte);

        Console.WriteLine();
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "tara_turlar", tablo));
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "tara_api_top10", api));
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "tara_kategoriler", kat));
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.JsonYaz(cikti, "tara", new
        {
            yetki = new { yetki.RolAdi, yetki.ButunlukAdi, yetki.YukseltmeTuruAdi },
            tekrar,
            turlar = turlar.Select(s => new { dosya = s.Dosyalar.Count, s.ToplamBoyut, s.ToplamDiskte, s.Olcum.DuvarMs, s.Olcum.KernelMs, s.Olcum.UserMs, s.Olcum.KernelYuzde, s.Olcum.BaglamDegisimi, api = s.Olcum.ApiCagrilari.ToDictionary(k => k.Key, k => k.Value) }),
        }));
        return 0;
    }

    // ------------------------------------------------------------------------------------------
    //  --bukum : B1–B5 + C3 canlı gösterim (demo klasöründe).
    // ------------------------------------------------------------------------------------------
    private static int Bukum(string cikti)
    {
        var kayit = new List<string>();
        void Yaz(string s) { Console.WriteLine(s); kayit.Add(s); }

        var yetki = YetkiBilgisi.Oku();
        Yaz($"[C3] Yetki: {yetki.RolAdi} · bütünlük düzeyi {yetki.ButunlukAdi} · {yetki.YukseltmeTuruAdi}");

        // Demo klasörü ve kilit: KilitTutucu çalışmıyorsa 60 saniyelik bir tanesini GÖRÜNÜR pencerede başlat.
        string dosya = DemoUretici.KilitliDosya;
        Process? baslattigimiz = null;
        if (!File.Exists(dosya) || KilitSondaci.Sina(dosya).Silinebilir)
        {
            string exe = Path.Combine(AppContext.BaseDirectory, "KilitTutucu.exe");
            if (!File.Exists(exe)) { Yaz("KilitTutucu.exe bulunamadı: " + exe); return 1; }
            Yaz("KilitTutucu başlatılıyor (görünür pencere, 60 sn)...");
            baslattigimiz = Process.Start(new ProcessStartInfo(exe, "--sure 60") { UseShellExecute = true });
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < 30 && (!File.Exists(dosya) || KilitSondaci.Sina(dosya).Silinebilir)) Thread.Sleep(250);
        }

        // B1
        var sonda = KilitSondaci.Sina(dosya);
        Yaz($"[B1] CreateFileW(DELETE, SHARE_ALL) → hata {sonda.HataKodu}: {sonda.Aciklama}");
        var kutu = GeriDonusumKutusu.Tasi(new[] { dosya });
        Yaz($"[B1] IFileOperation ile kutuya taşıma denemesi → {GeriDonusumKutusu.HResultAciklama(kutu[0].HResult)}; başarılı = {kutu[0].Basarili}");
        Yaz($"     {kutu[0].Aciklama}");

        // B2
        var rm = RestartManagerSorgu.Sorgula(dosya);
        Yaz($"[B2] Restart Manager (RmGetList) hata={rm.HataKodu}, {rm.Processler.Count} process:");
        foreach (var p in rm.Processler)
            Yaz($"     PID {p.Pid} · {p.Ad} · {p.TurAdi} · {p.ExeYolu}" + (baslattigimiz != null && p.Pid == baslattigimiz.Id ? "  ← bizim başlattığımız KilitTutucu (eşleşti)" : ""));

        // B3
        int onceSayi = BeklemeKuyrugu.Oku().Count;
        var b3 = YenidenBaslatmaSilici.Ekle(dosya);
        Yaz($"[B3] MoveFileExW(DELAY_UNTIL_REBOOT) → {(b3.Basarili ? "BAŞARILI" : "hata " + b3.HataKodu)}");
        Yaz($"     {b3.Mesaj}");
        var kuyruk = BeklemeKuyrugu.Oku();
        Yaz($"[B3] PendingFileRenameOperations(+2): {kuyruk.Count} girdi (önce {onceSayi}); bu aracınki: {kuyruk.Count(k => k.BuAracEkledi)}");
        foreach (var k in kuyruk.Take(20)) Yaz($"     {k.DegerAdi}#{k.Sira} {k.IslemAdi,-28} {k.Kaynak} {(k.Hedef.Length > 0 ? "→ " + k.Hedef : "")} {(k.BuAracEkledi ? "[BU ARAÇ]" : "[başka yazılım]")}");
        if (b3.Basarili)
        {
            var geri = YenidenBaslatmaSilici.GeriAl(dosya);
            Yaz($"[B3] Gösterim bitti, eklenen girdi geri alındı: {geri.Mesaj}");
        }

        // B4
        var alan = AlanRaporu.Olustur(Directory.GetFiles(DemoUretici.DemoKlasoru).Select(f => ("demo", f, (uint)File.GetAttributes(f))), true);
        Yaz($"[B4] Alan analizi (küme {alan.KumeBoyutu} B):");
        foreach (var d in alan.Dosyalar.OrderBy(d => d.Yol))
            Yaz($"     {Path.GetFileName(d.Yol),-28} {d.Bilgi.TurAdi,-20} mantıksal {d.Bilgi.Mantiksal,12:N0}  Alloc {d.Bilgi.AllocationSize,12:N0}  diskte {d.Bilgi.Diskte,12:N0}  naif {d.Bilgi.NaifTahmin,12:N0}  link {d.Bilgi.LinkSayisi}");
        var t = alan.Toplam;
        Yaz($"     TOPLAM: mantıksal {t.Mantiksal:N0} B · diskte {t.Diskte:N0} B · naif tahmin {t.Naif:N0} B · küme israfı {t.KumeIsrafi:N0} B · sıkıştırma kazancı {t.SikistirmaKazanci:N0} B · seyrek kazancı {t.SeyrekKazanci:N0} B · MFT içi {t.MftIciAdet} · hard link'li {t.HardLinkAdet}");

        // B5
        Yaz("[B5] Registry temizliği YAPILMAZ: kazanç ölçülemeyecek kadar küçük, risk büyük (bkz. Hakkında sekmesi ve SAVUNMA_NOTLARI.md).");

        Console.WriteLine();
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "bukum_alan_dosyalar", alan.DosyaCsv()));
        var metin = Path.Combine(cikti, $"bukum_{OlcumKaydedici.ZamanDamgasi()}.txt");
        File.WriteAllLines(metin, kayit, new UTF8Encoding(true));
        Console.WriteLine("Yazıldı: " + metin);
        return 0;
    }

    private static int KarsilastirKomutu(string klasor, int tekrar, string cikti)
    {
        Console.WriteLine($"Karşılaştırma: {klasor} · {tekrar} tekrar + 1 ısınma");
        var olcumler = Karsilastirma.Calistir(klasor, tekrar, new Progress<string>(Console.WriteLine));
        var ozet = Karsilastirma.Ozetle(olcumler);
        Console.WriteLine();
        foreach (var o in ozet)
            Console.WriteLine($"{o.Yontem,-42} n={o.N} dosya={o.DosyaSayisi:N0}  süre {Bicim.Ondalik(o.SureOrt)} ± {Bicim.Ondalik(o.SureSs)} ms  " +
                              $"kernel {Bicim.Ondalik(o.KernelOrt)} ± {Bicim.Ondalik(o.KernelSs)} ms  user {Bicim.Ondalik(o.UserOrt)} ± {Bicim.Ondalik(o.UserSs)} ms  " +
                              $"bağlam {Bicim.Ondalik(o.BaglamOrt, 0)} ± {Bicim.Ondalik(o.BaglamSs, 0)}  API {Bicim.Ondalik(o.ApiOrt, 0)}");
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "karsilastir_ham", Karsilastirma.HamCsv(olcumler)));
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "karsilastir_ozet", Karsilastirma.OzetCsv(ozet)));
        return 0;
    }

    private static int AlanKomutu(string klasor, string cikti)
    {
        var dosyalar = new List<(string, string, uint)>();
        Tarayici.KlasorAgaciniGez(klasor, true, new TaramaSecenekleri(), null, default,
            (k, v) => dosyalar.Add((Path.GetFileName(klasor), Path.Combine(k, v.cFileName), v.dwFileAttributes)));
        var r = AlanRaporu.Olustur(dosyalar, true);
        var t = r.Toplam;
        Console.WriteLine($"{klasor}: {t.Adet:N0} dosya · mantıksal {t.Mantiksal:N0} B · diskte {t.Diskte:N0} B · naif {t.Naif:N0} B · küme israfı {t.KumeIsrafi:N0} B · MFT içi {t.MftIciAdet} · sıkıştırılmış {t.SikistirilmisAdet} · seyrek {t.SeyrekAdet} · hard link'li {t.HardLinkAdet}");
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "alan_dosyalar", r.DosyaCsv()));
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "alan_ozet", r.KategoriCsv()));
        return 0;
    }

    // ------------------------------------------------------------------------------------------
    //  --tasima-olc : "Kutuya taşımak yer açar mı?" sorusunun ölçümü (C1/C4).
    //  GÜVENLİK: Yalnızca programın kendi ürettiği demo_XX.tmp dosyaları seçilir; seçimde
    //  tek bir yabancı yol varsa ölçüm hiç başlamadan durur. Arayüzdeki "Taşı" düğmesiyle
    //  AYNI kod yolu (TasimaIslemi.Calistir → IFileOperation) kullanılır.
    // ------------------------------------------------------------------------------------------
    private static int TasimaOlc(int tekrar, string cikti)
    {
        var t = new CsvTablo("Tur", "Taşınan dosya", "Taşınan mantıksal (B)", "Taşınan diskte (B)",
            "Taşıma: boş alan farkı (B)", "Taşıma: kutu artışı (B)", "Kalıcı silme: boş alan farkı (B)",
            "Taşıma süre ms", "Kernel ms", "User ms", "Bağlam değişimi", "IFileOperation.PerformOperations", "CreateFileW");
        var desen = new System.Text.RegularExpressions.Regex(@"^demo_\d\d\.tmp$");

        for (int r = 1; r <= tekrar; r++)
        {
            DemoUretici.Olustur(kilitliDosyaDahil: false);            // her turda taze 20 × 1 MB

            // Yalnız demo klasörünü kök alan geçici bir kategori + beyaz liste.
            var k = new Kategori { Kimlik = "demo", Ad = "Demo" };
            k.Kokler.Add(new TaramaKoku(DemoUretici.DemoKlasoru, "*", false));
            var liste = BeyazListe.KategorilerdenOlustur(new[] { k });
            var tarama = new Tarayici(liste).Tara(new[] { k }, new TaramaSecenekleri());

            var secilen = tarama.Dosyalar.Where(d => desen.IsMatch(d.Ad)).ToList();
            string kok = Path.GetFullPath(DemoUretici.DemoKlasoru).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (secilen.Count != 20 || secilen.Any(d => !d.TamYol.StartsWith(kok, StringComparison.OrdinalIgnoreCase)))
            {
                Console.WriteLine("Beklenmeyen seçim — güvenlik için ölçüm durduruldu.");
                return 1;
            }

            var rap = TasimaIslemi.Calistir(secilen, liste, kuruCalistirma: false);   // → kutuya

            long once = KutuBilgisi.BosAlan();
            var hatalar = new List<string>();
            int silinen = GeriDonusumKutusu.KutudanKaliciSil(rap.KutuYollari, hatalar); // yalnız bu 20 dosya
            long sonra = KutuBilgisi.BosAlan();

            var api = rap.Olcum.ApiCagrilari.ToDictionary(x => x.Key, x => x.Value);
            long A(string ad) => api.TryGetValue(ad, out var v) ? v : 0;
            t.Ekle(r, rap.Tasinan, rap.TasinanBoyut, rap.TasinanDiskte, rap.AcilanAlan, rap.KutuArtisi, sonra - once,
                   rap.Olcum.DuvarMs, rap.Olcum.KernelMs, rap.Olcum.UserMs, rap.Olcum.BaglamDegisimi,
                   A("IFileOperation.PerformOperations"), A("CreateFileW"));
            Console.WriteLine($"Tur {r}: taşınan {rap.Tasinan} ({rap.TasinanBoyut:N0} B) · taşımada boş alan farkı {rap.AcilanAlan:N0} B · " +
                              $"kutu +{rap.KutuArtisi:N0} B · kutudan kalıcı silinen {silinen} → boş alan +{sonra - once:N0} B · " +
                              $"{Bicim.Ondalik(rap.Olcum.DuvarMs)} ms · hata {hatalar.Count}");
        }
        Console.WriteLine("Yazıldı: " + OlcumKaydedici.CsvYaz(cikti, "tasima_kutu", t));
        return 0;
    }

    private static string? Secenek(string[] a, string ad)
    {
        int i = Array.IndexOf(a, ad);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    private static int SecenekSayi(string[] a, string ad, int varsayilan) =>
        int.TryParse(Secenek(a, ad), out int n) && n > 0 ? n : varsayilan;
}
