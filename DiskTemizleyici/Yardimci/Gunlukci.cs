// =====================================================================================
//  Gunlukci.cs — C5 görünürlük: aracın yaptığı HER işlem düz metin günlüğe yazılır.
// -------------------------------------------------------------------------------------
//  Konum: %LOCALAPPDATA%\DiskTemizleyici\log.txt  (kullanıcı Not Defteri ile açıp okuyabilir)
//  Gizli kayıt yok, uzak sunucuya gönderim yok. Arayüzdeki "Günlüğü aç" düğmesi bu dosyayı açar.
// =====================================================================================

using System.Globalization;
using System.Text;

namespace DiskTemizleyici.Yardimci;

public static class Gunlukci
{
    private static readonly object _kilit = new();

    /// <summary>Uygulamanın kendi veri klasörü (tarama beyaz listesinin DIŞINDA).</summary>
    public static string VeriKlasoru
    {
        get
        {
            string k = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskTemizleyici");
            Directory.CreateDirectory(k);
            return k;
        }
    }

    public static string DosyaYolu => Path.Combine(VeriKlasoru, "log.txt");

    /// <summary>Günlüğe zaman damgalı bir satır ekler. Günlük yazılamazsa program çökmez.</summary>
    public static void Yaz(string mesaj)
    {
        try
        {
            string satir = $"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)} [PID {Environment.ProcessId}] {mesaj}{Environment.NewLine}";
            lock (_kilit) File.AppendAllText(DosyaYolu, satir, Encoding.UTF8);
        }
        catch
        {
            // Günlük dosyası kilitliyse ya da disk doluysa asıl işi durdurmayız.
        }
    }
}
