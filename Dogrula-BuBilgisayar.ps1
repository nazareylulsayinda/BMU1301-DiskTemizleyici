# =====================================================================================
#  Dogrula-BuBilgisayar.ps1 — "Bu bilgisayar" modunun GERÇEKTEN çalıştığının kanıtı
#
#  Ne yapar?
#   1) Disk Temizleyici'yi komut satırında çalıştırır:  DiskTemizleyici.exe --tara --tekrar 1
#      (salt okuma; hiçbir dosyayı taşımaz/silmez; ölçüm dosyaları geçici bir klasöre yazılır).
#   2) AYNI klasörleri Windows'un kendi aracı ROBOCOPY ile sayar:  robocopy <klasör> <yok> /L ...
#      /L = "yalnız listele": robocopy hiçbir dosyayı kopyalamaz, taşımaz, silmez; hedef klasör oluşmaz.
#      /XJ = junction'lara girme (Disk Temizleyici de reparse point klasörlerine girmez).
#   3) İki sonucu kategori kategori yan yana gösterir: dosya sayısı ve bayt.
#
#  Küçük farklar normaldir: %TEMP% saniye saniye değişir (iki sayım birkaç saniye arayla yapılır),
#  araç bulut yer tutucu (OneDrive çevrim dışı) dosyaları saymaz, robocopy sayar.
#
#  Çalıştırma (proje klasöründe):
#     powershell -ExecutionPolicy Bypass -File .\Dogrula-BuBilgisayar.ps1
# =====================================================================================
$ErrorActionPreference = 'Stop'
$kok = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $kok 'cikti\Release\DiskTemizleyici.exe'
if (-not (Test-Path $exe)) { Write-Host "Önce derleyin: dotnet build DiskTemizleyici.sln -c Release" -ForegroundColor Red; exit 1 }

