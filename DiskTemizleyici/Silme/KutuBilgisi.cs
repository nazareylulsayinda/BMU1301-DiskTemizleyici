// =====================================================================================
//  KutuBilgisi.cs — Geri Dönüşüm Kutusu ve sürücü boş alanı ölçümü.
// -------------------------------------------------------------------------------------
//  Önemli işletim sistemi gerçeği (ölçümle doğrulandı):
//  Bir dosyayı Geri Dönüşüm Kutusu'na "taşımak" ALAN AÇMAZ. Aynı birimdeki taşıma, NTFS'te
//  yalnızca bir YENİDEN ADLANDIRMADIR: dosya C:\$Recycle.Bin\<kullanıcı SID>\$Rxxxxxx.ext
//  adını alır, yanına orijinal yolu ve silinme zamanını tutan küçük bir $Ixxxxxx.ext yazılır.
//  Veri kümeleri yerinden kıpırdamaz. Alan, ancak kutudan kalıcı silinince açılır.
//  Bu yüzden arayüz iki değeri AYRI gösterir: "Taşınan boyut" ve "Diskte gerçekten açılan alan".
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;

namespace DiskTemizleyici.Silme;

public static class KutuBilgisi
{
    /// <summary>Sürücüdeki boş alan (bayt). GetDiskFreeSpaceExW.</summary>
    public static long BosAlan(string surucu = "C:\\")
    {
        ApiSayaci.Artir("GetDiskFreeSpaceExW");
        return NativeMethods.GetDiskFreeSpaceEx(surucu, out ulong kullanilabilir, out _, out _) ? (long)kullanilabilir : -1;
    }

    public static long ToplamAlan(string surucu = "C:\\")
    {
        ApiSayaci.Artir("GetDiskFreeSpaceExW");
        return NativeMethods.GetDiskFreeSpaceEx(surucu, out _, out ulong toplam, out _) ? (long)toplam : -1;
    }

    /// <summary>Geri Dönüşüm Kutusu'nun boyutu ve öğe sayısı (yalnız verilen sürücü).</summary>
    public static (long Boyut, long Adet) Kutu(string surucu = "C:\\")
    {
        var bilgi = new NativeMethods.SHQUERYRBINFO { cbSize = Marshal.SizeOf<NativeMethods.SHQUERYRBINFO>() };
        ApiSayaci.Artir("SHQueryRecycleBinW");
        int hr = NativeMethods.SHQueryRecycleBin(surucu, ref bilgi);
        return hr == 0 ? (bilgi.i64Size, bilgi.i64NumItems) : (-1, -1);
    }
}
