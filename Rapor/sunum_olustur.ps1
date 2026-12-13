# Sunumu PowerPoint ile üretir (COM). 6 slayt, 16:9 (sınıf sunumu: 4 dk anlatım + canlı demo), konuşmacı notları Türkçe.
# Sayılar Olcumler\ klasöründeki ölçümlerden alınmıştır (rapordaki tablolarla aynı); burada yeni sayı üretilmez.
# Tasarım: sınıfta projektörde okunacak sade bir düzen. Beyaz zemin, tek vurgu rengi (mavi), her slaytta TEK mesaj,
# büyük yazı (gövde ≥ 14 pt, başlık 30 pt), büyük ekran görüntüleri. Yazı tipi Segoe UI (Windows'ta her zaman var).
param([string]$Cikti = "C:\BMU1301\Sunum\BMU1301_[Öğrenci No]_DiskTemizleyici_Sunum.pptx")
$G = "C:\BMU1301\Rapor\gorseller"
New-Item -ItemType Directory -Force -Path (Split-Path $Cikti) | Out-Null

function Renk($hex) { $r=[Convert]::ToInt32($hex.Substring(0,2),16); $g=[Convert]::ToInt32($hex.Substring(2,2),16); $b=[Convert]::ToInt32($hex.Substring(4,2),16); return $r + 256*$g + 65536*$b }
$MAVI = Renk "1D5FD1"; $MAVI_ACIK = Renk "E8F0FD"; $LACI = Renk "0F1E3D"
$KOYU = Renk "1A2233"; $GRI = Renk "5A6478"; $SOLUK = Renk "8A94A8"; $PANEL = Renk "F3F6FA"; $CIZGI = Renk "DCE2EB"
$BEYAZ = Renk "FFFFFF"; $KIRMIZI = Renk "D9363E"; $YESIL = Renk "1E9E5A"; $BUZ = Renk "C9D6EE"
$BASLIK_FONT = "Segoe UI Semibold"; $GOVDE_FONT = "Segoe UI"; $TOPLAM = 6

$app = New-Object -ComObject PowerPoint.Application
$pres = $app.Presentations.Add(0)   # pencere göstermeden
$pres.PageSetup.SlideWidth = 960; $pres.PageSetup.SlideHeight = 540

