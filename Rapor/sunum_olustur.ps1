# Sunumu PowerPoint ile üretir (COM). 6 slayt, 16:9, konuşmacı notları Türkçe.
# Sayılar Olcumler\ klasöründeki CSV'lerden alınmıştır (rapordaki Tablo 1 ile aynı).
param([string]$Cikti = "C:\BMU1301\Sunum\BMU1301_[Öğrenci No]_DiskTemizleyici_Sunum.pptx")
$G = "C:\BMU1301\Rapor\gorseller"
New-Item -ItemType Directory -Force -Path (Split-Path $Cikti) | Out-Null

function Renk($hex) { $r=[Convert]::ToInt32($hex.Substring(0,2),16); $g=[Convert]::ToInt32($hex.Substring(2,2),16); $b=[Convert]::ToInt32($hex.Substring(4,2),16); return $r + 256*$g + 65536*$b }
$LACI = Renk "1B2A4A"; $LACI2 = Renk "2C3E66"; $BEYAZ = Renk "FFFFFF"; $ZEMIN = Renk "F4F6FA"
$TURUNCU = Renk "E07A1F"; $TEAL = Renk "0E7C7B"; $GRI = Renk "5A6478"; $KOYU = Renk "1B1F2A"; $KART = Renk "FFFFFF"; $ACIK = Renk "DCE4F2"

$app = New-Object -ComObject PowerPoint.Application
$pres = $app.Presentations.Add(0)   # pencere göstermeden
$pres.PageSetup.SlideWidth = 960; $pres.PageSetup.SlideHeight = 540

function Yazi($s, $x, $y, $w, $h, $metin, $boy=16, $renk=$KOYU, $kalin=$false, $hiza=1, $font="Calibri") {
  $t = $s.Shapes.AddTextbox(1, $x, $y, $w, $h)
  $tf = $t.TextFrame; $tf.WordWrap = -1; $tf.AutoSize = 0
  $tf.MarginLeft = 0; $tf.MarginRight = 0; $tf.MarginTop = 0; $tf.MarginBottom = 0
  $r = $tf.TextRange; $r.Text = $metin
  $r.Font.Name = $font; $r.Font.Size = [single]$boy; $r.Font.Color.RGB = $renk; $r.Font.Bold = [int]$kalin
  $r.ParagraphFormat.Alignment = $hiza; $r.ParagraphFormat.SpaceAfter = 4
  return $t
}
function Kart($s, $x, $y, $w, $h, $renk=$KART, $golge=$true) {
  $k = $s.Shapes.AddShape(5, $x, $y, $w, $h)   # yuvarlatılmış dikdörtgen
  $k.Adjustments.Item(1) = 0.08
  $k.Fill.ForeColor.RGB = $renk; $k.Line.Visible = 0
  if ($golge) { $k.Shadow.Visible = -1; $k.Shadow.Blur = 8; $k.Shadow.OffsetX = 0; $k.Shadow.OffsetY = 2; $k.Shadow.Transparency = 0.82; $k.Shadow.ForeColor.RGB = $LACI }
  return $k
}
function Daire($s, $x, $y, $cap, $renk, $metin) {
  $d = $s.Shapes.AddShape(9, $x, $y, $cap, $cap); $d.Fill.ForeColor.RGB = $renk; $d.Line.Visible = 0
  $r = $d.TextFrame.TextRange; $r.Text = $metin; $r.Font.Name = "Calibri"; $r.Font.Size = [int]($cap*0.42); $r.Font.Bold = -1; $r.Font.Color.RGB = $BEYAZ
  $d.TextFrame.MarginLeft = 0; $d.TextFrame.MarginRight = 0
  return $d
}
function Resim($s, $yol, $x, $y, $w) { $p = $s.Shapes.AddPicture($yol, 0, -1, $x, $y); $oran = $p.Height / $p.Width; $p.Width = $w; $p.Height = $w * $oran; return $p }
function Baslik($s, $metin, $ust="") {
  if ($ust) { Yazi $s 48 26 860 18 $ust 12 $TEAL $true 1 | Out-Null }
  Yazi $s 48 44 864 48 $metin 30 $LACI $true 1 "Cambria" | Out-Null
}
function Zemin($s, $renk) { $s.FollowMasterBackground = 0; $s.Background.Fill.ForeColor.RGB = $renk; $s.Background.Fill.Solid() }
function Not($s, $metin) { $s.NotesPage.Shapes.Placeholders(2).TextFrame.TextRange.Text = $metin }
function Numara($s, $n, $renk=$GRI) { Yazi $s 880 506 40 16 "$n / 6" 10 $renk $false 3 | Out-Null }

