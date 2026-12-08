// =====================================================================================
//  TestKlasoru.cs — Her test için %TEMP% altında ayrı, geçici bir klasör.
//  Test bitince (Dispose) silinir. Testler sistem klasörlerine ve gerçek dosyalara DOKUNMAZ.
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Tarama;

namespace DiskTemizleyici.Tests;

public sealed class TestKlasoru : IDisposable
{
    public string Yol { get; } = Path.Combine(Path.GetTempPath(), "DT_Test_" + Guid.NewGuid().ToString("N")[..8]);
    private readonly List<string> _junctionlar = new();
    private readonly List<string> _ekKlasorler = new();

    public TestKlasoru() => Directory.CreateDirectory(Yol);

    public string Dosya(string ad, int boyut = 100, DateTime? zaman = null)
    {
        string y = Path.Combine(Yol, ad);
        Directory.CreateDirectory(Path.GetDirectoryName(y)!);
        File.WriteAllBytes(y, new byte[boyut]);
        File.SetLastWriteTime(y, zaman ?? DateTime.Now.AddDays(-2));
        return y;
    }

    /// <summary>Test klasörünü kök alan, tek kategorili bir beyaz liste ve kategori.</summary>
    public (Kategori Kat, BeyazListe Liste) Kategori()
    {
        var k = new Kategori { Kimlik = "test", Ad = "Test" };
        k.Kokler.Add(new TaramaKoku(Yol, "*", true));
        return (k, BeyazListe.KategorilerdenOlustur(new[] { k }));
    }

    /// <summary>Beyaz liste DIŞINDA bir klasör (test bitince silinir).</summary>
    public string DisKlasor()
    {
        string d = Path.Combine(Path.GetTempPath(), "DT_Dis_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(d);
        _ekKlasorler.Add(d);
        return d;
    }

    /// <summary>mklink /J ile junction oluşturur (standart kullanıcı yapabilir).</summary>
    public string Junction(string ad, string hedef)
    {
        string link = Path.Combine(Yol, ad);
        var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{hedef}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        p.WaitForExit();
        _junctionlar.Add(link);
        return link;
    }

    public void Dispose()
    {
        // Önce junction'ları kaldır (hedefin içi silinmesin), sonra klasörleri.
        foreach (var j in _junctionlar) try { Directory.Delete(j); } catch { }
        try { Directory.Delete(Yol, true); } catch { }
        foreach (var d in _ekKlasorler) try { Directory.Delete(d, true); } catch { }
    }
}