# ---------------------------------------------------------------- yardımcılar
function Yazi($s, $x, $y, $w, $h, $metin, $boy=16, $renk=$KOYU, $kalin=$false, $hiza=1, $font=$GOVDE_FONT) {
  $t = $s.Shapes.AddTextbox(1, $x, $y, $w, $h)
  $tf = $t.TextFrame; $tf.WordWrap = -1; $tf.AutoSize = 0
  $tf.MarginLeft = 0; $tf.MarginRight = 0; $tf.MarginTop = 0; $tf.MarginBottom = 0
  $r = $tf.TextRange; $r.Text = $metin
  $r.Font.Name = $font; $r.Font.Size = [single]$boy; $r.Font.Color.RGB = $renk; $r.Font.Bold = [int]$kalin
  $r.ParagraphFormat.Alignment = $hiza; $r.ParagraphFormat.SpaceAfter = 4
  return $t
}
function Kutu($s, $x, $y, $w, $h, $renk=$PANEL, $yuvarlak=0.05) {
  $k = $s.Shapes.AddShape(5, $x, $y, $w, $h); $k.Adjustments.Item(1) = $yuvarlak
  $k.Fill.ForeColor.RGB = $renk; $k.Line.Visible = 0; $k.Shadow.Visible = 0
  return $k
}
function Daire($s, $x, $y, $cap, $renk, $metin, $yaziRenk=$BEYAZ, $oran=0.46) {
  $d = $s.Shapes.AddShape(9, $x, $y, $cap, $cap); $d.Fill.ForeColor.RGB = $renk; $d.Line.Visible = 0; $d.Shadow.Visible = 0
  $tf = $d.TextFrame; $tf.MarginLeft = 0; $tf.MarginRight = 0; $tf.MarginTop = 0; $tf.MarginBottom = 0; $tf.WordWrap = 0
  $r = $tf.TextRange; $r.Text = $metin; $r.Font.Name = $BASLIK_FONT; $r.Font.Size = [single]([int]($cap*$oran)); $r.Font.Color.RGB = $yaziRenk
  $r.ParagraphFormat.Alignment = 2
  return $d
}
function Resim($s, $yol, $x, $y, $w, $golge=$true) {
  $p = $s.Shapes.AddPicture($yol, 0, -1, $x, $y); $oran = $p.Height / $p.Width; $p.Width = $w; $p.Height = $w * $oran
  $p.Line.Visible = -1; $p.Line.ForeColor.RGB = $CIZGI; $p.Line.Weight = 0.75
  if ($golge) { $p.Shadow.Visible = -1; $p.Shadow.Blur = 20; $p.Shadow.OffsetX = 0; $p.Shadow.OffsetY = 6; $p.Shadow.Transparency = 0.80; $p.Shadow.ForeColor.RGB = $LACI }
  return $p
}
function Ok($s, $x1, $y1, $x2, $y2, $renk=$SOLUK) {
  $c = $s.Shapes.AddConnector(1, $x1, $y1, $x2, $y2); $c.Line.ForeColor.RGB = $renk; $c.Line.Weight = 2; $c.Line.EndArrowheadStyle = 2
}
function Baslik($s, $metin, $ust) {
  Yazi $s 48 26 864 18 $ust 12.5 $MAVI $true 1 $BASLIK_FONT | Out-Null
  Yazi $s 48 46 864 44 $metin 30 $KOYU $false 1 $BASLIK_FONT | Out-Null
}
function Not($s, $metin) { $s.NotesPage.Shapes.Placeholders(2).TextFrame.TextRange.Text = $metin }
function Alt($s, $n, $renk=$SOLUK) {
  Yazi $s 48 510 500 16 "Disk Temizleyici · BMU1301 · Proje 064" 11 $renk $false 1 | Out-Null
  Yazi $s 812 510 100 16 "$n / $TOPLAM" 11 $renk $true 3 | Out-Null
}
function Yeni($n) { $s = $pres.Slides.Add($n, 12); $s.FollowMasterBackground = 0; $s.Background.Fill.ForeColor.RGB = $BEYAZ; $s.Background.Fill.Solid(); return $s }

# ================================================================ 1. Kapak
$s = Yeni 1
Kutu $s 450 0 510 540 $MAVI_ACIK 0 | Out-Null
$s.Shapes.AddPicture("$G\ekran_simge.png", 0, -1, 48, 56, 44, 44) | Out-Null
Yazi $s 104 60 330 18 "BMU1301 İşletim Sistemleri" 13 $MAVI $true 1 $BASLIK_FONT | Out-Null
Yazi $s 104 80 330 18 "Dönem projesi · No 064 · C4" 13 $GRI | Out-Null
Yazi $s 48 150 400 70 "Disk Temizleyici" 46 $KOYU $false 1 $BASLIK_FONT | Out-Null
Yazi $s 48 216 380 60 "Windows'ta kilitli dosyalar ve yeniden başlatmada silme" 20 $GRI | Out-Null
$y = 296
foreach ($m in @("Gereksiz dosyaları bulur ve önce gösterir", "Onay alıp Geri Dönüşüm Kutusu'na taşır", "Silinemeyen dosyayı kimin tuttuğunu söyler")) {
  Daire $s 48 ($y+3) 12 $MAVI "" | Out-Null
  Yazi $s 70 $y 370 22 $m 15 $KOYU | Out-Null
  $y += 28
}
Yazi $s 48 384 390 40 "Sorun: sıradan temizleyiciler kilitli dosyada sessizce susar, kutuya taşımayı da ""yer açıldı"" sanır." 13 $GRI | Out-Null
Yazi $s 48 440 380 22 "Nazar Eylül Sayında · [Öğrenci No]" 16 $KOYU $true 1 $BASLIK_FONT | Out-Null
Yazi $s 48 464 380 18 "17 Aralık 2026 · Bilgisayar Laboratuvarı 2" 13 $GRI | Out-Null
Resim $s "$G\ekran_genel.png" 478 130 456 | Out-Null
Yazi $s 478 390 456 18 "Uygulamanın Genel bakış sayfası — bu bilgisayarda çalışırken" 12 $GRI $false 2 | Out-Null
Not $s ("(≈20 sn) Merhaba, ben Nazar Eylül Sayında. Projem 064: Windows için bir disk temizleyici. " +
"Üç şey yapıyor: gereksiz dosyaları bulup önce gösteriyor, onay alıp Geri Dönüşüm Kutusu'na taşıyor, silinemeyen dosyada da dosyayı hangi programın tuttuğunu söylüyor. " +
"Sağdaki ekran, programın şu an bu bilgisayarda çalışırkenki hâli.")

