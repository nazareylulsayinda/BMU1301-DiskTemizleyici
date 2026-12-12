# Ölçüm Rehberi

Bu belge, rapordaki **her sayının** nasıl alındığını ve nasıl yeniden alınacağını anlatır.
Bütün sayılar 08.12.2026'da **bu bilgisayarda** alınmıştır; ham dosyalar `Olcumler/` klasöründedir.

**Ölçüm ortamı:** Windows 11 Home 10.0.26300 · x64 · NTFS, küme 4096 B · .NET 8 ·
Release derlemesi · standart kullanıcı (Medium bütünlük, TokenElevationTypeLimited) ·
bilgisayar prizde, başka ağır program açık değil.

**İstatistik:** Her ölçüm 1 ısınma turu (sayılmaz) + 5 tekrar. Ortalama ± **örneklem**
standart sapması (n − 1). CSV: `;` ayraçlı, tr-TR sayı biçimi (virgüllü ondalık), UTF-8 BOM —
Excel'de doğrudan açılır.

---

## 1. Komutlar (hepsi `C:\BMU1301` içinde)

```powershell
dotnet build DiskTemizleyici.sln -c Release
```

```powershell
.\cikti\Release\DiskTemizleyici.exe --tara --tekrar 5 --cikti C:\BMU1301\Olcumler | Out-Host
```

```powershell
.\cikti\Release\DiskTemizleyici.exe --karsilastir $env:TEMP --tekrar 5 --cikti C:\BMU1301\Olcumler | Out-Host
```

```powershell
.\cikti\Release\DiskTemizleyici.exe --alan --cikti C:\BMU1301\Olcumler | Out-Host
```

```powershell
.\cikti\Release\DiskTemizleyici.exe --bukum --cikti C:\BMU1301\Olcumler | Out-Host
```

```powershell
.\cikti\Release\DiskTemizleyici.exe --tasima-olc --tekrar 5 --cikti C:\BMU1301\Olcumler | Out-Host
```

| Komut | Dosyalara etkisi |
|---|---|
| `--tara`, `--karsilastir`, `--alan` | **Salt okuma.** Hiçbir dosya taşınmaz/silinmez. |
| `--bukum` | Demo klasörünü yeniden üretir; KilitTutucu'yu görünür pencerede açar; `MoveFileEx` dener (standart kullanıcıda hata 5, kayda hiçbir şey yazılmaz). |
| `--tasima-olc` | **Yalnız** `%TEMP%\DiskTemizleyici_Demo\demo_01..20.tmp` (programın ürettiği 20 × 1 MB) kutuya taşınır, sonra **yalnız bu 20 dosya** kutudan silinir. Seçimde başka bir yol olursa ölçüm başlamadan durur. |

Arayüzden de aynı ölçümler alınır: **Ölçümler** sayfası → "Taramayı N kez tekrarla",
"3 yöntemi karşılaştır"; sağ üstte **Ölçümleri dışa aktar**. Arayüz ve komut satırı **aynı
sınıfları** (`Tarayici`, `TasimaIslemi`, `SurecOlcer`) kullanır.

---

## 2. C1 — System call izi

### 2a. Uygulama içi sayaç (her işlemde otomatik)

Her Win32 çağrısının yanında `ApiSayaci.Artir("...")` vardır (`Olcum/ApiSayaci.cs`).
İşlemden önce ve sonra anlık görüntü alınır, fark o işlemin çağrı sayısıdır.

**Ölçülen: `--tara`, 8 standart kategori, 72.453 dosya (5,4 GB), bir tur**
(`Olcumler/tara_api_top10_20261208_163257.csv`; 5 turun hepsinde aynı: toplam 343.266 çağrı)

