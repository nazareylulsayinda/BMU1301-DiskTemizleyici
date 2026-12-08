// =====================================================================================
//  AnaForm.Mod.cs — "Demo" ↔ "Bu bilgisayar" geçişi (bkz. CalismaModu.cs).
// -------------------------------------------------------------------------------------
//  Mod değişince önceki tarama sonuçları temizlenir: iki modun dosyaları birbirine karışmaz.
//  Demo modunda Temizlik sayfasının solunda gerçek kategoriler yerine tek bir "Demo klasörü"
//  satırı görünür; Genel bakış sayfasının üstünde hangi modda olunduğu açıkça yazar.
// =====================================================================================

using DiskTemizleyici.Ortak;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed partial class AnaForm
{
    private ModAnahtari _modAnahtari = null!;
    private readonly ToolTip _modIpucu = new();
    private Kategori _demoKategorisi = null!;
    private KategoriSatiri _demoSatiri = null!;
    private NotKarti _demoNotu = null!, _gbModNotu = null!;

    /// <summary>Başlık çubuğuna Demo | Bu bilgisayar anahtarını koyar.</summary>
    private Control ModAnahtariOlustur()
    {
        _modAnahtari = new ModAnahtari();
        _modAnahtari.Degisti += ModDegistir;
        _modIpucu.SetToolTip(_modAnahtari,
            "Demo: yalnız %TEMP%\\DiskTemizleyici_Demo taranır; taşıma ve kilit işlemleri deneme dosyalarında güvenle gösterilir.\n" +
            "Bu bilgisayar: gerçek klasörler taranır (%TEMP%, tarayıcı önbellekleri, hata raporları...).\n" +
            "İki modda da aynı kod ve aynı Windows çağrıları çalışır.");
        var kap = new Panel { Dock = DockStyle.Right, Width = _modAnahtari.Width + Tema.O(18), BackColor = Tema.Arkaplan };
        kap.Controls.Add(_modAnahtari);
        kap.Resize += (_, _) => _modAnahtari.Location = new Point(0, (kap.Height - _modAnahtari.Height) / 2);
        return kap;
    }

    private Panel _demoPaneli = null!;
    private Control _kategoriKabi = null!;

    /// <summary>
    /// Temizlik sayfasının solunda demo modunda görünen panel: "Demo klasörü" satırı + açıklama.
    /// Gerçek kategorilerin paneli olduğu gibi kalır; iki panelden yalnız biri görünür.
    /// </summary>
    private Panel DemoPaneliOlustur()
    {
        _demoKategorisi = new Kategori { Kimlik = "demo", Ad = "Demo klasörü", Aciklama = @"%TEMP%\DiskTemizleyici_Demo" };
        _demoKategorisi.Kokler.Add(new TaramaKoku(DemoUretici.DemoKlasoru, "*", true));
        _demoSatiri = new KategoriSatiri("demo", "Demo klasörü", Tema.KategoriRenkleri[4], false, true)
        {
            Dock = DockStyle.Top, Ozet = "henüz taranmadı", Secili = true,
        };
        _demoSatiri.SuzTiklandi += (_, _) => { if (_tumDosyalar.Count > 0) { _kategoriSuzgeci = "demo"; ListeyiSuz(); } };
        new ToolTip().SetToolTip(_demoSatiri, @"%TEMP%\DiskTemizleyici_Demo" + "\nBu klasörü araç kendisi oluşturur (Demo verisi oluştur). Başka hiçbir dosya taranmaz.");
        _demoNotu = new NotKarti("Demo modu: yalnız deneme dosyaları taranır. Gerçek klasörler için başlık çubuğundan 'Bu bilgisayar'a geçin.",
            Tema.Mor) { Dock = DockStyle.Top, Simge = Tema.Simge.Kitap, MetinFontu = Tema.Kucuk };
        _demoPaneli = new Panel { Dock = DockStyle.Fill, BackColor = Tema.Kart, Visible = false };
        _demoPaneli.Controls.Add(_demoSatiri);
        _demoPaneli.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Tema.O(10), BackColor = Tema.Kart });
        _demoPaneli.Controls.Add(_demoNotu);         // Dock=Top: en son eklenen en üstte
        return _demoPaneli;
    }

    /// <summary>Genel bakış sayfasının üstündeki mod açıklaması.</summary>
    private NotKarti GenelModNotuOlustur() =>
        _gbModNotu = new NotKarti("", Tema.Mor) { Dock = DockStyle.Top };

    /// <summary>Taramada kullanılacak kategoriler: demo modunda yalnız demo klasörü.</summary>
    private IEnumerable<Kategori> GorunenKategoriler => CalismaModu.Demo ? new[] { _demoKategorisi } : _kategoriler;

    private KategoriSatiri SatirBul(string kimlik) => kimlik == "demo" ? _demoSatiri : _kategoriSatirlari[kimlik];

    private void ModDegistir(bool demo)
    {
        if (_isSuruyor) { Bilgi("Mod değiştirilemedi", "Tarama sürüyor. Önce bitmesini bekleyin ya da Durdur'a basın.", BildirimTuru.Uyari); return; }
        var perde = GecisPerdesi.Ort(this);
        CalismaModu.Demo = demo;
        Ayarlar.Kaydet();
        _modAnahtari.Guncelle();
        TaramayiSifirla();
        ModGorunumunuUygula();
        HakkindaMetniniYaz();
        GenelBakisiGuncelle();     // "Son tarama" kartı ve kategori grafiği eski moddan kalmasın
        Invalidate(true);
        Update();
        perde?.Kaldir(260);
        Gunlukci.Yaz("Çalışma modu: " + (demo ? "Demo" : "Bu bilgisayar"));
        Bilgi(demo ? "Demo modu" : "Bu bilgisayar",
            demo ? @"Yalnız %TEMP%\DiskTemizleyici_Demo taranır. Taşıma, kilit ve yeniden başlatmada silme deneme dosyalarında güvenle gösterilir."
                 : "Gerçek klasörler taranır: %TEMP%, tarayıcı önbellekleri, hata raporları. Tarama yalnız okur; taşıma yine onayınızı ister.");
    }

    /// <summary>Modun görünüşe etkileri: kategori satırları, notlar, gizlenen yollar.</summary>
    private void ModGorunumunuUygula()
    {
        bool demo = CalismaModu.Demo;
        _kategoriKabi.Visible = !demo;
        _demoPaneli.Visible = demo;

        _gbModNotu.Renk = demo ? Tema.Mor : Tema.Yesil;
        _gbModNotu.Simge = demo ? Tema.Simge.Kitap : Tema.Simge.Disk;
        _gbModNotu.Metin = demo
            ? @"DEMO MODU · Taramalar yalnız %TEMP%\DiskTemizleyici_Demo klasöründeki deneme dosyalarında yapılır; ekrandaki yollarda kullanıcı klasörünüz gizlenir. " +
              "Disk, Geri Dönüşüm Kutusu ve kuyruk değerleri yine bu bilgisayardan GERÇEK olarak okunur."
            : "BU BİLGİSAYAR · Gerçek klasörler taranır: %TEMP%, Chrome/Edge önbelleği, küçük resim önbelleği, hata raporları. " +
              "Tarama yalnız okur; hiçbir dosya onayınız olmadan taşınmaz. Masaüstü ve belgelerinize hiç bakılmaz.";
        _karsilastirKlasor.Text = CalismaModu.Goster(BeyazListe.Normallestir(Path.GetTempPath()));
        Text = "Disk Temizleyici" + (_yetki.Yonetici ? " (Yönetici)" : "") + (demo ? " · Demo" : "");
    }

    /// <summary>Önceki tarama sonuçlarını temizler (mod değişince iki modun dosyaları karışmasın).</summary>
    private void TaramayiSifirla()
    {
        _sonTarama = null;
        _tumDosyalar = new();
        _kategoriSuzgeci = null;
        _gorunum = ListeGorunumu.Tumu;
        _arama.Kutu.Text = "";
        foreach (var s in _kategoriSatirlari.Values.Append(_demoSatiri)) { if (s.Enabled) s.Ozet = "henüz taranmadı"; s.Oran = 0; }
        _ozet.Halka.Ayarla(Array.Empty<HalkaGrafik.Dilim>(), "bulunan", "—", "tarama yok");
        _ozet.Deger = "";
        _ozet.BaslikMetni = "Tarama bekleniyor";
        _ozet.Sayilar.Clear();
        _ozet.Aciklama = CalismaModu.Demo
            ? "Demo modu: Tara'ya basın. Demo klasörü yoksa önce otomatik oluşturulur."
            : "Soldan kategorileri seçin ve Tara'ya basın. Tarama yalnız okur; hiçbir dosyaya dokunmaz.";
        _ozet.Yenile();
        _adimlar.Aktif = 0;
        ListeyiSuz();
        OzetiGuncelle();
        UstSeridiGuncelle();
    }
}