# ================================================================ 2. Ne yapar, nasıl güvenli? (C3, C5, B5)
$s = Yeni 2
Baslik $s "Önce gösterir, sonra sorar, sonra taşır" "NASIL ÇALIŞIR · GÜVENLİK"
$adim = @(@("1", "Tara", "yalnız okur"), @("2", "İncele", "liste, boyut, durum"), @("3", "Onayla", "varsayılan: Vazgeç"), @("4", "Kutuya taşı", "kalıcı silmez"))
$x = 48
foreach ($a in $adim) {
  Daire $s $x 104 40 $MAVI $a[0] | Out-Null
  Yazi $s ($x+50) 104 150 22 $a[1] 17 $KOYU $false 1 $BASLIK_FONT | Out-Null
  Yazi $s ($x+50) 127 150 18 $a[2] 13 $GRI | Out-Null
  if ($x -lt 600) { Ok $s ($x+180) 124 ($x+206) 124 }
  $x += 222
}
Resim $s "$G\ekran_gercek_temizlik.png" 48 178 520 | Out-Null
Yazi $s 48 470 520 18 "Temizlik sayfası · Bu bilgisayar modu: gerçek klasörler, hiçbir dosya işaretli gelmez" 12 $GRI $false 2 | Out-Null
Kutu $s 596 178 316 314 $PANEL | Out-Null
Yazi $s 616 194 280 20 "Güvenlik sözleri" 17 $KOYU $false 1 $BASLIK_FONT | Out-Null
$y = 228
foreach ($m in @("Yalnız izin verilen klasörler (beyaz liste)", "Taşımadan hemen önce dosyayı yeniden denetler",
                 "Yönetici istemez, kendini gizlemez", "Programları kapatmaz, servis kurmaz", "Kayıt defteri temizliği yapmaz")) {
  Yazi $s 616 $y 22 22 "✓" 16 $YESIL $true 1 $BASLIK_FONT | Out-Null
  Yazi $s 640 $y 258 44 $m 14.5 $KOYU | Out-Null
  $y += 50
}
Alt $s 2
Not $s ("(≈25 sn) Program dört adımda çalışıyor: tarar, ki tarama yalnız okur; listeyi gösterir; onay ister, onay penceresinde varsayılan düğme Vazgeç; " +
"onaylanırsa dosyayı kalıcı silmez, Geri Dönüşüm Kutusu'na taşır. Sağda güvenlik sözleri var: yalnızca izin verilen klasörlere dokunuyor, taşımadan hemen önce dosyayı yeniden denetliyor, " +
"yönetici yetkisi istemiyor, hiçbir programı kapatmıyor ve kayıt defterini temizlemiyor, çünkü kazancı yok, riski büyük.")