# ---------------------------------------------------------------- 1. Kapak
$s = $pres.Slides.Add(1, 12); Zemin $s $LACI
Yazi $s 60 60 600 20 "BMU1301 İŞLETİM SİSTEMLERİ · DÖNEM PROJESİ · No 064 · C4" 13 (Renk "9FB3D9") $true | Out-Null
Yazi $s 60 110 620 120 "Disk Temizleyici (Windows)" 46 $BEYAZ $true 1 "Cambria" | Out-Null
Yazi $s 60 185 600 70 "Kilitli dosya ve yeniden başlatmada silme" 24 (Renk "DCE4F2") $false | Out-Null
Yazi $s 60 300 560 90 ("Önce önizle, onayla, Geri Dönüşüm Kutusu'na taşı." + "`r" + "Silinemeyeni kimin tuttuğunu göster. Her adımı ölç.") 17 (Renk "C9D3E6") | Out-Null
Yazi $s 60 440 500 50 ("Nazar Eylül Sayında · [Öğrenci No]" + "`r" + "17 Aralık 2026 · Bilgisayar Lab. 2") 15 $BEYAZ | Out-Null
$k = Kart $s 680 110 230 300 $LACI2 $false
Yazi $s 700 130 190 20 "BU BİLGİSAYARDA ÖLÇÜLDÜ" 11 (Renk "9FB3D9") $true | Out-Null
Yazi $s 700 155 190 60 "%90,8" 48 $TURUNCU $true 1 "Cambria" | Out-Null
Yazi $s 700 212 190 40 "tarama CPU süresinin kernel modundaki payı" 13 $BEYAZ | Out-Null
Yazi $s 700 275 190 60 "72.453" 40 $BEYAZ $true 1 "Cambria" | Out-Null
Yazi $s 700 325 190 40 "dosya, 5 tekrar, 3.621 ± 13 ms" 13 $BEYAZ | Out-Null
Not $s ("Merhaba, ben Nazar Eylül Sayında. Projem 064 numaralı C4: Windows için bir disk temizleyici. " +
"Araç geçici dosyaları ve önbellekleri buluyor, önce bana gösteriyor, ben onaylayınca Geri Dönüşüm Kutusu'na taşıyor; kalıcı silmiyor. " +
"Bir dosya silinemiyorsa Windows'un verdiği gerçek hata kodunu ve dosyayı tutan programı gösteriyor. " +
"Sağdaki sayı projenin en önemli ölçümü: 72 bin dosyalık taramada CPU süresinin yüzde 91'i kernel modunda geçiyor. Yani işi aslında işletim sistemi yapıyor.")