| # | Win32 API | Çağrı | Kernel'e giden yol |
|---|---|---:|---|
| 1 | FindNextFileW | 104.797 | kernelbase (tampon boşsa) → ntdll!NtQueryDirectoryFileEx → I/O Manager → NTFS IRP_MJ_DIRECTORY_CONTROL |
| 2 | GetFileInformationByHandleEx | 72.460 | kernelbase → ntdll!NtQueryInformationFile → I/O Manager → NTFS IRP_MJ_QUERY_INFORMATION |
| 3 | CreateFileW | 72.453 | kernelbase → ntdll!NtCreateFile → I/O Manager (IoCheckShareAccess) → NTFS IRP_MJ_CREATE |
| 4 | CloseHandle | 72.453 | kernelbase → ntdll!NtClose → Object Manager → IRP_MJ_CLEANUP + IRP_MJ_CLOSE |
| 5 | FindFirstFileExW | 10.543 | kernelbase → ntdll!NtOpenFile + NtQueryDirectoryFileEx → NTFS IRP_MJ_DIRECTORY_CONTROL |
| 6 | FindClose | 10.543 | kernelbase → ntdll!NtClose → Object Manager → IRP_MJ_CLEANUP / IRP_MJ_CLOSE |
| 7 | GetFileAttributesW | 14 | kernelbase → ntdll!NtQueryAttributesFile → NTFS |
| 8 | GetProcessIoCounters | 1 | ntdll!NtQueryInformationProcess(ProcessIoCounters) |
| 9 | NtQuerySystemInformation | 1 | syscall → kernel (SystemProcessInformation) |
| 10 | GetProcessTimes | 1 | ntdll!NtQueryInformationProcess(ProcessTimes) |

Yorum:
- `CreateFileW = CloseHandle = 72.453` → açılan her handle kapatıldı (sızıntı yok; test
  `TaramaApiCagrilariniSayar` bunu denetler).
- `FindFirstFileExW = FindClose = 10.543` → taranan klasör sayısı.
- `CreateFileW` dosya sayısı kadar, çünkü B4 için her dosyanın diskte kapladığı alan ölçülür
  ("Diskte alanı ölç" seçeneği kapatılırsa bu 3 satır kaybolur).
- `FindNextFileW` bir Win32 çağrısıdır ama **her çağrı bir system call değildir**:
  `FIND_FIRST_EX_LARGE_FETCH` ile kernelbase büyük bir tampon doldurur; tampon boşalana kadar
  kernel'e inilmez. Bu yüzden gerçek `NtQueryDirectoryFileEx` sayısı Procmon'da daha azdır.

### 2b. Process Monitor ile doğrulama (✅ 11.12.2026 yapıldı — sonuç: `Olcumler/procmon_c1_20261211.txt`)

