// =====================================================================================
//  BukumTestleri.cs — B1 (kilit), B2 (Restart Manager), B3 (kuyruk çözümleyici),
//  B4 (alan analizi) ve Geri Dönüşüm Kutusu'na taşıma.
// =====================================================================================

using System.Runtime.InteropServices;
using System.Text;
using DiskTemizleyici.Alan;
using DiskTemizleyici.Kilit;
using DiskTemizleyici.Native;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using Xunit;

namespace DiskTemizleyici.Tests;

public class BukumTestleri
{
    // ------------------------------------------------ B1 + B2 ------------------------------------------------

    [Fact]
    public void KilitliDosya32HatasiylaKilitliCikarVeRestartManagerTutaniBulur()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("kilitli.tmp", 4096);
        using (var akis = new FileStream(y, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var sonda = KilitSondaci.Sina(y);
            Assert.Equal(DosyaDurumu.Kilitli, sonda.Durum);
            Assert.Equal(NativeMethods.ERROR_SHARING_VIOLATION, sonda.HataKodu);   // 32

            var rm = RestartManagerSorgu.Sorgula(y);
            Assert.Equal(0, rm.HataKodu);
            Assert.Contains(rm.Processler, p => p.Pid == Environment.ProcessId);    // tutan = bu test process'i
        }
        Assert.True(KilitSondaci.Sina(y).Silinebilir);                              // kilit kalkınca serbest
    }

