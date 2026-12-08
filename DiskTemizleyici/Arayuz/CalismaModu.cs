// =====================================================================================
//  CalismaModu.cs — "Demo" ↔ "Bu bilgisayar" çalışma modu ve başlık çubuğundaki anahtarı.
// -------------------------------------------------------------------------------------
//  İKİ MOD, AYNI KOD:
//    Bu bilgisayar → gerçek klasörler taranır (%TEMP%, tarayıcı önbellekleri, WER ...).
//                    Uygulamanın bu bilgisayarda gerçekten çalıştığını gösterir.
//    Demo          → yalnız %TEMP%\DiskTemizleyici_Demo taranır (araç kendisi oluşturur).
//                    Taşıma, kilit ve yeniden başlatmada silme gibi dosya DEĞİŞTİREN işler
//                    başka programların dosyalarına dokunmadan güvenle gösterilir.
//  Demo dosyaları da GERÇEK dosyalardır: aynı Win32 çağrıları (FindFirstFileEx, Restart
//  Manager, SHFileOperation, MoveFileEx) aynı biçimde çalışır; yalnız hedef klasör farklıdır.
//
//  Demo modunda ekrandaki yollarda kullanıcı klasörü gizlenir:
//    C:\Users\<ad>\AppData\Local\Temp\...  →  %TEMP%\...
//  Bu yalnız GÖRÜNTÜDÜR; işlemler gerçek tam yolla yapılır, günlüğe de tam yol yazılır.
// =====================================================================================

using System.Text.RegularExpressions;

namespace DiskTemizleyici.Arayuz;

public static class CalismaModu
{
    /// <summary>true = Demo modu, false = Bu bilgisayar. Ayar dosyasında saklanır.</summary>
    public static bool Demo { get; set; } = true;

    private static readonly string Temp = Path.GetTempPath().TrimEnd('\\');
    private static readonly string Profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');

    /// <summary>Demo modunda yoldaki kullanıcı klasörünü %TEMP% / %USERPROFILE% ile gizler.</summary>
    public static string Goster(string? metin)
    {
        if (!Demo || string.IsNullOrEmpty(metin)) return metin ?? "";
        return Gizle(metin);
    }

    /// <summary>Moddan bağımsız gizleme (ipuçları gibi bir kez yazılan metinler için).</summary>
    public static string Gizle(string metin)
    {
        if (Temp.Length > 3) metin = Regex.Replace(metin, Regex.Escape(Temp), "%TEMP%", RegexOptions.IgnoreCase);
        if (Profil.Length > 3) metin = Regex.Replace(metin, Regex.Escape(Profil), "%USERPROFILE%", RegexOptions.IgnoreCase);
        return metin;
    }

    /// <summary>Kullanıcı adı: demo modunda gizli.</summary>
    public static string KullaniciAdi(string ad) => Demo ? "•••• (demo modunda gizli)" : ad;
}

/// <summary>
/// Başlık çubuğundaki iki parçalı anahtar: [ Demo | Bu bilgisayar ]. Seçili parçanın zemini
/// yumuşakça kayar. Demo mor, "Bu bilgisayar" yeşil: hangi modda olunduğu her sayfada görünür.
/// </summary>
public sealed class ModAnahtari : CizilenKontrol
{
    private float _konum;        // 0 = Demo, 1 = Bu bilgisayar (animasyonlu)
    private int _ustunde = -1;
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };

    /// <summary>Kullanıcı modu değiştirmek istediğinde (yeni değer: true = Demo).</summary>
    public event Action<bool>? Degisti;

    public ModAnahtari()
    {
        Size = Tema.Boyut(236, 30);
        Cursor = Cursors.Hand;
        _konum = CalismaModu.Demo ? 0 : 1;
        _anim.Tick += (_, _) =>
        {
            float hedef = CalismaModu.Demo ? 0 : 1;
            _konum += Math.Sign(hedef - _konum) * 0.14f;
            if (Math.Abs(hedef - _konum) < 0.14f) { _konum = hedef; _anim.Stop(); }
            Invalidate();
        };
    }

    /// <summary>Mod dışarıdan değişince kaydırma animasyonunu başlatır.</summary>
    public void Guncelle() => _anim.Start();

    private Rectangle Parca(int i) => new(i == 0 ? 0 : Width / 2 - Tema.O(18), 0, i == 0 ? Width / 2 - Tema.O(18) : Width / 2 + Tema.O(18), Height);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int u = Parca(0).Contains(e.Location) ? 0 : 1;
        if (u != _ustunde) { _ustunde = u; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { _ustunde = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        bool demo = Parca(0).Contains(e.Location);
        if (demo != CalismaModu.Demo) Degisti?.Invoke(demo);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var dis = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Ciz.YuvarlakKutu(g, dis, dis.Height / 2, Tema.Zemin2, Tema.Cizgi);

        // Kayan seçim zemini
        var a = Parca(0); var b = Parca(1);
        float x = a.X + (b.X - a.X) * _konum, w = a.Width + (b.Width - a.Width) * _konum;
        var secim = new RectangleF(x + Tema.Of(3), Tema.Of(3), w - Tema.Of(6), Height - Tema.Of(6));
        Color renk = Tema.Karisim(Tema.Mor, Tema.Yesil, _konum);
        Ciz.YuvarlakKutu(g, secim, secim.Height / 2, renk);

        void Yaz(int i, string simge, string metin)
        {
            var r = Parca(i);
            bool secili = (i == 0) == CalismaModu.Demo;
            Color yazi = secili ? Color.White : _ustunde == i ? Tema.MetinKoyu : Tema.MetinSoluk;
            int gen = Ciz.Genislik(metin, Tema.KucukKalin) + Tema.O(20);
            int x0 = r.X + (r.Width - gen) / 2;
            Ciz.Simge(g, simge, 8f, yazi, new Rectangle(x0, 0, Tema.O(16), Height));
            Ciz.Yazi(g, metin, Tema.KucukKalin, yazi, new Rectangle(x0 + Tema.O(20), 0, gen, Height));
        }
        Yaz(0, Tema.Simge.Kitap, "Demo");
        Yaz(1, Tema.Simge.Disk, "Bu bilgisayar");
    }

    protected override void Dispose(bool disposing) { if (disposing) _anim.Dispose(); base.Dispose(disposing); }
}
