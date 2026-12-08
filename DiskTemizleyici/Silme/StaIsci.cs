// =====================================================================================
//  StaIsci.cs — Kabuk (shell) COM nesneleri için tek, uzun ömürlü STA iş parçacığı.
// -------------------------------------------------------------------------------------
//  IFileOperation gibi kabuk COM nesneleri "Single-Threaded Apartment" (STA) ister:
//  oluşturuldukları thread'de, o thread'in mesaj döngüsüyle kullanılmalıdır. Arayüz
//  thread'i de STA'dır ama onu kilitlersek pencere donar. Bu yüzden arka planda AYRI ve
//  KALICI bir STA thread'i açıyoruz; işler kuyruğa atılır, sırayla çalıştırılır.
//  Kalıcı olmasının bir nedeni de ölçümdür: thread bitince bağlam değişimi sayacı da
//  kaybolur (bkz. BaglamDegisimi.cs).
// =====================================================================================

using System.Collections.Concurrent;

namespace DiskTemizleyici.Silme;

public static class StaIsci
{
    private static readonly BlockingCollection<Action> _kuyruk = new();
    private static readonly Thread _thread;

    static StaIsci()
    {
        _thread = new Thread(() =>
        {
            foreach (var is_ in _kuyruk.GetConsumingEnumerable()) is_();
        })
        { IsBackground = true, Name = "Kabuk STA işçisi" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>İşi STA thread'inde çalıştırır ve sonucunu bekler (istisnayı da geri fırlatır).</summary>
    public static T Calistir<T>(Func<T> is_)
    {
        if (Thread.CurrentThread == _thread) return is_();
        T sonuc = default!;
        Exception? hata = null;
        using var bitti = new ManualResetEventSlim(false);
        _kuyruk.Add(() =>
        {
            try { sonuc = is_(); }
            catch (Exception e) { hata = e; }
            finally { bitti.Set(); }
        });
        bitti.Wait();
        if (hata != null) throw new InvalidOperationException("STA işçisinde hata: " + hata.Message, hata);
        return sonuc;
    }
}
