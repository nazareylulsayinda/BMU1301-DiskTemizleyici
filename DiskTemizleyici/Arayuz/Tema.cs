// =====================================================================================
//  Tema.cs — Arayüzün renkleri, yazı tipleri, simgeleri ve ölçek yardımcısı.
// -------------------------------------------------------------------------------------
//  Bütün renkler tek yerde: bir rengi değiştirmek için yalnız burayı değiştirmek yeter.
//  Tasarım dili: koyu lacivert sol menü + açık gri içerik zemini + beyaz, köşeleri yuvarlak
//  kartlar + camgöbeği (teal) vurgu rengi. Durum renkleri sabittir:
//      Kilitli = turuncu, Hata = kırmızı, Taşındı = yeşil, Kuru çalıştırma = mavi.
//
//  ÖLÇEK (DPI): Program "PerMonitorV2" DPI farkındalığıyla çalışır; yani Windows bize
//  gerçek pikselleri verir. %125 ölçekli bir ekranda 100 piksellik bir kutu küçük görünür.
//  Bu yüzden bütün piksel ölçüleri 96 DPI'ya göre yazılır ve O(...) ile ekran ölçeğine
//  çevrilir: O(100) → %125 ekranda 125 piksel. Yazı tipleri "punto" (pt) cinsinden olduğu
//  için Windows onları zaten ölçekler.
// =====================================================================================

using System.Drawing.Text;
using DiskTemizleyici.Tarama;

namespace DiskTemizleyici.Arayuz;

public static class Tema
{
    // ---------------------------------------------------------------------------------
    //  Ölçek
    // ---------------------------------------------------------------------------------

    /// <summary>Ekran ölçeği: 96 DPI = 1,0 · 120 DPI (%125) = 1,25 · 144 DPI (%150) = 1,5.</summary>
    public static readonly float Olcek = EkranOlcegi();