# ================================================================ 3. Büküm: kilitli dosya (B1–B3)
$s = Yeni 3
Baslik $s "Kilitli dosya: Windows ne diyor, kim tutuyor?" "BÜKÜM · B1 · B2 · B3"
Resim $s "$G\ekran_kilitli.png" 48 104 540 | Out-Null
Yazi $s 48 404 540 18 "Kilitli dosyalar sayfası · Demo modu (Kilit Tutucu bir deneme dosyasını açık tutuyor)" 12 $GRI $false 2 | Out-Null
$kart = @(@("hata 32", $KIRMIZI, "Dosya başka bir programda açık (paylaşım ihlali). Program bunu sessizce atlamaz."),
          @("PID ✓", $MAVI, "Tutan program bulundu (Restart Manager). Görev Yöneticisi'ndeki numarayla aynı."),
          @("hata 5", $KIRMIZI, "'Yeniden başlatınca sil' yönetici ister. Standart kullanıcıya Windows izin vermez."))
$y = 104
foreach ($k in $kart) {
  Kutu $s 612 $y 300 92 $PANEL | Out-Null
  Yazi $s 630 ($y+10) 270 30 $k[0] 24 $k[1] $false 1 $BASLIK_FONT | Out-Null
  Yazi $s 630 ($y+44) 270 46 $k[2] 13 $KOYU | Out-Null
  $y += 102
}
Kutu $s 48 434 864 58 $MAVI_ACIK | Out-Null
Yazi $s 66 446 830 40 "Araç tutan programı yalnızca gösterir, asla kapatmaz. Yeniden başlatma kuyruğundaki başka yazılımların girdileri listelenir, dokunulmaz." 14 $LACI | Out-Null
Alt $s 3
Not $s ("(≈25 sn) Asıl konu kilitli dosya. Kilit Tutucu adlı küçük programım bir deneme dosyasını açık tutuyor. Silmeye çalışınca Windows hata 32 veriyor: paylaşım ihlali; " +
"bu kararı kernel'deki I/O Manager veriyor. Sonra Restart Manager ile dosyayı tutan programı buluyorum; PID, Görev Yöneticisi'ndekiyle aynı. Programı kapatmıyorum. " +
"Son olarak yeniden başlatmada silmeyi deniyorum: standart kullanıcıda hata 5, çünkü bu kayıt HKLM'de ve yönetici ister. Bu, Windows izin modelinin kanıtı.")

# ================================================================ 4. Kanıt: Bu bilgisayar modu Windows ile aynı sayıyı buluyor
$s = Yeni 4
Baslik $s "Gerçekten çalışıyor mu? Windows da aynı sayıyı buluyor" "KANIT · BU BİLGİSAYAR MODU · 09.12.2026"
Kutu $s 48 104 300 236 $MAVI_ACIK | Out-Null
Yazi $s 68 120 260 18 "Disk Temizleyici buldu" 14 $GRI | Out-Null
Yazi $s 68 140 260 46 "73.258 dosya" 32 $MAVI $false 1 $BASLIK_FONT | Out-Null
Yazi $s 68 198 260 18 "Windows robocopy saydı" 14 $GRI | Out-Null
Yazi $s 68 218 260 46 "73.262 dosya" 32 $KOYU $false 1 $BASLIK_FONT | Out-Null
Yazi $s 68 280 260 44 "Fark: 4 dosya (%0,01) — %TEMP% iki sayım arasında değişir" 14 $KOYU | Out-Null
# Kategori tablosu
$x0 = 376; $y = 104
Yazi $s $x0 $y 220 18 "Kategori" 13 $GRI $true 1 | Out-Null
Yazi $s ($x0+230) $y 100 18 "Araç" 13 $MAVI $true 3 | Out-Null
Yazi $s ($x0+340) $y 100 18 "Windows" 13 $GRI $true 3 | Out-Null
Yazi $s ($x0+450) $y 86 18 "Boyut" 13 $GRI $true 3 | Out-Null
$satir = @(@("Kullanıcı geçici dosyaları", "57.778", "57.782", "3,3 GB"), @("Chrome önbelleği", "11.298", "11.298", "1,8 GB"),
           @("Edge önbelleği", "4.067", "4.067", "264 MB"), @("Küçük resim önbelleği", "15", "15", "105 MB"),
           @("Günlük dosyaları", "98", "98", "0,2 MB"), @("Çökme dökümleri", "2", "2", "3,6 MB"))
