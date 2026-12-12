# Savunma Notları

Sunumda ve soru-cevapta kullanmak için. Her başlıkta önce **tek cümlelik cevap**, sonra
**ayrıntı**, sonra **kodda nerede** (dosya:satır) ve **kanıt** var. Sayılar `Olcumler/`
klasöründeki gerçek ölçümlerdendir (bkz. OLCUM_REHBERI.md).

---

## 0. 30 saniyelik özet (ezberle)

> "Aracım geçici dosyaları bulur, önce listeler, onay alınca **Geri Dönüşüm Kutusu'na taşır** —
> kalıcı silmez. Bir dosya kilitliyse Windows'un verdiği gerçek hatayı (32) gösterir,
> **Restart Manager** ile dosyayı tutan programı bulur, istenirse dosyayı **yeniden başlatmada
> silinmek** üzere sıraya koyar. Her işlemde CPU'nun ne kadarının kernel'de geçtiğini, bağlam
> değişimini ve hangi sistem çağrılarını kaç kez yaptığımı ölçüyorum. 72 bin dosyalık taramada
> sürenin %91'i kernel'de geçiyor. Ve ölçümle gösterdim: kutuya taşımak **yer açmıyor**."

---

## 1. Handle ve paylaşım kipi (B1)

**Kısa:** Windows'ta bir dosyayı açan program bir **handle** alır ve "ben açıkken başkaları ne
yapabilir" sorusunu **paylaşım kipi** ile söyler. `FILE_SHARE_DELETE` vermediyse başkası o dosyayı
silemez → `ERROR_SHARING_VIOLATION` (32).

**Ayrıntı:**
- Handle = process'in kernel'deki bir nesneye (burada dosya nesnesi) erişim bileti. Process'in
  handle tablosunda durur.
- `CreateFileW` çağrısında 3 paylaşım bayrağı: `FILE_SHARE_READ`, `FILE_SHARE_WRITE`,
  `FILE_SHARE_DELETE`. KilitTutucu dosyayı `FileShare.None` (hiçbiri) ile açar.
- Kernel'de I/O Manager, yeni açılışta `IoCheckShareAccess` ile eski açılışların paylaşım
  kiplerine bakar; uyuşmazsa 32 döner.
- **Benim sondam:** `CreateFileW(DELETE, FILE_SHARE_READ|WRITE|DELETE, OPEN_EXISTING,
  FILE_FLAG_OPEN_REPARSE_POINT)`. Yani "silmek istiyorum, ben herkese her şeyi paylaşıyorum".
  Bu tam olarak silmenin yapacağı denetimdir.
- **Neden `GENERIC_READ` + paylaşım 0 değil?** O yöntem, dosyayı silmeye **izin vererek** açmış
  programları da "kilitli" sayardı (yanlış pozitif). Test: `SilmeyeIzinVerenAcikHandleKilitSayilmaz`.
- 33 = `ERROR_LOCK_VIOLATION`: dosyanın bir bölgesi `LockFileEx` ile kilitli.
- **Tuzak:** Kilitli dosyayı `IFileOperation` ile taşımaya çalışınca `0x80270027` döndü. Bu kabuğun
  kopyalama motorunun kendi kodudur (COPYENGINE), Win32 kodu **değildir**; `& 0xFFFF` yapıp "39"
  diye yorumlamak yanlış olur. Bu yüzden başarısız her dosyayı sondayla **yeniden** denetleyip
  gerçek nedeni (32) gösteriyorum.

**Kodda:** `DiskTemizleyici/Silme/KilitSondaci.cs:37` (`Sina`), hata yorumu hemen altında
`HataYorumla`. Yeniden denetim: `Silme/GeriDonusumKutusu.cs:93` (`Tasi`).
**Kanıt:** `Olcumler/bukum_20261208_163628.txt` — "[B1] CreateFileW → hata 32", "0x80270027 →
yeniden denetim: Paylaşım ihlali (32)". Test `KilitliDosya32HatasiylaKilitliCikarVeRestartManagerTutaniBulur`.

---

## 2. Restart Manager (B2)

