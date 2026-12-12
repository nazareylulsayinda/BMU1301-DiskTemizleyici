# Sunum ve Demo Senaryosu (4 dakika: 6 slayt + canlı demo)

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
| 1 | **Geri yükleme noktası** — 11.12.2026'da oluşturuldu ("BMU1301 sunum öncesi"); sunum sabahı `Get-ComputerRestorePoint` ile var olduğunu gör | C6 zorunlu; bir şey ters giderse geri dönüş |
| 2 | `dotnet build DiskTemizleyici.sln -c Release` ve `dotnet test` (36/36) | Son kod derleniyor mu |
| 3 | Bilgisayarı **prize** tak, bildirimleri kapat (Odak / Rahatsız etme) | Ölçüm ve görüntü kesilmesin |
| 4 | Ekran ölçeğini %100–125 yap; projektörde yazıların okunduğunu kontrol et. Gerekirse sağ üstteki ay/güneş düğmesiyle açık temaya geç | Projektörde açık tema daha iyi okunur |
| 5 | `cikti\Release\DiskTemizleyici.exe`'yi aç; anahtarı **Bu bilgisayar**'a al | Parça A ile başlanır |
| 6 | Arka planda açık kalsın: **Dosya Gezgini** (Bu bilgisayar), **Görev Yöneticisi** (Ayrıntılar sekmesi), bir **PowerShell** penceresi | Windows'la doğrulama için |
| 7 | Yedek: `Olcumler\bukum_*.txt`, ekran görüntüleri ve slaytlar açık bir klasörde | Canlı demo bozulursa |

---

## Dakika dakika (toplam 4:00 — sonra 3 dk kırılma testi ve sorular)

Sunum **6 slayt** ve yaklaşık **2 dk 15 sn** sürer; kalan **1 dk 45 sn** canlı demodur.
Slaytlardaki konuşmacı notlarının başında süreleri yazar. Notları okumayın, kendi cümlenizle söyleyin.

### 0:00 – 2:20 · Slaytlar (PowerPoint, sunum modu)
| Slayt | Süre | Tek cümlelik mesaj |
|---|---|---|
| 1 · Kapak | 20 sn | Kim olduğum; araç bulur, sorar, kutuya taşır, kilidi kimin tuttuğunu söyler |
| 2 · Nasıl çalışır · güvenlik | 25 sn | Tara → İncele → Onayla → Kutuya taşı; beyaz liste, yönetici yok, registry yok |
| 3 · Büküm B1–B3 | 25 sn | Hata 32 → tutan program (PID eşleşir) → yeniden başlatmada sil standart kullanıcıda hata 5 |
| 4 · Kanıt: Bu bilgisayar | 25 sn | Araç 73.258, Windows robocopy 73.262 dosya; fark %0,01 |
| 5 · En önemli ölçüm | 25 sn | 72 bin dosyada CPU süresinin %90,8'i kernel'de; Win32 → ntdll → syscall → NTFS |
| 6 · Bulgular + demo | 20 sn | Kutu yer açmaz, boyut ≠ alan, kilit Windows'a özgü → **Alt+Tab** ile uygulamaya geç |

### 2:20 – 2:50 · Bu bilgisayar (gerçek, yalnız okur)
1. Uygulama **Genel bakış**'ta, anahtar **Bu bilgisayar**'da. Sol alt: **Standart kullanıcı · Medium** (C3).
2. **Temizlik** → **Tara**. On binlerce dosya gelir, hiçbiri işaretli değildir.
   Söyle: *"Gerçek bilgisayarda araç kendiliğinden hiçbir şey seçmez."*
