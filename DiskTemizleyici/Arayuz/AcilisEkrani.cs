// =====================================================================================
//  AcilisEkrani.cs — Program açılırken bir saniyelik "hazırlanıyor" ekranı.
// -------------------------------------------------------------------------------------
//  Süs değil: her satır GERÇEK bir işletim sistemi sorgusudur ve sonucu sağda yazar.
//    1. Erişim belirteci (token)  → GetTokenInformation: rol + bütünlük düzeyi (C3)
//    2. C: sürücüsü               → dosya sistemi, küme boyutu (GetDiskFreeSpaceW), boş alan
//    3. Geri Dönüşüm Kutusu       → SHQueryRecycleBinW: boyut + öğe sayısı
//    4. Yeniden başlatma kuyruğu  → PendingFileRenameOperations (yalnız OKUNUR)
//    5. Kategoriler               → beyaz listedeki kategori sayısı
//  Bir sorgu başarısız olursa satır turuncu "okunamadı" der ve açılış sürer (program çökmez).
//  Pencere kenarlıksızdır; Windows 11'de köşeleri yuvarlak, altında gölge vardır.
// =====================================================================================

using DiskTemizleyici.Alan;
using DiskTemizleyici.Kilit;
using DiskTemizleyici.Native;
using DiskTemizleyici.Olcum;
using DiskTemizleyici.Silme;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed class AcilisEkrani : Form
{
    private sealed class Adim
    {
        public string Ad = "", Sonuc = "";
        public int Durum;   // 0 bekliyor, 1 çalışıyor, 2 bitti, 3 hata
    }

    private static readonly Color Zemin = Color.FromArgb(15, 23, 42);
    private static readonly Color Cizgi = Color.FromArgb(30, 41, 64);
    private static readonly Font BaslikFontu = new("Segoe UI Semibold", 20f);
    private readonly List<Adim> _adimlar = new();
    private double _ilerleme;

    public AcilisEkrani()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        Text = "Disk Temizleyici";
        Icon = UygulamaSimgesi.Al();
        BackColor = Zemin;
        AutoScaleMode = AutoScaleMode.None;
        Size = Tema.Boyut(560, 372);
        DoubleBuffered = true;
        foreach (var ad in new[] { "Erişim belirteci (token)", "C: sürücüsü", "Geri Dönüşüm Kutusu", "Yeniden başlatma kuyruğu", "Kategoriler" })
            _adimlar.Add(new Adim { Ad = ad });
        Opacity = 0;
        Shown += async (_, _) =>
        {
            Animasyon.Baslat(220, o => Opacity = o);   // yumuşakça belir
            await Calistir();
        };
    }

    // Kenarlıksız pencereye gölge (CS_DROPSHADOW)
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x00020000; return cp; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        PencereApi.KoseleriYuvarla(Handle);
    }

    private async Task Calistir()
    {
        await Adimla(0, () =>
        {
            var y = YetkiBilgisi.Oku();
            return $"{y.RolAdi} · {y.ButunlukAdi.Split(' ')[0]}";
        });
        await Adimla(1, () =>
        {
            var d = new DriveInfo("C");
            long kume = AlanAnalizcisi.KumeBoyutu(@"C:\");
            return $"{d.DriveFormat} · küme {Bicim.Boyut(kume)} · {Bicim.Boyut(KutuBilgisi.BosAlan())} boş";
        });
        await Adimla(2, () =>
        {
            var (b, a) = KutuBilgisi.Kutu();
            return b < 0 ? throw new IOException() : $"{Bicim.Boyut(b)} · {Bicim.Sayi(a)} öğe";
        });
        await Adimla(3, () =>
        {
            var g = BeklemeKuyrugu.Oku();
            int bizim = g.Count(x => x.BuAracEkledi);
            return $"{g.Count} girdi · " + (bizim == 0 ? "hiçbiri bu aracın değil" : $"{bizim} tanesi bu aracın");
        });
        await Adimla(4, () => $"{KategoriTanimlari.Hepsi().Count} kategori · beyaz liste");
        await Task.Delay(250);
        // Yumuşakça sol, sonra kapan (ana pencere de yumuşakça belirecek)
        var bitti = new TaskCompletionSource();
        Animasyon.Baslat(200, o => Opacity = 1 - o, () => bitti.SetResult());
        await bitti.Task;
        DialogResult = DialogResult.OK;
        Close();
    }

    private async Task Adimla(int i, Func<string> sorgu)
    {
        var a = _adimlar[i];
        a.Durum = 1; Invalidate();
        var saat = System.Diagnostics.Stopwatch.StartNew();
        try { a.Sonuc = await Task.Run(sorgu); a.Durum = 2; }
        catch (Exception e) { a.Sonuc = "okunamadı"; a.Durum = 3; Gunlukci.Yaz($"Açılış: {a.Ad} okunamadı: {e.Message}"); }
        // Satırın okunabilmesi için her adım en az ~150 ms görünür (sorgular çoğunlukla daha hızlıdır)
        int kalan = 150 - (int)saat.ElapsedMilliseconds;
        if (kalan > 0) await Task.Delay(kalan);
        _ilerleme = (i + 1) / (double)_adimlar.Count;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Zemin);
        using (var p = new Pen(Cizgi)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        int sol = Tema.O(36), gen = Width - 2 * sol;

        // Logo + ad
        var karo = new Rectangle(sol, Tema.O(34), Tema.O(64), Tema.O(64));
        Logo.Ciz(g, karo);
        int x = karo.Right + Tema.O(18);
        Ciz.Yazi(g, "Disk Temizleyici", BaslikFontu, Color.White, new Rectangle(x, karo.Y + Tema.O(4), Width - x - sol, Tema.O(38)));
        Ciz.Yazi(g, "Kilitli dosya ve yeniden başlatmada silme · BMU1301 No 064", Tema.Kucuk, Color.FromArgb(148, 163, 184),
            new Rectangle(x, karo.Y + Tema.O(42), Width - x - sol, Tema.O(18)));

        // Adımlar
        int y = karo.Bottom + Tema.O(26), satir = Tema.O(32);
        foreach (var a in _adimlar)
        {
            using (var p = new Pen(Cizgi)) g.DrawLine(p, sol, y, sol + gen, y);
            var r = new Rectangle(sol, y, gen, satir);
            string simge = a.Durum switch { 2 => Tema.Simge.Tamam, 3 => Tema.Simge.Uyari, 1 => Tema.Simge.Yenile, _ => "" };
            Color renk = a.Durum switch { 2 => Tema.MenuVurgu, 3 => Color.FromArgb(251, 146, 60), 1 => Color.FromArgb(251, 191, 36), _ => Color.FromArgb(71, 85, 105) };
            if (simge.Length > 0) Ciz.Simge(g, simge, 9f, renk, new Rectangle(sol, y, Tema.O(20), satir));
            bool hazir = a.Ad == "Kategoriler";   // bu satır okunmaz, hazırlanır
            string ad = a.Durum == 2 ? a.Ad + (hazir ? " hazırlandı" : " okundu") : a.Durum == 1 ? a.Ad + (hazir ? " hazırlanıyor…" : " okunuyor…") : a.Ad;
            Ciz.Yazi(g, ad, Tema.Normal, a.Durum == 0 ? Color.FromArgb(100, 116, 139) : Color.FromArgb(226, 232, 240), new Rectangle(sol + Tema.O(30), y, gen / 2, satir));
            Ciz.Yazi(g, a.Sonuc, Tema.Kucuk, a.Durum == 3 ? Color.FromArgb(251, 146, 60) : Color.FromArgb(148, 163, 184), r, TextFormatFlags.Right);
            y += satir;
        }

        // İlerleme çubuğu
        y += Tema.O(16);
        var iz = new RectangleF(sol, y, gen, Tema.O(4));
        Ciz.YuvarlakKutu(g, iz, Tema.Of(2), Cizgi);
        if (_ilerleme > 0) Ciz.YuvarlakKutu(g, new RectangleF(sol, y, (float)(gen * _ilerleme), iz.Height), Tema.Of(2), Tema.MenuVurgu);

        // Alt satır
        y += Tema.O(20);
        var alt = new Rectangle(sol, y, gen, Tema.O(18));
        Ciz.Yazi(g, "Nazar Eylül Sayında · [Öğrenci No]", Tema.Kucuk, Color.FromArgb(100, 116, 139), alt);
        Ciz.Yazi(g, "Hiçbir dosya onayınız olmadan taşınmaz", Tema.Kucuk, Color.FromArgb(100, 116, 139), alt, TextFormatFlags.Right);
    }
}
