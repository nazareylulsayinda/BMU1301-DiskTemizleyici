// =====================================================================================
//  SafeFindHandle.cs — FindFirstFileExW'nin döndürdüğü arama handle'ı için güvenli sarmalayıcı.
// -------------------------------------------------------------------------------------
//  Arama handle'ı sıradan bir dosya handle'ı DEĞİLDİR: CloseHandle ile değil FindClose ile
//  kapatılmalıdır. .NET'in hazır SafeFileHandle sınıfı CloseHandle çağırdığı için burada
//  kendi SafeHandle sınıfımızı yazıyoruz. "using" bloğu bittiğinde ReleaseHandle →
//  FindClose çağrılır; tarama yarıda iptal edilse bile handle sızmaz.
// =====================================================================================

using Microsoft.Win32.SafeHandles;

namespace DiskTemizleyici.Native;

public sealed class SafeFindHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    // P/Invoke bu kurucuyu kullanır (handle değerini kendisi yerleştirir).
    public SafeFindHandle() : base(ownsHandle: true) { }

    protected override bool ReleaseHandle()
    {
        Olcum.ApiSayaci.Artir("FindClose");
        return NativeMethods.FindClose(handle);
    }
}