**Kısa:** Windows'un "bu dosyayı hangi programlar kullanıyor" sorusuna cevap veren servisi/API'si;
kurulum programları güncelleme öncesi bunu kullanır.

**Akış (4 çağrı):**
1. `RmStartSession` — oturum aç.
2. `RmRegisterResources` — dosya yolunu kaydet.
3. `RmGetList` — önce boş dizi ile çağır; `ERROR_MORE_DATA` (234) dönerse kaç process olduğunu
   öğrenip diziyi büyüt, tekrar çağır (arada yeni process gelebilir diye 3 kez denenir).
4. `RmEndSession` — `finally` içinde, hata olsa bile kapat.

Her process için: PID, ad, tür (`RmConsole` = konsol, `RmMainWindow` = pencereli, `RmService` …),
başlama zamanı. Ben ayrıca exe yolunu `QueryFullProcessImageNameW` ile buluyorum.

**Process'i öldürmüyorum** (C5 rıza ilkesi): yalnız gösteriyorum, Görev Yöneticisi'ni açabiliyorum,
kullanıcı kapatınca "Kapatınca tekrar dene" var.

**Kodda:** `DiskTemizleyici/Kilit/RestartManagerSorgu.cs:56` (`Sorgula`).
**Kanıt:** `--bukum`: "PID 23780 · KilitTutucu · Konsol uygulaması … (eşleşti)" — bulduğu PID,
benim başlattığım process'in PID'iyle aynı.

---

## 3. MoveFileEx + smss.exe (B3)

**Kısa:** Kilitli dosya şimdi silinemiyorsa, `MoveFileExW(yol, NULL, MOVEFILE_DELAY_UNTIL_REBOOT)`
silmeyi **bir sonraki açılışa** bırakır; Windows bunu kayıt defterine yazar, açılışta **smss.exe**
(Session Manager) hiçbir program dosyayı açmadan önce siler.

**Ayrıntı:**
- Yazılan yer: `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\PendingFileRenameOperations`
  (REG_MULTI_SZ). Çiftler hâlinde: `\??\kaynak` , `hedef`. Hedef boşsa **sil**; `!` öneki **üzerine yaz**.
- smss.exe, Windows'un kullanıcı modunda başlayan **ilk** process'idir; o anda henüz hiçbir
  uygulama dosyayı açmamıştır → kilit yoktur.
- **Yönetici ister:** HKLM'deki bu anahtarın ACL'i yalnız Administrators ve SYSTEM'e yazma izni
  verir. Standart kullanıcıda **ERROR_ACCESS_DENIED (5)** ölçtüm — izin modelinin kanıtı (C3).
- Okurken .NET `Registry` sınıfını kullanmadım: REG_MULTI_SZ içindeki **boş dizeleri** (yani "sil"
  anlamındaki boş hedefleri) kaybedebilir. `RegGetValueW` ile ham bayt okuyup `\0`'a göre
  bölüyorum.