3. Önceden açık PowerShell'de (proje klasöründe, komut yazılı hazır dursun) Windows karşılaştırmasını çalıştır (≈ 15 sn):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Dogrula-BuBilgisayar.ps1
   ```
   Betik aynı klasörleri hem araçla hem Windows'un **robocopy /L** (yalnız listeler) komutuyla sayar ve kategori kategori
   yan yana gösterir. 09.12.2026 provası: araç 73.258, Windows 73.262 dosya (fark %0,01; boyutlar bayt bayt aynı) —
   `Olcumler/dogrulama_bu_bilgisayar_20261209.txt`. Söyle: *"Sayıyı ben değil, Windows'un kendi aracı doğruluyor."*

### 2:50 – 3:10 · Demo moduna geç
1. Anahtarı **Demo**'ya al. Söyle: *"Dosya değiştiren her şeyi aracın kendi deneme dosyalarıyla yapıyorum."*
2. **Demo verisi oluştur** → **Kilit tutucuyu başlat** (konsol açılır, PID yazar; **Enter'a basma**) → **Tara**.

### 3:10 – 3:35 · Taşı → onay → yer açılmadı (B4)
1. **Geri Dönüşüm Kutusu'na taşı** → onay metnini göster → **Onayla**.
2. Sonuç: **Taşınan** ≈ 20 MB, **Diskte açılan** ≈ 0. Söyle: *"Taşımak yeniden adlandırmadır, yer açmaz."*
3. "1 dosya kilitli" sorusuna **Evet**.

### 3:35 – 4:00 · Kilitli dosya (B1, B2, B3)
1. `kilitli_demo.tmp`: **hata 32**, tutan process **KilitTutucu**, PID → Görev Yöneticisi'nde **aynı PID** (B1 + B2).
2. **Yeniden başlatmada sil** → onay → **hata 5 (erişim reddedildi)**: *"Kayıt HKLM'de, standart kullanıcı yazamaz."* (B3 + C3)
3. Bitiş cümlesi: *"Teşekkürler; sorularınızı ve kırılma testini bekliyorum."*

### Soru / kırılma testi sırasında gösterilebilecek yedekler (sırası önemli değil)
| Hoca sorarsa | Göster |
|---|---|
| "Kilidi bırakınca ne olur?" | KilitTutucu'da **Enter** → **Kapatınca tekrar dene** → dosya **Taşındı** |
| "Kutudan silince yer açılıyor mu?" | Temizlik → **Bu aracın taşıdığı … dosyayı kutudan KALICI sil ve ölç** → boş alan artar |
| "Boyut ile kaplanan alan farkı?" | **Alan analizi** → **Demo klasörü**: MFT içi dosyalar 0, seyrek 64 MB → 0, sıkıştırma, hard link 2 |
| "Kernel süresini nereden ölçüyorsun?" | **Ölçümler** sayfası: kernel/user, bağlam değişimi, en sık API'ler ve kernel yolları |
| "Kuyruk gerçekten kayıt defteri mi?" | Yeniden başlatma kuyruğu sayfası (başka yazılımların girdileri) ve `reg query "HKLM\SYSTEM\CurrentControlSet\Control\Session Manager" /v PendingFileRenameOperations` |
| "C: boş alanı doğru mu?" | Dosya Gezgini → Bu bilgisayar; Genel bakış'taki kartla karşılaştır |
| "Gerçek bilgisayarda taşı" | *(İsteğe bağlı, kararı sizin)* `Set-Content "$env:TEMP\hoca_testi.txt" "deneme"` → Bu bilgisayar modunda Tara → aramaya `hoca_testi` → yalnız o satırı işaretle → taşı → Geri Dönüşüm Kutusu'ndan **Geri yükle** |

## Bir şey ters giderse

| Sorun | Yapılacak |
|---|---|
| Anahtar değişmiyor ("Tarama sürüyor") | Önce **Durdur**'a bas ya da taramanın bitmesini bekle; tarama sürerken mod değiştirilmez |
| KilitTutucu açılmadı | `cikti\Release\KilitTutucu.exe`'yi elle çift tıkla |
| Kilitli dosya listede yok | **Kilitli dosyalar** → **Taranan dosyalarda kilit ara** |
| Tarama çok uzun | **Durdur** → o ana kadar bulunanlar listede kalır (bu da bir kırılma kartı) |
| Program çöktü / donuyor | Slayttaki ekran görüntüleri + `Olcumler\bukum_*.txt` ile anlat; `%LOCALAPPDATA%\DiskTemizleyici\log.txt`'i göster |
| UAC penceresi çıktı | "Hayır" de → program `ERROR_CANCELLED (1223)` der ve standart devam eder |
| Hoca "gerçek bilgisayarda taşı" derse | Yedekler tablosundaki `hoca_testi.txt` adımı: yalnız o dosya, Geri Dönüşüm Kutusu'ndan geri yüklenebilir |

## Komut satırı yedeği (30 saniye)

```powershell
.\cikti\Release\DiskTemizleyici.exe --bukum | Out-Host
```

B1 (hata 32), B2 (PID eşleşti), B3 (hata 5 + kuyruktaki girdiler), B4 tablosu ve B5 notu tek ekranda çıkar.
