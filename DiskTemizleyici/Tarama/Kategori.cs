// =====================================================================================
//  Kategori.cs — Temizlenecek yer türleri (geçici dosyalar, tarayıcı önbellekleri, günlükler...).
// -------------------------------------------------------------------------------------
//  Her kategori bir ya da birkaç "tarama kökü" içerir. Kökler ortam değişkenlerinden
//  (%TEMP%, %LOCALAPPDATA%) hesaplanır; böylece başka kullanıcıda da doğru yeri bulur.
//  Bu liste aynı zamanda BEYAZ LİSTEDİR: burada olmayan yere dokunulmaz.
//  Esin kaynağı: Windows Disk Temizleme (cleanmgr) ve Depolama Algısı'nın kategorileri.
// =====================================================================================

namespace DiskTemizleyici.Tarama;

/// <summary>Bir tarama kökü. UstDuzeyHaric: kökün hemen altındaki bu desendeki dosyalar başka kategoriye ait.</summary>
public sealed record TaramaKoku(string Klasor, string Desen, bool AltKlasorler, string? UstDuzeyHaric = null);

public sealed class Kategori
{
    public string Kimlik { get; init; } = "";
    public string Ad { get; init; } = "";
    public string Aciklama { get; init; } = "";
    public bool YoneticiGerekir { get; init; }        // arayüzde 🔒 ile gösterilir
    public List<TaramaKoku> Kokler { get; } = new();

    public override string ToString() => YoneticiGerekir ? "🔒 " + Ad : Ad;
}

