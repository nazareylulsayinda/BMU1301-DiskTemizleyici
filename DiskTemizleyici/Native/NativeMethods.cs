// =====================================================================================
//  NativeMethods.cs  —  BÜTÜN Win32 / NT API bildirimleri bu dosyada toplanır.
// -------------------------------------------------------------------------------------
//  Neden tek dosya?  Sunumda "programım işletim sistemine hangi kapılardan giriyor?"
//  sorusunun cevabı tek bir yerde görünsün diye. C# kodu bu fonksiyonları P/Invoke
//  (Platform Invoke) ile çağırır: .NET, parametreleri yerel (native) biçime çevirir ve
//  kernel32.dll / ntdll.dll gibi DLL'lerdeki fonksiyonu doğrudan çalıştırır.
//
//  Kurallar:
//   * SetLastError = true  → Win32 hatası (GetLastError) Marshal.GetLastWin32Error ile okunur.
//   * Handle'lar SafeHandle ile tutulur → "using" bloğu bitince CloseHandle/FindClose
//     kendiliğinden çağrılır, istisna olsa bile handle sızmaz.
//   * Yalnız "W" (Unicode) sürümler kullanılır → Türkçe karakterli yollar bozulmaz.
// =====================================================================================

using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DiskTemizleyici.Native;

public static class NativeMethods
{
    // ---------------------------------------------------------------------------------
    //  SABİTLER (Windows SDK başlık dosyalarındaki değerler)
    // ---------------------------------------------------------------------------------

    // Win32 hata kodları (winerror.h)
    public const int ERROR_SUCCESS = 0;
    public const int ERROR_FILE_NOT_FOUND = 2;
    public const int ERROR_PATH_NOT_FOUND = 3;
    public const int ERROR_ACCESS_DENIED = 5;
    public const int ERROR_SHARING_VIOLATION = 32;   // B1: başka process paylaşım izni vermemiş
    public const int ERROR_LOCK_VIOLATION = 33;      // dosyanın bir bölgesi kilitli (LockFile)
    public const int ERROR_NO_MORE_FILES = 18;
    public const int ERROR_MORE_DATA = 234;

    // Dosya öznitelikleri (winnt.h)
    public const uint FILE_ATTRIBUTE_READONLY = 0x00000001;
    public const uint FILE_ATTRIBUTE_HIDDEN = 0x00000002;
    public const uint FILE_ATTRIBUTE_SYSTEM = 0x00000004;
    public const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;
    public const uint FILE_ATTRIBUTE_SPARSE_FILE = 0x00000200;      // seyrek dosya
    public const uint FILE_ATTRIBUTE_REPARSE_POINT = 0x00000400;    // junction / symlink / bulut
    public const uint FILE_ATTRIBUTE_COMPRESSED = 0x00000800;       // NTFS sıkıştırması
    public const uint FILE_ATTRIBUTE_OFFLINE = 0x00001000;          // içerik diskte değil
    public const uint FILE_ATTRIBUTE_RECALL_ON_OPEN = 0x00040000;   // bulut yer tutucu
    public const uint FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS = 0x00400000; // OneDrive vb.
    public const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFF;

    // Erişim hakları
    public const uint DELETE = 0x00010000;              // "bu dosyayı silmek istiyorum"
    public const uint FILE_READ_ATTRIBUTES = 0x0080;    // yalnız öznitelik okumak (en hafif açılış)
    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;

    // Paylaşım kipleri: "ben açıkken başkaları ne yapabilir?"
    public const uint FILE_SHARE_READ = 0x1;
    public const uint FILE_SHARE_WRITE = 0x2;
    public const uint FILE_SHARE_DELETE = 0x4;
    public const uint FILE_SHARE_ALL = FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE;

    public const uint OPEN_EXISTING = 3;
    public const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;   // klasör açabilmek için
    public const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000; // bağlantıyı İZLEME, kendisini aç

    // FindFirstFileEx ayarları
    public enum FINDEX_INFO_LEVELS { FindExInfoStandard = 0, FindExInfoBasic = 1 }
    public enum FINDEX_SEARCH_OPS { FindExSearchNameMatch = 0, FindExSearchLimitToDirectories = 1 }
    public const uint FIND_FIRST_EX_LARGE_FETCH = 0x2; // kernel'den tek seferde daha büyük tampon iste

