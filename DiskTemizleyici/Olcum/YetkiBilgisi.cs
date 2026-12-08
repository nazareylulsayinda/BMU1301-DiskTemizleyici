// =====================================================================================
//  YetkiBilgisi.cs — C3 izin modeli: "Ben kimim, hangi yetkiyle çalışıyorum?"
// -------------------------------------------------------------------------------------
//  Windows'ta her process'in bir ERİŞİM TOKEN'ı vardır. Token şunları taşır:
//   * Bütünlük düzeyi (Mandatory Integrity Control): Low / Medium / High / System.
//     Standart kullanıcı ve UAC'li yönetici normalde MEDIUM çalışır; "Yönetici olarak
//     çalıştır" denince HIGH olur. Düşük bütünlüklü process yüksek olana yazamaz.
//     UIPI (User Interface Privilege Isolation) de bu düzeye göre pencereler arası
//     mesajları engeller: Medium bir program High bir pencereye tuş/tık gönderemez.
//   * TokenElevationType: 1 = Varsayılan (UAC kapalı ya da standart kullanıcı),
//     2 = Tam (yükseltilmiş), 3 = Sınırlı (yönetici ama UAC ile süzülmüş token).
//
//  Not (ölçüldü): .NET'in WindowsIdentity.Groups listesi bütünlük SID'ini döndürmüyor;
//  bu yüzden GetTokenInformation(TokenIntegrityLevel = 25) ile doğrudan okunur.
// =====================================================================================

using System.Runtime.InteropServices;
using System.Security.Principal;
using DiskTemizleyici.Native;

namespace DiskTemizleyici.Olcum;

public sealed class YetkiBilgisi
{
    public bool Yonetici { get; init; }            // token yükseltilmiş mi (Administrators grubu etkin mi)
    public uint ButunlukRid { get; init; }         // 0x2000 Medium, 0x3000 High...
    public int YukseltmeTuru { get; init; }        // TokenElevationType
    public string KullaniciAdi { get; init; } = "";

    public string ButunlukAdi => ButunlukRid switch
    {
        0x0000 => "Untrusted",
        0x1000 => "Low (Düşük)",
        0x2000 => "Medium (Orta)",
        0x2100 => "Medium Plus",
        0x3000 => "High (Yüksek)",
        0x4000 => "System",
        _ => $"0x{ButunlukRid:X4}",
    };

    public string YukseltmeTuruAdi => YukseltmeTuru switch
    {
        1 => "Varsayılan (TokenElevationTypeDefault)",
        2 => "Tam / yükseltilmiş (TokenElevationTypeFull)",
        3 => "Sınırlı / UAC süzgeçli (TokenElevationTypeLimited)",
        _ => "Bilinmiyor",
    };

    public string RolAdi => Yonetici ? "Yönetici" : "Standart kullanıcı";

    /// <summary>Kendi process token'ımızı okur.</summary>
    public static YetkiBilgisi Oku()
    {
        uint rid = 0; int tur = 0;
        if (NativeMethods.OpenProcessToken(NativeMethods.GetCurrentProcess(), NativeMethods.TOKEN_QUERY, out IntPtr token))
        {
            try
            {
                rid = ButunlukOku(token);
                tur = TamsayiOku(token, NativeMethods.TokenElevationType);
            }
            finally { NativeMethods.CloseHandle(token); }
        }

        using var kimlik = WindowsIdentity.GetCurrent();
        bool yonetici = new WindowsPrincipal(kimlik).IsInRole(WindowsBuiltInRole.Administrator);
        return new YetkiBilgisi { Yonetici = yonetici, ButunlukRid = rid, YukseltmeTuru = tur, KullaniciAdi = kimlik.Name };
    }

    /// <summary>TOKEN_MANDATORY_LABEL → SID → son alt yetki (RID) = bütünlük düzeyi.</summary>
    private static uint ButunlukOku(IntPtr token)
    {
        ApiSayaci.Artir("GetTokenInformation");
        NativeMethods.GetTokenInformation(token, NativeMethods.TokenIntegrityLevel, IntPtr.Zero, 0, out int gereken);
        if (gereken <= 0) return 0;
        IntPtr tampon = Marshal.AllocHGlobal(gereken);
        try
        {
            ApiSayaci.Artir("GetTokenInformation");
            if (!NativeMethods.GetTokenInformation(token, NativeMethods.TokenIntegrityLevel, tampon, gereken, out _)) return 0;
            IntPtr sid = Marshal.ReadIntPtr(tampon);            // TOKEN_MANDATORY_LABEL.Label.Sid
            int altSayisi = Marshal.ReadByte(NativeMethods.GetSidSubAuthorityCount(sid));
            return (uint)Marshal.ReadInt32(NativeMethods.GetSidSubAuthority(sid, (uint)(altSayisi - 1)));
        }
        finally { Marshal.FreeHGlobal(tampon); }
    }

    private static int TamsayiOku(IntPtr token, int sinif)
    {
        IntPtr tampon = Marshal.AllocHGlobal(4);
        try
        {
            ApiSayaci.Artir("GetTokenInformation");
            return NativeMethods.GetTokenInformation(token, sinif, tampon, 4, out _) ? Marshal.ReadInt32(tampon) : 0;
        }
        finally { Marshal.FreeHGlobal(tampon); }
    }
}