# ---------------------------------------------------------------- 2. Problem ve mimari
$s = $pres.Slides.Add(2, 12); Zemin $s $ZEMIN
Baslik $s "Temizleyiciler dört şeyi gizler; bu araç gizlemez" "PROBLEM VE TASARIM"
$maddeler = @(
  @("1", $TURUNCU, "Kilitli dosya", "Sessizce atlanmaz: hata 32 ve tutan process gösterilir (B1, B2)"),
  @("2", $TEAL, "Kutuya taşımak", "Yer açmaz; ayrı ölçülür ve ayrı gösterilir"),
  @("3", $LACI2, "Boyut toplamı", "Diskte kaplanan alan değildir: küme, MFT, sıkıştırma (B4)"),
  @("4", $GRI, "Registry temizliği", "Yapılmaz: kazanç ≈ 0, risk büyük (B5)")
)
$y = 112
foreach ($m in $maddeler) {
  Kart $s 48 $y 400 78 | Out-Null
  Daire $s 62 ($y+19) 40 $m[1] $m[0] | Out-Null
  Yazi $s 116 ($y+12) 320 22 $m[2] 17 $LACI $true | Out-Null
  Yazi $s 116 ($y+36) 320 40 $m[3] 14 $GRI | Out-Null
  $y += 92
}
Kart $s 470 112 442 360 | Out-Null
Resim $s "$G\sekil_mimari.png" 480 122 422 | Out-Null
Yazi $s 480 444 422 20 "Kullanıcı modu modüller → kernelbase/ntdll → syscall → I/O Manager, NTFS, Registry, SRM" 11 $GRI $false 2 | Out-Null
Numara $s 2
Not $s ("Piyasadaki temizleyiciler 'şu kadar yer kazandınız' der ama dört şeyi gizler. Birincisi: başka bir programın açık tuttuğu dosyayı sessizce atlar. " +
"İkincisi: Geri Dönüşüm Kutusu'na taşımayı yer açmak sanar. Üçüncüsü: dosya boyutlarını toplar, oysa diskte kaplanan alan farklıdır. Dördüncüsü: bazıları kayıt defterini temizler, bu risklidir. " +
"Sağdaki şema mimari: üstte benim programım kullanıcı modunda; Win32 fonksiyonları kernelbase ve ntdll üzerinden syscall ile kernel'e iniyor. Orada I/O Manager, NTFS sürücüsü, kayıt defteri ve güvenlik denetimi var. " +
"Program standart kullanıcıyla, Medium bütünlük düzeyinde çalışıyor; yönetici istemiyor.")

# ---------------------------------------------------------------- 3. Kilitli dosya (B1–B3)
$s = $pres.Slides.Add(3, 12); Zemin $s $ZEMIN
Baslik $s "Kilitli dosya: Windows ne diyor, kim tutuyor?" "BÜKÜM B1 · B2 · B3"
Kart $s 48 108 520 330 | Out-Null
Resim $s "$G\ekran_kilitli.png" 83 118 450 | Out-Null
Yazi $s 58 410 500 20 "Restart Manager'ın bulduğu PID, KilitTutucu'nun kendi yazdığı PID ile aynı" 11 $GRI $false 2 | Out-Null
$adim = @(
  @("B1", $TURUNCU, "Hata 32", "CreateFileW(DELETE) → ERROR_SHARING_VIOLATION. Kutuya taşıma 0x80270027 döner; gerçek neden yeniden denetlenir."),
  @("B2", $TEAL, "RmGetList", "Oturum → kaydet → liste (234 ise büyüt) → kapat. Process gösterilir, ASLA kapatılmaz."),
  @("B3", $LACI2, "MoveFileExW", "Yeniden başlatmada silme. Standart kullanıcıda hata 5 (HKLM ACL). Kuyruktaki 15 yabancı girdiye dokunulmadı.")
)
$y = 108
foreach ($a in $adim) {
  Kart $s 588 $y 324 104 | Out-Null
  Daire $s 600 ($y+12) 38 $a[1] $a[0] | Out-Null
  Yazi $s 648 ($y+18) 250 24 $a[2] 18 $LACI $true | Out-Null
  Yazi $s 604 ($y+54) 296 48 $a[3] 12.5 $GRI | Out-Null
  $y += 114
}
Numara $s 3
Not $s ("Kilit Tutucu adlı küçük demo programım bir dosyayı FileShare.None ile açıyor, yani kimseye silme izni vermiyor. " +
"B1: Silmeden önce dosyayı silme hakkıyla açmayı deniyorum; Windows 32 numaralı paylaşım ihlali hatasını veriyor. Kernel'de I/O Manager bu kararı IoCheckShareAccess ile veriyor. " +
"Kutuya taşımayı denediğimde kabuk 0x80270027 döndürüyor; bu Win32 kodu değil, o yüzden gerçek nedeni yeniden denetleyip 32'yi gösteriyorum. " +
"B2: Restart Manager ile dosyayı kimin tuttuğunu buluyorum. Ekrandaki PID, Kilit Tutucu'nun kendi penceresinde yazdığı PID ile aynı. Programı kapatmıyorum, sadece gösteriyorum. " +
"B3: Kullanıcı isterse dosyayı yeniden başlatmada silinmek üzere MoveFileEx ile sıraya koyuyorum. Açılışta smss.exe programlar açılmadan önce siliyor. " +
"Standart kullanıcıda bu hata 5 veriyor; çünkü kayıt HKLM'de ve yalnız yönetici yazabiliyor. Bu, izin modelinin kanıtı. Kuyrukta başka yazılımların 15 girdisi var; onlara hiç dokunmuyorum.")