- Bu bilgisayarda kuyrukta zaten başka yazılımların girdileri var (08.12'de **15**: Edge, Chrome, Copilot,
  OneDrive güncellemeleri; 11.12'de **21**: yazıcı sürücüsü ve Office yazı tipleri — sayı zamanla değişir).
  Bunlara **asla dokunmuyorum**, yalnız listeliyorum. Kendi eklediğim girdiyi ayrı bir dosyada
  (`kuyruga_eklediklerim.txt`) tutuyorum; "Geri al" yalnız onlara uygulanır.
- Bulgu: girdilerin başında belgelenmemiş `*1` / `*2` öneki var. Bunu **yorumlamıyorum**, ham
  olarak ayrı "Önek" sütununda gösteriyorum. (Dürüst cevap: "Belgelenmediği için anlamını
  uydurmadım.")
- Kalıcı silme olduğu için ayrı onay: *"Bu dosya bilgisayar yeniden başladığında, programlar
  açılmadan önce kalıcı olarak silinecek. Geri alınamaz."*

**Kodda:** `Kilit/YenidenBaslatmaSilici.cs:31` (`Ekle`), `:59` (`GeriAl`);
`Kilit/BeklemeKuyrugu.cs:94` (`Cozumle`).
**Kanıt:** `--bukum` standart: "MoveFileExW → hata 5", "PendingFileRenameOperations: 15 girdi (önce 15);
bu aracınki: 0". Yönetici (11.12.2026, `Olcumler/yonetici_provasi_20261211.txt`): "MoveFileExW(DELAY_UNTIL_REBOOT) → BAŞARILI",
"22 girdi (önce 21); bu aracınki: 1", sonra "geri alındı … 22 → 21"; önce/sonra 42 dize birebir aynı. Testler: `KuyrukBosHedefSilDemektir`, `KuyrukUnlemOnekiUzerineYazDemektir`,
`KuyrukKarisikListeVeSondakiCiftSifirDogruBolunur`, `KuyrukYildizOnekiAyiklanir`.

---

## 4. Geri Dönüşüm Kutusu neden yer açmaz?

**Kısa:** Çünkü "kutuya taşımak" aynı disk içinde bir **yeniden adlandırmadır**: dosya
`C:\$Recycle.Bin\<SID>\$Rxxxxxx.tmp` olur, verisi diskte aynen kalır.

**Ayrıntı:**
- `IFileOperation` + `FOFX_RECYCLEONDELETE` → kabuk `NtSetInformationFile(FileRenameInformation)`
  çağırır → NTFS'te `IRP_MJ_SET_INFORMATION`. Ayrıca küçük bir `$Ixxxxxx` dosyası (asıl yol + silme
  zamanı) yazılır → boş alan biraz **azalır**.
- `<SID>` = kullanıcının güvenlik kimliği; her kullanıcının kutusu ayrıdır.
- **Ölçüm (5 tekrar, 20 × 1 MB demo dosyası):** taşımada boş alan **−42.598 ± 32.330 B**
  (azaldı!), kutu **+20.971.520 B**; kutudan kalıcı silince boş alan **+20.969.882 ± 2.244 B**.
- Bu yüzden sonuç ekranında iki sayı **ayrı**: "Taşınan boyut" ve "Diskte gerçekten açılan alan".
- `FOF_WANTNUKEWARNING`: dosya kutuya sığmazsa Windows onu **sessizce kalıcı silmek yerine** uyarır.
  Bu bayrak olmasa "kutuya taşıdım" sanılan dosya geri getirilemezdi.
- `IFileOperation` COM nesnesi **STA** iş parçacığı ister; bunun için kalıcı bir STA thread'i
  (`StaIsci`) var. Başarısız olursa yedek `SHFileOperationW`.

**Kodda:** `Silme/GeriDonusumKutusu.cs:93` (`Tasi`), `:224` (`KutudanKaliciSil` — yalnız bizim
taşıdığımız `$R` dosyalarını siler, kutunun geri kalanına dokunmaz), `Silme/TasimaIslemi.cs`.
**Kanıt:** `Olcumler/tasima_kutu_20261208_163613.csv`; test `DosyaKutuyaTasinirVeYalnizBizimkiKutudanSilinir`.

---

## 5. Diskte kaplanan alan (B4): küme, sıkıştırma, seyrek, hard link, MFT

| Kavram | Bir cümle | Ölçülen örnek (küme 4096 B) |
|---|---|---|
| **Küme (cluster)** | NTFS'in en küçük ayırma birimi; 1 bayt fazlası bütün bir küme daha ister | 4.097 B → **8.192 B** (küme israfı 4.095 B) |
| **MFT içinde (resident)** | Çok küçük dosyanın verisi MFT kaydının (1 KB) içine sığar, hiç küme almaz | 65 B → **0 B** (naif tahmin 4.096 B) |
| **NTFS sıkıştırma** | 64 KB'lık birimler sıkıştırılır; `CompressedFileSize` gerçek yeri verir | 2.912.000 B → **364.544 B** |
| **Seyrek (sparse)** | Sıfır olan bölgeler için küme ayrılmaz | 64 MB → **0 B** |
| **Hard link** | Bir veriye iki ad; bir adı silmek yer açmaz, son ad silinince açılır | `NumberOfLinks = 2` |

- Mantıksal boyut = `EndOfFile`; ayrılan = `AllocationSize`; ikisi de
  `GetFileInformationByHandleEx(FileStandardInfo)`.
- **Bulgu:** MFT içindeki dosyada `AllocationSize` 0 değil, 8'e yuvarlanmış boyut (65 → 72). Bu
  yüzden kural: `Size > 0 && AllocationSize < küme && sıkıştırılmamış && seyrek değil` → 0 küme.
- Demo klasörü toplamı: mantıksal **96.780.912 B**, diskte **27.144.192 B**, naif tahmin
  **96.841.728 B**. Yani "dosya boyutlarını topla" yaklaşımı gerçekte açılacak yerden **3,6 kat**
  fazla söylüyor.
- Dosya `FILE_READ_ATTRIBUTES` + tam paylaşım ile açıldığı için **kilitli dosyada da** çalışır
  (test `AlanAnaliziKilitliDosyadaDaCalisir`).

**Kodda:** `Alan/AlanAnalizcisi.cs:86` (`Siniflandir` — saf fonksiyon, test edilebilir), `:135`.

---

## 6. System call yolu (C1)

**Kısa:** Benim çağırdığım Win32 fonksiyonu (ör. `CreateFileW`) kernelbase.dll'de; o, ntdll.dll'deki
`NtCreateFile`'ı çağırır; ntdll `syscall` komutuyla kernel moduna geçer; kernel'de I/O Manager bir
**IRP** (I/O isteği paketi) oluşturup NTFS sürücüsüne gönderir.

```
CreateFileW  →  kernelbase  →  ntdll!NtCreateFile  →  [syscall]  →  I/O Manager (IoCheckShareAccess)  →  NTFS: IRP_MJ_CREATE
```

**En sık 10 (ölçülen, 72.453 dosyalık tarama):** FindNextFileW 104.797 · GetFileInformationByHandleEx
72.460 · CreateFileW 72.453 · CloseHandle 72.453 · FindFirstFileExW 10.543 · FindClose 10.543 ·
GetFileAttributesW 14 · GetProcessIoCounters / NtQuerySystemInformation / GetProcessTimes 1'er.
Tam tablo ve kernel yolları: OLCUM_REHBERI §2.

- Her Win32 çağrısı bir system call değildir: `FindNextFileW` çoğu zaman kernelbase'in tamponundan
  döner (LARGE_FETCH ile büyük tampon).
- Procmon IRP'leri gösterir, ben Win32 çağrılarını sayıyorum; sayıların birebir tutmaması normal.

**Kodda:** `Olcum/ApiSayaci.cs` (sayaç + `KernelYolu` tablosu, satır 49–73).

---

## 7. User mode / kernel mode, bağlam değişimi (C2)

- **User mode:** benim C# kodum, .NET. **Kernel mode:** dosya sistemi, I/O Manager, sürücüler.
- `GetProcessTimes` → process'in kernel ve user CPU süresi. Çözünürlük ≈ 15,6 ms.
- **Ölçüm (5 tekrar):** süre 3.621 ± 13 ms; kernel 3.262,5 ± 55,7 ms; user 331,3 ± 48,7 ms →
  **kernel payı %90,8 ± 1,4**. Bağlam değişimi 2.187 ± 140.
- **Bağlam değişimi:** CPU'nun bir thread'i bırakıp başka bir thread'e geçmesi. Benim thread'im
  G/Ç beklerken ya da zaman dilimi bitince olur. `NtQuerySystemInformation(5)` ile kendi
  thread'lerimin `ContextSwitches` alanlarını topluyorum.
- Neden kernel payı yüksek? Asıl iş dizin okuma ve dosya bilgisi sorgulama — bunları NTFS yapıyor.
  Benim kodum yalnız sonuçları listeye ekliyor.

**Kodda:** `Olcum/SurecOlcer.cs`, `Olcum/BaglamDegisimi.cs:34`.

---

## 8. UAC, bütünlük düzeyi, UIPI (C3)

- **UAC:** Yönetici hesabında bile programlar **süzgeçli (filtered) token** ile açılır (Medium).
  Yönetici yetkisi ancak kullanıcı onay penceresinde "Evet" deyince (yükseltme) gelir.
- **Bütünlük düzeyi (Mandatory Integrity Control):** Her token'da bir düzey: Low (0x1000),
  **Medium (0x2000)**, **High (0x3000)**, System (0x4000). Düşük düzey, yüksek düzeydeki nesneye
  yazamaz. `GetTokenInformation(TokenIntegrityLevel = 25)` → SID'in son RID'i.
- **TokenElevationType (18):** Default / **Full** (yükseltilmiş) / **Limited** (süzgeçli).
- Benim ölçümüm: **Standart kullanıcı · Medium · Limited**.
- **UIPI (User Interface Privilege Isolation):** Medium bir program, High bir pencereye tuş/fare
  mesajı gönderemez (pencere mesajı ile yetki yükseltme saldırısını önler). Bu yüzden
  "Yönetici olarak yeniden başlat" mevcut pencereyi yükseltmez, **yeni bir process** açar
  (`ProcessStartInfo.Verb = "runas"`); kullanıcı UAC'de "Hayır" derse `ERROR_CANCELLED` (1223).
- Uygulama `asInvoker` bildirimiyle açılır: yönetici gerekmeyen işler için yönetici istemez
  (en az yetki ilkesi). Kalkan simgeli düğmeler yönetici ister.
- Windows'un denetimi: işlem bir nesneye erişmek istediğinde **Security Reference Monitor**,
  nesnenin ACL'ini (DACL) token'daki SID'lerle ve bütünlük etiketiyle karşılaştırır.

**Kodda:** `Olcum/YetkiBilgisi.cs:52` (`Oku`), `Arayuz/Tema.cs` (`YoneticiDugmesi`), `app.manifest`.

---

## 9. Registry temizliği neden YOK? (B5)

1. **Yer kazancı ≈ 0:** Hive dosyaları anahtar silinince küçülmez; boşalan hücre dosyanın içinde kalır.
2. **Hız kazancı yok:** Anahtarlar ağaç + karma (hash) indeksli listelerle aranır; "artık"
   anahtarlar aramayı fark edilir biçimde yavaşlatmaz.
3. **Risk büyük:** Bir anahtarın gerçekten sahipsiz olduğunu güvenle bilmenin yolu yok (COM kayıtları,
   dosya ilişkilendirmeleri, sürücüler). Yanlış silme bir programı ya da açılışı bozabilir; geri
   dönüşüm kutusu gibi bir "geri al" yoktur.
4. **Microsoft desteklemiyor:** Microsoft registry temizleme araçlarının kullanımını desteklemediğini
   açıkça belirtir; Windows'un kendi Disk Temizleme ve Depolama Algısı da registry'ye dokunmaz.
5. **En az yetki:** HKLM'ye yazmak yönetici ister. Benim araç registry'yi yalnız **okur**; tek yazma
   Windows'un kendi `MoveFileEx`'i ve yalnız bizim eklediğimiz girdinin geri alınmasıdır.

**Kodda:** Hakkında sayfası, `Arayuz/AnaForm.Hakkinda.cs` (`HakkindaMetniniYaz`, "Registry temizliği neden YOK?" bölümü).

---

## 10. 5 işletim sistemi karşılaştırması (C4)

| | **Windows (064, bu proje)** | **Linux (065)** | **macOS (066)** | **Android (067)** | **iOS (068)** |
|---|---|---|---|---|---|
| Açık dosyayı silmek | Paylaşım kipi izin vermezse **reddedilir** (32) | `unlink` her zaman başarılı; veri son handle kapanınca boşalır | Linux gibi (POSIX unlink) | Linux çekirdeği; ama uygulama başkasının dosyasına zaten erişemez | Uygulama yalnız kendi sandbox kabını görür |
| Kim tutuyor? | **Restart Manager** (`RmGetList`) | `/proc/*/fd` sembolik bağları, `lsof` | `lsof` | Root olmadan görülemez | Görülemez |
| Sonra sil | `MoveFileEx` + smss.exe | Gerek yok (unlink) | Gerek yok | Gerek yok | Gerek yok |
| Çöp kutusu | `$Recycle.Bin\<SID>` + `$I`/`$R` | FreeDesktop **Trash** belirtimi (`files/` + `info/*.trashinfo`) | `~/.Trash` | MediaProvider "çöp" (`IS_TRASHED`) | Fotoğraflar "Son Silinenler" |
| Alan | Küme, NTFS sıkıştırma, seyrek, hard link | Blok, hard link (inode link sayısı) | **APFS anlık görüntüleri**, klonlar, **temizlenebilir (purgeable)** alan | Uygulama **önbellek kotası**; sistem gerekince önbelleği boşaltır | Temizlenebilir alan; sistem önbelleği kendisi boşaltır |
| Yetki modeli | ACL + UAC + bütünlük düzeyi | Unix izinleri, root, SELinux/AppArmor | **SIP** + **Tam Disk Erişimi (TCC)** | **Uygulama başına UID** + SELinux + FUSE | **Sandbox** + kullanıcı onayı (PhotoKit) |

Ana fikir: Windows'ta "kilitli dosya" sorunu **paylaşım kipi** yüzünden var; Unix ailesinde
`unlink` semantiği bu sorunu ortadan kaldırır. Mobil sistemlerde ise bir "temizleyici" uygulama
başka uygulamaların dosyalarına zaten **erişemez** — temizliği işletim sistemi yapar.

(Şema raporda Şekil olarak verilir.)

---

## 11. Güvenlik tasarımı — "bir şey yanlışlıkla silinebilir mi?"

Katman katman savunma:
1. **Beyaz liste** (`Tarama/BeyazListe.cs:63` `IzinliMi`): yalnız kategori klasörü + desen.
   `Path.GetFullPath` ile normalleştirme, `..` içeren yol **reddedilir**, karşılaştırma
   `OrdinalIgnoreCase` (Türkçe İ/ı tuzağı yok). Programın kendi klasörü ve veri klasörü yasak.
2. **Junction/symlink:** Taramada reparse point klasörlerine girilmez; taşımadan hemen önce yolun
   hiçbir parçasında reparse point olmadığı yeniden denetlenir (`Tarayici.cs:258` `YoldaReparseVar`).
   Test `JunctionIcineGirilmez`: junction'ın arkasındaki dosya listeye gelmedi ve taşınmadı.
3. **Ön denetim** (`TasimaIslemi.cs:120` `OnDenetim`): dosya hâlâ var mı, boyutu/tarihi değişti mi,
   kilitli mi? Değiştiyse **atlanır**.
4. **Yaş filtresi:** son 24 saatte değişenler işaretsiz gelir (şu an kullanılan dosya olabilir).
5. **Onay** (varsayılan düğme Vazgeç) + **kuru çalıştırma** + **geri alınabilir** taşıma.
   "Bu bilgisayar" modunda tarama sonrası **hiçbir dosya işaretli gelmez** (`AnaForm.Temizlik.cs`, `Tara`);
   Demo modunda yalnız `%TEMP%\DiskTemizleyici_Demo` taranır.
6. Bulut yer tutucu dosyalar (OneDrive "yalnız çevrimiçi") atlanır — dokunmak indirmeyi tetikler.

---

## 12. Hocanın sorabileceği sorular ve kısa cevaplar

1. **"Dosya neden silinemiyor, Windows tam olarak ne diyor?"**
   → `ERROR_SHARING_VIOLATION` (32). Başka bir process dosyayı `FILE_SHARE_DELETE` vermeden açmış;
   kernel'de `IoCheckShareAccess` reddediyor. Ekranda bu kodu ve tutan process'i gösteriyorum.

2. **"Linux'ta da böyle mi olur?"**
   → Hayır. Linux'ta `unlink` açık dosyada da başarılı olur; ad dizinden kalkar, veri son handle
   kapanınca serbest kalır. Windows'ta paylaşım kipi bunu engeller.

3. **"Kutuya taşıyınca disk boşalıyor mu?"**
   → Hayır, ölçtüm: 20 MB taşıdım, boş alan 42 KB **azaldı**, kutu 20 MB büyüdü. Taşıma bir
   yeniden adlandırmadır. Kutudan silince 20,97 MB açıldı.

4. **"Yeniden başlatmada silme nasıl çalışıyor, neden yönetici istiyor?"**
   → `MoveFileEx` kaydı `PendingFileRenameOperations`'a yazar, açılışta smss.exe programlar
   açılmadan siler. Kayıt HKLM'de, ACL'i yalnız yöneticiye yazma izni veriyor; standart kullanıcıda
   hata 5 aldım.

5. **"Kayıttaki diğer girdiler ne? Onlara dokundun mu?"**
   → Başka yazılımların (tarayıcı/OneDrive güncellemeleri, yazıcı sürücüsü, Office yazı tipleri) bıraktığı istekler;
   sayı zamanla değişir (15 → 21). Hiçbirine
   dokunmadım; yalnız listeledim ve "başka yazılım" diye işaretledim. Geri al yalnız benim
   girdime uygulanır.

6. **"Sürenin ne kadarı kernel'de?"**
   → 72.453 dosyalık taramada %90,8 ± 1,4. 5 tekrar, ısınma turu hariç, örneklem std. sapması.

6b. **"Demo modunda gösterdin; gerçek bilgisayarda çalışıyor mu?"**
   → Başlıktaki anahtarı **Bu bilgisayar**'a alıp gerçek `%TEMP%` ve önbellekleri tararım. Sayıları
   Windows'un kendi araçlarıyla karşılaştırırım: C: boş alanı Dosya Gezgini'yle, `%TEMP%` dosya sayısı
   PowerShell'le (`Get-ChildItem … -Recurse -File`), kuyruk `reg query` ile, KilitTutucu'nun PID'i
   Görev Yöneticisi'yle. Demo ve gerçek mod **aynı kodu** çalıştırır; fark yalnız taranan klasördür
   (`CalismaModu.Demo`, `AnaForm.Mod.cs`). Dosya değiştiren işlemleri demo klasöründe gösteriyorum, çünkü
   gerçek geçici dosyaları başka programlar açık tutuyor olabilir. İsterseniz şimdi oluşturacağım bir
   deneme dosyasını gerçek `%TEMP%`'ten kutuya taşıyıp Geri Dönüşüm Kutusu'nda gösterebilirim.

6c. **"Ekranda neden C:\Users\… yazmıyor?"**
   → Demo modunda kullanıcı adım ve klasör yollarım gizleniyor (`CalismaModu.Gizle`). Yalnız
   görüntüdür; araç yine gerçek yollarla çalışır. "Bu bilgisayar" modunda gerçek yollar görünür.

7. **"En çok hangi sistem çağrısını yapıyorsun, kernel'de nereye gidiyor?"**
   → FindNextFileW (104.797) → ntdll!NtQueryDirectoryFileEx → NTFS IRP_MJ_DIRECTORY_CONTROL.
   Sonra CreateFileW → NtCreateFile → IRP_MJ_CREATE.

8. **"Dosyanın boyutu ile diskte kapladığı yer neden farklı?"**
   → Küme yuvarlama, MFT içinde duran küçük dosyalar (0 küme), NTFS sıkıştırma, seyrek dosyalar,
   hard link. Demo klasöründe 92,3 MB mantıksal, 25,9 MB gerçek (1 MB = 1.048.576 B).

9. **"Neden registry temizlemiyorsun?"**
   → Kazanç yok (hive küçülmez, arama hızlanmaz), risk büyük, geri alma yok, Microsoft desteklemiyor,
   yönetici ister. Aracım registry'yi yalnız okur.

10. **"Bir saldırgan junction ile seni System32'yi sildirmeye kandırabilir mi?"**
    → Hayır: reparse point klasörlerine girmiyorum, taşımadan hemen önce yolu yeniden denetliyorum,
    ayrıca beyaz liste dışındaki yolu reddediyorum. Bunun testi var (`JunctionIcineGirilmez`).

11. **"Tarama ile taşıma arasında dosya değişirse?"**
    → Boyut ve son değişim zamanı yeniden okunur; değiştiyse "Değişti" durumuyla atlanır. Silindiyse
    "Bulunamadı". Testleri: `TaramadanSonraDegisenDosyaAtlanir`, `TaramadanSonraSilinenDosyaBulunamadiOlur`.

12. **"56 bin dosyada liste nasıl donmuyor?"**
    → `ListView` **VirtualMode**: liste yalnız ekranda görünen satırları ister; 72 bin öğe için 72 bin
    nesne çizilmez. Tarama ayrı bir thread'de (`async` + `CancellationToken`), arayüz donmaz.

13. **"Bu kodu sen mi yazdın?"**
    → Kodu Claude (yapay zekâ) ile yazdım, BENIOKU'da beyan ettim. Her parçayı derledim, 36 testle
    sınadım ve kendi bilgisayarımda çalıştırdım. Ölçüm sayılarını yapay zekâ değil, program üretti.
    (Ardından istenen herhangi bir fonksiyonu §13'teki notlarla anlat.)

---

## 13. Kodu anlatma rehberi (en önemli 5 fonksiyon)

**a) `KilitSondaci.Sina` — "dosya silinebilir mi?"** (`Silme/KilitSondaci.cs:37`)
```
CreateFileW(yol, DELETE, SHARE_ALL, OPEN_EXISTING, OPEN_REPARSE_POINT)
  handle geçerli     → "Silinebilir" (handle using ile hemen kapanır)
  geçersiz → GetLastWin32Error → 32/33 Kilitli · 5 Erişim reddedildi · 2/3 Bulunamadı
```
Anlatırken: "Silmeyi gerçekten denemiyorum, yalnız *silme hakkıyla açabiliyor muyum* diye
soruyorum. Açabiliyorsam kapatıyorum, dosyaya hiçbir şey olmuyor."

**b) `RestartManagerSorgu.Sorgula` — "kim tutuyor?"** (`Kilit/RestartManagerSorgu.cs:56`)
Oturum aç → dosyayı kaydet → listeyi iste (yetmezse büyüt, tekrar iste) → `finally` ile oturumu kapat.