    [Fact]
    public void SilmeyeIzinVerenAcikHandleKilitSayilmaz()
    {
        // FILE_SHARE_DELETE ile açık tutan okuyucu silmeyi ENGELLEMEZ → sonda "silinebilir" demeli.
        // (GENERIC_READ + paylaşım 0 ile yapılan naif sonda burada yanlış pozitif verirdi.)
        using var t = new TestKlasoru();
        string y = t.Dosya("paylasimli.tmp");
        using var akis = new FileStream(y, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        Assert.True(KilitSondaci.Sina(y).Silinebilir);
    }

    [Fact]
    public void HataKodlariDogruYorumlanir()
    {
        Assert.Equal(DosyaDurumu.Kilitli, KilitSondaci.HataYorumla(33).Durum);
        Assert.Equal(DosyaDurumu.ErisimReddedildi, KilitSondaci.HataYorumla(5).Durum);
        Assert.Equal(DosyaDurumu.Bulunamadi, KilitSondaci.HataYorumla(2).Durum);
        Assert.Contains("Win32 hata 5", GeriDonusumKutusu.HResultAciklama(unchecked((int)0x80070005)));
        Assert.Contains("Win32 kodu DEĞİL", GeriDonusumKutusu.HResultAciklama(unchecked((int)0x80270027)));
        // Kart 4: kutuya sığmayan dosyada "kalıcı silinsin mi?" sorusuna "Hayır" → 0x00270005 (kullanıcı kararı, hata değil)
        Assert.Contains("kullanıcı işlemi reddetti", GeriDonusumKutusu.HResultAciklama(0x00270005));
    }

    // ------------------------------------------------ B3: kuyruk çözümleyici ------------------------------------------------

    private static byte[] Ham(string s) => Encoding.Unicode.GetBytes(s);

    [Fact]
    public void KuyrukBosHedefSilDemektir()
    {
        var c = BeklemeKuyrugu.Cozumle(Ham(@"\??\C:\a.tmp" + "\0" + "\0" + "\0"));
        Assert.Single(c);
        Assert.Equal(@"\??\C:\a.tmp", c[0].Kaynak);
        Assert.Equal("", c[0].Hedef);
        Assert.Equal(KuyrukIslemi.Sil, new KuyrukGirdisi { KaynakHam = c[0].Kaynak, HedefHam = c[0].Hedef }.Islem);
    }

    [Fact]
    public void KuyrukUnlemOnekiUzerineYazDemektir()
    {
        var c = BeklemeKuyrugu.Cozumle(Ham(@"\??\C:\yeni.dll" + "\0" + @"!\??\C:\eski.dll" + "\0" + "\0"));
        var g = new KuyrukGirdisi { KaynakHam = c[0].Kaynak, HedefHam = c[0].Hedef };
        Assert.Equal(KuyrukIslemi.UzerineYazarakYenidenAdlandir, g.Islem);
        Assert.Equal(@"C:\eski.dll", g.Hedef);
    }

    [Fact]
    public void KuyrukKarisikListeVeSondakiCiftSifirDogruBolunur()
    {
        // sil, yeniden adlandır, sil — sonunda \0\0. Boş hedefler çiftleri KAYDIRMAMALI.
        string ham = @"\??\C:\1.tmp" + "\0" + "" + "\0" +
                     @"\??\C:\2.tmp" + "\0" + @"\??\C:\3.tmp" + "\0" +
                     @"\??\C:\4.tmp" + "\0" + "" + "\0" + "\0";
        var c = BeklemeKuyrugu.Cozumle(Ham(ham));
        Assert.Equal(3, c.Count);
        Assert.Equal(("\\??\\C:\\1.tmp", ""), c[0]);
        Assert.Equal(("\\??\\C:\\2.tmp", "\\??\\C:\\3.tmp"), c[1]);
        Assert.Equal(("\\??\\C:\\4.tmp", ""), c[2]);
    }

    [Fact]
    public void KuyrukSonlandiricisizVeBosVeriBozulmaz()
    {
        Assert.Empty(BeklemeKuyrugu.Cozumle(Array.Empty<byte>()));
        var c = BeklemeKuyrugu.Cozumle(Ham(@"\??\C:\x.tmp" + "\0"));   // hedef ve sonlandırıcı eksik
        Assert.Single(c);
        Assert.Equal("", c[0].Hedef);
    }

    [Fact]
    public void KuyrukYildizOnekiAyiklanir()
    {
        var g = new KuyrukGirdisi { KaynakHam = @"*1\??\C:\Program Files\x\old.exe", HedefHam = "" };
        Assert.Equal("*1", g.Onek);
        Assert.Equal(@"C:\Program Files\x\old.exe", g.Kaynak);
    }

    [Fact]
    public void KuyrukOlusturVeCozumleBirbirininTersi()
    {
        var ciftler = new List<(string, string)> { (@"\??\C:\a", ""), (@"\??\C:\b", @"!\??\C:\c"), (@"\??\C:\d", "") };
        Assert.Equal(ciftler, BeklemeKuyrugu.Cozumle(BeklemeKuyrugu.Olustur(ciftler)));
    }

    [Fact]
    public void StandartKullanicidaMoveFileExErisimReddedilirYoneticideKuyrugaGirer()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("yb.tmp");
        var yetki = Olcum.YetkiBilgisi.Oku();
        var sonuc = YenidenBaslatmaSilici.Ekle(y);
        if (!yetki.Yonetici)
        {
            Assert.False(sonuc.Basarili);
            Assert.Equal(NativeMethods.ERROR_ACCESS_DENIED, sonuc.HataKodu);      // izin modeli kanıtı
        }
        else
        {
            Assert.True(sonuc.Basarili);
            Assert.Contains(BeklemeKuyrugu.Oku(), g => g.BuAracEkledi && g.Kaynak.Equals(y, StringComparison.OrdinalIgnoreCase));
            Assert.True(YenidenBaslatmaSilici.GeriAl(y).Basarili);                 // test kuyrukta iz bırakmaz
        }
    }

    // ------------------------------------------------ B4: alan analizi ------------------------------------------------

