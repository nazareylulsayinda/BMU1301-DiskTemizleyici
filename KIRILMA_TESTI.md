# Kırılma Testi (C6)

Hoca sunumda programı "bozmaya" çalışabilir. Bu belge her senaryoda **beklenen davranışı**,
**nasıl gösterileceğini** ve **şu ana kadar nasıl doğrulandığını** dürüstçe listeler.

Durum sütunu:
- ✅ **Otomatik test** — `dotnet test` ile her derlemede sınanıyor (36/36 geçti, 09.12.2026).
- ✅ **Gerçek çalıştırma** — bu bilgisayarda program çalıştırılarak görüldü (çıktı `Olcumler/`).
- ☐ **Prova bekliyor** — elle provadan geçirilecek; geçince kutuyu işaretle ve tarih yaz.

---

## 0. Sunumdan önce: sistem geri yükleme noktası

**Arayüzle (önerilen):**
1. Başlat → **"Geri yükleme noktası oluştur"** yazın → açılan *Sistem Özellikleri › Sistem Koruması*.
2. **C:** sürücüsünde koruma "Kapalı" ise: C: seç → **Yapılandır** → *Sistem korumasını aç* →
   kullanım %3–5 → Tamam.
3. **Oluştur…** → ad: `BMU1301 sunum öncesi` → Oluştur → "başarıyla oluşturuldu" mesajı.
4. Ekran görüntüsü al (C6 kanıtı).

**PowerShell ile (yönetici PowerShell):**

```powershell
Checkpoint-Computer -Description "BMU1301 sunum öncesi" -RestorePointType MODIFY_SETTINGS
```

```powershell
Get-ComputerRestorePoint | Select-Object -Last 3
```

Not: Windows varsayılan olarak 24 saatte bir yeni nokta oluşturur; daha önce oluşturulduysa komut
uyarı verip yeni nokta oluşturmayabilir — o zaman arayüz yolunu kullanın.
**Geri dönmek gerekirse:** `rstrui.exe` → noktayı seç → İleri → Son (yeniden başlatır).

| Durum | ☐ Prova bekliyor (öğrenci yapacak) |
|---|---|

---

## Kart 1 — Tutan process öldürülür