    // MoveFileEx bayrakları
    public const uint MOVEFILE_DELAY_UNTIL_REBOOT = 0x4; // B3: işlemi yeniden başlatmaya bırak

    // GetFileInformationByHandleEx sınıfları (FILE_INFO_BY_HANDLE_CLASS)
    public const int FileStandardInfo = 1;
    public const int FileCompressionInfo = 8;

    // Registry
    public static readonly IntPtr HKEY_LOCAL_MACHINE = new(unchecked((int)0x80000002));
    public const uint RRF_RT_ANY = 0x0000FFFF;
    public const uint REG_MULTI_SZ = 7;
    public const int KEY_QUERY_VALUE = 0x0001;
    public const int KEY_SET_VALUE = 0x0002;

    // DeviceIoControl kodları (NTFS)
    public const uint FSCTL_SET_COMPRESSION = 0x0009C040;
    public const uint FSCTL_SET_SPARSE = 0x000900C4;
    public const ushort COMPRESSION_FORMAT_DEFAULT = 1;

    // NT durum kodları
    public const uint STATUS_INFO_LENGTH_MISMATCH = 0xC0000004;

    // ---------------------------------------------------------------------------------
    //  YAPILAR (struct) — bellekteki düzenleri C'deki karşılıklarıyla birebir aynıdır.
    // ---------------------------------------------------------------------------------

    /// <summary>FILETIME: 1601'den beri 100 ns aralık sayısı, iki 32 bitlik parça.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FILETIME
    {
        public uint Low;
        public uint High;
        public long ToLong() => ((long)High << 32) | Low;
    }

    /// <summary>FindFirstFileExW / FindNextFileW'nin doldurduğu dizin girdisi.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WIN32_FIND_DATAW
    {
        public uint dwFileAttributes;
        public FILETIME ftCreationTime;
        public FILETIME ftLastAccessTime;
        public FILETIME ftLastWriteTime;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint dwReserved0;   // reparse point ise burada "reparse tag" bulunur
        public uint dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string cAlternateFileName;
    }

    /// <summary>
    /// FILE_STANDARD_INFO (B4 için asıl kaynak):
    ///  AllocationSize = dosyaya ayrılan alan (kümeye yuvarlanmış), EndOfFile = mantıksal boyut,
    ///  NumberOfLinks = hard link sayısı.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FILE_STANDARD_INFO
    {
        public long AllocationSize;
        public long EndOfFile;
        public uint NumberOfLinks;
        public byte DeletePending;
        public byte Directory;
    }

    /// <summary>FILE_COMPRESSION_INFO: sıkıştırılmış/seyrek dosyanın diskte GERÇEKTEN kapladığı bayt.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct FILE_COMPRESSION_INFO
    {
        public long CompressedFileSize;
        public ushort CompressionFormat;
        public byte CompressionUnitShift;
        public byte ChunkShift;
        public byte ClusterShift;
        public byte Reserved0, Reserved1, Reserved2;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
        public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;      // Geri Dönüşüm Kutusu'ndaki toplam bayt
        public long i64NumItems;  // öğe sayısı
    }