    [Fact]
    public void SiniflandirmaKurallari()
    {
        const long k = 4096;
        Assert.Equal(AlanTuru.MftIci, AlanAnalizcisi.Siniflandir(100, 104, -1, 0, 1, k).Tur);           // ölçülen NTFS davranışı: Alloc 8'e yuvarlı
        Assert.Equal(0, AlanAnalizcisi.Siniflandir(100, 104, -1, 0, 1, k).Diskte);
        Assert.Equal(4096, AlanAnalizcisi.Siniflandir(100, 104, -1, 0, 1, k).NaifTahmin);              // naif tahmin yanılır
        Assert.Equal(8192, AlanAnalizcisi.Siniflandir(4097, 8192, -1, 0, 1, k).Diskte);
        Assert.Equal(4095, AlanAnalizcisi.Siniflandir(4097, 8192, -1, 0, 1, k).KumeIsrafi);
        var s = AlanAnalizcisi.Siniflandir(3_000_000, 3_000_000, 900_000, NativeMethods.FILE_ATTRIBUTE_COMPRESSED, 1, k);
        Assert.Equal(AlanTuru.Sikistirilmis, s.Tur); Assert.Equal(2_100_000, s.Kazanc);
        Assert.Equal(AlanTuru.Bos, AlanAnalizcisi.Siniflandir(0, 0, -1, 0, 1, k).Tur);
    }

    [Fact]
    public void MftIcindeDuranKucukDosya()
    {
        using var t = new TestKlasoru();
        string y = Path.Combine(t.Yol, "kucuk.txt");
        File.WriteAllText(y, new string('x', 80));
        var a = AlanAnalizcisi.Olc(y, AlanAnalizcisi.KumeBoyutu(y));
        Assert.Equal(AlanTuru.MftIci, a.Tur);
        Assert.Equal(0, a.Diskte);
        Assert.Equal(80, a.Mantiksal);
    }

    [Fact]
    public void KumeArtiBirBaytIkiKumeKaplar()
    {
        using var t = new TestKlasoru();
        long kume = AlanAnalizcisi.KumeBoyutu(t.Yol);
        string y = t.Dosya("kume1.bin", (int)kume + 1);
        var a = AlanAnalizcisi.Olc(y, kume);
        Assert.Equal(AlanTuru.Normal, a.Tur);
        Assert.Equal(2 * kume, a.Diskte);
        Assert.Equal(kume - 1, a.KumeIsrafi);
    }

    [Fact]
    public void SikistirilmisDosyaDaHaAzYerKaplar()
    {
        using var t = new TestKlasoru();
        string y = Path.Combine(t.Yol, "sik.log");
        File.WriteAllBytes(y, Array.Empty<byte>());
        using (var fs = new FileStream(y, FileMode.Open, FileAccess.ReadWrite))
        {
            ushort bicim = NativeMethods.COMPRESSION_FORMAT_DEFAULT;
            Assert.True(NativeMethods.DeviceIoControl(fs.SafeFileHandle, NativeMethods.FSCTL_SET_COMPRESSION, ref bicim, 2, IntPtr.Zero, 0, out _, IntPtr.Zero));
            var satir = Encoding.ASCII.GetBytes("tekrar eden gunluk satiri tekrar eden gunluk satiri\r\n");
            for (int i = 0; i < 20_000; i++) fs.Write(satir);
            // NTFS veriyi diske yazarken sıkıştırır; önbellekte bekleyen veri henüz sıkıştırılmamış görünebilir.
            // Ölçmeden önce diske zorla yazdırılır (FlushFileBuffers), yoksa test ara sıra yanlış kalır.
            fs.Flush(flushToDisk: true);
        }
        var a = AlanAnalizcisi.Olc(y, AlanAnalizcisi.KumeBoyutu(y));
        Assert.Equal(AlanTuru.Sikistirilmis, a.Tur);
        Assert.True(a.Diskte < a.Mantiksal / 2, $"diskte {a.Diskte}, mantıksal {a.Mantiksal}");
    }