$y = 128
foreach ($r in $satir) {
  $c = $s.Shapes.AddLine($x0, $y - 4, $x0 + 536, $y - 4); $c.Line.ForeColor.RGB = $CIZGI; $c.Line.Weight = 0.75
  Yazi $s $x0 $y 230 20 $r[0] 15 $KOYU | Out-Null
  Yazi $s ($x0+230) $y 100 20 $r[1] 15 $MAVI $true 3 | Out-Null
  Yazi $s ($x0+340) $y 100 20 $r[2] 15 $KOYU $false 3 | Out-Null
  Yazi $s ($x0+450) $y 86 20 $r[3] 15 $GRI $false 3 | Out-Null
  $y += 34
}
Yazi $s $x0 ($y+2) 536 18 "Boyutlar da iki araçta bayt bayt aynı (5,5 GB). Firefox ve hata raporları: ikisinde de 0." 12.5 $GRI | Out-Null
Kutu $s 48 360 864 132 $PANEL | Out-Null
Yazi $s 68 374 300 20 "Nasıl doğrulanır? (sınıfta canlı)" 17 $KOYU $false 1 $BASLIK_FONT | Out-Null
$adim = @(@("1", "Dogrula-BuBilgisayar.ps1 çalışır"), @("2", "Araç taradığı klasörleri sayar"), @("3", "robocopy /L aynı klasörleri sayar"), @("4", "Sonuçlar yan yana çıkar"))
$x = 68
foreach ($a in $adim) {
  Daire $s $x 410 30 $MAVI $a[0] | Out-Null
  Yazi $s ($x+38) 408 162 40 $a[1] 13.5 $KOYU | Out-Null
  $x += 210
}
Yazi $s 68 458 830 22 "İkisi de yalnız okur: robocopy /L hiçbir dosyayı kopyalamaz, taşımaz, silmez. Kayıt: Olcumler/dogrulama_bu_bilgisayar_20261209.txt" 12.5 $GRI | Out-Null
Alt $s 4
Not $s ("(≈25 sn) Bu bilgisayar modunun gerçekten çalıştığını nasıl bilebilirsiniz? Aynı klasörleri Windows'un kendi aracı robocopy ile saydırdım. " +
"Program 73.258, Windows 73.262 dosya buldu; fark 4 dosya, yüzde 0,01. Bu fark, iki sayım arasında geçici klasörün değişmesinden. Boyutlar bayt bayt aynı. " +
"Bunu demoda canlı olarak tek komutla yeniden çalıştıracağım; robocopy'yi /L ile, yani yalnızca listeleyerek çağırıyorum, hiçbir dosyaya dokunmuyor.")

