# Disk Temizleyici (Windows) — Kilitli Dosya ve Yeniden Başlatmada Silme

**BMU1301 İşletim Sistemleri · Dönem Projesi No 064 · C4 (Grup C, Zorluk ★★)**
Hazırlayan: Nazar Eylül Sayında · [Öğrenci No] · 2026–2027 Güz Yarıyılı

Geçici dosyaları ve önbellekleri bulan, **önce önizleyen, sonra onay alıp Geri Dönüşüm
Kutusu'na taşıyan** bir Windows aracı. Kilitli dosyada "kim tutuyor?" sorusuna Restart
Manager ile cevap verir; gerekirse dosyayı **yeniden başlatmada silinmek üzere** sıraya koyar
(`MoveFileExW` + `MOVEFILE_DELAY_UNTIL_REBOOT`). Her işlemin kernel/user süresini, bağlam
değişimini ve hangi Win32 API'lerini kaç kez çağırdığını ölçer.

---

## 1. Gereksinimler

| Gereken | Sürüm | Not |
|---|---|---|
| Windows | 10 / 11, x64 | Geliştirildi ve ölçüldü: Windows 11 Home 10.0.26300 |
| .NET SDK | 8.0 (8.0.428 ile derlendi) | `dotnet --version` |
| Yönetici hakkı | **Gerekmez** | Yalnız "yeniden başlatmada sil" ve korumalı kategoriler için (UAC ile) |

> Proje klasörü kısa bir yolda olmalıdır (ör. `C:\BMU1301`). Çok uzun yollarda MSBuild
> geçici dosyaları sorun çıkarabilir.

## 2. Derleme, test, çalıştırma

```powershell
cd C:\BMU1301
dotnet build DiskTemizleyici.sln -c Release
dotnet test DiskTemizleyici.sln -c Release
.\cikti\Release\DiskTemizleyici.exe
```

