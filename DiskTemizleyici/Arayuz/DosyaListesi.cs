// =====================================================================================
//  DosyaListesi.cs — 72.000 dosyada donmayan, onay kutulu, sıralanabilir dosya listesi.
// -------------------------------------------------------------------------------------
//  NEDEN VirtualMode?  Normal ListView her satır için bir ListViewItem nesnesi ve bir Win32
//  liste öğesi (LVM_INSERTITEM mesajı) oluşturur. 72.000 satırda bu, saniyelerce donma ve
//  yüzlerce MB bellek demektir. VirtualMode'da liste yalnızca "kaç satır var" bilgisini tutar;
//  ekranda GÖRÜNEN ~25 satır için RetrieveVirtualItem olayıyla veriyi bizden ister.
//  Böylece 72.000 ya da 500.000 satır aynı hızda açılır.
//
//  Görünüm ModernListe'den gelir (düz başlık, renkli durum etiketi, yuvarlak onay kutusu).
//  Onay kutusu = ilk sütun; tıklayınca DosyaKaydi.Secili değişir. Boşluk tuşu seçili
//  satırların onayını değiştirir.
// =====================================================================================

using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed class DosyaListesi : ModernListe
{
    /// <summary>Ekranda gösterilen (süzülmüş ve sıralanmış) dosyalar.</summary>
    public List<DosyaKaydi> Gorunen { get; private set; } = new();

    /// <summary>Kullanıcı bir onay kutusunu değiştirince tetiklenir (alt özet güncellensin).</summary>
    public event EventHandler? SecimDegisti;

    private int _siralamaSutunu = -1;
    private bool _artan = true;
    private readonly string[] _basliklar = { "", "Dosya", "Boyut", "Diskte", "Değişim", "Durum", "Kategori", "Klasör" };

    // Sütun numaraları (okunabilirlik için). En önemli bilgi (Durum) dar pencerede de görünsün
    // diye boyut/tarihten hemen sonra gelir; kategori ve klasör sağa alındı.
    private const int SSec = 0, SAd = 1, SBoyut = 2, SDiskte = 3, STarih = 4, SDurum = 5, SKategori = 6, SKlasor = 7;

    public DosyaListesi()
    {
        VirtualMode = true;
        OnayKutulu = true;
        KalinSutun = SAd;
        EtiketSutunu = SDurum;
        // Dar pencerede önce klasör ve kategori daralır; dosya adı, tarih ve durum en son.
        DaraltmaSirasi = new[] { SKlasor, SKategori, SAd, SDurum, STarih, SBoyut, SDiskte };
        EnAzGenislik = new() { [SAd] = 100, [SBoyut] = 74, [SDiskte] = 74, [STarih] = 104, [SDurum] = 112, [SKategori] = 84, [SKlasor] = 80 };
        IsaretliMi = it => it.Tag is DosyaKaydi d && d.Secili;
        BosMesaj = "Henüz tarama yapılmadı";
        BosAciklama = "Soldan taranacak kategorileri seçin ve üstteki Tara düğmesine basın. Hiçbir dosya onayınız olmadan taşınmaz.";
        int[] gen = { 42, 190, 74, 74, 118, 210, 160, 230 };
        for (int i = 0; i < _basliklar.Length; i++)
            Columns.Add(_basliklar[i], Tema.O(gen[i]), i is SBoyut or SDiskte ? HorizontalAlignment.Right : HorizontalAlignment.Left);
    }

    /// <summary>Listeyi yeni verilerle doldurur (sıralama korunur).</summary>
    public void Yukle(List<DosyaKaydi> dosyalar)
    {
        Gorunen = dosyalar;
        if (_siralamaSutunu >= 0) Sirala();
        VirtualListSize = Gorunen.Count;
        Invalidate();
    }

    public void Yenile() => Invalidate();

    // --- VirtualMode: görünen satırı ekrana ver ---
    protected override void OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs e)
    {
        if (e.ItemIndex < 0 || e.ItemIndex >= Gorunen.Count) { e.Item = new ListViewItem(""); return; }
        var d = Gorunen[e.ItemIndex];
        var (renk, _) = Tema.DurumRengi(d.Durum);
        bool yeni = d.Yeni && d.Durum == DosyaDurumu.Bekliyor;

        // Durum etiketi: kısa ad | yanında gri açıklama
        string etiket = d.Durum switch
        {
            DosyaDurumu.Bekliyor => yeni ? "Yeni" : d.Secili ? "Taşınacak" : "Bekliyor",
            DosyaDurumu.Tasindi => "Kutuya taşındı",
            DosyaDurumu.KuruCalistirma => "Taşınacaktı",
            _ => DosyaKaydi.DurumMetni(d.Durum),
        };
        string ek = yeni ? "son 24 saatte değişti · işaretsiz"
                  : d.Durum == DosyaDurumu.KuruCalistirma ? "kuru çalıştırma · dokunulmadı"
                  : d.Durum != DosyaDurumu.Bekliyor ? d.DurumAciklama : "";
        if (d.Durum == DosyaDurumu.Bekliyor && d.Secili && !yeni) renk = Tema.Vurgu;

        var it = new ListViewItem("") { Tag = d, ForeColor = yeni ? Tema.MetinSilik : Tema.MetinKoyu, ToolTipText = d.TamYol };
        // Alt öğeler SÜTUN SIRASIYLA eklenir (SAd, SBoyut, SDiskte, STarih, SDurum, SKategori, SKlasor)
        it.SubItems.Add(d.Ad);
        it.SubItems.Add(Bicim.Boyut(d.Boyut));
        it.SubItems.Add(d.DiskteKaplanan < 0 ? "—" : Bicim.Boyut(d.DiskteKaplanan));
        it.SubItems.Add(Bicim.Tarih(d.SonDegisim));
        it.SubItems.Add(new ListViewItem.ListViewSubItem(it, etiket + (ek.Length > 0 ? "|" + ek : "")) { Tag = renk });
        it.SubItems.Add(d.KategoriAdi);
        it.SubItems.Add(KisaKlasor(d.Klasor));
        e.Item = it;
    }

    /// <summary>Uzun klasör yolunu son iki parçasına kısaltır ("…\Temp\DiskTemizleyici_Demo"). Tam yol ipucunda görünür.</summary>
    private static string KisaKlasor(string k)
    {
        var parca = k.TrimEnd('\\').Split('\\');
        return parca.Length <= 3 ? k : "…\\" + parca[^2] + "\\" + parca[^1];
    }

    // --- Onay kutusuna tıklama: yalnız ilk sütuna tıklanınca değiştir ---
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var hit = HitTest(e.Location);
        if (hit.Item != null && e.X < Columns[SSec].Width) Degistir(new[] { hit.Item.Index });
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var hit = HitTest(e.Location);
        if (hit.Item != null && e.X >= Columns[SSec].Width) Degistir(new[] { hit.Item.Index });
    }

    // --- Boşluk tuşu: seçili satırların onayını değiştir; Ctrl+A: hepsini seç ---
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space && SelectedIndices.Count > 0)
        {
            Degistir(SelectedIndices.Cast<int>().ToArray());
            e.Handled = true; e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.A && e.Control)
        {
            BeginUpdate();
            for (int i = 0; i < Gorunen.Count; i++) SelectedIndices.Add(i);
            EndUpdate();
        }
    }

    private void Degistir(int[] indeksler)
    {
        if (indeksler.Length == 0) return;
        bool yeni = !Gorunen[indeksler[0]].Secili;   // ilk satırın tersine göre hepsini ayarla
        foreach (int i in indeksler)
        {
            var d = Gorunen[i];
            if (d.Durum is DosyaDurumu.Tasindi or DosyaDurumu.Bulunamadi) continue; // taşınmış dosya seçilemez
            d.Secili = yeni;
        }
        Invalidate();
        SecimDegisti?.Invoke(this, EventArgs.Empty);
    }

    public void HepsiniAyarla(bool secili)
    {
        foreach (var d in Gorunen)
            if (d.Durum is not (DosyaDurumu.Tasindi or DosyaDurumu.Bulunamadi)) d.Secili = secili;
        Invalidate();
        SecimDegisti?.Invoke(this, EventArgs.Empty);
    }

    // --- Sütun başlığına tıklayınca sırala (ikinci tıklama ters çevirir) ---
    protected override void OnColumnClick(ColumnClickEventArgs e)
    {
        base.OnColumnClick(e);
        if (e.Column == _siralamaSutunu) _artan = !_artan;
        else { _siralamaSutunu = e.Column; _artan = e.Column is not (SBoyut or SDiskte or STarih); }
        Sirala();
        for (int i = 0; i < Columns.Count; i++)
            Columns[i].Text = _basliklar[i] + (i == _siralamaSutunu && i != SSec ? (_artan ? "  ↑" : "  ↓") : "");
        Invalidate();
    }

    private void Sirala()
    {
        Comparison<DosyaKaydi> k = _siralamaSutunu switch
        {
            SSec => (a, b) => a.Secili.CompareTo(b.Secili),
            SAd => (a, b) => string.Compare(a.Ad, b.Ad, StringComparison.OrdinalIgnoreCase),
            SKlasor => (a, b) => string.Compare(a.Klasor, b.Klasor, StringComparison.OrdinalIgnoreCase),
            SKategori => (a, b) => string.Compare(a.KategoriAdi, b.KategoriAdi, Bicim.Tr, System.Globalization.CompareOptions.None),
            SBoyut => (a, b) => a.Boyut.CompareTo(b.Boyut),
            SDiskte => (a, b) => a.DiskteKaplanan.CompareTo(b.DiskteKaplanan),
            STarih => (a, b) => a.SonDegisim.CompareTo(b.SonDegisim),
            SDurum => (a, b) => a.Durum.CompareTo(b.Durum),
            _ => (a, b) => 0,
        };
        var son = _artan ? k : (a, b) => k(b, a);
        // Kararlı sıralama: eşit öğeler eski sırasını korusun (OrderBy kararlıdır).
        Gorunen = Gorunen.OrderBy(x => x, Comparer<DosyaKaydi>.Create(son)).ToList();
    }
}