    [Fact]
    public void SeyrekDosyaNeredeyseHicYerKaplamaz()
    {
        using var t = new TestKlasoru();
        string y = Path.Combine(t.Yol, "seyrek.tmp");
        using (var fs = new FileStream(y, FileMode.CreateNew, FileAccess.ReadWrite))
        {
            Assert.True(NativeMethods.DeviceIoControlBos(fs.SafeFileHandle, NativeMethods.FSCTL_SET_SPARSE, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero));
            fs.SetLength(32L * 1024 * 1024);
        }
        var a = AlanAnalizcisi.Olc(y, AlanAnalizcisi.KumeBoyutu(y));
        Assert.Equal(AlanTuru.Seyrek, a.Tur);
        Assert.Equal(32L * 1024 * 1024, a.Mantiksal);
        Assert.True(a.Diskte < 1024 * 1024, $"diskte {a.Diskte}");
    }

    [Fact]
    public void HardLinkSayisiIkiOlur()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("asil.tmp", 10_000);
        string y2 = Path.Combine(t.Yol, "ikinci_ad.tmp");
        Assert.True(NativeMethods.CreateHardLink(y2, y, IntPtr.Zero), "hata " + Marshal.GetLastWin32Error());
        Assert.Equal(2u, AlanAnalizcisi.Olc(y, 4096).LinkSayisi);
        Assert.Equal(2u, AlanAnalizcisi.Olc(y2, 4096).LinkSayisi);
    }

    [Fact]
    public void AlanAnaliziKilitliDosyadaDaCalisir()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("kilitli_alan.tmp", 50_000);
        using var akis = new FileStream(y, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var a = AlanAnalizcisi.Olc(y, AlanAnalizcisi.KumeBoyutu(y));     // FILE_READ_ATTRIBUTES paylaşım denetimine takılmaz
        Assert.NotEqual(AlanTuru.Hata, a.Tur);
        Assert.Equal(50_000, a.Mantiksal);
    }

    // ------------------------------------------------ Geri Dönüşüm Kutusu ------------------------------------------------

    [Fact]
    public void DosyaKutuyaTasinirVeYalnizBizimkiKutudanSilinir()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("kutu_testi.tmp", 3000);

        var s = GeriDonusumKutusu.Tasi(new[] { y });
        Assert.True(s[0].Basarili, s[0].Aciklama);
        Assert.False(File.Exists(y));
        Assert.NotNull(s[0].KutudakiYol);
        Assert.Contains("$Recycle.Bin", s[0].KutudakiYol!, StringComparison.OrdinalIgnoreCase);   // taşıma = yeniden adlandırma
        Assert.True(File.Exists(s[0].KutudakiYol!));

        // Temizlik: yalnız bu testin dosyası kutudan silinir.
        var hatalar = new List<string>();
        Assert.Equal(1, GeriDonusumKutusu.KutudanKaliciSil(new[] { s[0].KutudakiYol! }, hatalar));
        Assert.False(File.Exists(s[0].KutudakiYol!));
    }

    [Fact]
    public void KilitliDosyaKutuyaTasinmazVeGercekNedenBulunur()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("kutu_kilitli.tmp", 3000);
        using var akis = new FileStream(y, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var s = GeriDonusumKutusu.Tasi(new[] { y });
        Assert.False(s[0].Basarili);
        Assert.True(File.Exists(y));
        Assert.Contains("Paylaşım ihlali (32)", s[0].Aciklama);
    }

    [Fact]
    public void KutuYoluDisindakiDosyaKaliciSilinmez()
    {
        using var t = new TestKlasoru();
        string y = t.Dosya("$Rsahte.tmp");                // adı $R ile başlıyor ama kutuda değil
        var hatalar = new List<string>();
        Assert.Equal(0, GeriDonusumKutusu.KutudanKaliciSil(new[] { y }, hatalar));
        Assert.True(File.Exists(y));
        Assert.Single(hatalar);
    }
}