- Çıktılar `cikti\Release\` klasörüne gider: `DiskTemizleyici.exe` (arayüz) ve
  `KilitTutucu.exe` (kilit demosu).
- Testler: **36 test**, hepsi geçiyor (son çalıştırma 09.12.2026).

### Komut satırı (rapor ölçümleri)

Program pencereli bir uygulama olduğu için PowerShell'de çıktıyı `| Out-Host` ile alın:

```powershell
.\cikti\Release\DiskTemizleyici.exe --tara --tekrar 5 --cikti C:\BMU1301\Olcumler | Out-Host
```

| Komut | Ne yapar | Dosyaya dokunur mu? |
|---|---|---|
| `--tara [--tekrar 5]` | Gerçek kategorileri tarar, süre/kernel/user/bağlam/API ölçer | **Hayır**, salt okuma |
| `--karsilastir <klasör> [--tekrar 5]` | 3 numaralandırma yöntemini karşılaştırır | **Hayır** |
| `--alan [<klasör>]` | B4 alan analizi (varsayılan demo klasörü) | **Hayır** |
| `--bukum` | B1–B5'i KilitTutucu ile gösterir | Yalnız demo dosyası (standart kullanıcıda reddedilir) |
| `--tasima-olc [--tekrar 5]` | Kutuya taşımanın yer açıp açmadığını ölçer | **Yalnız** programın ürettiği `demo_XX.tmp` dosyaları |

Ayrıntı: [OLCUM_REHBERI.md](OLCUM_REHBERI.md).

### "Bu bilgisayar" modunun Windows ile doğrulanması

```powershell
powershell -ExecutionPolicy Bypass -File .\Dogrula-BuBilgisayar.ps1
```

Araç `--tara` ile gerçek kategorileri tarar; betik **aynı klasörleri** Windows'un `robocopy /L` komutuyla (yalnız listeler,
hiçbir dosyayı kopyalamaz/taşımaz/silmez) sayar ve kategori kategori yan yana gösterir. 09.12.2026 sonucu: araç 73.258,
Windows 73.262 dosya (fark %0,01, `%TEMP%` iki sayım arasında değiştiği için); boyutlar bayt bayt aynı —
`Olcumler/dogrulama_bu_bilgisayar_20261209.txt`.

## 3. Arayüz (sol menüde 7 sayfa)

| Sayfa | Ne var |
|---|---|
| **Genel bakış** | C: boş alan halkası, Geri Dönüşüm Kutusu, kuyruk ve son tarama kartları, hızlı işlemler, son taramanın kategori grafiği. Değerler açılışta ölçülür |
| **Temizlik** | Kategoriler (kalkanlı olanlar yönetici ister), yaş filtresi (varsayılan 24 saat), Tara → arama ve süzgeç çipleri (Tümü · Seçili · Kilitli · Yalnız demo) → **Kuru çalıştır** ya da **Geri Dönüşüm Kutusu'na taşı** (onay penceresi) |
| **Kilitli dosyalar** | Kilitli dosyalar, tutan process (PID, ad, tür), "kapatınca tekrar dene", **yeniden başlatmada sil**, geri al |
| **Yeniden başlatma kuyruğu** | `PendingFileRenameOperations` girdileri (salt listeleme; yalnız bu aracın eklediği geri alınabilir) |
| **Alan analizi** | Mantıksal boyut ↔ diskte gerçek boyut; küme israfı, MFT içi, sıkıştırma, seyrek, hard link |
| **Ölçümler** | Son işlemin kernel/user süresi, bağlam değişimi, API sayaçları ve kernel yolu, 3 yöntem karşılaştırması |
| **Hakkında** | Güvenlik ilkeleri, registry temizliğinin neden yapılmadığı (B5), 5 işletim sistemi karşılaştırması |

Sol altta her zaman: kullanıcı yetkisi, bütünlük düzeyi (Medium/High), C: boş alan, kutu boyutu.

**Başlık çubuğu:** **[ Demo | Bu bilgisayar ]** çalışma modu anahtarı, açık/karanlık tema düğmesi (ay/güneş),
pencere düğmeleri. Seçilen mod ve tema `%LOCALAPPDATA%\DiskTemizleyici\ayarlar.txt` dosyasında tutulur.

| Mod | Ne taranır | Seçim | Ekranda |
|---|---|---|---|
| **Demo** (varsayılan) | Yalnız `%TEMP%\DiskTemizleyici_Demo` (yoksa Tara'dan önce oluşturulur) | Deneme dosyalarının hepsi işaretli gelir | Kullanıcı adı ve klasör yolları gizlenir (`C:\Users\…` → `%TEMP%`, `%USERPROFILE%`). Yalnız görüntüdür |
| **Bu bilgisayar** | Gerçek kategoriler (`%TEMP%`, tarayıcı önbellekleri, küçük resim önbelleği, hata raporları…) | **Hiçbir dosya işaretli gelmez**; taşınacakları kullanıcı kendisi seçer | Gerçek yollar |

Tarama sürerken mod değiştirilemez. Mod değişince önceki tarama sonuçları silinir.
Sunumda kullanım: [DEMO_SENARYOSU.md](DEMO_SENARYOSU.md).

## 4. Güvenlik ilkeleri (kodla zorlanır)

1. **Varsayılan işlem Geri Dönüşüm Kutusu'na taşımaktır** (`IFileOperation`, geri alınabilir).
2. Taşımadan önce onay: *"X dosya, Y MB Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?"*
   Varsayılan düğme **Vazgeç**.
3. Dosyayı yerinde kalıcı silen tek işlem "Yeniden başlatmada sil"dir; ayrı onay ister:
   *"Bu dosya bilgisayar yeniden başladığında, programlar açılmadan önce kalıcı olarak silinecek. Geri alınamaz."*
   Taşıma sonucu ekranındaki "kutudan KALICI sil ve ölç" düğmesi de ayrı onay ister ve **yalnız
   bu aracın az önce taşıdığı** dosyaları kutudan siler (kutudaki diğer öğelere dokunmaz);
   amacı, yerin ancak kutu boşalınca açıldığını ölçmektir.
4. **Beyaz liste:** yalnız kategori klasörleri + desenleri; `..` içeren yol reddedilir;
   programın kendi klasörü ve veri klasörü yasak.
5. **Junction/sembolik bağ içine girilmez**; taşımadan hemen önce yol yeniden denetlenir.
6. Taramadan sonra **değişen/silinen** dosya atlanır (boyut + son değişim zamanı).
7. Son 24 saatte değişen dosyalar listede görünür ama **işaretsiz** gelir.
8. **Registry temizliği yok. Gizli kip, servis, zamanlanmış görev, otomatik başlatma yok.**
9. `PendingFileRenameOperations` içindeki başka yazılımların girdilerine **asla** dokunulmaz.
10. Process sonlandırılmaz; yalnız gösterilir (Görev Yöneticisi açılabilir).

## 5. Klasör yapısı

```
DiskTemizleyici.sln
DiskTemizleyici/          Ana program (WinForms, .NET 8, x64)
  Native/                 P/Invoke bildirimleri, SafeFindHandle, IFileOperation COM arayüzleri
  Tarama/                 Kategoriler, beyaz liste, FindFirstFileExW ile tarayıcı
  Silme/                  Kilit sondası, IFileOperation ile kutuya taşıma, taşıma işlemi
  Kilit/                  Restart Manager, PendingFileRenameOperations okuma, yeniden başlatmada sil
  Alan/                   B4 alan analizi (küme, MFT, sıkıştırma, seyrek, hard link)
  Olcum/                  API sayacı, süreç ölçümü, bağlam değişimi, yetki, CSV/JSON
  Arayuz/                 Formlar ve kontroller
  KomutSatiri/            --tara, --bukum, --karsilastir, --alan, --tasima-olc
