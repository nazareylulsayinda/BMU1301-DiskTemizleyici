// =====================================================================================
//  SurecOlcer.cs — C2: "CPU süresinin ne kadarı kernel'de geçti?" ve bağlam değişimi.
// -------------------------------------------------------------------------------------
//  Bir işin ÖNCESİNDE ve SONRASINDA "anlık görüntü" alınır, fark hesaplanır:
//    * GetProcessTimes   → process'in kernel modunda ve user modunda harcadığı CPU süresi
//    * GetProcessIoCounters → okuma/yazma/diğer G/Ç işlem sayıları
//    * NtQuerySystemInformation(5) → thread'lerin bağlam değişimi (context switch) toplamı
//    * Stopwatch          → duvar saati süresi
//    * ApiSayaci          → uygulama içi Win32 çağrı sayıları
//
//  DİKKAT (ölçüldü): GetProcessTimes'ın çözünürlüğü ~15,6 ms'dir (zamanlayıcı kesmesi).
//  Küçük klasörlerde kernel süresi 0 çıkabilir; bu yüzden kernel/user ölçümü büyük
//  klasörde (gerçek %TEMP%, ~57.000 dosya) ve 5 tekrarla yapılır.
// =====================================================================================

using System.Diagnostics;
using DiskTemizleyici.Native;

namespace DiskTemizleyici.Olcum;

/// <summary>Belli bir andaki process sayaçları.</summary>
public sealed class SurecAnlik
{
    public long Kernel100ns;   // kernel modunda harcanan CPU (100 ns birimi)
    public long User100ns;     // user modunda harcanan CPU
    public long BaglamDegisimi;// bütün thread'lerin bağlam değişimi toplamı
    public NativeMethods.IO_COUNTERS Io;
    public long ZamanDamgasi;  // Stopwatch.GetTimestamp()
    public Dictionary<string, long> Api = new();

    /// <summary>Şu anki process durumunu ölçer.</summary>
    public static SurecAnlik Al()
    {
        var a = new SurecAnlik();
        ApiSayaci.Artir("GetProcessTimes");
        NativeMethods.GetProcessTimes(NativeMethods.GetCurrentProcess(), out _, out _, out a.Kernel100ns, out a.User100ns);
        ApiSayaci.Artir("GetProcessIoCounters");
        NativeMethods.GetProcessIoCounters(NativeMethods.GetCurrentProcess(), out a.Io);
        a.BaglamDegisimi = Olcum.BaglamDegisimi.KendiProcessim();
        a.Api = ApiSayaci.AnlikGoruntu();
        a.ZamanDamgasi = Stopwatch.GetTimestamp();
        return a;
    }
}

/// <summary>İki anlık görüntü arasındaki fark = bir işin maliyeti.</summary>
public sealed class SurecFarki
{
    public double DuvarMs;
    public double KernelMs;
    public double UserMs;
    public long BaglamDegisimi;
    public ulong OkumaIslem, YazmaIslem, DigerIslem;
    public List<KeyValuePair<string, long>> ApiCagrilari = new();

    /// <summary>CPU süresinin yüzde kaçı kernel modunda geçti.</summary>
    public double KernelYuzde => (KernelMs + UserMs) > 0 ? 100.0 * KernelMs / (KernelMs + UserMs) : 0;
    public long ToplamApi => ApiCagrilari.Sum(k => k.Value);

    public static SurecFarki Hesapla(SurecAnlik once, SurecAnlik sonra) => new()
    {
        DuvarMs = (sonra.ZamanDamgasi - once.ZamanDamgasi) * 1000.0 / Stopwatch.Frequency,
        KernelMs = (sonra.Kernel100ns - once.Kernel100ns) / 10_000.0,
        UserMs = (sonra.User100ns - once.User100ns) / 10_000.0,
        BaglamDegisimi = Math.Max(0, sonra.BaglamDegisimi - once.BaglamDegisimi),
        OkumaIslem = sonra.Io.ReadOperationCount - once.Io.ReadOperationCount,
        YazmaIslem = sonra.Io.WriteOperationCount - once.Io.WriteOperationCount,
        DigerIslem = sonra.Io.OtherOperationCount - once.Io.OtherOperationCount,
        ApiCagrilari = ApiSayaci.Fark(once.Api, sonra.Api),
    };
}
