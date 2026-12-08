// =====================================================================================
//  AlanAnalizcisi.cs — B4: "Dosyanın mantıksal boyutu" ile "diskte kapladığı alan" farkı.
// -------------------------------------------------------------------------------------
//  Bir dosyanın boyutu (Explorer'daki "Boyut") ile diskte kapladığı yer ("Diskteki boyut")
//  çoğu zaman farklıdır. Nedenleri (NTFS):
//
//   1. KÜME (cluster) İSRAFI (slack): NTFS diski 4096 baytlık kümelere böler; 4097 baytlık
//      dosya 2 küme = 8192 bayt kaplar. Boşa giden 4095 bayta "slack" denir.
//   2. MFT İÇİNDE DURAN (resident) DOSYA: çok küçük dosyaların (~700 bayttan az) içeriği
//      Master File Table kaydının İÇİNE yazılır; hiç küme ayrılmaz → diskte 0 ek alan.
//      DİKKAT (ölçüldü): NTFS bu dosyalar için AllocationSize'ı 0 değil, 8'e yuvarlanmış
//      boyut olarak döndürür. Bu yüzden kural:
//        Boyut > 0  &&  AllocationSize < küme  &&  sıkıştırılmamış  &&  seyrek değil  → MFT içi.
//   3. NTFS SIKIŞTIRMASI: dosya sıkıştırılmışsa CompressedFileSize mantıksal boyuttan küçüktür.
//   4. SEYREK (sparse) DOSYA: sıfırlarla dolu bölgeler için küme ayrılmaz (64 MB → 0 B olabilir).
//   5. HARD LINK: aynı veriye birden çok ad. NumberOfLinks > 1 ise BİR adı silmek alan AÇMAZ;
//      veri, son ad da silinene kadar diskte kalır.
//
//  Kullanılan çağrılar:
//   CreateFileW(FILE_READ_ATTRIBUTES, paylaşım okuma|yazma|silme, OPEN_REPARSE_POINT)
//     → yalnız öznitelik okuma hakkı ister; bu yüzden BAŞKASININ KİLİTLİ TUTTUĞU dosyada da açılır
//       (paylaşım denetimi yalnız okuma/yazma/silme verisi isteyen açılışları engeller).
//   GetFileInformationByHandleEx(FileStandardInfo)    → EndOfFile, AllocationSize, NumberOfLinks
//   GetFileInformationByHandleEx(FileCompressionInfo) → CompressedFileSize (sıkıştırılmış/seyrek)
//   GetDiskFreeSpaceW → küme boyutu = sektör/küme × bayt/sektör
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;

namespace DiskTemizleyici.Alan;

public enum AlanTuru { Normal, Bos, MftIci, Sikistirilmis, Seyrek, Hata }

/// <summary>Bir dosyanın alan analizi sonucu.</summary>
public sealed class AlanBilgisi
{
    public long Mantiksal;         // EndOfFile
    public long AllocationSize;    // NTFS'in bildirdiği ayrılan boyut
    public long SikistirilmisBoyut = -1; // FileCompressionInfo (yalnız sıkıştırılmış/seyrek)
    public long Diskte;            // bizim hesapladığımız GERÇEK diskte kaplanan alan
    public long NaifTahmin;        // ceil(boyut/küme)×küme: "her dosya en az bir küme" varsayımı
    public uint LinkSayisi;
    public AlanTuru Tur;
    public int HataKodu;

    /// <summary>Küme israfı: kümeye yuvarlamadan kaynaklanan boş bayt (yalnız normal dosyalarda).</summary>
    public long KumeIsrafi => Tur == AlanTuru.Normal && Diskte > Mantiksal ? Diskte - Mantiksal : 0;

    /// <summary>Sıkıştırma/seyreklik sayesinde kazanılan bayt.</summary>
    public long Kazanc => (Tur == AlanTuru.Sikistirilmis || Tur == AlanTuru.Seyrek) && Mantiksal > Diskte ? Mantiksal - Diskte : 0;

    public string TurAdi => Tur switch
    {
        AlanTuru.Normal => "Normal",
        AlanTuru.Bos => "Boş (0 B)",
        AlanTuru.MftIci => "MFT içinde",
        AlanTuru.Sikistirilmis => "NTFS sıkıştırılmış",
        AlanTuru.Seyrek => "Seyrek (sparse)",
        _ => "Okunamadı",
    };
}

public static class AlanAnalizcisi
{
    private static readonly Dictionary<string, long> _kumeOnbellek = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Yolun bulunduğu sürücünün küme boyutu (bayt). Okunamazsa 4096 varsayılır.</summary>
    public static long KumeBoyutu(string yol)
    {
        string kok = Path.GetPathRoot(Path.GetFullPath(yol)) ?? "C:\\";
        lock (_kumeOnbellek)
        {
            if (_kumeOnbellek.TryGetValue(kok, out long k)) return k;
            ApiSayaci.Artir("GetDiskFreeSpaceW");
            k = NativeMethods.GetDiskFreeSpace(kok, out uint spc, out uint bps, out _, out _) ? (long)spc * bps : 4096;
            _kumeOnbellek[kok] = k;
            return k;
        }
    }