public static class KategoriTanimlari
{
    /// <summary>Bu bilgisayardaki bütün kategorileri ve köklerini hesaplar.</summary>
    public static List<Kategori> Hepsi()
    {
        string temp = BeyazListe.Normallestir(Path.GetTempPath());
        string yerel = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        var liste = new List<Kategori>();

        // 1) Kullanıcının geçici dosyaları: %TEMP% (alt klasörler dahil).
        //    Kökteki *.log dosyaları "Günlükler" kategorisine ait olduğundan burada atlanır.
        var kTemp = new Kategori { Kimlik = "temp", Ad = "Kullanıcı geçici dosyaları", Aciklama = "%TEMP% klasörü" };
        kTemp.Kokler.Add(new TaramaKoku(temp, "*", true, UstDuzeyHaric: "*.log"));
        liste.Add(kTemp);

        // 2) Windows geçici dosyaları (yönetici gerekir: C:\Windows\Temp'in ACL'i standart kullanıcıya listelemeyi kapatır)
        var kWinTemp = new Kategori { Kimlik = "wintemp", Ad = "Windows geçici dosyaları", Aciklama = @"C:\Windows\Temp", YoneticiGerekir = true };
        kWinTemp.Kokler.Add(new TaramaKoku(Path.Combine(windows, "Temp"), "*", true));
        liste.Add(kWinTemp);

        // 3-4) Chromium tabanlı tarayıcılar: her profil (Default, Profile 1, ...) için önbellek klasörleri
        liste.Add(Chromium("chrome", "Chrome önbelleği", Path.Combine(yerel, "Google", "Chrome", "User Data")));
        liste.Add(Chromium("edge", "Edge önbelleği", Path.Combine(yerel, "Microsoft", "Edge", "User Data")));

        // 5) Firefox: Profiles\*\cache2 (önbellek LOCALAPPDATA altındadır, yer imleri ROAMING altında → dokunulmaz)
        var kFf = new Kategori { Kimlik = "firefox", Ad = "Firefox önbelleği", Aciklama = @"Profiles\*\cache2" };
        string ffProfiller = Path.Combine(yerel, "Mozilla", "Firefox", "Profiles");
        foreach (var p in GuvenliAltKlasorler(ffProfiller))
            kFf.Kokler.Add(new TaramaKoku(Path.Combine(p, "cache2"), "*", true));
        liste.Add(kFf);

        // 6) Küçük resim önbelleği: Explorer bu dosyaları çoğu zaman AÇIK tutar → kilitli dosya örneği
        var kThumb = new Kategori { Kimlik = "thumb", Ad = "Küçük resim önbelleği", Aciklama = "thumbcache_*.db (Explorer)" };
        kThumb.Kokler.Add(new TaramaKoku(Path.Combine(yerel, "Microsoft", "Windows", "Explorer"), "thumbcache_*.db", false));
        liste.Add(kThumb);

        // 7) Çökme dökümleri
        var kDump = new Kategori { Kimlik = "dump", Ad = "Çökme dökümleri", Aciklama = @"%LOCALAPPDATA%\CrashDumps" };
        kDump.Kokler.Add(new TaramaKoku(Path.Combine(yerel, "CrashDumps"), "*", true));
        liste.Add(kDump);

        // 8) Windows Hata Raporlama (kullanıcı ve makine düzeyi)
        var kWer = new Kategori { Kimlik = "wer", Ad = "Hata raporları (WER)", Aciklama = "ReportArchive, ReportQueue" };
        kWer.Kokler.Add(new TaramaKoku(Path.Combine(yerel, "Microsoft", "Windows", "WER", "ReportArchive"), "*", true));
        kWer.Kokler.Add(new TaramaKoku(Path.Combine(yerel, "Microsoft", "Windows", "WER", "ReportQueue"), "*", true));
        liste.Add(kWer);

        var kWerSys = new Kategori { Kimlik = "wersys", Ad = "Sistem hata raporları (WER)", Aciklama = @"ProgramData\...\WER", YoneticiGerekir = true };
        kWerSys.Kokler.Add(new TaramaKoku(Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportArchive"), "*", true));
        kWerSys.Kokler.Add(new TaramaKoku(Path.Combine(programData, "Microsoft", "Windows", "WER", "ReportQueue"), "*", true));
        liste.Add(kWerSys);

        // 9) Günlükler: %TEMP%\*.log (yalnız kök) ve CBS günlükleri (yönetici)
        var kLog = new Kategori { Kimlik = "log", Ad = "Günlük dosyaları", Aciklama = @"%TEMP%\*.log" };
        kLog.Kokler.Add(new TaramaKoku(temp, "*.log", false));
        liste.Add(kLog);

        var kCbs = new Kategori { Kimlik = "cbs", Ad = "Windows CBS günlükleri", Aciklama = @"C:\Windows\Logs\CBS\*.log", YoneticiGerekir = true };
        kCbs.Kokler.Add(new TaramaKoku(Path.Combine(windows, "Logs", "CBS"), "*.log", false));
        liste.Add(kCbs);

        return liste;
    }

    /// <summary>Chromium profilleri: User Data\Default ve User Data\Profile N altındaki iki önbellek klasörü.</summary>
    private static Kategori Chromium(string kimlik, string ad, string userData)
    {
        var k = new Kategori { Kimlik = kimlik, Ad = ad, Aciklama = @"User Data\<profil>\Cache\Cache_Data, Code Cache" };
        foreach (var profil in GuvenliAltKlasorler(userData))
        {
            string pAd = Path.GetFileName(profil);
            if (!pAd.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                !pAd.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase)) continue;
            k.Kokler.Add(new TaramaKoku(Path.Combine(profil, "Cache", "Cache_Data"), "*", true));
            k.Kokler.Add(new TaramaKoku(Path.Combine(profil, "Code Cache"), "*", true));
        }
        return k;
    }

    /// <summary>Klasör yoksa ya da okunamıyorsa boş liste döner (program çökmez).</summary>
    private static IEnumerable<string> GuvenliAltKlasorler(string klasor)
    {
        try { return Directory.Exists(klasor) ? Directory.GetDirectories(klasor) : Array.Empty<string>(); }
        catch { return Array.Empty<string>(); }
    }
}