# ---------------------------------------------------------------- 4. Ölçüm: iş kernel'de (C1, C2)
$s = $pres.Slides.Add(4, 12); Zemin $s $ZEMIN
Baslik $s "Bir temizleyicinin işi kernel'de geçer" "ÖLÇÜM · C1 · C2 · 72.453 dosya · 5 tekrar"
$stat = @(
  @("%90,8", "± 1,4 · CPU'nun kernel payı", $TURUNCU),
  @("3.621 ms", "± 13 · tarama süresi", $LACI),
  @("2.187", "± 140 · bağlam değişimi", $TEAL),
  @("343.266", "Win32 API çağrısı / tur", $LACI2)
)
$x = 48
foreach ($t in $stat) {
  Kart $s $x 108 204 112 | Out-Null
  Yazi $s ($x+14) 122 180 50 $t[0] 34 $t[2] $true 1 "Cambria" | Out-Null
  Yazi $s ($x+14) 178 180 36 $t[1] 13 $GRI | Out-Null
  $x += 220
}
Kart $s 48 240 864 230 | Out-Null
Yazi $s 66 254 830 22 "En sık çağrılar ve kernel'e giden yolları (uygulama içi sayaç)" 16 $LACI $true | Out-Null
$api = @(
  @("FindNextFileW", "104.797", "ntdll!NtQueryDirectoryFileEx → I/O Manager → NTFS IRP_MJ_DIRECTORY_CONTROL"),
  @("GetFileInformationByHandleEx", "72.460", "ntdll!NtQueryInformationFile → NTFS IRP_MJ_QUERY_INFORMATION"),
  @("CreateFileW", "72.453", "ntdll!NtCreateFile → IoCheckShareAccess → NTFS IRP_MJ_CREATE"),
  @("CloseHandle", "72.453", "ntdll!NtClose → Object Manager → IRP_MJ_CLEANUP + IRP_MJ_CLOSE"),
  @("FindFirstFileExW", "10.543", "ntdll!NtOpenFile + NtQueryDirectoryFileEx (klasör başına bir)")
)
$y = 288
foreach ($a in $api) {
  Yazi $s 66 $y 230 20 $a[0] 14 $KOYU $true | Out-Null
  Yazi $s 296 $y 80 20 $a[1] 14 $TURUNCU $true 3 | Out-Null
  Yazi $s 396 $y 500 20 $a[2] 13 $GRI | Out-Null
  $y += 32
}
Numara $s 4
Not $s ("Bu ölçümler benim bilgisayarımda, 8 kategoride 72 bin 453 dosya üzerinde, bir ısınma turu ve 5 tekrarla alındı; ortalama artı eksi standart sapma. " +
"CPU süresinin yüzde 90,8'i kernel modunda geçiyor. Neden? Asıl iş dizin okumak ve dosya bilgisi sorgulamak; bunu NTFS sürücüsü yapıyor, benim kodum sadece sonucu listeye ekliyor. " +
"Kernel ve user süresini GetProcessTimes ile, bağlam değişimini NtQuerySystemInformation ile kendi thread'lerimden okuyorum. " +
"Alttaki tablo en sık çağrılarım ve her birinin kernel'e giden yolu: örneğin CreateFileW, ntdll'deki NtCreateFile'ı çağırıyor, syscall ile kernel'e iniyor, I/O Manager paylaşım kipini denetliyor ve NTFS'e IRP_MJ_CREATE gidiyor. " +
"CreateFileW ve CloseHandle sayılarının eşit olması, açtığım her handle'ı kapattığımı gösteriyor.")