| | |
|---|---|
| **Tetikle** | Anahtar **Demo**'da → KilitTutucu'yu başlat → Tara → Geri Dönüşüm Kutusu'na taşı (kilitli dosya "Kilitli" kalır) → **Kilitli dosyalar** sayfasında tutan process görünür → KilitTutucu'yu **Görev Yöneticisi'nden** "Görevi sonlandır" ile öldür (programım öldürmez). |
| **Beklenen** | **Kilitlileri yeniden sorgula** → tutan process listesi boşalır, durum "Bekliyor" olur. **Kapatınca tekrar dene** → onay → dosya kutuya taşınır. Program çökmez; Restart Manager artık yaşamayan PID'i göstermez. |
| **Neden sağlam** | Her sorgu için **ayrı** Restart Manager oturumu açılıyor (`RestartManagerSorgu.cs:56`), eski PID saklanmıyor; exe yolu bulunamazsa boş geçiliyor. Taşımadan önce sonda yeniden çalışıyor (`TasimaIslemi.OnDenetim`). |
| **Durum** | ✅ Gerçek çalıştırma: B1/B2 (`--bukum`), Enter ile kapatıp taşıma (arayüz). ✅ **09.12.2026 arayüz provası** (`Olcumler/kirilma_provasi_20261209.txt`): process yaşarken "tekrar dene" → "Hâlâ kilitli (32)"; KilitTutucu dışarıdan `TerminateProcess` ile öldürüldü (Görev Yöneticisi'ndeki "Görevi sonlandır" ile aynı çağrı) → "tekrar dene" → onay → dosya kutuya taşındı; program çökmedi. Sunumda öldürme işini **Görev Yöneticisi'nden elle** yapın. |

## Kart 2 — Yetkisiz kalınır (yönetici değil)

| | |
|---|---|
| **Tetikle** | Standart kullanıcıyla: (a) kalkanlı kategoriler (`C:\Windows\Temp`, WER sistem, CBS günlükleri) işaretli tara; (b) **Yeniden başlatmada sil**; (c) Kuyrukta **geri al**. |
| **Beklenen** | (a) Erişilemeyen klasör sayılır ("erişimsiz klasör N"), tarama sürer, çökmez. (b) **ERROR_ACCESS_DENIED (5)** + açıklama (HKLM ACL, Medium token, UAC). Kayda hiçbir şey yazılmaz. (c) Aynı. |
| **Yönetici ile karşılaştırma** | **Yönetici olarak yeniden başlat** → UAC "Evet" → başlıkta **High** · Tam. (b) başarılı → kuyrukta "bu araç" girdisi → **geri al** → girdi silinir, diğer 15 girdi aynen kalır. UAC'de "Hayır" → `ERROR_CANCELLED (1223)` mesajı, program standart devam eder. |
| **Durum** | ✅ Gerçek çalıştırma: (b) hata 5, kuyruk 15 → 15 (`Olcumler/bukum_20261208_163628.txt`). ✅ Otomatik test `StandartKullanicidaMoveFileExErisimReddedilirYoneticideKuyrugaGirer`. ☐ **Yönetici ile ekle + geri al provası bekliyor** (yalnız demo dosyasıyla; ekledikten sonra hemen geri al ki yeniden başlatmada bir şey silinmesin). |

## Kart 3 — Dosya tarama ile taşıma arasında değişir ya da silinir

| | |
|---|---|
| **Tetikle** | Anahtar **Demo**'da → **Tara** (40 demo dosyası işaretli gelir) → (taşımadan önce) PowerShell'de aşağıdaki iki komut → **Geri Dönüşüm Kutusu'na taşı**. |
| **Beklenen** | `demo_05.tmp` → durum **Değişti** (boyut/tarih farklı), taşınmaz. `demo_06.tmp` → **Bulunamadı**. Diğerleri taşınır. Program çökmez. |
| **Neden sağlam** | `TasimaIslemi.OnDenetim` (satır 120) taşımadan hemen önce boyut + son değişim zamanını yeniden okur. |
| **Durum** | ✅ Otomatik test `TaramadanSonraDegisenDosyaAtlanir`, `TaramadanSonraSilinenDosyaBulunamadiOlur`, `TasimadaAtlananDosyalarinIsaretiKalkar`. ✅ **09.12.2026 arayüz provası** (`Olcumler/kirilma_provasi_20261209.txt`): taramadan sonra `demo_01.tmp` değiştirildi, `demo_02.tmp` silindi → "Değişti" ve "Bulunamadı", ikisi de taşınmadı, kalan 37 dosya taşındı. Provada bulunan hata düzeltildi: atlanan dosyaların onay kutusu işaretli kalıyordu; artık işaret kalkar. |

```powershell
Add-Content "$env:TEMP\DiskTemizleyici_Demo\demo_05.tmp" "degisti"
```

```powershell
Remove-Item "$env:TEMP\DiskTemizleyici_Demo\demo_06.tmp"
```

## Kart 4 — Geri Dönüşüm Kutusu dolu / dosya kutuya sığmıyor

| | |
|---|---|
| **Tetikle** | Masaüstünde Geri Dönüşüm Kutusu → sağ tık → **Özellikler** → C: → *Özel boyut* = **1** MB → Tamam. Sonra KilitTutucu kapalıyken `kilitli_demo.tmp` (5 MB) dahil demo dosyalarını taşı. |
| **Beklenen** | `FOF_WANTNUKEWARNING` sayesinde Windows dosyayı **sessizce kalıcı silmez**; "kutu için çok büyük, kalıcı silinsin mi?" diye sorar. **Hayır** → dosya yerinde kalır, program onu "taşınamadı" olarak gösterir. |
| **Neden önemli** | Bu bayrak olmasaydı `FOF_NOCONFIRMATION` ile dosya hiç sorulmadan **kalıcı** silinebilirdi — "geri alınabilir" sözü bozulurdu. |
| **SONRA** | Kutu boyutunu **eski değerine geri al** (önce ekran görüntüsünü al ki eski değeri bil). |
| **Durum** | ☐ **Prova bekliyor — henüz denenmedi.** Bayrak kodda var (`Native/ShellComArayuzleri.cs`, `FileOpBayraklari.Hepsi`); Windows'un göstereceği pencerenin tam metni provada görülecek. |

## Kart 5 — Tarama yarıda iptal edilir

| | |
|---|---|
| **Tetikle** | Anahtar **Bu bilgisayar**'da (yalnız okur), bütün kategoriler işaretli → **Tara** → 1 saniye sonra **Durdur**. |
| **Beklenen** | "Durduruldu — o ana kadar bulunanlar listede." Bulunanlar listede kalır, ölçüm yine yazılır, program donmaz; tekrar Tara çalışır. Açık handle kalmaz (`SafeFindHandle` iptalde de `FindClose` çağırır). |
| **Durum** | ✅ Otomatik test `TaramaIptalEdilinceBulunanlarKorunur`. ✅ **09.12.2026 arayüz provası** (`Olcumler/kirilma_provasi_20261209.txt`): Bu bilgisayar modunda tarama başladıktan ~0,7 sn sonra Durdur → "Durduruldu — o ana kadar bulunanlar listede" (22.392 dosya), hiçbiri işaretli değil, Tara yeniden kullanılabilir. |

## Kart 6 — Disk dolu

| | |
|---|---|
| **Nasıl davranır** | **Tarama** salt okumadır; disk dolu olsa da çalışır. **Kutuya taşıma** aynı birimde yeniden adlandırmadır, veri kopyalanmaz; yalnız küçük `$I` kaydı yazılır — o da yazılamazsa Windows işlemi başarısız sayar, dosya **yerinde kalır** (veri kaybı yok). **Ölçüm dışa aktarma** yazılamazsa: *"Disk dolu (ERROR_DISK_FULL). Ölçüm dosyası yazılamadı; hiçbir dosyanız etkilenmedi."* uyarısı (`AnaForm.Olcum.cs`, `OlcumleriDisaAktar`). **Günlük** yazılamazsa sessizce geçilir (`Gunlukci.Yaz` try/catch), program durmaz. Beklenmeyen her hata genel yakalayıcıda mesaj + günlük (`Program.cs`). |
| **Gösterme** | C: sürücüsünü gerçekten doldurmak **riskli** olduğu için yapılmaz. Sunumda kod gösterilerek anlatılır. (İsteğe bağlı güvenli prova: dolu bir USB belleği ölçüm klasörü yapmak için `--cikti E:\` ile komut satırından ölçüm yazmayı denemek → hata mesajı.) |
| **Durum** | ☐ **Canlı denenmedi** (bilerek). Kod incelemesi ile anlatılacak. |

---

## Ek kartlar (hoca sorarsa)

| Senaryo | Beklenen | Durum |
|---|---|---|
| Junction ile beyaz liste dışına kaçma | Junction içine girilmez; taşımadan önce yol yeniden denetlenir | ✅ Test `JunctionIcineGirilmez` |
| `..\..\Windows\win.ini` gibi yol | "Üst klasöre kaçış (..)" diye reddedilir | ✅ Test `UstKlasorKacisiReddedilir` |
| Beyaz liste dışı yol (System32, Belgeler) | Reddedilir | ✅ Test `BeyazListeDisindakiYolReddedilir` |
| Programın kendi klasörü | Reddedilir | ✅ Test `ProgramKendiKlasorunuReddeder` |
| Kuru çalıştırma | Her şey hesaplanır, hiçbir dosya taşınmaz | ✅ Test `KuruCalistirmadaHicbirDosyaTasinmaz` |
| Son 24 saatte değişen dosya | Listede, işaretsiz | ✅ Test `YasFiltresiYeniDosyalariIsaretsizGetirir` |
| Kilitli dosyayı kutuya taşıma | Taşınmaz, gerçek neden 32 gösterilir | ✅ Test `KilitliDosyaKutuyaTasinmazVeGercekNedenBulunur` |
| "Kutudan kalıcı sil" kutunun geri kalanına dokunur mu? | Hayır; yalnız `$Recycle.Bin` altındaki bizim `$R` yolları | ✅ Test `KutuYoluDisindakiDosyaKaliciSilinmez` |
| Bozuk/boş `PendingFileRenameOperations` verisi | Çözümleyici çökmez | ✅ Test `KuyrukSonlandiricisizVeBosVeriBozulmaz` |
| 72 bin dosyada arayüz | Donmaz (VirtualMode + arka plan) | ✅ Gerçek çalıştırma (72.435 dosya listelendi) |

---

## Prova kontrol listesi (sunumdan önce doldur)

| Kart | Prova tarihi | Sonuç / not |
|---|---|---|
| 0 Geri yükleme noktası | | |
| 1 Process öldürülür | 09.12.2026 | Geçti (arayüz; öldürme TerminateProcess ile). Sunumda Görev Yöneticisi'yle bir kez elle dene. |
| 2 Yetkisiz / yönetici | | |
| 3 Değişti / silindi | 09.12.2026 | Geçti (arayüz); işaret tutarsızlığı bulundu ve düzeltildi |
| 4 Kutu dolu | | |
| 5 İptal | 09.12.2026 | Geçti (arayüz, Bu bilgisayar modu, yalnız okuma) |
| 6 Disk dolu (anlatım) | | |
