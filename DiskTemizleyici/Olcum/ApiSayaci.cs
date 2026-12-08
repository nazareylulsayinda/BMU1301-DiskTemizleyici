// =====================================================================================
//  ApiSayaci.cs — Uygulama içi "system call" sayacı (C1).
// -------------------------------------------------------------------------------------
//  Her Win32 çağrısından hemen önce ApiSayaci.Artir("Adı") çağrılır. Böylece Process
//  Monitor açmadan da "tarama sırasında kaç kez FindNextFileW çağırdım?" sorusunun
//  cevabı elimizde olur. Procmon ise aynı işi KERNEL tarafından (IRP düzeyinde) görür;
//  ikisini karşılaştırmak raporda C1'in kanıtıdır (bkz. OLCUM_REHBERI.md).
//
//  Önemli fark: Win32 çağrısı sayısı ≠ kernel'e giriş sayısı. Örneğin FindNextFileW,
//  FindFirstFileExW'nin kernel'den aldığı tamponda hâlâ girdi varsa kernel'e HİÇ inmez
//  (kullanıcı modunda tampondan okur). LARGE_FETCH bu yüzden kernel geçişini azaltır.
// =====================================================================================

using System.Collections.Concurrent;

namespace DiskTemizleyici.Olcum;

public static class ApiSayaci
{
    // Çok iş parçacıklı erişime dayanıklı sözlük: API adı → çağrı sayısı
    private static readonly ConcurrentDictionary<string, long> _sayac = new(StringComparer.Ordinal);

    /// <summary>Bir API çağrısını sayar.</summary>
    public static void Artir(string api, long adet = 1) => _sayac.AddOrUpdate(api, adet, (_, eski) => eski + adet);

    /// <summary>Sayaçların o anki kopyası (ölçümün başında ve sonunda alınır, fark hesaplanır).</summary>
    public static Dictionary<string, long> AnlikGoruntu() => new(_sayac, StringComparer.Ordinal);

    /// <summary>İki anlık görüntü arasındaki farkı, en çok çağrılandan aza sıralı verir.</summary>
    public static List<KeyValuePair<string, long>> Fark(Dictionary<string, long> once, Dictionary<string, long> sonra)
    {
        var sonuc = new List<KeyValuePair<string, long>>();
        foreach (var (ad, deger) in sonra)
        {
            once.TryGetValue(ad, out long eski);
            if (deger - eski > 0) sonuc.Add(new(ad, deger - eski));
        }
        sonuc.Sort((a, b) => b.Value.CompareTo(a.Value));
        return sonuc;
    }

    /// <summary>
    /// Her API'nin kullanıcı modundan kernel'e giden yolu (C1 tablosu).
    /// Kaynak: Windows Internals 7. baskı, Bölüm 6 (I/O sistemi) ve Microsoft Learn belgeleri.
    /// Bu yollar Procmon "Stack" sekmesinde doğrulanabilir (OLCUM_REHBERI.md).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> KernelYolu = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["FindFirstFileExW"] = "kernelbase → ntdll!NtOpenFile + NtQueryDirectoryFileEx → I/O Manager → NTFS IRP_MJ_DIRECTORY_CONTROL",
        ["FindNextFileW"] = "kernelbase (tampon boşsa) → ntdll!NtQueryDirectoryFileEx → I/O Manager → NTFS IRP_MJ_DIRECTORY_CONTROL",
        ["FindClose"] = "kernelbase → ntdll!NtClose → Object Manager → IRP_MJ_CLEANUP / IRP_MJ_CLOSE",
        ["CreateFileW"] = "kernelbase → ntdll!NtCreateFile → I/O Manager (IoCheckShareAccess) → NTFS IRP_MJ_CREATE",
        ["GetFileInformationByHandleEx"] = "kernelbase → ntdll!NtQueryInformationFile → I/O Manager → NTFS IRP_MJ_QUERY_INFORMATION",
        ["CloseHandle"] = "kernelbase → ntdll!NtClose → Object Manager → IRP_MJ_CLEANUP + IRP_MJ_CLOSE",
        ["GetFileAttributesW"] = "kernelbase → ntdll!NtQueryAttributesFile → I/O Manager → NTFS (IRP_MJ_CREATE + QUERY_INFORMATION + CLOSE)",
        ["GetDiskFreeSpaceExW"] = "kernelbase → ntdll!NtQueryVolumeInformationFile → NTFS IRP_MJ_QUERY_VOLUME_INFORMATION",
        ["GetDiskFreeSpaceW"] = "kernelbase → ntdll!NtQueryVolumeInformationFile → NTFS IRP_MJ_QUERY_VOLUME_INFORMATION",
        ["IFileOperation.PerformOperations"] = "shell32 kopyalama motoru → NtSetInformationFile(FileRenameInformation) → NTFS IRP_MJ_SET_INFORMATION ($Recycle.Bin'e yeniden adlandırma)",
        ["SHFileOperationW"] = "shell32 → (IFileOperation ile aynı motor) → NtSetInformationFile → IRP_MJ_SET_INFORMATION",
        ["SHQueryRecycleBinW"] = "shell32 → $Recycle.Bin\\<SID> klasörünün taranması (NtQueryDirectoryFileEx)",
        ["RmStartSession"] = "rstrtmgr.dll → oturum nesnesi (kullanıcı modu)",
        ["RmRegisterResources"] = "rstrtmgr.dll → kaynak listesi (kullanıcı modu)",
        ["RmGetList"] = "rstrtmgr.dll → NtQueryInformationFile(FileProcessIdsUsingFileInformation) + NtQuerySystemInformation",
        ["RmEndSession"] = "rstrtmgr.dll → oturumun kapatılması",
        ["MoveFileExW"] = "kernelbase → (DELAY_UNTIL_REBOOT) ntdll!NtOpenKey + NtSetValueKey → Configuration Manager (registry)",
        ["RegGetValueW"] = "advapi32/kernelbase → ntdll!NtOpenKey + NtQueryValueKey → Configuration Manager",
        ["RegSetValueExW"] = "kernelbase → ntdll!NtSetValueKey → Configuration Manager",
        ["DeleteFileW"] = "kernelbase → ntdll!NtOpenFile + NtSetInformationFile(FileDispositionInformationEx) → IRP_MJ_SET_INFORMATION",
        ["GetProcessTimes"] = "kernelbase → ntdll!NtQueryInformationProcess(ProcessTimes)",
        ["GetProcessIoCounters"] = "kernelbase → ntdll!NtQueryInformationProcess(ProcessIoCounters)",
        ["NtQuerySystemInformation"] = "ntdll!NtQuerySystemInformation → syscall → kernel (SystemProcessInformation)",
        ["GetTokenInformation"] = "advapi32/kernelbase → ntdll!NtQueryInformationToken → Security Reference Monitor",
        ["DeviceIoControl"] = "kernelbase → ntdll!NtFsControlFile → NTFS IRP_MJ_FILE_SYSTEM_CONTROL",
    };

    public static string YolunuGetir(string api) => KernelYolu.TryGetValue(api, out var y) ? y : "-";
}
