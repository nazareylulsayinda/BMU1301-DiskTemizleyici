// =====================================================================================
//  TasimaIslemi.cs — "Taşı" düğmesinin arkasındaki bütün akış (onay ALINDIKTAN SONRA çağrılır).
// -------------------------------------------------------------------------------------
//  Her seçili dosya için, TAŞIMADAN HEMEN ÖNCE yeniden denetim yapılır (tarama ile taşıma
//  arasında dünya değişmiş olabilir — kırılma testi senaryosu):
//    1. Beyaz liste: yol hâlâ izinli mi?
//    2. Dosya hâlâ var mı? Boyutu ve son değişiklik zamanı taramadakiyle AYNI mı?
//       Değiştiyse "Değişti" olarak atlanır (başka bir program o dosyayı yeni yazmış olabilir).
//    3. Yolun bir üst klasörü junction/symlink'e dönüşmüş mü?
//    4. Kilit sondası (B1): başka process tutuyor mu?
//    5. Kuru çalıştırma işaretliyse burada durulur: hiçbir dosya taşınmaz.
//  Sonra kalanlar 200'lük gruplar hâlinde kutuya gönderilir. Önce/sonra ölçülenler:
//  sürücü boş alanı, kutu boyutu, kernel/user CPU, bağlam değişimi, API sayıları.
// =====================================================================================

using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Silme;

public sealed class TasimaRaporu
{
    public bool KuruCalistirma;
    public int Istenen, Tasinan, Kilitli, Erisim, Bulunamadi, Degisti, Hata;
    public long TasinanBoyut;          // taşınan dosyaların mantıksal boyutu
    public long TasinanDiskte;         // taşınan dosyaların diskte kapladığı
    public long BosOnce, BosSonra;     // C: boş alan
    public long KutuOnce, KutuSonra;   // Geri Dönüşüm Kutusu boyutu
    public SurecFarki Olcum = new();
    public List<string> KutuYollari = new();

    /// <summary>Diskte gerçekten açılan alan (pozitif = boş alan arttı).</summary>
    public long AcilanAlan => BosSonra - BosOnce;
    public long KutuArtisi => KutuSonra - KutuOnce;
}

public static class TasimaIslemi
{
    private const int GrupBoyutu = 200;