    private static float EkranOlcegi()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);   // masaüstü penceresinin DPI'ı
        return g.DpiX / 96f;
    }

    /// <summary>96 DPI'ya göre yazılmış bir piksel ölçüsünü ekran ölçeğine çevirir.</summary>
    public static int O(int px) => (int)Math.Round(px * Olcek);
    public static float Of(float px) => px * Olcek;
    public static Padding O(int sol, int ust, int sag, int alt) => new(O(sol), O(ust), O(sag), O(alt));
    public static Size Boyut(int gen, int yuk) => new(O(gen), O(yuk));

    // ---------------------------------------------------------------------------------
    //  Renk paleti: AÇIK ve KARANLIK tema
    // ---------------------------------------------------------------------------------
    //  Her renk iki değerlidir: (açık temadaki, karanlık temadaki). Renkler özellik (property)
    //  olduğu için çizim kodu her seferinde o anki temanın rengini okur. Kontrollerin
    //  BackColor/ForeColor gibi SAKLANAN renkleri ise TemaDegistir() ile tek tek çevrilir
    //  (bkz. TemaGecisi.cs). Sol menü iki temada da koyudur.

    /// <summary>Karanlık tema açık mı? Ayar dosyasından okunur, başlık çubuğundaki ay/güneş düğmesiyle değişir.</summary>
    public static bool Karanlik { get; set; }

    /// <summary>Bir paletin bütün renkleri. Açık ve Koyu adlı iki örneği vardır.</summary>
    public sealed class Palet
    {
        public Color Arkaplan, Kart, Cizgi, CizgiAcik, Zemin2, MetinKoyu, MetinSoluk, MetinSilik;
        public Color Vurgu, VurguKoyu, VurguUstunde, VurguAcik, VurguCizgi, VurguYazi;
        public Color Turuncu, TuruncuAcik, Kirmizi, KirmiziAcik, Yesil, YesilAcik, Mavi, MaviAcik, Mor, MorAcik, Gri, GriAcik;
        public Color Kontrol, Kenar, KenarUstunde, DugmeKenari, PasifDolgu, Ustunde, Basili, KalkanRengi, Golge;
    }

    // NOT: açık temadaki kart rengi tam beyaz DEĞİL (254,254,255): tema değişirken saklanan
    // renkler değerine göre eşlenir; beyaz yazılar (ör. düğme yazısı) karta dönüşmesin diye.
    public static readonly Palet AcikPalet = new()
    {
        Arkaplan = Color.FromArgb(244, 246, 250), Kart = Color.FromArgb(254, 254, 255), Cizgi = Color.FromArgb(228, 231, 238),
        CizgiAcik = Color.FromArgb(240, 242, 246), Zemin2 = Color.FromArgb(247, 248, 251),
        MetinKoyu = Color.FromArgb(27, 35, 51), MetinSoluk = Color.FromArgb(91, 101, 121), MetinSilik = Color.FromArgb(138, 147, 166),
        Vurgu = Color.FromArgb(14, 124, 134), VurguKoyu = Color.FromArgb(10, 98, 106), VurguUstunde = Color.FromArgb(12, 112, 121),
        VurguAcik = Color.FromArgb(230, 246, 245), VurguCizgi = Color.FromArgb(153, 220, 214), VurguYazi = Color.FromArgb(14, 124, 134),
        Turuncu = Color.FromArgb(194, 98, 12), TuruncuAcik = Color.FromArgb(255, 241, 220),
        Kirmizi = Color.FromArgb(192, 38, 38), KirmiziAcik = Color.FromArgb(253, 232, 232),
        Yesil = Color.FromArgb(21, 128, 61), YesilAcik = Color.FromArgb(227, 246, 234),
        Mavi = Color.FromArgb(37, 99, 235), MaviAcik = Color.FromArgb(227, 236, 253),
        Mor = Color.FromArgb(124, 58, 237), MorAcik = Color.FromArgb(239, 231, 253),
        Gri = Color.FromArgb(107, 116, 136), GriAcik = Color.FromArgb(238, 241, 246),
        Kontrol = Color.FromArgb(207, 213, 224), Kenar = Color.FromArgb(220, 225, 233), KenarUstunde = Color.FromArgb(205, 211, 222),
        DugmeKenari = Color.FromArgb(218, 223, 232), PasifDolgu = Color.FromArgb(196, 214, 218),
        Ustunde = Color.FromArgb(232, 235, 241), Basili = Color.FromArgb(214, 219, 228), KalkanRengi = Color.FromArgb(202, 138, 4),
        Golge = Color.FromArgb(24, 31, 45),
    };

    public static readonly Palet KoyuPalet = new()
    {
        Arkaplan = Color.FromArgb(15, 19, 28), Kart = Color.FromArgb(25, 31, 43), Cizgi = Color.FromArgb(44, 52, 68),
        CizgiAcik = Color.FromArgb(34, 41, 55), Zemin2 = Color.FromArgb(32, 39, 52),
        MetinKoyu = Color.FromArgb(230, 235, 244), MetinSoluk = Color.FromArgb(160, 170, 189), MetinSilik = Color.FromArgb(115, 126, 147),
        Vurgu = Color.FromArgb(17, 148, 158), VurguKoyu = Color.FromArgb(13, 120, 129), VurguUstunde = Color.FromArgb(22, 165, 175),
        VurguAcik = Color.FromArgb(22, 52, 58), VurguCizgi = Color.FromArgb(30, 110, 116), VurguYazi = Color.FromArgb(45, 212, 191),
        Turuncu = Color.FromArgb(251, 146, 60), TuruncuAcik = Color.FromArgb(58, 39, 24),
        Kirmizi = Color.FromArgb(248, 113, 113), KirmiziAcik = Color.FromArgb(60, 30, 34),
        Yesil = Color.FromArgb(74, 222, 128), YesilAcik = Color.FromArgb(22, 52, 38),
        Mavi = Color.FromArgb(96, 165, 250), MaviAcik = Color.FromArgb(27, 42, 70),
        Mor = Color.FromArgb(167, 139, 250), MorAcik = Color.FromArgb(44, 35, 72),
        Gri = Color.FromArgb(148, 160, 182), GriAcik = Color.FromArgb(37, 44, 58),
        Kontrol = Color.FromArgb(64, 74, 94), Kenar = Color.FromArgb(52, 61, 79), KenarUstunde = Color.FromArgb(70, 80, 101),
        DugmeKenari = Color.FromArgb(55, 64, 82), PasifDolgu = Color.FromArgb(40, 70, 76),
        Ustunde = Color.FromArgb(38, 46, 61), Basili = Color.FromArgb(48, 57, 74), KalkanRengi = Color.FromArgb(250, 204, 21),
        Golge = Color.FromArgb(0, 0, 0),
    };

    /// <summary>Şu anki temanın paleti.</summary>
    public static Palet P => Karanlik ? KoyuPalet : AcikPalet;

    // Sol menü (iki temada da koyu)
    public static readonly Color Menu = Color.FromArgb(17, 26, 46);            // #111A2E
    public static readonly Color MenuSecili = Color.FromArgb(29, 42, 69);      // seçili menü öğesi
    public static readonly Color MenuUstunde = Color.FromArgb(23, 33, 56);     // fare üstündeki menü öğesi
    public static readonly Color MenuKart = Color.FromArgb(24, 35, 59);        // menünün altındaki sistem kartı
    public static readonly Color MenuCizgi = Color.FromArgb(42, 55, 83);
    public static readonly Color MenuYazi = Color.FromArgb(201, 210, 227);
    public static readonly Color MenuSoluk = Color.FromArgb(127, 138, 163);
    public static readonly Color MenuBolum = Color.FromArgb(100, 112, 140);
    public static readonly Color MenuVurgu = Color.FromArgb(45, 212, 191);     // açık camgöbeği

    // İçerik
    public static Color Arkaplan => P.Arkaplan;
    public static Color Kart => P.Kart;
    public static Color Cizgi => P.Cizgi;
    public static Color CizgiAcik => P.CizgiAcik;
    public static Color Zemin2 => P.Zemin2;             // tablo başlığı, giriş kutusu
    public static Color MetinKoyu => P.MetinKoyu;
    public static Color MetinSoluk => P.MetinSoluk;
    public static Color MetinSilik => P.MetinSilik;

    // Vurgu
    public static Color Vurgu => P.Vurgu;               // #0E7C86 ana düğmeler
    public static Color VurguKoyu => P.VurguKoyu;
    public static Color VurguUstunde => P.VurguUstunde;
    public static Color VurguAcik => P.VurguAcik;       // seçili satır
    public static Color VurguCizgi => P.VurguCizgi;
    public static Color VurguYazi => P.VurguYazi;       // vurgu renkli YAZI (karanlıkta daha açık)

    // Durum renkleri (yazı + açık zemin)
    public static Color Turuncu => P.Turuncu;           // Kilitli
    public static Color TuruncuAcik => P.TuruncuAcik;
    public static Color Kirmizi => P.Kirmizi;           // Hata, kalıcı silme
    public static Color KirmiziAcik => P.KirmiziAcik;
    public static Color Yesil => P.Yesil;               // Taşındı
    public static Color YesilAcik => P.YesilAcik;
    public static Color Mavi => P.Mavi;
    public static Color MaviAcik => P.MaviAcik;
    public static Color Mor => P.Mor;
    public static Color MorAcik => P.MorAcik;
    public static Color Gri => P.Gri;
    public static Color GriAcik => P.GriAcik;
    public static readonly Color Sari = Color.FromArgb(251, 191, 36);          // UAC kalkanı

    // Kontrol ayrıntıları
    public static Color Kontrol => P.Kontrol;           // kapalı anahtar, onay kutusu kenarı
    public static Color Kenar => P.Kenar;               // çip / arama kutusu kenarı
    public static Color KenarUstunde => P.KenarUstunde;
    public static Color DugmeKenari => P.DugmeKenari;
    public static Color PasifDolgu => P.PasifDolgu;     // devre dışı ana düğme
    public static Color Ustunde => P.Ustunde;           // fare üstünde (pencere düğmeleri)
    public static Color Basili => P.Basili;
    public static Color KalkanRengi => P.KalkanRengi;
    public static Color Golge => P.Golge;               // bildirim balonu gölgesi

    /// <summary>Kategorilere sabit renk: halka grafiği ile kategori simgesi aynı rengi taşır.</summary>
    public static readonly Color[] KategoriRenkleri =
    {
        Color.FromArgb(14, 124, 134), Color.FromArgb(37, 99, 235), Color.FromArgb(29, 78, 216), Color.FromArgb(234, 88, 12),
        Color.FromArgb(124, 58, 237), Color.FromArgb(194, 65, 12), Color.FromArgb(219, 39, 119), Color.FromArgb(101, 163, 13),
        Color.FromArgb(75, 85, 99), Color.FromArgb(8, 145, 178), Color.FromArgb(202, 138, 4),
    };

    /// <summary>Bir rengi kart rengiyle karıştırır (oran 0 = renk, 1 = kart). Açık zemin üretmek için.</summary>
    public static Color Acik(Color c, float oran = 0.88f) => Karisim(c, Kart, oran);

    /// <summary>İki rengi karıştırır (oran 0 = a, 1 = b). Animasyonlarda da kullanılır.</summary>
    public static Color Karisim(Color a, Color b, float oran)
    {
        oran = Math.Clamp(oran, 0f, 1f);
        return Color.FromArgb((int)(a.R + (b.R - a.R) * oran), (int)(a.G + (b.G - a.G) * oran), (int)(a.B + (b.B - a.B) * oran));
    }

    // ---------------------------------------------------------------------------------
    //  Yazı tipleri
    // ---------------------------------------------------------------------------------
    public static readonly Font Normal = new("Segoe UI", 9.75f);
    public static readonly Font Kalin = new("Segoe UI Semibold", 9.75f);
    public static readonly Font Kucuk = new("Segoe UI", 8.5f);
    public static readonly Font KucukKalin = new("Segoe UI Semibold", 8.5f);
    public static readonly Font Bolum = new("Segoe UI Semibold", 11f);
    public static readonly Font SayfaBaslik = new("Segoe UI Semibold", 18f);
    public static readonly Font BuyukSayi = new("Segoe UI Semibold", 19f);
    public static readonly Font DevSayi = new("Segoe UI", 22f, FontStyle.Bold);
    public static readonly Font OrtaSayi = new("Segoe UI Semibold", 13f);
    public static readonly Font Kalin16 = new("Segoe UI Semibold", 16f);
    public static readonly Font Kod = new("Consolas", 9.5f);

    // Eski adlar (diyalog pencereleri bunları kullanır)
    public static Font Baslik => SayfaBaslik;
    public static Font AltBaslik => Normal;

    // ---------------------------------------------------------------------------------
    //  Simgeler: Windows'un kendi simge yazı tipi
    // ---------------------------------------------------------------------------------
    //  Windows 11'de "Segoe Fluent Icons", Windows 10'da "Segoe MDL2 Assets" yüklüdür.
    //  Her simge yazı tipindeki bir karakterdir (Unicode özel kullanım alanı). Böylece
    //  dışarıdan resim dosyası eklemeden keskin, ölçeklenebilir simgeler çizeriz.

    public static readonly string SimgeYaziTipi = SimgeYaziTipiniBul();

    private static string SimgeYaziTipiniBul()
    {
        using var yuklu = new InstalledFontCollection();
        var adlar = yuklu.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return adlar.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }

    private static readonly Dictionary<float, Font> _simgeFontlari = new();

    /// <summary>İstenen puntoda simge yazı tipi (önbellekli).</summary>
    public static Font SimgeFontu(float punto)
    {
        if (!_simgeFontlari.TryGetValue(punto, out var f))
            _simgeFontlari[punto] = f = new Font(SimgeYaziTipi, punto, GraphicsUnit.Point);
        return f;
    }

    /// <summary>Kullandığımız simgelerin karakter kodları (Segoe MDL2 / Fluent).</summary>
    public static class Simge
    {
        public const string Cop = "";          // Delete — temizlik
        public const string Kilit = "";        // Lock
        public const string Yenile = "";       // Refresh
        public const string Geri = "";         // UpdateRestore — yeniden başlatma
        public const string Disk = "";         // HardDrive
        public const string Grafik = "";       // AreaChart
        public const string Bilgi = "";        // Info
        public const string Ara = "";          // Search
        public const string Kalkan = "";       // Shield
        public const string Klasor = "";       // Folder
        public const string Dunya = "";        // Globe — tarayıcı önbelleği
        public const string Resim = "";        // Photo
        public const string Uyari = "";        // Warning
        public const string Belge = "";        // Document
        public const string Tamam = "";        // CheckMark
        public const string Kapat = "";        // ChromeClose
        public const string Kucult = "";       // ChromeMinimize
        public const string Buyut = "";        // ChromeMaximize
        public const string Geriyukle = "";    // ChromeRestore
        public const string Oynat = "";        // Play
        public const string Durdur = "";       // Stop
        public const string Kitap = "";        // Library — demo verisi
        public const string Islem = "";        // Admin
        public const string Uygulama = "";     // TaskView
        public const string Ekle = "";         // Add
        public const string Kaydet = "";       // Save
        public const string Disari = "";       // Export
        public const string Gunluk = "";       // Page
        public const string Saat = "";         // Clock
        public const string Ok = "";           // ChevronRight
        public const string OkAsagi = "";      // ChevronDown
        public const string OkYukari = "";     // ChevronUp
        public const string Hiz = "";          // Speed
        public const string Kategori = "";     // BulletedList
        public const string Gorev = "";        // Diagnostic
        public const string Link = "";
        public const string Ay = "";           // QuietHours — karanlık temaya geç
        public const string Gunes = "";        // Brightness — açık temaya geç
        public const string Ev = "";           // Home — genel bakış         // Link
        public const string Geridonusum = "";
    }

    /// <summary>Kategori kimliğine göre simge.</summary>
    public static string KategoriSimgesi(string kimlik) => kimlik switch
    {
        "temp" or "wintemp" => Simge.Klasor,
        "chrome" or "edge" or "firefox" => Simge.Dunya,
        "thumb" => Simge.Resim,
        "dump" => Simge.Uyari,
        "wer" or "wersys" => Simge.Gorev,
        _ => Simge.Belge,
    };

    // ---------------------------------------------------------------------------------
    //  Durum renkleri
    // ---------------------------------------------------------------------------------

    /// <summary>Durumun yazı ve etiket zemini rengi (listede renkli etiket çizmek için).</summary>
    public static (Color On, Color Arka) DurumRengi(DosyaDurumu d) => d switch
    {
        DosyaDurumu.Kilitli => (Turuncu, TuruncuAcik),
        DosyaDurumu.Hata => (Kirmizi, KirmiziAcik),
        DosyaDurumu.ErisimReddedildi => (Kirmizi, KirmiziAcik),
        DosyaDurumu.Tasindi => (Yesil, YesilAcik),
        DosyaDurumu.Bulunamadi or DosyaDurumu.Degisti => (Gri, GriAcik),
        DosyaDurumu.KuruCalistirma => (Mavi, MaviAcik),
        DosyaDurumu.YenidenBaslatmada => (Mor, MorAcik),
        _ => (MetinSoluk, GriAcik),
    };

    // ---------------------------------------------------------------------------------
    //  Kontrol üreticileri (her yerde aynı görünüm için)
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Düğme üretir. birincil = vurgu renginde dolu ana düğme (bir ekranda bir tane);
    /// diğerleri beyaz, ince kenarlı. renk verilirse (ör. kırmızı) o renkte çizilir.
    /// </summary>
    public static ModernDugme Dugme(string metin, bool birincil = false, Color? renk = null, string? simge = null) =>
        new(metin, simge, birincil ? DugmeTuru.Ana : renk.HasValue ? DugmeTuru.Renkli : DugmeTuru.Ikincil, renk);

    /// <summary>Yönetici gerektiren işlem düğmesi: Windows'un standart işareti olan kalkan simgesiyle.</summary>
    public static ModernDugme YoneticiDugmesi(string metin, Color? renk = null) =>
        new(metin, Simge.Kalkan, renk.HasValue ? DugmeTuru.Renkli : DugmeTuru.Ikincil, renk) { SimgeRengi = KalkanRengi };

    public static Label Etiket(string metin, Font? yazi = null, Color? renk = null) => new()
    {
        Text = metin, AutoSize = true, Font = yazi ?? Normal, ForeColor = renk ?? MetinKoyu,
        Margin = O(3, 6, 3, 3), BackColor = Color.Transparent,
    };

    /// <summary>Yatay düğme sırası (sığmazsa alt satıra geçer).</summary>
    public static FlowLayoutPanel DugmeSirasi(DockStyle dock = DockStyle.Top) => new()
    {
        Dock = dock, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        FlowDirection = FlowDirection.LeftToRight, WrapContents = true, BackColor = Color.Transparent,
        Padding = O(0, 0, 0, 0), Margin = new Padding(0),
    };

    /// <summary>Ayrıntı listesi: düz başlıklı, ferah satırlı, sahibi çizen (owner-draw) liste.</summary>
    public static ModernListe Liste(params (string Baslik, int Genislik)[] sutunlar)
    {
        var l = new ModernListe { Dock = DockStyle.Fill };
        foreach (var (b, g) in sutunlar) l.Columns.Add(b, O(g));
        return l;
    }
}
