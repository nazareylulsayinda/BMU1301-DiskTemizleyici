# Word ile .docx → .pdf; ana bölümlerin hangi sayfada başladığını yazar.
param([string]$Docx = "$PSScriptRoot\BMU1301_[Öğrenci No]_DiskTemizleyici.docx")
$pdf = [IO.Path]::ChangeExtension($Docx, ".pdf")
$w = New-Object -ComObject Word.Application; $w.Visible = $false
try {
  $doc = $w.Documents.Open($Docx, $false, $true); $doc.Repaginate()
  "Fiziksel sayfa: " + $doc.ComputeStatistics(2)
  $doc.ExportAsFixedFormat($pdf, 17)
  foreach ($p in $doc.Paragraphs) {
    $t = $p.Range.Text.Trim()
    if ($t -match '^(ÖZET|[1-6]\. [A-ZÇĞİÖŞÜ ]+|KAYNAKLAR|EK\. .*)$') { "$t -> fiziksel sayfa " + $p.Range.Information(3) + " / numaralı " + $p.Range.Information(1) }
  }
  $doc.Close($false)
} finally { $w.Quit() }
