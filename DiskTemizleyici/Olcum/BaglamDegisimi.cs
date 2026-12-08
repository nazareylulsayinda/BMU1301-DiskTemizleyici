// =====================================================================================
//  BaglamDegisimi.cs — Kendi process'imizin bağlam değişimi (context switch) sayısı (C2).
// -------------------------------------------------------------------------------------
//  Bağlam değişimi: işlemcinin bir thread'i bırakıp başka bir thread'e geçmesi. Bir thread
//  disk G/Ç'sini beklerken (bloklanınca) ya da zaman dilimi bitince değişim olur.
//  Windows'ta bunu veren belgelenmiş Win32 fonksiyonu yoktur; Process Explorer da
//  NtQuerySystemInformation(SystemProcessInformation = 5) kullanır. Biz de onu kullanırız.
//
//  Dönen tampon, her process için bir SYSTEM_PROCESS_INFORMATION kaydı ve hemen ardından
//  o process'in thread'leri için SYSTEM_THREAD_INFORMATION dizisi içerir.
//  x64 ofsetleri (Windows Internals / phnt başlıkları):
//    SYSTEM_PROCESS_INFORMATION : NextEntryOffset 0x00, NumberOfThreads 0x04,
//                                 UniqueProcessId 0x50, yapı boyutu 0x100
//    SYSTEM_THREAD_INFORMATION  : boyut 0x50, ContextSwitches +0x40
//
//  Sınır: yalnız HÂLÂ YAŞAYAN thread'lerin sayaçları toplanır; ölçüm sırasında biten
//  thread'lerin değişimleri kaybolur. Bu yüzden ölçüm yapan işler uzun ömürlü thread'de çalışır.
// =====================================================================================

using System.Runtime.InteropServices;
using DiskTemizleyici.Native;

namespace DiskTemizleyici.Olcum;

public static class BaglamDegisimi
{
    private const int SystemProcessInformation = 5;
    private const int ProcBoyut = 0x100, OfsThreadSayisi = 0x04, OfsPid = 0x50;
    private const int ThreadBoyut = 0x50, OfsContextSwitches = 0x40;

    private static int _sonTamponBoyutu = 512 * 1024;

    /// <summary>Kendi PID'imizin bütün thread'lerindeki ContextSwitches toplamı. Hata olursa -1.</summary>
    public static long KendiProcessim() => Process(Environment.ProcessId);

    public static long Process(int pid)
    {
        int boyut = _sonTamponBoyutu;
        for (int deneme = 0; deneme < 8; deneme++)
        {
            IntPtr tampon = Marshal.AllocHGlobal(boyut);
            try
            {
                ApiSayaci.Artir("NtQuerySystemInformation");
                uint durum = NativeMethods.NtQuerySystemInformation(SystemProcessInformation, tampon, boyut, out int gereken);
                if (durum == NativeMethods.STATUS_INFO_LENGTH_MISMATCH)
                {
                    // Tampon küçük kaldı: çekirdeğin söylediği boyuttan biraz büyük ayır, yeniden dene.
                    boyut = Math.Max(boyut * 2, gereken + 64 * 1024);
                    continue;
                }
                if (durum != 0) return -1;
                _sonTamponBoyutu = boyut;

                // Bağlı liste gibi kayıtlar arasında NextEntryOffset ile ilerle.
                long ofs = 0;
                while (true)
                {
                    IntPtr kayit = tampon + (int)ofs;
                    long kayitPid = Marshal.ReadIntPtr(kayit, OfsPid).ToInt64();
                    if (kayitPid == pid)
                    {
                        int threadSayisi = Marshal.ReadInt32(kayit, OfsThreadSayisi);
                        long toplam = 0;
                        for (int i = 0; i < threadSayisi; i++)
                        {
                            IntPtr thread = kayit + ProcBoyut + i * ThreadBoyut;
                            toplam += (uint)Marshal.ReadInt32(thread, OfsContextSwitches);
                        }
                        return toplam;
                    }
                    int sonraki = Marshal.ReadInt32(kayit, 0);
                    if (sonraki == 0) return -1;
                    ofs += sonraki;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(tampon);
            }
        }
        return -1;
    }
}