KilitTutucu/              Dosyayı FileShare.None ile tutan görünür konsol demosu
Ortak/DemoUretici.cs      %TEMP%\DiskTemizleyici_Demo içeriğini üretir
DiskTemizleyici.Tests/    xUnit testleri (36)
Dogrula-BuBilgisayar.ps1  "Bu bilgisayar" taramasını Windows robocopy /L sayımıyla karşılaştırır (salt okuma)
Olcumler/                 Bu bilgisayarda alınan gerçek ölçüm CSV/JSON dosyaları
```

Program verileri: `%LOCALAPPDATA%\DiskTemizleyici\` (log.txt, Olcumler\, kuyruga_eklediklerim.txt).

## 6. Katalog maddeleri → dosya → kanıt

| Madde | Nerede | Kanıt |
|---|---|---|
| Çekirdek: tara → önizle → onay → kutuya taşı | `Tarama/Tarayici.cs`, `Silme/TasimaIslemi.cs`, `Silme/GeriDonusumKutusu.cs` | Test `DosyaKutuyaTasinirVeYalnizBizimkiKutudanSilinir`; `Olcumler/tasima_kutu_*.csv` |
| B1 Kilitli dosya, gerçek hata kodu | `Silme/KilitSondaci.cs` | `--bukum` çıktısı: hata 32; IFileOperation 0x80270027 |
| B2 Kim tutuyor (Restart Manager) | `Kilit/RestartManagerSorgu.cs` | `--bukum`: PID + KilitTutucu eşleşti |
| B3 Yeniden başlatmada sil + kuyruk | `Kilit/YenidenBaslatmaSilici.cs`, `Kilit/BeklemeKuyrugu.cs` | Standart kullanıcıda hata 5; yönetici olarak eklendi + geri alındı (21 → 22 → 21, `Olcumler/yonetici_provasi_20261211.txt`); yabancı girdiler yalnız listelendi |
| B4 Gerçek kazanılan alan | `Alan/AlanAnalizcisi.cs`, `Alan/AlanRaporu.cs` | `Olcumler/alan_*.csv`, `bukum_alan_dosyalar_*.csv` |
| B5 Registry temizliği neden yok | Hakkında sayfası, `SAVUNMA_NOTLARI.md` | Gerekçe metni |
| C1 System call izi (en sık 10 çağrı, API → kernel yolu) | `Olcum/ApiSayaci.cs`, Ölçümler sayfası; Process Monitor adımları OLCUM_REHBERI §2 | `Olcumler/tara_api_top10_*.csv`; Process Monitor izi `Olcumler/procmon_c1_20261211.txt` |
| C2 User / kernel modu, bağlam değişimi | `Olcum/SurecOlcer.cs`, `Olcum/BaglamDegisimi.cs` | `Olcumler/tara_turlar_*.csv` (5 tekrar) |
| C3 İzin modeli (UAC, bütünlük düzeyi, UIPI) | `Olcum/YetkiBilgisi.cs`, başlık kartları, "Yönetici olarak yeniden başlat" | `--bukum`: Medium + Limited; MoveFileEx hata 5 |
| C4 OS karşılaştırması (5 OS) | Hakkında sayfası, SAVUNMA_NOTLARI §9 | Tablo + şema (raporda) |
| C5 Görünürlük ve rıza | Görünür pencere/konsol, onay pencereleri, günlük; servis/görev/otomatik başlatma yok | `%LOCALAPPDATA%\DiskTemizleyici\log.txt` |
| C6 Kırılma testine hazırlık | KIRILMA_TESTI.md, testler | 36 test + 6 kartın hepsi prova edildi (Olcumler/kirilma_provasi_20261209.txt, kirilma_kart4_20261211.txt, yonetici_provasi_20261211.txt) + geri yükleme noktası 11.12.2026 |
| Yöntem karşılaştırması (3 numaralandırma yöntemi) | `Olcum/Karsilastirma.cs` | `Olcumler/karsilastir_*.csv` |

## 7. Bilinen sınırlar (dürüstçe)

- Kutuya taşımak **yer açmaz** (dosya `$Recycle.Bin` içine yeniden adlandırılır). Yer, kutu
  boşaltılınca açılır. Bu, ölçümle gösterildi (OLCUM_REHBERI §4).
- `GetProcessTimes` çözünürlüğü yaklaşık 15,6 ms'dir; kısa işlemlerin kernel/user değerleri
  bu adımlarla görünür.
- Yeniden başlatmada silme **yönetici** ister. Standart kullanıcıda hata 5 gösterilir; yönetici
  olarak kuyruğa ekleme ve geri alma 11.12.2026'da prova edildi. Bilgisayar **gerçekten yeniden
  başlatılmadı** (bilerek): girdi hemen geri alındı, yeniden başlatmada hiçbir şey silinmedi.
- Kuyruktaki girdilerde görülen `*1` / `*2` öneki belgelenmemiştir; program onu **yorumlamaz**,
  yalnız ayrı sütunda ham olarak gösterir.
- OneDrive "yalnız çevrimiçi" dosyaları ve reparse noktaları atlanır (indirme tetiklenmesin diye).

## 8. Kullanılan kaynaklar ve hazır kodlar

- **Hazır kod / kütüphane kullanılmadı.** Yalnız .NET 8 ve Windows'un kendi API'leri.
  Test için xUnit 2.5.3 ve Microsoft.NET.Test.Sdk 17.8.0 (NuGet).
- Microsoft Learn belgeleri: `FindFirstFileExW`, `CreateFileW` (paylaşım kipleri),
  `GetFileInformationByHandleEx`, `IFileOperation`, `IFileOperationProgressSink`,
  Restart Manager (`RmStartSession`, `RmGetList`), `MoveFileExW`, `GetProcessTimes`,
  `GetTokenInformation`, Mandatory Integrity Control, UIPI.
- `NtQuerySystemInformation(SystemProcessInformation)` yapı ofsetleri: belgelenmemiş yapı;
  x64 ofsetleri ders yönergesinde verildiği gibi kullanıldı ve testle doğrulandı
  (`BaglamDegisimiOkunur`).
- Esin: CCleaner, Windows Disk Temizleme (cleanmgr), Depolama Algısı (kod alınmadı;
  yalnız "kategori + önizleme + onay" akışı).

## 9. Yapay zekâ kullanım beyanı

Bu projede **Claude (Anthropic, Claude Code, model: Claude Opus 5.5)** kullanılmıştır.

| Araç | Bölüm ya da dosya | Ne için | Nasıl doğrulandı |
|---|---|---|---|
| Claude | Tüm C# kaynak kodu (`DiskTemizleyici/`, `KilitTutucu/`, `Ortak/`) | Kodun yazılması ve Türkçe açıklamaları | Derleme (0 hata), 36 xUnit testi, bu bilgisayarda gerçek çalıştırma ve ekran görüntüleri |
| Claude | `DiskTemizleyici.Tests/` | Test senaryoları | `dotnet test`: 36/36 geçti |
| Claude | 5 adet .md belgesi, rapor ve sunum taslağı | Metin yazımı | Her sayı `Olcumler/` klasöründeki gerçek CSV'lerle karşılaştırıldı |
| — | Ölçüm sayıları | **Yapay zekâ üretmedi**; program bu bilgisayarda ölçtü | CSV dosyaları ve komutlar OLCUM_REHBERI'nde |

Kodu sunumda anlatabilmek için kritik fonksiyonlar SAVUNMA_NOTLARI.md'de satır satır
açıklanmıştır. Sorumluluk öğrencidedir; yapay zekânın her çıktısı derlenerek, test edilerek
ve gerçek bilgisayarda çalıştırılarak kontrol edilmiştir.