**Sonuç (özet):** Procmon 4.21 yönetici olarak komut satırından kayda alındı (`/AcceptEula /Quiet /Minimized /BackingFile`).
Kayıt sırasında standart kullanıcı `--tara --tekrar 1` komutunu **Dosya Gezgini üzerinden** başlattı (iki tarama: ısınma
turu 74.837, ölçüm turu 74.851 dosya). Hiçbir olay ayıklanmadı. Dosya başına açılış (`CreateFile`, "Read Attributes,
Synchronize") **149.688 = 74.837 + 74.851** — yol yol sayıldı, her dosya turda tam bir kez açılmış. `QueryStandardInformationFile`
149.717 ≈ `GetFileInformationByHandleEx` 2 × 74.858. Dizin okumada 239.558 Win32 çağrısına karşılık yalnız 66.027
`QueryDirectory` IRP'si (LARGE_FETCH tamponu). En sık 10 işlem ve API → ntdll → kernel yolu:
`Olcumler/procmon_c1_top10_20261211.csv`. Procmon açıkken tarama yavaşlar; süre ölçümleri Procmon kapalıyken alınır.

*Neden Dosya Gezgini?* İlk kayıtta (11.12 23:11) tarama Claude masaüstü uygulamasının (MSIX paketi) içinden başlatılmıştı;
Windows paketli uygulamaların alt process'lerinde `%LOCALAPPDATA%` yollarını önce paketin `LocalCache` klasörüne
yönlendirdiği için 66.852 başarısız açılış görülmüştü. İkinci kayıtta bu yönlendirme yok (0 olay); raporda o kullanılır.
Kayıt dosyaları (PML ≈ 10 GB, CSV 3,6 GB) teslime konmadı, silindi.

**Elle tekrarlamak için:**

1. Process Monitor'ü indirin (Sysinternals, Microsoft) ve **yönetici olarak** açın.
2. `Ctrl+L` → Filter: **Process Name** `is` `DiskTemizleyici.exe` → **Include** → Add → OK.
3. Araç çubuğunda yalnız **File System** etkinliği açık kalsın (registry/ağ/process kapalı).
4. `Ctrl+E` ile yakalamayı başlatın, programda **Tara**'ya basın, bitince `Ctrl+E` ile durdurun.
5. **Tools → Count Occurrences** → Column: **Operation** → Count. Bu, en sık 10 işlemin tablosudur
   (beklenen: `CreateFile`, `QueryDirectory`, `QueryStandardInformationFile`, `CloseFile`,
   `QueryCompressionInformationFile` …). Ekran görüntüsü alın.
6. Bir satıra çift tıklayın → **Stack** sekmesi: `ntdll!NtCreateFile` → `KernelBase!CreateFileW`
   → `DiskTemizleyici` zinciri görünür. Ekran görüntüsü alın (raporda API → kernel kanıtı).
7. `File → Save` → PML olarak kaydedin (teslime koymayın; büyük olur).

**Procmon'daki işlem ile Win32 çağrısı aynı şey değildir.** Procmon, sürücü düzeyindeki
IRP'leri gösterir (ör. `IRP_MJ_CREATE` → "CreateFile"). Bir Win32 çağrısı birden fazla IRP
doğurabilir (`CloseHandle` → `IRP_MJ_CLEANUP` + `IRP_MJ_CLOSE`; `GetFileAttributesW` → açma +
sorgulama + kapama) ya da hiç doğurmayabilir (`FindNextFileW` tampondan döndüğünde). Bu yüzden
uygulama içi sayaç ile Procmon sayıları birebir tutmaz; raporda ikisi yan yana verilir.

### 2c. (İsteğe bağlı) WPR/WPA

`wpr -start GeneralProfile -start FileIO` → Tara → `wpr -stop iz.etl` → WPA'da
"File I/O" ve "System Calls" tabloları. Yönetici ister.

---

## 3. C2 — User mode / kernel mode ve bağlam değişimi

- **CPU süresi:** `GetProcessTimes` (kernel ve user, 100 ns birim) işlem öncesi/sonrası farkı.
  Çözünürlük ≈ **15,6 ms** (zamanlayıcı kesmesi); bu yüzden kernel/user değerleri 15,625'in
  katlarıdır. Kısa işlemlerde 0 çıkabilir → ölçüm büyük klasörde yapıldı.
- **Bağlam değişimi:** `NtQuerySystemInformation(SystemProcessInformation=5)` ile kendi PID'imin
  her thread'inin `ContextSwitches` alanı toplanır (`Olcum/BaglamDegisimi.cs`).
- **G/Ç sayaçları:** `GetProcessIoCounters`.

**Ölçülen: `--tara`, 72.453 dosya, 5 tekrar** (`Olcumler/tara_turlar_20261208_163257.csv`)

| Ölçüm | Ortalama | Std. sapma | Birim |
|---|---:|---:|---|
| Duvar saati süresi | 3.621,4 | 12,9 | ms |
| Kernel CPU | 3.262,5 | 55,7 | ms |
| User CPU | 331,3 | 48,7 | ms |
| Kernel payı | 90,8 | 1,4 | % |
| Bağlam değişimi | 2.187 | 140 | adet |
| Win32 API çağrısı | 343.266 | 0 | adet |

Bulgu: Tarama süresinin **%90'ından fazlası kernel'de** geçiyor; program asıl işini dosya
sistemine (NTFS) yaptırıyor. Önbellek sıcak (ısınma turu) olduğu için disk beklemesi çok az.

**Process Explorer ile karşılaştırma (isteğe bağlı çapraz kontrol; katalog C2 için GetProcessTimes yeterli):** Process Explorer → DiskTemizleyici.exe →
Properties → **Performance** sekmesi: "Kernel Time", "User Time", "Context Switches";
**Threads** sekmesi: thread başına "Context Switch Delta". Tara öncesi/sonrası değerleri yazın.

**Soğuk önbellek ölçümü (ELLE, isteğe bağlı):** Yukarıdaki değerler sıcak önbellektir. Soğuk
önbellek için bilgisayarı yeniden başlatıp ilk taramayı ölçün ya da Sysinternals **RAMMap** →
Empty → **Empty Standby List** (yönetici) sonrası ölçün. Fark raporda "ilk tarama neden yavaş"
sorusunun cevabıdır.

---

## 4. "Kutuya taşımak yer açar mı?" (Tanım: kazanılan alan)

Yöntem (`--tasima-olc`): Her turda demo klasörü yeniden üretilir, 20 × 1 MB `demo_XX.tmp`
arayüzdeki **Taşı** düğmesiyle aynı kodla (`TasimaIslemi.Calistir` → `IFileOperation`) kutuya
taşınır. `GetDiskFreeSpaceEx` ve `SHQueryRecycleBinW` önce/sonra okunur. Sonra **yalnız bu 20
dosyanın** `$R`/`$I` dosyaları kutudan silinir ve boş alan tekrar okunur.

**Ölçülen: 5 tekrar** (`Olcumler/tasima_kutu_20261208_163613.csv`)

| Ölçüm | Ortalama | Std. sapma | Birim |
|---|---:|---:|---|
| Taşınan (mantıksal) | 20.971.520 | 0 | B |
| Taşımada C: boş alan değişimi | −42.598 | 32.330 | B |
| Taşımada kutu artışı | 20.971.520 | 0 | B |
| Kutudan kalıcı silmede boş alan değişimi | +20.969.882 | 2.244 | B |
| Taşıma süresi (20 dosya) | 170,9 | 37,3 | ms |
| Kernel CPU | 84,4 | 39,2 | ms |
| User CPU | 71,9 | 28,4 | ms |
| Bağlam değişimi | 351 | 131 | adet |

Bulgu: **Taşımak yer açmaz** — boş alan hatta biraz azalır (kutunun `$I` meta dosyaları ve
o anda diskte çalışan başka işlemler; bu yüzden sapma büyük). Kutu tam 20 MB büyür. Yer, ancak
kutudan kalıcı silindiğinde açılır (+20,97 MB). Neden: taşıma aslında aynı birimde bir
**yeniden adlandırmadır** (`NtSetInformationFile(FileRenameInformation)` → `$Recycle.Bin\<SID>\$R…`).

Not: Aynı ölçüm ilk olarak geçici bir test programıyla (aynı sınıflar) alındı:
`Olcumler/tasima_kutu_5tekrar_20261208_163338.csv` — sonuç aynı yönde (taşımada −20 KB … −528 KB,
silmede +20.967.424 B). Raporda programın kendi komutuyla alınan `163613` dosyası kullanılır.

---

## 5. B4 — Mantıksal boyut ↔ diskte kaplanan alan

Yöntem: Her dosya `CreateFileW(FILE_READ_ATTRIBUTES, paylaşım okuma|yazma|silme,
FILE_FLAG_OPEN_REPARSE_POINT)` ile açılır (kilitli dosyada da çalışır),
`GetFileInformationByHandleEx(FileStandardInfo)` → `EndOfFile`, `AllocationSize`,
`NumberOfLinks`; sıkıştırılmışsa `FileCompressionInfo` → `CompressedFileSize`. Küme boyutu
`GetDiskFreeSpaceW` ile alınır. **"Naif tahmin"** = boyutu kümeye yukarı yuvarlamak.

**Ölçülen: demo klasörü, 40 dosya, küme 4096 B** (`Olcumler/alan_ozet_20261208_163309.csv`,
dosya dosya: `alan_dosyalar_20261208_163309.csv`, `bukum_alan_dosyalar_20261208_163628.csv`)

| Dosya türü | Mantıksal | Diskte (ölçülen) | Naif tahmin |
|---|---:|---:|---:|
| 10 küçük dosya (65–110 B) | 875 B | **0 B** (MFT içinde) | 40.960 B |
| 5 × "küme + 1 bayt" (4.097 B) | 20.485 B | 40.960 B (her biri 2 küme) | 40.960 B |
| Seyrek dosya | 67.108.864 B | **0 B** | 67.108.864 B |
| NTFS sıkıştırılmış günlük | 2.912.000 B | 364.544 B (ikinci üretimde 446.464 B) * | 2.912.256 B |
| Hard link çifti (aynı veri, 2 ad) | 2 × 262.144 B | 2 × 262.144 B ** | 524.288 B |
| **Toplam (40 dosya)** | **96.780.912 B** | **27.144.192 B** | **96.841.728 B** |

\* Sıkıştırılmış dosyanın diskte kapladığı alan, dosya her yeniden üretildiğinde biraz değişti
(`alan_dosyalar_…163309`: 364.544 B; `bukum_alan_dosyalar_…163628`: 446.464 B). NTFS sıkıştırmayı
64 KB'lık birimler hâlinde yapar ve bir birim yeterince küçülmezse onu sıkıştırmadan bırakır.
İki değer de dürüstçe verilir; her ikisinde de dosya mantıksal boyutunun %12,5–15,3’ü kadar yer kaplıyor.

\*\* Hard link'te iki ad **aynı veriyi** gösterir; her ad için `AllocationSize` 262.144 B döner
(`NumberOfLinks = 2`). Toplam satırı ad başına toplar, yani bu veriyi iki kez sayar. Bu yüzden
program hard link'li dosyaları ayrıca işaretler: **bir adı silmek yer açmaz**, son ad silinince açılır.

Önemli kural (ölçümle bulundu): NTFS, MFT içinde duran küçük dosyalarda `AllocationSize`'ı
**0 değil**, 8 bayta yuvarlanmış boyut döndürür (ör. 65 B → 72 B). Doğru kural:
`Size > 0 && AllocationSize < küme && sıkıştırılmamış && seyrek değil` → diskte 0 küme.

---

## 6. Yöntem karşılaştırması (FindFirstFileEx seçenekleri)

Yöntem: Aynı klasör (`%TEMP%`, 57.180 dosya), 1 ısınma + 5 tur; **her turda üç yöntem sırayla**
ve sıra her turda kaydırılarak (sıralama etkisi olmasın diye). Alan ölçümü kapalı (yalnız
numaralandırma).

**Ölçülen** (`Olcumler/karsilastir_ozet_20261208_163309.csv`, ham: `karsilastir_ham_…`)

| Yöntem | Süre (ms) | Kernel (ms) | User (ms) | Bağlam değ. | API çağrısı |
|---|---:|---:|---:|---:|---:|
| A · .NET `Directory.EnumerateFiles` | 324,5 ± 6,3 | 312,5 ± 34,9 | 18,8 ± 20,4 | 178 ± 14 | sayılmaz * |
| B · `FindFirstFileExW` Standard | 369,9 ± 6,3 | 346,9 ± 20,4 | 18,8 ± 13,1 | 179 ± 45 | 109.762 |
| C · `FindFirstFileExW` Basic + LARGE_FETCH | 350,6 ± 7,3 | 312,5 ± 15,6 | 34,4 ± 7,0 | 185 ± 26 | 109.762 |

\* .NET kendi içinde `NtQueryDirectoryFile` çağırır; bizim sayacımızdan geçmez.

Bulgu: C, B'den ≈ %5 hızlı (kısa adları üretmemek + büyük tampon). .NET'in yöntemi en hızlı
çıktı: doğrudan `NtQueryDirectoryFile` kullanıp kernelbase katmanını atlıyor ve dosya başına
`WIN32_FIND_DATA` kopyalamıyor. Farklar küçük (std. sapmanın birkaç katı); asıl maliyet her
üçünde de kernel'de (%89–96).

---

## 7. Dürüstlük notları — yapılanlar ve bilerek yapılmayanlar

| Ne | Durum |
|---|---|
| Process Monitor yakalaması (§2b) | ✅ 11.12.2026 — `Olcumler/procmon_c1_20261211.txt` (Stack sekmesi ekran görüntüsü alınmadı; yol tablosu kayıttan çıkarıldı) |
| Process Explorer karşılaştırması (§3) | **Gerekmedi** — katalog C2'de "GetProcessTimes **ya da** Process Explorer" diyor; ölçüm GetProcessTimes ile programın içinden alındı (Tablo 1). §3'teki adım isteğe bağlı çapraz kontroldür |
| Soğuk önbellek ölçümü | **Bilerek yapılmadı** — katalog istemiyor; raporda "önbellek sıcak" diye açıkça yazılı |
| Yönetici olarak `MoveFileEx` | ✅ 11.12.2026 — kuyruk 21 → 22 → 21, aracın girdisi eklendi ve geri alındı (`Olcumler/yonetici_provasi_20261211.txt`); standart kullanıcıda hata 5 |
| Gerçek yeniden başlatma | **Bilerek yapılmadı** — katalog "kuyruğa bırak ve göster" istiyor; girdi hemen geri alındı |
| Bütün sayılar | Bu bilgisayarda, programın kendisiyle ölçüldü; uydurma değer yok |