$yerel = $env:LOCALAPPDATA
$temp  = [IO.Path]::GetTempPath().TrimEnd('\')
$yok   = 'C:\_robocopy_hedef_yok_'          # /L ile bu klasör OLUŞMAZ; yalnız sözdizimi gereği verilir

# robocopy /L çıktısının özet satırlarından toplam dosya ve bayt sayısını okur
function Say-Robocopy([string]$klasor, [string]$desen = '*', [switch]$AltKlasorler) {
    if (-not (Test-Path -LiteralPath $klasor)) { return [pscustomobject]@{ Dosya = 0; Bayt = 0 } }
    $arg = @($klasor, $yok, $desen, '/L', '/XJ', '/R:0', '/W:0', '/NFL', '/NDL', '/NJH', '/NP', '/BYTES')
    if ($AltKlasorler) { $arg += '/S' }
    $cikti = & robocopy @arg
    $satirlar = $cikti | Where-Object { $_ -match '^\s*\S+\s*:\s+\d' }   # Dirs / Files / Bytes satırları
    $sayilar = foreach ($s in $satirlar) { ,(($s -split ':', 2)[1].Trim() -split '\s+') }
    [pscustomobject]@{ Dosya = [long]$sayilar[1][0]; Bayt = [long]$sayilar[2][0] }
}
function Topla($liste) {
    $liste = @($liste | Where-Object { $_ })        # Firefox yoksa liste boştur → 0
    if ($liste.Count -eq 0) { return [pscustomobject]@{ Dosya = [long]0; Bayt = [long]0 } }
    [pscustomobject]@{ Dosya = [long]($liste | Measure-Object Dosya -Sum).Sum; Bayt = [long]($liste | Measure-Object Bayt -Sum).Sum }
}
function Profiller([string]$userData) {
    if (-not (Test-Path $userData)) { return @() }
    Get-ChildItem -LiteralPath $userData -Directory | Where-Object { $_.Name -eq 'Default' -or $_.Name -like 'Profile *' }
}

Write-Host ""
Write-Host "1) Disk Temizleyici taranıyor (yalnız okur)..." -ForegroundColor Cyan
$gecici = Join-Path $env:TEMP ("DT_dogrulama_" + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Path $gecici | Out-Null
# Uygulama pencereli (WinExe) bir programdır: PowerShell'in bitmesini beklemesi için Start-Process -Wait kullanılır
$ciktiDosyasi = Join-Path $gecici 'konsol.txt'
Start-Process -FilePath $exe -ArgumentList '--tara', '--tekrar', '1', '--cikti', "`"$gecici`"" -Wait -NoNewWindow -RedirectStandardOutput $ciktiDosyasi
$aracCikti = Get-Content -LiteralPath $ciktiDosyasi -Encoding UTF8
$aracCikti | Where-Object { $_ -match '^(Yetki|Tur 1)' } | ForEach-Object { Write-Host "   $_" }
$csv = Get-ChildItem $gecici -Filter 'tara_kategoriler_*.csv' | Select-Object -First 1
$arac = @{}
Import-Csv -LiteralPath $csv.FullName -Delimiter ';' -Encoding UTF8 | ForEach-Object {
    $arac[$_.Kategori] = [pscustomobject]@{ Dosya = [long]$_.Dosya; Bayt = [long]$_.'Mantıksal (B)' }
}

Write-Host "2) Aynı klasörler Windows'un robocopy aracıyla sayılıyor (/L: yalnız listeler)..." -ForegroundColor Cyan
$win = [ordered]@{}
# %TEMP% alt klasörlerle birlikte; kökteki *.log dosyaları "Günlük dosyaları" kategorisine aittir → çıkarılır
$tempTum = Say-Robocopy $temp -AltKlasorler
$tempLog = Say-Robocopy $temp '*.log'
$win['Kullanıcı geçici dosyaları'] = [pscustomobject]@{ Dosya = $tempTum.Dosya - $tempLog.Dosya; Bayt = $tempTum.Bayt - $tempLog.Bayt }
foreach ($t in @(@('Chrome önbelleği', "$yerel\Google\Chrome\User Data"), @('Edge önbelleği', "$yerel\Microsoft\Edge\User Data"))) {
    $parca = foreach ($p in Profiller $t[1]) {
        Say-Robocopy (Join-Path $p.FullName 'Cache\Cache_Data') -AltKlasorler
        Say-Robocopy (Join-Path $p.FullName 'Code Cache') -AltKlasorler
    }
    $win[$t[0]] = Topla @($parca)
}
$ff = foreach ($p in (Get-ChildItem "$yerel\Mozilla\Firefox\Profiles" -Directory -ErrorAction SilentlyContinue)) { Say-Robocopy (Join-Path $p.FullName 'cache2') -AltKlasorler }
$win['Firefox önbelleği']     = Topla @($ff)
$win['Küçük resim önbelleği'] = Say-Robocopy "$yerel\Microsoft\Windows\Explorer" 'thumbcache_*.db'
$win['Çökme dökümleri']       = Say-Robocopy "$yerel\CrashDumps" -AltKlasorler
$win['Hata raporları (WER)']  = Topla @((Say-Robocopy "$yerel\Microsoft\Windows\WER\ReportArchive" -AltKlasorler), (Say-Robocopy "$yerel\Microsoft\Windows\WER\ReportQueue" -AltKlasorler))
$win['Günlük dosyaları']      = $tempLog

Write-Host ""
Write-Host "3) KARŞILAŞTIRMA  (Disk Temizleyici  ↔  Windows robocopy)" -ForegroundColor Cyan
$tr = [Globalization.CultureInfo]'tr-TR'
$tablo = foreach ($ad in $win.Keys) {
    $a = $arac[$ad]; $w = $win[$ad]
    if ($null -eq $a) { $a = [pscustomobject]@{ Dosya = 0; Bayt = 0 } }
    [pscustomobject]@{
        Kategori              = $ad
        'Araç: dosya'         = $a.Dosya.ToString('N0', $tr)
        'Windows: dosya'      = $w.Dosya.ToString('N0', $tr)
        'Fark'                = ($a.Dosya - $w.Dosya).ToString('+#,0;-#,0;0', $tr)
        'Araç: MB'            = ($a.Bayt / 1MB).ToString('N1', $tr)
        'Windows: MB'         = ($w.Bayt / 1MB).ToString('N1', $tr)
    }
}
$tablo | Format-Table -AutoSize | Out-Host
$ta = ($arac.Values | Measure-Object Dosya -Sum).Sum; $tw = ($win.Values | Measure-Object Dosya -Sum).Sum
Write-Host ("TOPLAM: araç {0} dosya · Windows {1} dosya · fark {2} (%{3})" -f $ta.ToString('N0', $tr), $tw.ToString('N0', $tr),
    ($ta - $tw).ToString('+#,0;-#,0;0', $tr), ([math]::Abs($ta - $tw) * 100.0 / [math]::Max(1, $tw)).ToString('N2', $tr)) -ForegroundColor Green
Write-Host "Not: %TEMP% iki sayım arasında da değişir; küçük farklar bundandır. Hiçbir dosya taşınmadı ya da silinmedi." -ForegroundColor DarkGray
Remove-Item -LiteralPath $gecici -Recurse -Force    # yalnız bu betiğin oluşturduğu geçici ölçüm klasörü
