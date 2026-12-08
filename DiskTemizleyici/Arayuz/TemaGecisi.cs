// =====================================================================================
//  TemaGecisi.cs — Açık ↔ karanlık tema geçişi ve küçük ayar dosyası.
// -------------------------------------------------------------------------------------
//  Çizim kodu renkleri her seferinde Tema'dan okur; ama BackColor, ForeColor ve bileşenlerin
//  içinde saklanan renk alanları (ör. bir kartın vurgu rengi) oluşturulduğu andaki değeri
//  tutar. Uygula(): eski paletteki her rengi yeni paletteki karşılığıyla eşleyen bir sözlük
//  kurar ve pencere ağacındaki bütün kontrolleri gezip saklanan renkleri çevirir. Böylece
//  pencere yeniden oluşturulmaz: tarama sonuçları, seçimler, açık sayfa olduğu gibi kalır.
//
//  Ayar dosyası: %LOCALAPPDATA%\DiskTemizleyici\ayarlar.txt (düz metin: "tema=karanlik", "mod=demo").
//  Registry'ye YAZILMAZ.
// =====================================================================================

using System.Reflection;
using DiskTemizleyici.Native;
using DiskTemizleyici.Yardimci;

namespace DiskTemizleyici.Arayuz;

public static class Ayarlar
{
    private static string Yol => Path.Combine(Gunlukci.VeriKlasoru, "ayarlar.txt");

    /// <summary>Kayıtlı tercihleri okur: tema (açık/karanlık) ve çalışma modu (demo / bu bilgisayar).</summary>
    public static void Oku()
    {
        try
        {
            if (!File.Exists(Yol)) return;
            foreach (var satir in File.ReadAllLines(Yol))
            {
                var p = satir.Split('=', 2);
                if (p.Length != 2) continue;
                string ad = p[0].Trim().ToLowerInvariant(), deger = p[1].Trim().ToLowerInvariant();
                if (ad == "tema") Tema.Karanlik = deger == "karanlik";
                if (ad == "mod") CalismaModu.Demo = deger != "gercek";
            }
        }
        catch (Exception e) { Gunlukci.Yaz("Ayarlar okunamadı: " + e.Message); }
    }

    public static void Kaydet()
    {
        try
        {
            File.WriteAllText(Yol, "tema=" + (Tema.Karanlik ? "karanlik" : "acik") + Environment.NewLine +
                                   "mod=" + (CalismaModu.Demo ? "demo" : "gercek") + Environment.NewLine);
        }
        catch (Exception e) { Gunlukci.Yaz("Ayarlar yazılamadı: " + e.Message); }
    }
}

public static class TemaGecisi
{
    private static readonly FieldInfo[] PaletAlanlari = typeof(Tema.Palet).GetFields();

    /// <summary>Kökten başlayarak bütün kontrollerin saklanan renklerini eski paletten yenisine çevirir.</summary>
    public static void Uygula(Control kok, Tema.Palet eski, Tema.Palet yeni)
    {
        var harita = new Dictionary<int, Color>();
        foreach (var f in PaletAlanlari)
            harita.TryAdd(((Color)f.GetValue(eski)!).ToArgb(), (Color)f.GetValue(yeni)!);
        Color Cevir(Color c) => !c.IsEmpty && c.A == 255 && harita.TryGetValue(c.ToArgb(), out var y) ? y : c;

        void Gez(Control c)
        {
            var arka = Cevir(c.BackColor); if (arka != c.BackColor) c.BackColor = arka;
            var on = Cevir(c.ForeColor); if (on != c.ForeColor) c.ForeColor = on;
            AlanlariCevir(c, Cevir);
            if (c is ListView { VirtualMode: false } lv)   // sanal liste satırlarını çizerken üretir: renkler zaten güncel
                foreach (ListViewItem it in lv.Items)
                    foreach (ListViewItem.ListViewSubItem s in it.SubItems)
                    {
                        if (s.Tag is Color t) s.Tag = Cevir(t);
                        if (s.ForeColor != Cevir(s.ForeColor)) s.ForeColor = Cevir(s.ForeColor);
                        if (s.BackColor != Cevir(s.BackColor)) s.BackColor = Cevir(s.BackColor);
                    }
            if (c is TextBox) GorunumApi.DenetimTemasi(c, Tema.Karanlik);
            foreach (Control cocuk in c.Controls) Gez(cocuk);
        }
        kok.SuspendLayout();
        Gez(kok);
        kok.ResumeLayout();
        kok.Invalidate(true);
    }

    /// <summary>Bu projenin sınıflarında saklanan Color ve Color? alanlarını çevirir (ör. IstatistikKarti.Renk).</summary>
    private static void AlanlariCevir(object o, Func<Color, Color> cevir)
    {
        for (var t = o.GetType(); t != null && t.Namespace?.StartsWith("DiskTemizleyici", StringComparison.Ordinal) == true; t = t.BaseType)
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (f.IsInitOnly && f.FieldType != typeof(Color) && f.FieldType != typeof(Color?)) continue;
                if (f.FieldType == typeof(Color)) f.SetValue(o, cevir((Color)f.GetValue(o)!));
                else if (f.FieldType == typeof(Color?) && f.GetValue(o) is Color c) f.SetValue(o, (Color?)cevir(c));
            }
    }

    /// <summary>Yeni açılan bir pencere ya da kontrol ağacındaki yerleşik denetimlere o anki Windows temasını verir.</summary>
    public static void YerlesikDenetimler(Control kok)
    {
        // Listelerin Windows kaydırma çubukları zaten gizli (InceKaydirma); liste temasına dokunulmaz,
        // yoksa karanlık Windows teması boş liste alanına sütun çizgileri çizer.
        if (kok is TextBox) GorunumApi.DenetimTemasi(kok, Tema.Karanlik);
        foreach (Control c in kok.Controls) YerlesikDenetimler(c);
    }
}