# ================================================================ 5. En önemli ölçüm: iş kernel'de (C1, C2)
$s = Yeni 5
Baslik $s "Bir temizleyicinin işinin %90'ı kernel'de geçer" "ÖLÇÜM · C1 · C2 · 72.453 dosya · ısınma + 5 tekrar"
Yazi $s 48 100 420 110 "%90,8" 88 $MAVI $false 1 $BASLIK_FONT | Out-Null
Yazi $s 52 214 420 20 "± 1,4 · tarama CPU süresinin kernel modundaki payı" 15 $KOYU | Out-Null
$bw = 400
$k1 = $s.Shapes.AddShape(1, 52, 246, $bw * 0.908, 18); $k1.Fill.ForeColor.RGB = $MAVI; $k1.Line.Visible = 0; $k1.Shadow.Visible = 0
$k2 = $s.Shapes.AddShape(1, 52 + $bw * 0.908, 246, $bw * 0.092, 18); $k2.Fill.ForeColor.RGB = $BUZ; $k2.Line.Visible = 0; $k2.Shadow.Visible = 0
Yazi $s 52 270 200 18 "kernel modu" 13 $MAVI $true 1 | Out-Null
Yazi $s 252 270 200 18 "user modu ≈ %9" 13 $GRI $true 3 | Out-Null
$stat = @(@("3,6 sn", "tarama süresi"), @("343 bin", "Win32 çağrısı / tarama"), @("2.187", "bağlam değişimi"))
$x = 48
foreach ($t in $stat) {
  Kutu $s $x 318 132 92 $PANEL | Out-Null
  Yazi $s ($x+14) 330 110 34 $t[0] 24 $KOYU $false 1 $BASLIK_FONT | Out-Null
  Yazi $s ($x+14) 368 110 40 $t[1] 12.5 $GRI | Out-Null
  $x += 142
}
Kutu $s 492 100 420 350 $PANEL | Out-Null
Yazi $s 510 114 384 20 "Bir çağrı kernel'e nasıl iner?" 17 $KOYU $false 1 $BASLIK_FONT | Out-Null
# Sınıfta arkadan okunsun diye ayrıntılı mimari şekli (raporda Şekil 1) yerine büyük yazılı, 4 kutulu basit akış
function AkisKutusu($s, $y, $metin, $zemin, $yaziRenk) {
  $k = Kutu $s 510 $y 384 36 $zemin 0.18
  $tf = $k.TextFrame; $tf.MarginLeft = 8; $tf.MarginRight = 8; $tf.MarginTop = 0; $tf.MarginBottom = 0; $tf.WordWrap = -1
  $r = $tf.TextRange; $r.Text = $metin; $r.Font.Name = $BASLIK_FONT; $r.Font.Size = 16; $r.Font.Color.RGB = $yaziRenk; $r.ParagraphFormat.Alignment = 2
}
$MOR = Renk "E4DCF3"; $MOR_YAZI = Renk "3F2D74"
Yazi $s 510 146 384 14 "USER MODU" 11 $MAVI $true 1 $BASLIK_FONT | Out-Null
AkisKutusu $s 162 "Disk Temizleyici (programım)" $MAVI_ACIK $LACI
Ok $s 702 198 702 212 $GRI
AkisKutusu $s 212 "Windows kütüphaneleri · ntdll" $MAVI_ACIK $LACI
$cz = $s.Shapes.AddLine(500, 262, 904, 262); $cz.Line.ForeColor.RGB = $KIRMIZI; $cz.Line.Weight = 1.75; $cz.Line.DashStyle = 4
Yazi $s 650 266 244 16 "sistem çağrısı (syscall) ↓" 12.5 $KIRMIZI $true 3 | Out-Null
Yazi $s 510 270 200 14 "KERNEL MODU" 11 $MOR_YAZI $true 1 $BASLIK_FONT | Out-Null
AkisKutusu $s 288 "I/O Manager (G/Ç yöneticisi)" $MOR $MOR_YAZI
Ok $s 702 324 702 338 $GRI
AkisKutusu $s 338 "NTFS sürücüsü → disk" $MOR $MOR_YAZI
Yazi $s 510 392 384 44 "Dizin okumayı ve dosya bilgisini asıl kernel yapar." 14 $KOYU | Out-Null
Kutu $s 48 462 864 32 $MAVI_ACIK | Out-Null
Yazi $s 66 469 830 20 "Araçlar: GetProcessTimes · NtQuerySystemInformation · Win32 sayacı · Process Monitor (11.12): dosya açılışları sayaçla birebir" 12.5 $LACI | Out-Null
Alt $s 5
Not $s ("(≈25 sn) En önemli ölçümüm: 72 bin dosyalık taramada CPU süresinin yüzde 90,8'i kernel modunda geçiyor. Isınma turu ve 5 tekrarla, benim bilgisayarımda ölçtüm. " +
"Yani bir temizleyicinin asıl işini, dizin okumayı ve dosya bilgisini, NTFS sürücüsü yapıyor. Sağdaki şekil bir çağrının yolunu gösteriyor: " +
"Win32, ntdll, syscall, sonra I/O Manager ve NTFS. Süreleri GetProcessTimes ile, bağlam değişimini NtQuerySystemInformation ile ölçtüm. " +
"Sayacımı Microsoft'un Process Monitor aracıyla da doğruladım: her dosya turda tam bir kez açılmış, toplam 149 bin 688. Ama 240 bin dizin okuma çağrısından yalnız 66 bini kernel'e indi; çünkü Windows sonuçları tamponda topluyor.")

