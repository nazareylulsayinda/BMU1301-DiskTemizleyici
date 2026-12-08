// =====================================================================================
//  ModernListe.cs — Düz başlıklı, ferah satırlı, renkli durum etiketli liste.
// -------------------------------------------------------------------------------------
//  Windows'un ListView'ı çok hızlıdır (on binlerce satır) ama görünümü eskidir. Burada
//  ListView'ı "sahibi çizer" (OwnerDraw = true) moduna alıyoruz: Windows satırları ve
//  kaydırmayı yönetmeye devam eder, yalnızca HÜCRELERİ biz çizeriz:
//
//    * Başlık  : açık gri zemin, küçük kalın gri yazı, altında ince çizgi
//    * Satır   : 34 piksel yükseklik, altında çok ince ayraç, seçilince açık camgöbeği
//    * Etiket  : EtiketSutunu'ndaki hücre renkli, yuvarlak bir "hap" olarak çizilir
//                ("Kilitli", "Taşındı" ...). Hücre metninde '|' varsa: solu etiket,
//                sağı etiketin yanında gri açıklama olur.
//    * Onay    : OnayKutulu ise ilk sütunda yuvarlak köşeli onay kutusu çizilir.
//    * Boş     : liste boşsa ortada BosMesaj gösterilir ("ne yapmalıyım?" yönlendirmesi).
//
//  Satır yüksekliği: ListView satır yüksekliğini SmallImageList'teki resim boyundan alır.
//  Bu yüzden 1 piksel genişliğinde, 34 piksel yüksekliğinde boş bir resim listesi veririz.
// =====================================================================================

namespace DiskTemizleyici.Arayuz;

/// <summary>Titremeyi önlemek için DoubleBuffered açık ListView.</summary>
public class HizliListe : ListView
{
    public HizliListe()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

public class ModernListe : HizliListe
{
    /// <summary>Renkli etiket olarak çizilecek sütun (-1 = yok).</summary>
    public int EtiketSutunu { get; set; } = -1;
    /// <summary>Kalın yazılacak sütun (ör. dosya adı). -1 = yok.</summary>
    public int KalinSutun { get; set; } = -1;
    /// <summary>İlk sütunda onay kutusu çizilsin mi?</summary>
    public bool OnayKutulu { get; set; }
    /// <summary>Satırın onay durumu (OnayKutulu için). Varsayılan: item.Checked.</summary>
    public Func<ListViewItem, bool>? IsaretliMi { get; set; }
    /// <summary>Liste boşken ortada gösterilen başlık ve açıklama.</summary>
    public string BosMesaj { get; set; } = "";
    public string BosAciklama { get; set; } = "";

    public ModernListe()
    {
        OwnerDraw = true;
        View = View.Details;
        FullRowSelect = true;
        HideSelection = false;
        GridLines = false;
        BorderStyle = BorderStyle.None;
        HeaderStyle = ColumnHeaderStyle.Clickable;
        Font = Tema.Normal;
        BackColor = Tema.Kart;
        ForeColor = Tema.MetinKoyu;
        var satir = new ImageList { ImageSize = new Size(1, Tema.O(34)) };
        SmallImageList = satir;
    }

    // --- Başlık ---
    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        var g = e.Graphics;
        using (var b = new SolidBrush(Tema.Zemin2)) g.FillRectangle(b, e.Bounds);
        using (var p = new Pen(Tema.Cizgi)) g.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (e.Header == null) return;
        var r = Rectangle.Inflate(e.Bounds, -Tema.O(10), 0);
        if (OnayKutulu && e.ColumnIndex == 0) return;   // onay sütununun başlığı boş
        var hiza = e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right
                 : e.Header.TextAlign == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
        Ciz.Yazi(g, e.Header.Text, Tema.KucukKalin, Tema.MetinSoluk, r, hiza);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e) => e.DrawDefault = false;   // hücreler aşağıda çizilir

