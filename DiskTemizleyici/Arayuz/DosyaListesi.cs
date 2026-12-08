// =====================================================================================
//  DosyaListesi.cs — 57.000 dosyada donmayan, onay kutulu, sıralanabilir dosya listesi.
// -------------------------------------------------------------------------------------
//  NEDEN VirtualMode?  Normal ListView her satır için bir ListViewItem nesnesi ve bir Win32
//  liste öğesi (LVM_INSERTITEM mesajı) oluşturur. 57.000 satırda bu, saniyelerce donma ve
//  yüzlerce MB bellek demektir. VirtualMode'da liste yalnızca "kaç satır var" bilgisini tutar;
//  ekranda GÖRÜNEN ~30 satır için RetrieveVirtualItem olayıyla veriyi bizden ister.
//  Böylece 57.000 ya da 500.000 satır aynı hızda açılır.
//
//  Bedeli: VirtualMode'da ListView grupları (Groups) ve yerleşik onay kutuları güvenilir
//  çalışmaz. Çözümümüz:
//    * Onay kutusu = ilk sütundaki küçük resim (işaretli/işaretsiz). Tıklayınca biz değiştiririz.
//    * Kategori gruplaması = "Kategori" sütunu + sol paneldeki kategori özetine tıklayınca süzme
//      + kategori sütununa göre sıralama.
// =====================================================================================

using System.Windows.Forms.VisualStyles;
using DiskTemizleyici.Tarama;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public sealed class DosyaListesi : HizliListe
{
    /// <summary>Ekranda gösterilen (süzülmüş ve sıralanmış) dosyalar.</summary>
    public List<DosyaKaydi> Gorunen { get; private set; } = new();

    /// <summary>Kullanıcı bir onay kutusunu değiştirince tetiklenir (alt özet güncellensin).</summary>
    public event EventHandler? SecimDegisti;

    private int _siralamaSutunu = -1;
    private bool _artan = true;
    private readonly string[] _basliklar = { "Seç", "Kategori", "Dosya adı", "Klasör", "Boyut", "Diskte kaplanan", "Son değişiklik", "Durum" };

    public DosyaListesi()
    {
        VirtualMode = true;
        View = View.Details;
        FullRowSelect = true;
        HideSelection = false;
        Font = Tema.Normal;
        BorderStyle = BorderStyle.None;
        int[] gen = { 46, 170, 260, 330, 90, 120, 130, 220 };
        for (int i = 0; i < _basliklar.Length; i++)
            Columns.Add(_basliklar[i], gen[i], i is 4 or 5 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
        SmallImageList = OnayResimleri();
    }

    /// <summary>İşaretsiz (0) ve işaretli (1) onay kutusu resimleri — Windows'un kendi çizimiyle.</summary>
    private ImageList OnayResimleri()
    {
        int boyut = Math.Max(16, (int)(16 * DeviceDpi / 96.0));
        var liste = new ImageList { ImageSize = new Size(boyut + 6, boyut), ColorDepth = ColorDepth.Depth32Bit };
        foreach (var durum in new[] { CheckBoxState.UncheckedNormal, CheckBoxState.CheckedNormal })
        {
            var bmp = new Bitmap(boyut + 6, boyut);
            using (var g = Graphics.FromImage(bmp))
            {
                var gb = CheckBoxRenderer.GetGlyphSize(g, durum);
                CheckBoxRenderer.DrawCheckBox(g, new Point(4, (boyut - gb.Height) / 2), durum);
            }
            liste.Images.Add(bmp);
        }
        return liste;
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
        var (on, arka) = Tema.DurumRengi(d.Durum);
        string durum = DosyaKaydi.DurumMetni(d.Durum) + (d.Yeni && d.Durum == DosyaDurumu.Bekliyor ? " · yeni (yaş filtresi)" : "");
        if (d.DurumAciklama.Length > 0 && d.Durum != DosyaDurumu.Bekliyor) durum += " — " + d.DurumAciklama;

        var it = new ListViewItem("", d.Secili ? 1 : 0) { UseItemStyleForSubItems = true, ForeColor = d.Yeni && d.Durum == DosyaDurumu.Bekliyor ? Tema.MetinSoluk : on, BackColor = arka };
        it.SubItems.Add(d.KategoriAdi);
        it.SubItems.Add(d.Ad);
        it.SubItems.Add(d.Klasor);
        it.SubItems.Add(Bicim.Boyut(d.Boyut));
        it.SubItems.Add(d.DiskteKaplanan < 0 ? "—" : Bicim.Boyut(d.DiskteKaplanan));
        it.SubItems.Add(Bicim.Tarih(d.SonDegisim));
        it.SubItems.Add(durum);
        it.ToolTipText = d.TamYol;
        e.Item = it;
    }

    // --- Onay kutusuna tıklama: yalnız resmin üstüne tıklanınca değiştir ---
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var hit = HitTest(e.Location);
        if (hit.Item != null && (hit.Location & ListViewHitTestLocations.Image) != 0)
            Degistir(new[] { hit.Item.Index });
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var hit = HitTest(e.Location);
        if (hit.Item != null && (hit.Location & ListViewHitTestLocations.Image) == 0) Degistir(new[] { hit.Item.Index });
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
        if (e.Column == _siralamaSutunu) _artan = !_artan; else { _siralamaSutunu = e.Column; _artan = e.Column is 4 or 5 or 6 ? false : true; }
        Sirala();
        for (int i = 0; i < Columns.Count; i++)
            Columns[i].Text = _basliklar[i] + (i == _siralamaSutunu ? (_artan ? "  ▲" : "  ▼") : "");
        Invalidate();
    }

    private void Sirala()
    {
        Comparison<DosyaKaydi> k = _siralamaSutunu switch
        {
            0 => (a, b) => a.Secili.CompareTo(b.Secili),
            1 => (a, b) => string.Compare(a.KategoriAdi, b.KategoriAdi, Bicim.Tr, System.Globalization.CompareOptions.None),
            2 => (a, b) => string.Compare(a.Ad, b.Ad, StringComparison.OrdinalIgnoreCase),
            3 => (a, b) => string.Compare(a.Klasor, b.Klasor, StringComparison.OrdinalIgnoreCase),
            4 => (a, b) => a.Boyut.CompareTo(b.Boyut),
            5 => (a, b) => a.DiskteKaplanan.CompareTo(b.DiskteKaplanan),
            6 => (a, b) => a.SonDegisim.CompareTo(b.SonDegisim),
            7 => (a, b) => a.Durum.CompareTo(b.Durum),
            _ => (a, b) => 0,
        };
        var son = _artan ? k : (a, b) => k(b, a);
        // Kararlı sıralama: eşit öğeler eski sırasını korusun (OrderBy kararlıdır).
        Gorunen = Gorunen.OrderBy(x => x, Comparer<DosyaKaydi>.Create(son)).ToList();
    }
}