    public static TasimaRaporu Calistir(IList<DosyaKaydi> secilenler, BeyazListe beyazListe, bool kuruCalistirma,
                                        IntPtr sahipPencere = default, IProgress<int>? ilerleme = null,
                                        CancellationToken iptal = default)
    {
        var rapor = new TasimaRaporu { KuruCalistirma = kuruCalistirma, Istenen = secilenler.Count };
        var once = SurecAnlik.Al();
        rapor.BosOnce = KutuBilgisi.BosAlan();
        rapor.KutuOnce = KutuBilgisi.Kutu().Boyut;
        Gunlukci.Yaz($"Taşıma başladı: {secilenler.Count} dosya, kuru çalıştırma = {kuruCalistirma}");

        var gonderilecek = new List<DosyaKaydi>();
        int islenen = 0;
        foreach (var d in secilenler)
        {
            if (iptal.IsCancellationRequested) break;
            ilerleme?.Report(++islenen);
            if (!OnDenetim(d, beyazListe)) continue;

            if (kuruCalistirma)
            {
                d.Durum = DosyaDurumu.KuruCalistirma;
                d.DurumAciklama = "Kuru çalıştırma: taşınacaktı, dokunulmadı";
                rapor.Tasinan++; rapor.TasinanBoyut += d.Boyut; rapor.TasinanDiskte += Math.Max(0, d.DiskteKaplanan);
                continue;
            }
            gonderilecek.Add(d);
        }

        // Gerçek taşıma: gruplar hâlinde IFileOperation'a gönder.
        for (int i = 0; i < gonderilecek.Count && !iptal.IsCancellationRequested; i += GrupBoyutu)
        {
            var grup = gonderilecek.Skip(i).Take(GrupBoyutu).ToList();
            var sonuc = GeriDonusumKutusu.Tasi(grup.Select(g => g.TamYol).ToList(), sahipPencere);
            for (int j = 0; j < grup.Count; j++)
            {
                var d = grup[j]; var s = sonuc[j];
                if (s.Basarili)
                {
                    d.Durum = DosyaDurumu.Tasindi;
                    d.KutudakiYol = s.KutudakiYol;
                    d.DurumAciklama = s.KutudakiYol != null ? "→ " + s.KutudakiYol : "Geri Dönüşüm Kutusu'nda";
                    d.Secili = false;
                    rapor.Tasinan++; rapor.TasinanBoyut += d.Boyut; rapor.TasinanDiskte += Math.Max(0, d.DiskteKaplanan);
                    if (s.KutudakiYol != null) rapor.KutuYollari.Add(s.KutudakiYol);
                }
                else
                {
                    var sonda = KilitSondaci.Sina(d.TamYol);
                    d.Durum = sonda.Silinebilir ? DosyaDurumu.Hata : sonda.Durum;
                    d.SonHataKodu = sonda.HataKodu;
                    d.DurumAciklama = s.Aciklama;
                }
            }
        }

        foreach (var d in secilenler)
        {
            switch (d.Durum)
            {
                case DosyaDurumu.Kilitli: rapor.Kilitli++; break;
                case DosyaDurumu.ErisimReddedildi: rapor.Erisim++; break;
                case DosyaDurumu.Bulunamadi: rapor.Bulunamadi++; break;
                case DosyaDurumu.Degisti: rapor.Degisti++; break;
                case DosyaDurumu.Hata: rapor.Hata++; break;
            }
            // Gerçek taşımada atlanan dosyanın (kilitli, değişmiş, bulunamayan, erişilemeyen, hatalı) işareti kaldırılır:
            // ekrandaki onay kutusu "işaretli dosya yok" özetiyle çelişmesin; kullanıcı yeniden taramadan bir daha denenmez.
            if (!kuruCalistirma && d.Durum is DosyaDurumu.Kilitli or DosyaDurumu.ErisimReddedildi or DosyaDurumu.Bulunamadi
                                            or DosyaDurumu.Degisti or DosyaDurumu.Hata)
                d.Secili = false;
        }

        rapor.BosSonra = KutuBilgisi.BosAlan();
        rapor.KutuSonra = KutuBilgisi.Kutu().Boyut;
        rapor.Olcum = SurecFarki.Hesapla(once, SurecAnlik.Al());
        Gunlukci.Yaz($"Taşıma bitti: taşınan {rapor.Tasinan} ({Bicim.Boyut(rapor.TasinanBoyut)}), kilitli {rapor.Kilitli}, " +
                     $"erişim {rapor.Erisim}, bulunamadı {rapor.Bulunamadi}, değişti {rapor.Degisti}, hata {rapor.Hata}; " +
                     $"boş alan farkı {Bicim.Boyut(rapor.AcilanAlan)}, kutu artışı {Bicim.Boyut(rapor.KutuArtisi)}");
        return rapor;
    }

    /// <summary>Taşımadan hemen önceki güvenlik denetimleri. false = bu dosya taşınmayacak.</summary>
    public static bool OnDenetim(DosyaKaydi d, BeyazListe beyazListe)
    {
        if (!beyazListe.IzinliMi(d.TamYol, out string neden))
        { d.Durum = DosyaDurumu.Hata; d.DurumAciklama = "Reddedildi: " + neden; return false; }

        if (!Tarayici.GuncelBilgi(d.TamYol, out var v, out int hata))
        {
            var y = KilitSondaci.HataYorumla(hata);
            d.Durum = y.Durum == DosyaDurumu.Hata ? DosyaDurumu.Bulunamadi : y.Durum;
            d.SonHataKodu = hata; d.DurumAciklama = y.Aciklama;
            return false;
        }

        long boyut = ((long)v.nFileSizeHigh << 32) | v.nFileSizeLow;
        if (boyut != d.Boyut || v.ftLastWriteTime.ToLong() != d.SonDegisimHam)
        {
            d.Durum = DosyaDurumu.Degisti;
            d.DurumAciklama = "Taramadan sonra değişti (boyut/tarih farklı) → güvenlik için atlandı";
            return false;
        }

        const uint tehlikeli = NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT | NativeMethods.FILE_ATTRIBUTE_OFFLINE |
                               NativeMethods.FILE_ATTRIBUTE_RECALL_ON_OPEN | NativeMethods.FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS;
        if ((v.dwFileAttributes & tehlikeli) != 0 || Tarayici.YoldaReparseVar(d.TamYol))
        { d.Durum = DosyaDurumu.Hata; d.DurumAciklama = "Reparse point / bulut dosyası → dokunulmadı"; return false; }

        var sonda = KilitSondaci.Sina(d.TamYol);
        if (!sonda.Silinebilir)
        { d.Durum = sonda.Durum; d.SonHataKodu = sonda.HataKodu; d.DurumAciklama = sonda.Aciklama; return false; }

        return true;
    }
}