    // --- Hücre ---
    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.Item == null || e.SubItem == null) return;
        var g = e.Graphics;
        var it = e.Item;
        bool secili = it.Selected;
        Color zemin = secili ? Tema.VurguAcik : (it.BackColor.IsEmpty || it.BackColor == BackColor || it.BackColor == SystemColors.Window ? Tema.Kart : it.BackColor);
        using (var b = new SolidBrush(zemin)) g.FillRectangle(b, e.Bounds);
        using (var p = new Pen(Tema.CizgiAcik)) g.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        int sutun = e.ColumnIndex;
        var r = Rectangle.Inflate(e.Bounds, -Tema.O(10), 0);

        if (OnayKutulu && sutun == 0)
        {
            bool isaretli = IsaretliMi?.Invoke(it) ?? it.Checked;
            int s = Tema.O(17);
            var kutu = new RectangleF(e.Bounds.X + (e.Bounds.Width - s) / 2f, e.Bounds.Y + (e.Bounds.Height - s) / 2f, s, s);
            if (isaretli)
            {
                Ciz.YuvarlakKutu(g, kutu, Tema.Of(4.5f), Tema.Vurgu);
                Ciz.Simge(g, Tema.Simge.Tamam, 8f, Color.White, Rectangle.Round(kutu));
            }
            else Ciz.YuvarlakKutu(g, kutu, Tema.Of(4.5f), Tema.Kart, Tema.Kontrol, Tema.Of(1.4f));
            return;
        }

        var hiza = Columns[sutun].TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left;
        string metin = CalismaModu.Goster(e.SubItem.Text);   // demo modunda kullanıcı klasörü gizlenir

        if (sutun == EtiketSutunu && metin.Length > 0)
        {
            // Renkli etiket ("hap"): renk hücrenin Tag'inden (Color) ya da satırın yazı renginden
            string etiket = metin, ek = "";
            int ayrac = metin.IndexOf('|');
            if (ayrac >= 0) { etiket = metin[..ayrac]; ek = metin[(ayrac + 1)..]; }
            Color renk = e.SubItem.Tag is Color c ? c : (it.ForeColor.IsEmpty || it.ForeColor == ForeColor ? Tema.MetinSoluk : it.ForeColor);
            int w = Math.Min(Ciz.Genislik(etiket, Tema.KucukKalin) + Tema.O(18), r.Width);
            int h = Tema.O(22);
            var hap = new RectangleF(r.X, r.Y + (r.Height - h) / 2f, w, h);
            Ciz.YuvarlakKutu(g, hap, h / 2f, Tema.Acik(renk, 0.86f));
            Ciz.Yazi(g, etiket, Tema.KucukKalin, renk, Rectangle.Round(hap), TextFormatFlags.HorizontalCenter);
            if (ek.Length > 0 && r.Width - w > Tema.O(20))
                Ciz.Yazi(g, ek, Tema.Kucuk, Tema.MetinSilik, new Rectangle(r.X + w + Tema.O(8), r.Y, r.Width - w - Tema.O(8), r.Height));
            return;
        }

        Font f = sutun == KalinSutun ? Tema.Kalin : (it.Font ?? Font);
        Color yazi = it.ForeColor.IsEmpty ? Tema.MetinKoyu : it.ForeColor;
        if (it.ForeColor == SystemColors.WindowText) yazi = Tema.MetinKoyu;
        Ciz.Yazi(g, metin, f, yazi, r, hiza);
    }

    // OwnerDraw + FullRowSelect: seçim değişince bütün satırın yeniden çizilmesi için
    protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    protected override void OnVirtualItemsSelectionRangeChanged(ListViewVirtualItemsSelectionRangeChangedEventArgs e) { base.OnVirtualItemsSelectionRangeChanged(e); Invalidate(); }

    // --- Boş liste mesajı: Windows listeyi çizdikten SONRA üstüne yazarız ---
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        const int WM_PAINT = 0x000F;
        if (m.Msg != WM_PAINT || BosMesaj.Length == 0) return;
        int adet = VirtualMode ? VirtualListSize : Items.Count;
        if (adet > 0) return;
        using var g = CreateGraphics();
        int ust = Tema.O(70);
        Ciz.Yazi(g, BosMesaj, Tema.Bolum, Tema.MetinKoyu, new Rectangle(0, ust, ClientSize.Width, Tema.O(26)), TextFormatFlags.HorizontalCenter);
        if (BosAciklama.Length > 0)
            TextRenderer.DrawText(g, BosAciklama, Tema.Normal, new Rectangle(Tema.O(30), ust + Tema.O(30), ClientSize.Width - Tema.O(60), Tema.O(60)),
                Tema.MetinSoluk, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        SonSutunuDoldur(true);
        if ((VirtualMode ? VirtualListSize : Items.Count) == 0) Invalidate();
    }

    /// <summary>Son sütun, listenin kalan genişliğini doldursun mu? (yatay kaydırma çubuğu çıkmasın)</summary>
    public bool SonSutunDolsun { get; set; } = true;
    /// <summary>Sütunlar sığmazsa hangi sırayla daraltılacağı (sütun numaraları). null = hepsi oranla.</summary>
    public int[]? DaraltmaSirasi { get; set; }
    /// <summary>Daraltırken bir sütunun inebileceği en küçük genişlik (96 DPI pikseli).</summary>
    public Dictionary<int, int>? EnAzGenislik { get; set; }
    private readonly Dictionary<ColumnHeader, int> _ilkGenislik = new();
    private bool _dolduruluyor;

    private void SonSutunuDoldur() => SonSutunuDoldur(false);

    private void SonSutunuDoldur(bool tamDuzen)
    {
        if (!SonSutunDolsun || Columns.Count == 0 || _dolduruluyor || !IsHandleCreated) return;
        _dolduruluyor = true;
        try
        {
            foreach (ColumnHeader c in Columns) _ilkGenislik.TryAdd(c, c.Width);
            int hedef = (Parent is InceKaydirma k ? k.GorunurGenislik : ClientSize.Width) - 1;
            var son = Columns[^1];
            if (tamDuzen)
            {
                // Sütunlar sığmıyorsa (dar pencere) daraltılır; yatay kaydırma çubuğu çıkmaz.
                // 1) DaraltmaSirasi verilmişse sütunlar sırayla en küçük genişliklerine iner.
                // 2) Hâlâ sığmıyorsa kalan fark bütün sütunlara oranla paylaştırılır.
                var gen = new int[Columns.Count];
                for (int i = 0; i < gen.Length; i++) gen[i] = _ilkGenislik[Columns[i]];
                int acik = gen.Sum() - hedef;
                if (acik > 0 && DaraltmaSirasi != null)
                    foreach (int i in DaraltmaSirasi)
                    {
                        int enAz = Tema.O(EnAzGenislik?.GetValueOrDefault(i, 50) ?? 50);
                        int al = Math.Min(acik, Math.Max(0, gen[i] - enAz));
                        gen[i] -= al; acik -= al;
                        if (acik <= 0) break;
                    }
                if (acik > 0)
                {
                    int bas = OnayKutulu ? 1 : 0, esnek = gen.Skip(bas).Sum();
                    float oran = Math.Max(0.4f, (esnek - acik) / (float)Math.Max(1, esnek));
                    for (int i = bas; i < gen.Length; i++) gen[i] = Math.Max(Tema.O(36), (int)(gen[i] * oran));
                }
                for (int i = 0; i < Columns.Count - 1; i++) Columns[i].Width = gen[i];
            }
            int digerleri = 0;
            for (int i = 0; i < Columns.Count - 1; i++) digerleri += Columns[i].Width;
            son.Width = Math.Max(Tema.O(60), hedef - digerleri);
        }
        finally { _dolduruluyor = false; }
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); BeginInvoke(() => SonSutunuDoldur(true)); }
    protected override void OnColumnWidthChanged(ColumnWidthChangedEventArgs e) { base.OnColumnWidthChanged(e); if (e.ColumnIndex < Columns.Count - 1) SonSutunuDoldur(); }
}
