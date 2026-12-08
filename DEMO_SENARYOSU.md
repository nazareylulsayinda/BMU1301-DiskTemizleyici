# Demo Senaryosu (4 dakika, canlı)

17 Aralık 2026 Perşembe 09:15 · Bilgisayar Lab. 2

> **ALTIN KURAL:** `%TEMP%` içinde **gerçek** geçici dosyalar da var (başka programların açık
> dosyaları dahil). Canlı demoda **Taşı'ya basmadan önce mutlaka "Yalnız demo dosyalarını seç"**
> düğmesine basın. "Tümünü seç"e **basmayın**. Taşıma yalnız `%TEMP%\DiskTemizleyici_Demo`
> içindekilere yapılır.

---

## Sunumdan önce (evde / 10 dakika önce)

| # | Yapılacak | Neden |
|---|---|---|
| 1 | **Geri yükleme noktası** oluştur (KIRILMA_TESTI.md §0) | C6 zorunlu; bir şey ters giderse geri dönüş |
| 2 | `dotnet build DiskTemizleyici.sln -c Release` ve `dotnet test` (35/35) | Son kod derleniyor mu |
| 3 | Bilgisayarı **prize** tak, bildirimleri kapat (Odak / Rahatsız etme) | Ölçüm ve görüntü kesilmesin |
| 4 | Ekran ölçeğini %100–125 yap; projektörde yazıların okunduğunu kontrol et | |
| 5 | `cikti\Release\DiskTemizleyici.exe`'yi aç, pencereyi büyüt | |
| 6 | Yedek: `Olcumler\bukum_*.txt`, ekran görüntüleri ve slaytlar açık bir klasörde | Canlı demo bozulursa |

---

## Dakika dakika

### 0:00 – 0:20 · Açılış — kim olarak çalışıyorum? (C3)
- Üst şeritteki kartları göster: **Standart kullanıcı · Medium · Sınırlı (UAC süzgeçli)**,
  C: boş alan, Geri Dönüşüm Kutusu boyutu.
- Söyle: *"Program yönetici istemeden açılıyor (asInvoker). Kalkanlı düğmeler yönetici ister."*

### 0:20 – 0:45 · Demo verisi ve kilit
1. Sol panel → **Demo verisi oluştur** (20 × 1 MB, sıkıştırılmış, seyrek, MFT içi küçük dosyalar,
   hard link, junction).
2. **Kilit tutucuyu başlat** → görünür konsol penceresi açılır, **PID'ini** yazar.
- Söyle: *"Bu program dosyayı FileShare.None ile açık tutuyor — kimseye silme izni vermiyor."*
  Konsolu ekranın bir köşesine çek, **Enter'a basma**.

### 0:45 – 1:15 · Tara → önizle
1. Kategorilerde yalnız **Kullanıcı geçici dosyaları** işaretli olsun; **Kuru çalıştırma** kapalı.
2. **Tara** → birkaç saniyede on binlerce dosya (liste donmaz: VirtualMode + arka plan thread'i).
3. Söyle: *"Son 24 saatte değişen dosyalar listede ama işaretsiz geliyor — kullanılıyor olabilirler."*
4. **Yalnız demo dosyalarını seç** → liste yalnız demo klasörüne süzülür.

### 1:15 – 1:45 · Alan analizi (B4)
- **Alan Analizi** sekmesi → **Demo klasörünü analiz et (dosya dosya)**.
- Göster: küçük dosyalar **diskte 0** (MFT içinde), seyrek 64 MB → **0**, sıkıştırılmış günlük ≈ 1/8,
  "küme + 1 bayt" → 2 küme, hard link sayısı 2.
- Söyle: *"Dosya boyutlarını toplamak 92,3 MB diyor; gerçekte 25,9 MB yer kaplıyor (ekrandaki değerler biraz farklı olabilir)."*

### 1:45 – 2:30 · Taşı → onay → sonuç
1. **Temizlik** sekmesi → **Taşı → Geri Dönüşüm Kutusu**.
2. Onay metnini oku: *"X dosya, Y MB Geri Dönüşüm Kutusu'na taşınacak. Onaylıyor musunuz?"* →
   (varsayılan düğme Vazgeç) → **Onayla**.
3. Sonuç ekranı: **Taşınan** ↔ **Diskte gerçekten açılan** (≈ 0 ya da biraz eksi) ↔ **Kutu artışı**.
   Söyle: *"Taşımak bir yeniden adlandırma; yer açmıyor. Ölçümde 20 MB taşıdım, boş alan 42 KB azaldı."*
4. (Vakit varsa) **"…kutudan KALICI sil ve ölç"** → ayrı onay → boş alan artışı görünür.
5. 1 dosya kilitli kaldı: *"Kilitli Dosyalar sekmesinde göstereyim mi?"* → **Evet**.

### 2:30 – 3:15 · Kilitli dosya (B1, B2, B3)
1. `kilitli_demo.tmp` satırı: **hata 32 (paylaşım ihlali)**, tutan process **KilitTutucu**, PID —
   konsoldaki PID ile **aynı** olduğunu göster (B1 + B2, Restart Manager).
2. **Yeniden başlatmada sil** → kalıcı silme onay metni → **ERROR_ACCESS_DENIED (5)** ve açıklaması:
   *"HKLM'ye yazar, ACL yalnız yöneticiye izin verir; ben Medium token'la çalışıyorum."* (B3 + C3)
3. KilitTutucu konsolunda **Enter** → kapanır. **Kapatınca tekrar dene** → onay → dosya **Taşındı** (kutudaki yolu yazar).

### 3:15 – 3:40 · Yeniden başlatma kuyruğu (B3)
- **Yeniden Başlatma Kuyruğu** sekmesi → 15 girdi (Edge, Chrome, Copilot, OneDrive).
- Söyle: *"Bunlar başka yazılımların. Hiçbirine dokunmuyorum, yalnız listeliyorum. Geri al yalnız
  bu aracın eklediği girdide çalışır."* `*1`/`*2` önekini sorarlarsa: *"Belgelenmemiş, yorumlamıyorum."*

### 3:40 – 4:00 · Ölçümler (C1, C2) ve kapanış
- **Ölçümler** sekmesi: son işlemin kernel/user süresi, **kernel payı**, bağlam değişimi, en sık API'ler
  ve **kernel'e giden yolları**.
- Kapanış cümlesi: *"72 bin dosyalık taramada sürenin %91'i kernel'de. Registry'ye dokunmuyorum;
  nedenini Hakkında sekmesinde ve raporda açıkladım."*

---

## Bir şey ters giderse

| Sorun | Yapılacak |
|---|---|
| KilitTutucu açılmadı | `cikti\Release\KilitTutucu.exe`'yi elle çift tıkla |
| Kilitli dosya listede yok | **Kilitli Dosyalar** → **Taranan dosyalarda kilit ara** |
| Tarama çok uzun | **İptal** → "İPTAL EDİLDİ — o ana kadar bulunanlar listede" (bu da bir kırılma kartı) |
| Program çöktü / donuyor | Slayttaki ekran görüntüleri + `Olcumler\bukum_*.txt` ile anlat; `%LOCALAPPDATA%\DiskTemizleyici\log.txt`'i göster |
| UAC penceresi çıktı | "Hayır" de → program `ERROR_CANCELLED (1223)` der ve standart devam eder |

## Komut satırı yedeği (30 saniye)

```powershell
.\cikti\Release\DiskTemizleyici.exe --bukum | Out-Host
```

B1 (hata 32), B2 (PID eşleşti), B3 (hata 5 + 15 girdi), B4 tablosu ve B5 notu tek ekranda çıkar.
