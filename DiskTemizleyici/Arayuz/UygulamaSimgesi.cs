// =====================================================================================
//  UygulamaSimgesi.cs — Pencerenin, görev çubuğunun ve Alt+Tab'ın simgesi.
// -------------------------------------------------------------------------------------
//  Simge exe'nin içine gömülü kaynak olarak konur (csproj: EmbeddedResource). .ico dosyası
//  16'dan 256 piksele kadar 8 boyut içerir; Windows ekran ölçeğine uyan boyutu seçer.
//  Kaynak okunamazsa (beklenmez) Windows'un genel uygulama simgesi kullanılır.
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

public static class UygulamaSimgesi
{
    private static Icon? _simge;

    public static Icon Al()
    {
        if (_simge != null) return _simge;
        try
        {
            using var akis = typeof(UygulamaSimgesi).Assembly.GetManifestResourceStream("uygulama.ico");
            _simge = akis != null ? new Icon(akis) : SystemIcons.Application;
        }
        catch { _simge = SystemIcons.Application; }
        return _simge;
    }
}
