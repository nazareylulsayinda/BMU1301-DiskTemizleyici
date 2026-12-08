// =====================================================================================
//  KilitTutucu — "başka bir process'in açık tuttuğu dosya" demosu (B1, B2, B3).
// -------------------------------------------------------------------------------------
//  Kullanım:
//    KilitTutucu.exe                  → demo klasörünü hazırla, kilitli_demo.tmp'yi kilitle, Enter'ı bekle
//    KilitTutucu.exe --sure 60        → 60 saniye kilitli tut, sonra kendiliğinden çık (otomatik prova)
//    KilitTutucu.exe --dosya <yol>    → yalnız verilen dosyayı kilitle (demo üretme)
//
//  Rıza ilkesi (C5): pencere GÖRÜNÜRDÜR, ne yaptığını ve PID'ini ekrana yazar, gizlenmez.
//  Dosya FileShare.None ile açılır: kimseye okuma/yazma/SİLME paylaşımı verilmez.
//  Bu yüzden Disk Temizleyici'nin CreateFileW(DELETE) sondası ERROR_SHARING_VIOLATION (32) alır.
// =====================================================================================

using System.Diagnostics;
using System.Text;
using DiskTemizleyici.Ortak;

Console.OutputEncoding = Encoding.UTF8;
Console.Title = "KilitTutucu — Disk Temizleyici demosu";

int sure = -1;
string? dosya = null;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--sure" && i + 1 < args.Length) sure = int.Parse(args[++i]);
    else if (args[i] == "--dosya" && i + 1 < args.Length) dosya = args[++i];
}

Console.WriteLine("==============================================================");
Console.WriteLine(" KİLİT TUTUCU  ·  BMU1301 Disk Temizleyici demo programı");
Console.WriteLine("==============================================================");

if (dosya is null)
{
    Console.WriteLine("Demo dosyaları hazırlanıyor...");
    foreach (var satir in DemoUretici.Olustur()) Console.WriteLine("  · " + satir);
    dosya = DemoUretici.KilitliDosya;
}

// Dosyayı paylaşımsız aç (FileShare.None) ve AÇIK TUT.
FileStream akis;
try
{
    akis = new FileStream(dosya, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    if (akis.Length == 0) akis.SetLength(5 * 1024 * 1024);
}
catch (IOException e)
{
    Console.WriteLine($"Dosya açılamadı (başka bir KilitTutucu zaten tutuyor olabilir): {e.Message}");
    return 1;
}
// Tarihi handle üzerinden 2 gün geri çek (yaş filtresine takılmasın).
File.SetLastWriteTime(akis.SafeFileHandle, DateTime.Now.AddDays(-2));

Console.WriteLine();
Console.WriteLine($"KİLİTLİ DOSYA : {dosya}");
Console.WriteLine($"PAYLAŞIM KİPİ : FileShare.None (okuma/yazma/silme paylaşımı YOK)");
Console.WriteLine($"BU PROCESS    : {Process.GetCurrentProcess().ProcessName}.exe  PID = {Environment.ProcessId}");
Console.WriteLine();
Console.WriteLine("Disk Temizleyici'de bu dosya 'Kilitli' görünmeli ve Restart Manager bu PID'i göstermeli.");

if (sure > 0)
{
    Console.WriteLine($"{sure} saniye sonra kilit bırakılacak...");
    Thread.Sleep(sure * 1000);
}
else
{
    Console.WriteLine("Kilidi bırakmak ve çıkmak için Enter'a basın.");
    Console.ReadLine();
}

akis.Dispose();
Console.WriteLine("Kilit bırakıldı. Çıkılıyor.");
return 0;
