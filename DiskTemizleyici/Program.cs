// =====================================================================================
//  Program.cs — Giriş noktası.
// -------------------------------------------------------------------------------------
//  Argüman "--" ile başlıyorsa komut satırı modu (ölçüm/rapor), yoksa pencereli arayüz.
//  [STAThread]: WinForms ve kabuk COM nesneleri tek iş parçacıklı daire (STA) ister.
//  C5 (görünürlük): program kendini gizlemez, sistem tepsisine saklanmaz, otomatik
//  başlamaz, servis ya da zamanlanmış görev kurmaz. Yalnız kullanıcı açınca çalışır.
// =====================================================================================

using DiskTemizleyici.Arayuz;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal))
            return KomutSatiri.KomutSatiri.Calistir(args);

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Yakalanmamış bir hata olursa program sessizce kapanmasın: kullanıcıya göster ve günlüğe yaz.
        Application.ThreadException += (_, e) => HataGoster(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => HataGoster(e.ExceptionObject as Exception);

        Gunlukci.Yaz("Arayüz açıldı");
        Ayarlar.Oku();     // açık / karanlık tema tercihi (%LOCALAPPDATA%\DiskTemizleyici\ayarlar.txt)
        // Önce açılış ekranı (gerçek sistem sorguları, ~1 sn), sonra ana pencere.
        using (var acilis = new AcilisEkrani()) Application.Run(acilis);
        Application.Run(new AnaForm());
        Gunlukci.Yaz("Arayüz kapandı");
        return 0;
    }

    private static void HataGoster(Exception? e)
    {
        Gunlukci.Yaz("BEKLENMEYEN HATA: " + e);
        MessageBox.Show("Beklenmeyen bir hata oluştu. Ayrıntı günlük dosyasına yazıldı:\n" + Gunlukci.DosyaYolu +
                        "\n\n" + e?.Message, "Disk Temizleyici", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