    // ---------------------------------------------------------------------------------
    //  DOSYA SİSTEMİ — tarama (kernel32.dll)
    //  FindFirstFileExW → ntdll!NtOpenFile + NtQueryDirectoryFileEx → I/O Manager
    //                   → NTFS sürücüsü (IRP_MJ_DIRECTORY_CONTROL)
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "FindFirstFileExW")]
    public static extern SafeFindHandle FindFirstFileEx(
        string lpFileName,
        FINDEX_INFO_LEVELS fInfoLevelId,
        out WIN32_FIND_DATAW lpFindFileData,
        FINDEX_SEARCH_OPS fSearchOp,
        IntPtr lpSearchFilter,
        uint dwAdditionalFlags);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "FindNextFileW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool FindNextFile(SafeFindHandle hFindFile, out WIN32_FIND_DATAW lpFindFileData);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool FindClose(IntPtr hFindFile);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFileAttributesW")]
    public static extern uint GetFileAttributes(string lpFileName);

    // ---------------------------------------------------------------------------------
    //  DOSYA AÇMA ve BİLGİ — B1 (kilit) ve B4 (alan)
    //  CreateFileW → ntdll!NtCreateFile → I/O Manager → NTFS (IRP_MJ_CREATE)
    //  Paylaşım kipi denetimi tam burada, kernel'de (IoCheckShareAccess) yapılır.
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateFileW")]
    public static extern SafeFileHandle CreateFile(
        string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
        uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    // GetFileInformationByHandleEx → ntdll!NtQueryInformationFile → IRP_MJ_QUERY_INFORMATION
    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "GetFileInformationByHandleEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetFileInformationByHandleEx_Standard(
        SafeFileHandle hFile, int fileInformationClass, out FILE_STANDARD_INFO info, uint size);

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "GetFileInformationByHandleEx")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetFileInformationByHandleEx_Compression(
        SafeFileHandle hFile, int fileInformationClass, out FILE_COMPRESSION_INFO info, uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "DeleteFileW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteFile(string lpFileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CreateHardLinkW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CreateHardLink(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeviceIoControl(
        SafeFileHandle hDevice, uint dwIoControlCode, ref ushort lpInBuffer, uint nInBufferSize,
        IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true, EntryPoint = "DeviceIoControl")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeviceIoControlBos(
        SafeFileHandle hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize,
        IntPtr lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

    // ---------------------------------------------------------------------------------
    //  SÜRÜCÜ ALANI
    //  GetDiskFreeSpaceExW → ntdll!NtQueryVolumeInformationFile (FileFsSizeInformation)
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetDiskFreeSpaceExW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetDiskFreeSpaceEx(
        string lpDirectoryName, out ulong freeBytesAvailable, out ulong totalBytes, out ulong totalFreeBytes);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetDiskFreeSpaceW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetDiskFreeSpace(
        string lpRootPathName, out uint sectorsPerCluster, out uint bytesPerSector,
        out uint numberOfFreeClusters, out uint totalNumberOfClusters);

    // ---------------------------------------------------------------------------------
    //  YENİDEN BAŞLATMADA SİLME — B3
    //  MoveFileExW(yol, NULL, MOVEFILE_DELAY_UNTIL_REBOOT) dosyayı HEMEN silmez:
    //  HKLM\...\Session Manager\PendingFileRenameOperations değerine "\??\yol" + "" ekler.
    //  Bilgisayar açılırken smss.exe (Session Manager) bu listeyi programlar açılmadan uygular.
    //  HKLM'ye yazmak yönetici ister → standart kullanıcıda ERROR_ACCESS_DENIED (5).
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "MoveFileExW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool MoveFileEx(string lpExistingFileName, string? lpNewFileName, uint dwFlags);

    // RegGetValueW: ham baytları okuruz (REG_MULTI_SZ içindeki boş dizeler kaybolmasın diye).
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegGetValueW")]
    public static extern int RegGetValue(
        IntPtr hkey, string lpSubKey, string lpValue, uint dwFlags,
        out uint pdwType, byte[]? pvData, ref uint pcbData);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegOpenKeyExW")]
    public static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int samDesired, out IntPtr phkResult);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegSetValueExW")]
    public static extern int RegSetValueEx(IntPtr hKey, string lpValueName, int reserved, uint dwType, byte[] lpData, int cbData);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegDeleteValueW")]
    public static extern int RegDeleteValue(IntPtr hKey, string lpValueName);

    [DllImport("advapi32.dll")]
    public static extern int RegCloseKey(IntPtr hKey);

    // ---------------------------------------------------------------------------------
    //  RESTART MANAGER — B2: "Bu dosyayı hangi process tutuyor?"  (rstrtmgr.dll)
    //  Akış: RmStartSession → RmRegisterResources → RmGetList → RmEndSession
    // ---------------------------------------------------------------------------------

    public const int CCH_RM_SESSION_KEY = 32;
    public const int CCH_RM_MAX_APP_NAME = 255;
    public const int CCH_RM_MAX_SVC_NAME = 63;

    public enum RM_APP_TYPE
    {
        RmUnknownApp = 0, RmMainWindow = 1, RmOtherWindow = 2, RmService = 3,
        RmExplorer = 4, RmConsole = 5, RmCritical = 1000
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public FILETIME ProcessStartTime; // PID tekrar kullanılabilir; başlama zamanıyla tekilleşir
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)] public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)] public string strServiceShortName;
        public RM_APP_TYPE ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)] public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    public static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    public static extern int RmRegisterResources(
        uint dwSessionHandle, uint nFiles, string[] rgsFilenames,
        uint nApplications, IntPtr rgApplications, uint nServices, string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll")]
    public static extern int RmGetList(
        uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo,
        [In, Out] RM_PROCESS_INFO[]? rgAffectedApps, ref uint lpdwRebootReasons);

    [DllImport("rstrtmgr.dll")]
    public static extern int RmEndSession(uint pSessionHandle);

    // ---------------------------------------------------------------------------------
    //  PROCESS ve TOKEN — C2 (kernel/user süresi) ve C3 (izin modeli)
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll")]
    public static extern IntPtr GetCurrentProcess(); // sahte handle (-1), kapatılması gerekmez

    // GetProcessTimes → ntdll!NtQueryInformationProcess(ProcessTimes)
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetProcessTimes(
        IntPtr hProcess, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetProcessIoCounters(IntPtr hProcess, out IO_COUNTERS counters);

    // NtQuerySystemInformation: doğrudan ntdll'deki sistem çağrısı (Win32 sarmalayıcısı yok).
    [DllImport("ntdll.dll")]
    public static extern uint NtQuerySystemInformation(int infoClass, IntPtr buffer, int length, out int returnLength);

    public const uint TOKEN_QUERY = 0x0008;
    public const int TokenElevationType = 18;
    public const int TokenElevation = 20;
    public const int TokenIntegrityLevel = 25;

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    // GetTokenInformation → ntdll!NtQueryInformationToken
    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetTokenInformation(
        IntPtr tokenHandle, int tokenInformationClass, IntPtr tokenInformation, int length, out int returnLength);

    [DllImport("advapi32.dll")]
    public static extern IntPtr GetSidSubAuthorityCount(IntPtr pSid);

    [DllImport("advapi32.dll")]
    public static extern IntPtr GetSidSubAuthority(IntPtr pSid, uint nSubAuthority);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(IntPtr handle);

    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder exeName, ref int size);

    // ---------------------------------------------------------------------------------
    //  KABUK (shell32.dll) — Geri Dönüşüm Kutusu
    // ---------------------------------------------------------------------------------

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHQueryRecycleBinW")]
    public static extern int SHQueryRecycleBin(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    public static extern int SHCreateItemFromParsingName(
        string pszPath, IntPtr pbc, [In] ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

    // SHFileOperationW: IFileOperation başarısız olursa kullanılan eski (yedek) yol.
    public const uint FO_DELETE = 3;
    public const ushort FOF_SILENT = 0x0004;
    public const ushort FOF_NOCONFIRMATION = 0x0010;
    public const ushort FOF_ALLOWUNDO = 0x0040;          // = Geri Dönüşüm Kutusu'na gönder
    public const ushort FOF_NOERRORUI = 0x0400;
    public const ushort FOF_WANTNUKEWARNING = 0x4000;    // kutuya sığmazsa sessizce kalıcı silme, UYAR

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SHFILEOPSTRUCTW
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;   // ÇİFT '\0' ile biten yol listesi
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    public static extern int SHFileOperation(ref SHFILEOPSTRUCTW lpFileOp);

    // ---------------------------------------------------------------------------------
    //  Konsol (komut satırı modu için): GUI exe'si, kendisini başlatan terminale bağlanır.
    // ---------------------------------------------------------------------------------

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AttachConsole(int dwProcessId);
    public const int ATTACH_PARENT_PROCESS = -1;

    // ---------------------------------------------------------------------------------
    //  YARDIMCI: uzun yol öneki
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// 248+ karakterlik yollarda Win32'nin MAX_PATH sınırına takılmamak için "\\?\" öneki ekler.
    /// Kısa yollara dokunmaz (Procmon çıktısında yollar olduğu gibi görünsün).
    /// </summary>
    public static string UzunYol(string yol)
    {
        if (yol.Length < 248 || yol.StartsWith(@"\\?\", StringComparison.Ordinal)) return yol;
        if (yol.StartsWith(@"\\", StringComparison.Ordinal)) return @"\\?\UNC\" + yol.Substring(2);
        return @"\\?\" + yol;
    }
}
