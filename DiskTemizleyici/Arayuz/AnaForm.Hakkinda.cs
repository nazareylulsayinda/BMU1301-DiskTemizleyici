// =====================================================================================
//  AnaForm.Hakkinda.cs — Aracın ilkeleri: güvenlik, rıza (C5), izin modeli (C3) ve
//  "Registry temizliği neden YOK?" (B5). Kullanıcı aracın ne yapıp ne yapmadığını görür.
// =====================================================================================

using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private RichTextBox _hakkindaRtb = null!;

    private Sayfa HakkindaSayfasi()
    {
        var sayfa = new Sayfa("Hakkında", "Hakkında", "Bu araç ne yapar, ne yapmaz — ve neden.");
        _hakkindaRtb = new RichTextBox
        {
            Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Tema.Kart,
            Font = Tema.Normal, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.ForcedVertical,
        };
        HakkindaMetniniYaz();
        // Kalın Windows kaydırma çubuğu yerine ince çubuk (bkz. InceKaydirma.cs)
        var kart = KartPanel(new InceKaydirma(_hakkindaRtb));
        kart.Padding = Tema.O(24, 16, 8, 16);
        sayfa.Govde.Controls.Add(kart);
        return sayfa;
    }

    /// <summary>Metni o anki temanın renkleriyle (yeniden) yazar. Tema değişince de çağrılır.</summary>
    private void HakkindaMetniniYaz()
    {
        var rtb = _hakkindaRtb;
        rtb.Clear();
        rtb.BackColor = Tema.Kart;
        void B(string s) { rtb.SelectionFont = Tema.Bolum; rtb.SelectionColor = Tema.VurguYazi; rtb.AppendText("\n" + s + "\n"); }
        void P(string s) { rtb.SelectionFont = Tema.Normal; rtb.SelectionColor = Tema.MetinKoyu; rtb.AppendText(s + "\n"); }
        void M(string s) { rtb.SelectionFont = Tema.Normal; rtb.SelectionColor = Tema.MetinKoyu; rtb.SelectionBullet = true; rtb.AppendText(s + "\n"); rtb.SelectionBullet = false; }
        void K(string s) { rtb.SelectionFont = Tema.Kod; rtb.SelectionColor = Tema.MetinSoluk; rtb.AppendText(s + "\n"); }

        rtb.SelectionFont = Tema.Kalin16; rtb.SelectionColor = Tema.MetinKoyu;
        rtb.AppendText("Disk Temizleyici (Windows)\n");
        P("BMU1301 İşletim Sistemleri · Dönem Projesi No 064 · C4 · Kilitli Dosya ve Yeniden Başlatmada Silme · Nazar Eylül Sayında ([Öğrenci No])");
        P("Geçici dosyaları, önbellekleri ve günlükleri bulur; önce önizleme gösterir, onayınızla Geri Dönüşüm Kutusu'na taşır. " +
          "Kazanılan alanı, taranan dosya sayısını, tarama süresini ve system call sayısını ölçer; silinemeyen dosyayı tutan process'i gösterir.");

        B("Güvenlik ilkeleri");
        M("Beyaz liste: yalnız tanımlı klasörlere (TEMP, tarayıcı önbellekleri, küçük resim önbelleği, çökme dökümleri, WER, günlükler) dokunulur. Yollar Path.GetFullPath ile normalleştirilir; '..' içeren yol reddedilir.");
        M("Junction / symlink klasörlerine girilmez; OneDrive gibi bulut yer tutucu dosyalar (OFFLINE, RECALL_ON_DATA_ACCESS) atlanır. Program kendi klasörünü taramaz.");
        M("Varsayılan işlem Geri Dönüşüm Kutusu'na TAŞIMAKTIR; kalıcı silme yoktur. Tek istisna 'Yeniden başlatmada sil' — ayrı ve açık onay ister.");
        M("Onay alınmadan hiçbir dosya taşınmaz. Taşımadan hemen önce her dosya yeniden denetlenir: hâlâ var mı, boyutu/tarihi değişti mi, kilitli mi?");
        M("Kuru çalıştırma: her şey hesaplanır, hiçbir dosya taşınmaz.  Yaş filtresi: son 24 saatte değişen dosyalar işaretsiz gelir.");
        M("FOF_WANTNUKEWARNING: bir dosya kutuya sığmazsa Windows onu sessizce kalıcı silmek yerine uyarı gösterir.");

        B("Registry temizliği neden YOK? (B5)");
        M("Kazanç ölçülemeyecek kadar küçüktür: kayıt defteri hive dosyaları silinen anahtarlarla küçülmez (boşalan hücreler dosyanın içinde kalır). Disk alanı kazancı ≈ 0.");
        M("Performans kazancı yoktur: anahtarlar ağaç yapısında, karma (hash) indeksli listelerle aranır; 'artık' anahtarlar aramayı fark edilir biçimde yavaşlatmaz.");
        M("Risk büyüktür: bir anahtarın gerçekten 'sahipsiz' olduğunu güvenilir biçimde bilmenin yolu yoktur (COM kayıtları, dosya ilişkilendirmeleri, kaldırma bilgileri, sürücüler). Yanlış silme bir uygulamayı ya da açılışı bozabilir ve Geri Dönüşüm Kutusu gibi bir geri alma yolu yoktur.");
        M("Microsoft registry temizleme araçlarının kullanımını desteklemediğini açıkça belirtir; Windows'un kendi Disk Temizleme ve Depolama Algısı araçları da registry'ye dokunmaz.");
        M("HKLM'ye yazmak yönetici yetkisi ister; 'en az yetki' ilkesine aykırıdır. Bu araç registry'yi yalnız OKUR (PendingFileRenameOperations) — tek yazma, Windows'un MoveFileEx'i ve yalnız bu aracın eklediği girdinin geri alınmasıdır.");

        B("Görünürlük ve rıza (C5)");
        M("Gizli kip yok, sistem tepsisine saklanma yok, otomatik başlatma yok, servis yok, zamanlanmış görev yok. Program yalnız siz açınca çalışır.");
        M("KilitTutucu demo programı GÖRÜNÜR bir konsol penceresinde çalışır, PID'ini ekrana yazar.");
        M("Dosyayı tutan process'ler yalnız gösterilir; ASLA kapatılmaz.");
        M("Her işlem düz metin günlüğe yazılır:");
        K("    " + CalismaModu.Goster(Gunlukci.DosyaYolu));

        B("İzin modeli (C3) — şu anki durumunuz");
        K($"    Kullanıcı         : {CalismaModu.KullaniciAdi(_yetki.KullaniciAdi)}");
        K($"    Rol               : {_yetki.RolAdi}");
        K($"    Bütünlük düzeyi   : {_yetki.ButunlukAdi}  (RID 0x{_yetki.ButunlukRid:X4}, GetTokenInformation(TokenIntegrityLevel))");
        K($"    Yükseltme türü    : {_yetki.YukseltmeTuruAdi}");
        M("Program asInvoker bildirimiyle açılır: Medium bütünlük düzeyinde, standart token ile. Yönetici gereken işler: C:\\Windows\\Temp ve CBS günlükleri taraması, " +
          "MoveFileExW(DELAY_UNTIL_REBOOT), kuyruktan geri alma. Bunlar standart kullanıcıda ERROR_ACCESS_DENIED (5) alır; Windows, nesnenin ACL'ini token'daki SID'lerle karşılaştırır (Security Reference Monitor).");
        M("UAC: 'Yönetici olarak yeniden başlat' düğmesi programı Verb = runas ile yeniden açar; onay penceresi güvenli masaüstünde (consent.exe) çıkar. Onaylanırsa yeni process High bütünlük düzeyinde çalışır.");
        M("UIPI: Medium bütünlüklü bir program, High bütünlüklü bir pencereye tuş/tık mesajı gönderemez. Bu yüzden yükseltilmiş program ayrı bir process olarak açılır.");

        B("Aynı işlev, beş işletim sistemi (C4)");
        K("    Windows (bu proje) : paylaşım kipi ve kilit · Restart Manager · MoveFileEx (yeniden başlatmada sil) · $Recycle.Bin");
        K("    Linux (065)        : unlink semantiği — açık dosya silinir, inode son handle kapanınca boşalır · /proc/*/fd · FreeDesktop Trash");
        K("    macOS (066)        : APFS anlık görüntüleri · temizlenebilir (purgeable) alan · SIP ve Tam Disk Erişimi (TCC)");
        K("    Android (067)      : uygulama başına UID ve SELinux · FUSE/MediaProvider · önbellek kotası ve sistemin onay penceresi");
        K("    iOS (068)          : sandbox kabı · PhotoKit ve kullanıcı onayı · temizlenebilir alan, sistemin önbellek boşaltması");

        B("Esin kaynağı");
        P("CCleaner; Windows Disk Temizleme (cleanmgr) ve Depolama Algısı. Bu araç onların temel işini (geçici dosya temizliği) yapar, ama registry temizliği yapmaz ve her adımı ölçer.");

        rtb.SelectionStart = 0;
        rtb.ScrollToCaret();
    }
}
