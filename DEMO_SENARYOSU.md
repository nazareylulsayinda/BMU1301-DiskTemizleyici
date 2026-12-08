# Demo Senaryosu (4 dakika, canlı)

17 Aralık 2026 Perşembe 09:15 · Bilgisayar Lab. 2

Sunum **iki parçalıdır** ve bunun için başlık çubuğunda **[ Demo | Bu bilgisayar ]** anahtarı vardır:

| Parça | Mod | Ne gösterir | Dosyaya dokunur mu? |
|---|---|---|---|
| A | **Bu bilgisayar** | Aracın gerçek bilgisayarda çalıştığını: gerçek `%TEMP%` ve tarayıcı önbellekleri, gerçek kuyruk. Sayılar **Windows'un kendi araçlarıyla** karşılaştırılır. | Hayır, yalnız okur. Bu modda dosyalar **işaretsiz** gelir. |
| B | **Demo** | Taşıma, kilit, Restart Manager, alan analizi. Bunlar yalnız `%TEMP%\DiskTemizleyici_Demo` içinde, aracın kendi ürettiği deneme dosyalarıyla yapılır. | Yalnız demo klasörü |

> **ALTIN KURAL:** Taşıma (Geri Dönüşüm Kutusu'na) **yalnız Demo modunda** yapılır. "Bu bilgisayar"
> modunda "Tümünü işaretle"ye **basılmaz**. Tek istisna Parça A'daki isteğe bağlı adımdır: orada
> yalnız sunum sırasında **benim oluşturduğum** tek bir deneme dosyası taşınır.
>
> Demo modunda ekranda kullanıcı adı ve klasör yolları gizlidir (`C:\Users\…` yerine `%TEMP%`,
> `%USERPROFILE%` yazar). Bu yalnız görüntüdür: araç yine gerçek yollarla çalışır.

---

## Sunumdan önce (evde / 10 dakika önce)

| # | Yapılacak | Neden |
|---|---|---|
| 1 | **Geri yükleme noktası** oluştur (KIRILMA_TESTI.md §0) | C6 zorunlu; bir şey ters giderse geri dönüş |
| 2 | `dotnet build DiskTemizleyici.sln -c Release` ve `dotnet test` (35/35) | Son kod derleniyor mu |
| 3 | Bilgisayarı **prize** tak, bildirimleri kapat (Odak / Rahatsız etme) | Ölçüm ve görüntü kesilmesin |
| 4 | Ekran ölçeğini %100–125 yap; projektörde yazıların okunduğunu kontrol et. Gerekirse sağ üstteki ay/güneş düğmesiyle açık temaya geç | Projektörde açık tema daha iyi okunur |
| 5 | `cikti\Release\DiskTemizleyici.exe`'yi aç; anahtarı **Bu bilgisayar**'a al | Parça A ile başlanır |
| 6 | Arka planda açık kalsın: **Dosya Gezgini** (Bu bilgisayar), **Görev Yöneticisi** (Ayrıntılar sekmesi), bir **PowerShell** penceresi | Windows'la doğrulama için |
| 7 | Yedek: `Olcumler\bukum_*.txt`, ekran görüntüleri ve slaytlar açık bir klasörde | Canlı demo bozulursa |

---

## Dakika dakika

### 0:00 – 0:20 · Açılış — kim olarak çalışıyorum? (C3)
- **Genel bakış** sayfası: sol altta **Standart kullanıcı · Medium (Orta) · Sınırlı**; üstte C: boş alan,
  Geri Dönüşüm Kutusu, yeniden başlatma kuyruğu.
- Söyle: *"Program yönetici istemeden açılıyor (asInvoker). Kalkanlı düğmeler yönetici ister."*

### 0:20 – 1:10 · Parça A — gerçek bilgisayar, yalnız okuma
1. Anahtar **Bu bilgisayar**'da (yeşil not: *"Tarama yalnız okur; hiçbir dosya onaysız taşınmaz"*).
2. **Temizlik** → **Tara**. Birkaç saniyede on binlerce dosya gelir (liste donmaz: VirtualMode + arka
   plan thread'i). Hiçbir dosya işaretli değildir: *"Gerçek bilgisayarda araç kendiliğinden hiçbir şey seçmez."*
3. **Windows'la karşılaştır** (birini ya da ikisini göster):
   - Dosya Gezgini → C: boş alanı = Genel bakış'taki **C: boş alan** kartı.
   - PowerShell'de `%TEMP%`'teki dosya sayısı ≈ "Kullanıcı geçici dosyaları" satırındaki sayı:
     ```powershell
     (Get-ChildItem $env:TEMP -Recurse -File -Force -ErrorAction SilentlyContinue).Count
     ```
     (08.12.2026 provasında: araç 57.564, PowerShell 57.653. Küçük fark beklenir: araç junction
     arkasına girmez, bulut yer tutucu dosyaları ve kendi demo klasörünü saymaz, `%TEMP%` de sürekli değişir.)
   - **Yeniden başlatma kuyruğu** sayfası (15 girdi) = kayıt defterinin kendisi:
     ```powershell
     reg query "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager" /v PendingFileRenameOperations
     ```
     Söyle: *"Bunlar başka yazılımların (Edge, Chrome, Copilot, OneDrive). Hiçbirine dokunmuyorum, yalnız listeliyorum."*
4. *(İsteğe bağlı, hoca isterse — 30 sn)* Canlı dosya testi: PowerShell'de hocanın söylediği adla bir dosya oluştur:
   ```powershell
   Set-Content "$env:TEMP\hoca_testi.txt" "deneme"
   ```
   Araçta **Tara** → arama kutusuna `hoca_testi` yaz → yalnız o satırı işaretle → **Geri Dönüşüm Kutusu'na taşı**
   → onay → Masaüstündeki **Geri Dönüşüm Kutusu**'nu aç: dosya oradadır, **Geri yükle** ile geri alınır.

### 1:10 – 1:30 · Parça B'ye geçiş — Demo modu
1. Anahtarı **Demo**'ya al (mor not). Söyle: *"Bundan sonrasında dosya değiştiren her işlemi aracın kendi
   ürettiği deneme dosyalarıyla yapıyorum."*
2. **Temizlik** → **Demo verisi oluştur** (20 × 1 MB, sıkıştırılmış, seyrek, MFT içi küçük dosyalar,
   hard link, junction).
3. **Kilit tutucuyu başlat** → görünür konsol penceresi açılır, **PID'ini** yazar.
   Söyle: *"Bu program dosyayı FileShare.None ile açık tutuyor, kimseye silme izni vermiyor."*
   Konsolu ekranın bir köşesine çek, **Enter'a basma**.
4. **Tara** → yalnız demo klasörü taranır, 40 dosyanın hepsi işaretli gelir.

### 1:30 – 1:50 · Alan analizi (B4)
- **Alan analizi** → **Demo klasörü (dosya dosya)**.
- Göster: küçük dosyalar **diskte 0** (MFT içinde), seyrek 64 MB → **0**, sıkıştırılmış günlük çok daha küçük,
  "küme + 1 bayt" → 2 küme, hard link sayısı 2.
- Söyle: *"Dosya boyutlarını toplamak 92,3 MB diyor; gerçekte 25,9 MB yer kaplıyor (ekrandaki değerler biraz farklı olabilir)."*

### 1:50 – 2:35 · Taşı → onay → sonuç
1. **Temizlik** → **Geri Dönüşüm Kutusu'na taşı**.
2. Onay metnini oku: *"X dosya, Y MB Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?"* →
   (varsayılan düğme Vazgeç) → **Onayla**.
3. Sonuç ekranı: **Taşınan** ↔ **Diskte gerçekten açılan** (≈ 0 ya da biraz eksi) ↔ **Kutu artışı**.
   Söyle: *"Taşımak bir yeniden adlandırma; yer açmıyor. Ölçümde 20 MB taşıdım, boş alan 42 KB azaldı."*
4. (Vakit varsa) **"Bu aracın taşıdığı … dosyayı kutudan KALICI sil ve ölç"** → ayrı onay → boş alan artışı görünür.
5. 1 dosya kilitli kaldı: *"Kilitli Dosyalar sayfasında göstereyim mi?"* → **Evet**.

### 2:35 – 3:20 · Kilitli dosya (B1, B2, B3)
1. `kilitli_demo.tmp` satırı: **hata 32 (paylaşım ihlali)**, tutan process **KilitTutucu**, PID.
   Görev Yöneticisi → Ayrıntılar → **KilitTutucu.exe**'nin PID'i **aynı** (B1 + B2, Restart Manager).
2. **Yeniden başlatmada sil** → kalıcı silme onay metni → **ERROR_ACCESS_DENIED (5)** ve açıklaması:
   *"HKLM'ye yazar, ACL yalnız yöneticiye izin verir; ben Medium token'la çalışıyorum."* (B3 + C3)
3. KilitTutucu konsolunda **Enter** → kapanır. **Kapatınca tekrar dene** → onay → dosya **Taşındı** (kutudaki yolu yazar).

### 3:20 – 4:00 · Ölçümler (C1, C2) ve kapanış
- **Ölçümler** sayfası: son işlemin kernel/user süresi, **kernel payı**, bağlam değişimi, en sık API'ler
  ve **kernel'e giden yolları**.
- Kapanış cümlesi: *"Gerçek bilgisayarda 72 bin dosyalık taramada CPU süresinin yaklaşık %90'ı kernel'de (5 tekrar, raporda Tablo 1).
  Dosya değiştiren her şeyi demo klasöründe gösterdim. Registry'ye dokunmuyorum; nedenini Hakkında
  sayfasında ve raporda açıkladım."*

---

## Bir şey ters giderse

| Sorun | Yapılacak |
|---|---|
| Anahtar değişmiyor ("Tarama sürüyor") | Önce **Durdur**'a bas ya da taramanın bitmesini bekle; tarama sürerken mod değiştirilmez |
| KilitTutucu açılmadı | `cikti\Release\KilitTutucu.exe`'yi elle çift tıkla |
| Kilitli dosya listede yok | **Kilitli dosyalar** → **Taranan dosyalarda kilit ara** |
| Tarama çok uzun | **Durdur** → o ana kadar bulunanlar listede kalır (bu da bir kırılma kartı) |
| Program çöktü / donuyor | Slayttaki ekran görüntüleri + `Olcumler\bukum_*.txt` ile anlat; `%LOCALAPPDATA%\DiskTemizleyici\log.txt`'i göster |
| UAC penceresi çıktı | "Hayır" de → program `ERROR_CANCELLED (1223)` der ve standart devam eder |
| Hoca "gerçek bilgisayarda taşı" derse | Parça A'daki `hoca_testi.txt` adımı: yalnız o dosya, Geri Dönüşüm Kutusu'ndan geri yüklenebilir |

## Komut satırı yedeği (30 saniye)

```powershell
.\cikti\Release\DiskTemizleyici.exe --bukum | Out-Host
```

B1 (hata 32), B2 (PID eşleşti), B3 (hata 5 + 15 girdi), B4 tablosu ve B5 notu tek ekranda çıkar.