# ---------------------------------------------------------------- 5. Kutu yer açmaz, boyut ≠ alan (B4)
$s = $pres.Slides.Add(5, 12); Zemin $s $ZEMIN
Baslik $s "Kutuya taşımak yer açmaz; boyut, kaplanan alan değildir" "ÖLÇÜM · B4"
Kart $s 48 108 864 200 | Out-Null
Resim $s "$G\sekil_olcum.png" 64 116 520 | Out-Null
Yazi $s 640 124 256 24 "20 MB kutuya taşındı (n = 5)" 15 $LACI $true | Out-Null
Yazi $s 640 152 256 40 "−0,04 MB" 30 $TURUNCU $true 1 "Cambria" | Out-Null
Yazi $s 640 190 256 20 "boş alan değişimi (taşıma)" 12 $GRI | Out-Null
Yazi $s 640 222 256 40 "+20,00 MB" 30 $TEAL $true 1 "Cambria" | Out-Null
Yazi $s 640 260 256 40 "yalnız kutudan kalıcı silince; taşıma = `$Recycle.Bin içine yeniden adlandırma" 12 $GRI | Out-Null
$kartlar = @(
  @("92,3 → 25,9 MB", "Demo: boyut toplamı → diskte gerçek", $LACI),
  @("65 B → 0 B", "MFT içindeki küçük dosya (naif: 4 KB)", $TEAL),
  @("64 MB → 0 B", "Seyrek (sparse) dosya", $LACI2),
  @("link = 2", "Hard link: bir adı silmek yer açmaz", $TURUNCU)
)
$x = 48
foreach ($k in $kartlar) {
  Kart $s $x 328 204 120 | Out-Null
  Yazi $s ($x+14) 344 180 34 $k[0] 22 $k[2] $true 1 "Cambria" | Out-Null
  Yazi $s ($x+14) 384 180 50 $k[1] 13 $GRI | Out-Null
  $x += 220
}
Numara $s 5
Not $s ("İki önemli bulgu. Birincisi: Geri Dönüşüm Kutusu'na taşımak yer açmıyor. Yalnız programın ürettiği 20 tane 1 MB'lık demo dosyasını 5 kez taşıdım: boş alan artmadı, hatta 40 KB kadar azaldı; kutu tam 20 MB büyüdü. " +
"Çünkü aynı diskte kutuya taşımak, dosyanın Recycle.Bin klasörüne yeniden adlandırılması; veri yerinde kalıyor. Yer ancak kutudan kalıcı silince açıldı: artı 20 MB. Bu yüzden programım 'taşınan' ile 'açılan' alanı ayrı gösteriyor. " +
"Soldaki grafik ayrıca üç dosya listeleme yöntemini karşılaştırıyor; Basic artı LARGE_FETCH, Standard'dan yüzde 5 hızlı. " +
"İkinci bulgu B4: dosya boyutlarının toplamı 92,3 MB ama diskte 25,9 MB yer kaplıyor. Küçük dosyalar MFT kaydının içinde duruyor, hiç küme almıyor; seyrek dosya 64 MB görünüyor ama 0 bayt kaplıyor; hard link'te iki ad aynı veriyi gösteriyor. " +
"Bunu GetFileInformationByHandleEx ile AllocationSize ve CompressedFileSize okuyarak ölçüyorum.")