# ================================================================ 6. Bulgular + canlı demo (B4, C4)
$s = Yeni 6
Baslik $s "Üç bulgu — ve şimdi canlı demo" "BULGULAR · B4 · C4 · DEMO"
$bulgu = @(@("−0,04 MB", "Kutuya 20 MB taşıdım, boş alan artmadı. Yer ancak kutudan kalıcı silince açıldı (+20,00 MB)."),
           @("92,3 → 25,9 MB", "Dosya boyutlarının toplamı, diskte kaplanan gerçek alanı birkaç kat abartabilir."),
           @("Yalnız Windows", "Bugün sunulan 065 Linux ve 066 macOS'ta açık dosya da silinebilir; kilit sorunu Windows'a özgüdür."))
$x = 48
foreach ($b in $bulgu) {
  Kutu $s $x 100 276 140 $PANEL | Out-Null
  Yazi $s ($x+18) 114 244 40 $b[0] 28 $MAVI $false 1 $BASLIK_FONT | Out-Null
  Yazi $s ($x+18) 160 244 84 $b[1] 14 $KOYU | Out-Null
  $x += 294
}
Kutu $s 48 268 864 226 $LACI 0.04 | Out-Null
Yazi $s 72 286 400 20 "CANLI DEMO · AYNI PROGRAM, İKİ MOD" 13 $BUZ $true 1 $BASLIK_FONT | Out-Null
$mod = @(@(72, "Bu bilgisayar", "Gerçek klasörleri tarar, yalnız okur. Sayıyı Windows'la karşılaştırırım."),
         @(480, "Demo", "Deneme dosyaları. Kilit, 'kim tutuyor' ve kutuya taşıma burada."))
foreach ($m in $mod) {
  $x = $m[0]
  Kutu $s $x 318 396 112 (Renk "1C3360") | Out-Null
  Yazi $s ($x+18) 332 360 30 $m[1] 22 $BEYAZ $false 1 $BASLIK_FONT | Out-Null
  Yazi $s ($x+18) 368 360 56 $m[2] 14.5 $BUZ | Out-Null
}
Yazi $s 72 446 600 34 "Teşekkürler · sorular" 24 $BEYAZ $false 1 $BASLIK_FONT | Out-Null
Yazi $s 560 452 330 22 "36/36 test geçti · 6 kırılma kartı prova edildi" 13 $BUZ $false 3 | Out-Null
Alt $s 6
Not $s ("(≈20 sn, sonra uygulamaya geç) Üç bulgu: Geri Dönüşüm Kutusu'na 20 MB taşıdım, boş alan artmadı, çünkü taşıma bir yeniden adlandırma; yer ancak kalıcı silince açıldı. " +
"Dosya boyutlarının toplamı 92 MB derken diskte 26 MB yer kaplıyor. Bugün sunulan 065 Linux ve 066 macOS projelerinde açık dosya da silinebiliyor, 067 Android'de ise uygulama başkasının dosyasına hiç erişemiyor; yani kilit sorunu Windows'a özgü. " +
"Şimdi canlı göstereceğim: önce Bu bilgisayar modunda tarayıp Windows'la karşılaştıracağım, sonra Demo modunda kilit ve taşımayı göstereceğim. (Akış: DEMO_SENARYOSU.md)")

$pres.SaveAs($Cikti)
$pres.SaveAs([IO.Path]::ChangeExtension($Cikti, ".pdf"), 32)
$pres.Close(); $app.Quit()
"Yazıldı: $Cikti"
