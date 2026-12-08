// =====================================================================================
//  DemoUretici.cs — Canlı demo ve testler için ZARARSIZ örnek dosyalar üretir.
// -------------------------------------------------------------------------------------
//  Bu dosya İKİ projede ortak kullanılır (DiskTemizleyici ve KilitTutucu): tek kaynak.
//  Her şey %TEMP%\DiskTemizleyici_Demo altında oluşturulur. Gerçek dosyalara dokunulmaz.
//
//  Üretilenler ve neyi göstermek için:
//    kilitli_demo.tmp          5 MB  → KilitTutucu bunu FileShare.None ile açık tutar (B1, B2, B3)
//    demo_01..20.tmp           1 MB  → normal taşıma demosu (taşımak alan açmaz)
//    sikistirilmis_gunluk.log  ~3 MB → NTFS sıkıştırması (FSCTL_SET_COMPRESSION) (B4)
//    kucuk_01..10.txt          ~100 B → MFT içinde duran (resident) dosyalar (B4)
//    kume_arti_bir_1..5.bin    küme+1 B → küme israfı (slack) (B4)
//    hardlink_kaynak.tmp + hardlink_ikinci.tmp → aynı veri, iki ad (NumberOfLinks = 2) (B4)
//    seyrek.tmp                64 MB mantıksal, ~0 B diskte → sparse dosya (B4)
//    baglanti_junction\        → beyaz liste DIŞINDAKİ bir klasöre junction: tarayıcı İÇİNE GİRMEMELİ
//  Bütün dosyaların tarihleri 2 gün öncesine çekilir (yaş filtresine takılmasınlar).
// =====================================================================================

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DiskTemizleyici.Ortak;

public static class DemoUretici
{
    public static string DemoKlasoru => Path.Combine(Path.GetTempPath(), "DiskTemizleyici_Demo");
    public static string KilitliDosya => Path.Combine(DemoKlasoru, "kilitli_demo.tmp");

    /// <summary>Junction'ın hedefi: bilerek beyaz liste DIŞINDA (LOCALAPPDATA\DiskTemizleyici altında).</summary>
    public static string JunctionHedefi => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskTemizleyici", "junction_hedefi");