# ---------------------------------------------------------------- 6. Güvenlik, izin, OS, sonuç
$s = $pres.Slides.Add(6, 12); Zemin $s $LACI
Yazi $s 48 26 860 18 "GÜVENLİK · İZİN MODELİ · OS KARŞILAŞTIRMASI · SONUÇ" 12 (Renk "9FB3D9") $true | Out-Null
Yazi $s 48 44 864 48 "Güvenli, görünür, ölçülebilir" 30 $BEYAZ $true 1 "Cambria" | Out-Null
$ilke = @(
  @("Güvenlik", "Beyaz liste, '..' ve junction reddi, taşımadan hemen önce yeniden denetim, 24 saat yaş filtresi, onay (varsayılan: Vazgeç)"),
  @("İzin (C3)", "asInvoker · Medium · UAC süzgeçli token; yönetici işleri hata 5; UIPI yüzünden yükseltme yeni process (runas)"),
  @("Rıza (C5)", "Gizli kip, servis, zamanlanmış görev, otomatik başlatma yok; process kapatılmaz; her işlem günlükte"),
  @("B5", "Registry temizliği yok: hive küçülmez, hız kazancı yok, geri alma yok")
)
$y = 108
foreach ($i in $ilke) {
  Kart $s 48 $y 420 74 $LACI2 $false | Out-Null
  Yazi $s 64 ($y+10) 120 22 $i[0] 15 $TURUNCU $true | Out-Null
  Yazi $s 64 ($y+32) 392 40 $i[1] 12 $BEYAZ | Out-Null
  $y += 84
}
$k = Kart $s 488 108 424 190 $BEYAZ $false
Resim $s "$G\sekil_os.png" 496 118 408 | Out-Null
Yazi $s 496 262 408 30 "C4: Linux/macOS'ta unlink açık dosyayı da siler; mobilde temizliği işletim sistemi yapar." 11 $GRI $false 2 | Out-Null
Kart $s 488 312 424 168 $LACI2 $false | Out-Null
Yazi $s 504 324 392 22 "Sonuç" 17 $BEYAZ $true | Out-Null
Yazi $s 504 350 392 120 ("Hata 32 ve doğru PID gösterildi; beyaz liste dışına hiçbir şey taşınmadı (35/35 test)." + "`r" + "İşin %91'i kernel'de; kutu yer açmaz; boyut ≠ alan." + "`r" + "Sonraki adım: WPR/ETW ile otomatik system call izi.") 13 (Renk "DCE4F2") | Out-Null
Numara $s 6 (Renk "9FB3D9")
Not $s ("Son olarak güvenlik ve izin modeli. Araç yalnız beyaz listedeki klasörlere dokunuyor; iki nokta ile üst klasöre kaçışı ve junction'ları reddediyor; taşımadan hemen önce dosyayı yeniden denetliyor; son 24 saatte değişen dosyaları işaretsiz getiriyor. " +
"Program yönetici istemeden açılıyor; Medium bütünlük düzeyinde. Yönetici gereken işlerde Windows hata 5 veriyor. UIPI yüzünden yükseltme mevcut pencereye yapılamaz, program runas ile yeni bir process olarak açılıyor. " +
"Gizli kip, servis, otomatik başlatma yok; dosyayı tutan programı asla kapatmıyorum. Kayıt defteri temizliği yapmıyorum: kazancı yok, riski büyük. " +
"Diğer işletim sistemlerine bakınca: Linux ve macOS'ta açık dosya da silinebiliyor, yani kilit sorunu Windows'a özgü; mobilde ise temizliği işletim sistemi kendisi yapıyor. " +
"Sonuç: başarı ölçütlerinin hepsini karşıladım. Teşekkür ederim; isterseniz şimdi canlı gösterebilirim.")

$pres.SaveAs($Cikti)
$pres.SaveAs([IO.Path]::ChangeExtension($Cikti, ".pdf"), 32)
$pres.Close(); $app.Quit()
"Yazıldı: $Cikti"