**c) `GeriDonusumKutusu.Tasi` — kutuya taşıma** (`Silme/GeriDonusumKutusu.cs:93`)
STA thread'inde `IFileOperation` oluştur → bayrakları ver (RECYCLEONDELETE, WANTNUKEWARNING…) →
her dosya için `DeleteItem` → `PerformOperations` → dinleyici (`PostDeleteItem`) her dosyanın
sonucunu ve kutudaki yeni yolunu verir → başarısız olanları sondayla yeniden denetle.

**d) `YenidenBaslatmaSilici.Ekle` — yeniden başlatmada sil** (`Kilit/YenidenBaslatmaSilici.cs:31`)
Onay alındıktan sonra `MoveFileExW(yol, null, DELAY_UNTIL_REBOOT)`; başarılıysa yolu kendi
listemize yaz; hata 5 ise nedenini (ACL + Medium token) açıkla.

**e) `AlanAnalizcisi.Siniflandir` — diskte gerçek yer** (`Alan/AlanAnalizcisi.cs:86`)
Seyrek mi → ayrılanı kullan; sıkıştırılmış mı → CompressedFileSize; küçük ve ayrılan < küme →
MFT içi, 0; değilse ayrılan boyut. Saf fonksiyon olduğu için testi kolay (`SiniflandirmaKurallari`).

**Sık sorulan C# terimleri (tek cümle):**
- **P/Invoke (`DllImport`)**: C#'tan Windows'un C fonksiyonlarını çağırma yolu.
- **`SetLastError = true` + `Marshal.GetLastWin32Error()`**: Windows'un hata kodunu kaybetmeden almak.
- **`SafeHandle`**: handle'ı, hata olsa bile mutlaka kapatan sarmalayıcı (sızıntı olmaz).
- **COM / `IFileOperation`**: Windows kabuğunun nesne arayüzü; GUID (CLSID) ile oluşturulur.
- **STA**: COM nesnelerinin tek bir thread'den kullanılmasını isteyen thread modeli.
- **`async` / `CancellationToken`**: uzun işi arka planda yapıp arayüzü dondurmamak / iptal etmek.