    /// <summary>Demo klasörünü (yeniden) üretir; ne yaptığını satır satır döndürür.</summary>
    public static List<string> Olustur(bool kilitliDosyaDahil = true)
    {
        var rapor = new List<string>();
        Directory.CreateDirectory(DemoKlasoru);
        long kume = KumeBoyutu(DemoKlasoru);
        rapor.Add($"Demo klasörü: {DemoKlasoru} (küme boyutu {kume} B)");

        // 1) Kilitli olacak dosya (5 MB)
        if (kilitliDosyaDahil)
        {
            try { DosyaYaz(KilitliDosya, 5 * 1024 * 1024, rastgele: true); rapor.Add("kilitli_demo.tmp: 5 MB"); }
            catch (IOException) { rapor.Add("kilitli_demo.tmp zaten açık tutuluyor (KilitTutucu çalışıyor) → olduğu gibi bırakıldı"); }
        }

        // 2) 20 adet 1 MB'lık dosya
        for (int i = 1; i <= 20; i++) DosyaYaz(Path.Combine(DemoKlasoru, $"demo_{i:00}.tmp"), 1024 * 1024, rastgele: true);
        rapor.Add("demo_01..20.tmp: 20 × 1 MB");

        // 3) NTFS ile sıkıştırılmış günlük (tekrarlı metin → iyi sıkışır)
        string sk = Path.Combine(DemoKlasoru, "sikistirilmis_gunluk.log");
        SilVarsa(sk);
        File.WriteAllBytes(sk, Array.Empty<byte>());
        bool sikisti = Sikistir(sk);
        var satir = Encoding.UTF8.GetBytes("2026-12-08 12:00:00 BILGI DiskTemizleyici demo gunluk satiri: tekrar eden icerik sikisir.\r\n");
        using (var fs = new FileStream(sk, FileMode.Open, FileAccess.Write))
            for (int i = 0; i < 32_000; i++) fs.Write(satir);
        rapor.Add($"sikistirilmis_gunluk.log: {new FileInfo(sk).Length:N0} B, NTFS sıkıştırma {(sikisti ? "AÇIK" : "açılamadı")}");

        // 4) MFT içinde duracak çok küçük dosyalar
        for (int i = 1; i <= 10; i++)
            File.WriteAllText(Path.Combine(DemoKlasoru, $"kucuk_{i:00}.txt"), new string('x', 60 + i * 5));
        rapor.Add("kucuk_01..10.txt: 65–110 B (MFT içinde)");

        // 5) Küme + 1 bayt: ikinci kümenin neredeyse tamamı boşa gider
        for (int i = 1; i <= 5; i++) DosyaYaz(Path.Combine(DemoKlasoru, $"kume_arti_bir_{i}.bin"), (int)kume + 1, rastgele: true);
        rapor.Add($"kume_arti_bir_1..5.bin: {kume + 1} B (her biri {kume - 1} B küme israfı)");

        // 6) Hard link: aynı veriye iki ad
        string hk = Path.Combine(DemoKlasoru, "hardlink_kaynak.tmp"), h2 = Path.Combine(DemoKlasoru, "hardlink_ikinci.tmp");
        SilVarsa(h2); DosyaYaz(hk, 256 * 1024, rastgele: true);
        bool link = CreateHardLinkW(h2, hk, IntPtr.Zero);
        rapor.Add($"hardlink_kaynak.tmp + hardlink_ikinci.tmp: 256 KB, hard link {(link ? "oluştu" : "OLUŞMADI hata " + Marshal.GetLastWin32Error())}");

        // 7) Seyrek dosya: 64 MB mantıksal boyut, veri yazılmaz
        string sp = Path.Combine(DemoKlasoru, "seyrek.tmp");
        SilVarsa(sp);
        using (var fs = new FileStream(sp, FileMode.CreateNew, FileAccess.ReadWrite))
        {
            bool seyrek = DeviceIoControl(fs.SafeFileHandle, 0x000900C4 /*FSCTL_SET_SPARSE*/, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
            fs.SetLength(64L * 1024 * 1024);
            rapor.Add($"seyrek.tmp: 64 MB mantıksal, sparse {(seyrek ? "AÇIK" : "açılamadı")}");
        }

        // 8) Junction: tarayıcının içine GİRMEMESİ gereken bağlantı
        rapor.Add(JunctionOlustur());

        // 9) Bütün dosyaların tarihlerini 2 gün geriye çek
        var ikiGunOnce = DateTime.Now.AddDays(-2);
        foreach (var f in Directory.GetFiles(DemoKlasoru))
        {
            try { File.SetLastWriteTime(f, ikiGunOnce); File.SetCreationTime(f, ikiGunOnce); File.SetLastAccessTime(f, ikiGunOnce); }
            catch (IOException) { /* kilitli dosya: tarihi KilitTutucu kendisi ayarlar */ }
        }
        rapor.Add("Bütün dosyaların tarihi 2 gün öncesine ayarlandı");
        return rapor;
    }

    private static string JunctionOlustur()
    {
        string link = Path.Combine(DemoKlasoru, "baglanti_junction");
        Directory.CreateDirectory(JunctionHedefi);
        File.WriteAllText(Path.Combine(JunctionHedefi, "BU_DOSYA_LISTEDE_GORUNMEMELI.txt"),
            "Bu dosya beyaz liste dışındadır. Tarayıcı junction'a girmediği için listede görünmemelidir.");
        if (Directory.Exists(link)) return "baglanti_junction zaten var";
        // mklink /J standart kullanıcıyla çalışır (symlink'ten farklı olarak ayrıcalık istemez).
        var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{JunctionHedefi}\"")
        { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(psi)!;
        p.WaitForExit(10_000);
        return Directory.Exists(link) ? $"baglanti_junction → {JunctionHedefi} (junction)" : "junction oluşturulamadı";
    }

    private static void DosyaYaz(string yol, int boyut, bool rastgele)
    {
        var veri = new byte[boyut];
        if (rastgele) new Random(boyut).NextBytes(veri); // rastgele içerik → NTFS sıkıştırması fark yaratmaz
        File.WriteAllBytes(yol, veri);
    }

    private static void SilVarsa(string yol) { if (File.Exists(yol)) File.Delete(yol); }

    private static bool Sikistir(string yol)
    {
        using var fs = new FileStream(yol, FileMode.Open, FileAccess.ReadWrite);
        ushort bicim = 1; // COMPRESSION_FORMAT_DEFAULT (LZNT1)
        return DeviceIoControl(fs.SafeFileHandle, 0x0009C040 /*FSCTL_SET_COMPRESSION*/, ref bicim, 2, IntPtr.Zero, 0, out _, IntPtr.Zero);
    }

    private static long KumeBoyutu(string yol)
    {
        string kok = Path.GetPathRoot(Path.GetFullPath(yol))!;
        return GetDiskFreeSpaceW(kok, out uint spc, out uint bps, out _, out _) ? (long)spc * bps : 4096;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr sa);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, ref ushort inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint ret, IntPtr ov);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint ret, IntPtr ov);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetDiskFreeSpaceW(string root, out uint spc, out uint bps, out uint free, out uint total);
}
