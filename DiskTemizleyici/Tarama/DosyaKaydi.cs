// =====================================================================================
//  DosyaKaydi.cs — Taramada bulunan bir dosyanın bütün bilgisi (listedeki bir satır).
// =====================================================================================

namespace DiskTemizleyici.Tarama;

/// <summary>Bir dosyanın listedeki durumu. Arayüzde renkle gösterilir.</summary>
public enum DosyaDurumu
{
    Bekliyor,           // henüz işlem yapılmadı
    Tasindi,            // Geri Dönüşüm Kutusu'na taşındı
    Kilitli,            // B1: başka process paylaşım izni vermeden açık tutuyor (hata 32/33) — turuncu
    ErisimReddedildi,   // ACL izin vermiyor (hata 5)
    Bulunamadi,         // tarama ile taşıma arasında silinmiş (hata 2/3)
    Degisti,            // tarama ile taşıma arasında boyutu ya da tarihi değişmiş → güvenlik için atlandı
    Hata,               // diğer hatalar — kırmızı
    KuruCalistirma,     // kuru çalıştırmada "taşınacaktı"
    YenidenBaslatmada,  // B3: MoveFileEx ile yeniden başlatmada silinmek üzere kuyruğa alındı
}

public sealed class DosyaKaydi
{
    public string KategoriKimlik { get; init; } = "";
    public string KategoriAdi { get; init; } = "";
    public string TamYol { get; init; } = "";
    public string Ad => Path.GetFileName(TamYol);
    public string Klasor => Path.GetDirectoryName(TamYol) ?? "";

    /// <summary>Mantıksal boyut (EndOfFile): dosyanın "içinde" kaç bayt var.</summary>
    public long Boyut { get; set; }

    /// <summary>Diskte gerçekten kaplanan alan (B4). -1 = ölçülmedi.</summary>
    public long DiskteKaplanan { get; set; } = -1;

    /// <summary>Hard link sayısı (1'den büyükse silmek alan açmaz). 0 = ölçülmedi.</summary>
    public uint LinkSayisi { get; set; }

    public DateTime SonDegisim { get; set; }

    /// <summary>Son değişiklik zamanının ham FILETIME değeri (taşımadan önce "değişti mi?" denetimi için).</summary>
    public long SonDegisimHam { get; set; }

    public uint Oznitelikler { get; set; }

    /// <summary>Kullanıcı listede işaretledi mi?</summary>
    public bool Secili { get; set; }

    /// <summary>Yaş filtresine takıldı (son N saatte değişti) → işaretsiz gelir.</summary>
    public bool Yeni { get; set; }

    public DosyaDurumu Durum { get; set; } = DosyaDurumu.Bekliyor;
    public string DurumAciklama { get; set; } = "";
    public int SonHataKodu { get; set; }

    /// <summary>Kutuya taşındıysa kutudaki yeni adı ($Recycle.Bin\SID\$R....).</summary>
    public string? KutudakiYol { get; set; }

    public static string DurumMetni(DosyaDurumu d) => d switch
    {
        DosyaDurumu.Bekliyor => "Bekliyor",
        DosyaDurumu.Tasindi => "Taşındı",
        DosyaDurumu.Kilitli => "Kilitli",
        DosyaDurumu.ErisimReddedildi => "Erişim reddedildi",
        DosyaDurumu.Bulunamadi => "Bulunamadı",
        DosyaDurumu.Degisti => "Değişti (atlandı)",
        DosyaDurumu.Hata => "Hata",
        DosyaDurumu.KuruCalistirma => "Kuru çalıştırma",
        DosyaDurumu.YenidenBaslatmada => "Yeniden başlatmada silinecek",
        _ => d.ToString(),
    };
}