    /// <summary>
    /// Saf hesap (test edilebilir): NTFS'in verdiği sayılardan gerçek disk alanını ve türü çıkarır.
    /// </summary>
    public static AlanBilgisi Siniflandir(long mantiksal, long allocation, long sikistirilmis, uint oznitelik, uint linkler, long kume)
    {
        var a = new AlanBilgisi { Mantiksal = mantiksal, AllocationSize = allocation, SikistirilmisBoyut = sikistirilmis, LinkSayisi = linkler };
        a.NaifTahmin = mantiksal == 0 ? 0 : (mantiksal + kume - 1) / kume * kume;

        bool sikistirilmisMi = (oznitelik & NativeMethods.FILE_ATTRIBUTE_COMPRESSED) != 0;
        bool seyrekMi = (oznitelik & NativeMethods.FILE_ATTRIBUTE_SPARSE_FILE) != 0;

        if (mantiksal == 0 && allocation == 0) { a.Tur = AlanTuru.Bos; a.Diskte = 0; }
        else if (seyrekMi) { a.Tur = AlanTuru.Seyrek; a.Diskte = sikistirilmis >= 0 ? sikistirilmis : allocation; }
        else if (sikistirilmisMi) { a.Tur = AlanTuru.Sikistirilmis; a.Diskte = sikistirilmis >= 0 ? sikistirilmis : allocation; }
        else if (mantiksal > 0 && allocation < kume) { a.Tur = AlanTuru.MftIci; a.Diskte = 0; } // küme ayrılmadı
        else { a.Tur = AlanTuru.Normal; a.Diskte = allocation; }
        return a;
    }

    /// <summary>Dosyayı handle ile açıp NTFS'ten gerçek alan bilgisini okur (öznitelik bilinmiyorsa önce okunur).</summary>
    public static AlanBilgisi Olc(string yol, long kume)
    {
        ApiSayaci.Artir("GetFileAttributesW");
        uint oz = NativeMethods.GetFileAttributes(NativeMethods.UzunYol(yol));
        if (oz == NativeMethods.INVALID_FILE_ATTRIBUTES)
            return new AlanBilgisi { Tur = AlanTuru.Hata, HataKodu = Marshal.GetLastWin32Error(), Diskte = -1 };
        return Olc(yol, oz, kume);
    }

    /// <summary>Taramada öznitelik zaten bilindiğinden, ek GetFileAttributes çağrısı yapmayan hızlı sürüm.</summary>
    public static AlanBilgisi Olc(string yol, uint oznitelik, long kume)
    {
        ApiSayaci.Artir("CreateFileW");
        using SafeHandleSayacli h = new(NativeMethods.CreateFile(NativeMethods.UzunYol(yol),
            NativeMethods.FILE_READ_ATTRIBUTES, NativeMethods.FILE_SHARE_ALL, IntPtr.Zero,
            NativeMethods.OPEN_EXISTING, NativeMethods.FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero));
        if (h.Handle.IsInvalid)
            return new AlanBilgisi { Tur = AlanTuru.Hata, HataKodu = Marshal.GetLastWin32Error(), Diskte = -1 };

        ApiSayaci.Artir("GetFileInformationByHandleEx");
        if (!NativeMethods.GetFileInformationByHandleEx_Standard(h.Handle, NativeMethods.FileStandardInfo,
                out var std, (uint)Marshal.SizeOf<NativeMethods.FILE_STANDARD_INFO>()))
            return new AlanBilgisi { Tur = AlanTuru.Hata, HataKodu = Marshal.GetLastWin32Error(), Diskte = -1 };

        long sikistirilmis = -1;
        if ((oznitelik & (NativeMethods.FILE_ATTRIBUTE_COMPRESSED | NativeMethods.FILE_ATTRIBUTE_SPARSE_FILE)) != 0)
        {
            ApiSayaci.Artir("GetFileInformationByHandleEx");
            if (NativeMethods.GetFileInformationByHandleEx_Compression(h.Handle, NativeMethods.FileCompressionInfo,
                    out var ci, (uint)Marshal.SizeOf<NativeMethods.FILE_COMPRESSION_INFO>()))
                sikistirilmis = ci.CompressedFileSize;
        }
        return Siniflandir(std.EndOfFile, std.AllocationSize, sikistirilmis, oznitelik, std.NumberOfLinks, kume);
    }
}

/// <summary>
/// SafeFileHandle'ı "using" ile kapatırken CloseHandle çağrısını da sayan küçük sarmalayıcı (C1 sayacı için).
/// </summary>
public readonly struct SafeHandleSayacli : IDisposable
{
    public Microsoft.Win32.SafeHandles.SafeFileHandle Handle { get; }
    public SafeHandleSayacli(Microsoft.Win32.SafeHandles.SafeFileHandle h) => Handle = h;
    public void Dispose()
    {
        if (!Handle.IsInvalid && !Handle.IsClosed) ApiSayaci.Artir("CloseHandle");
        Handle.Dispose();
    }
}
