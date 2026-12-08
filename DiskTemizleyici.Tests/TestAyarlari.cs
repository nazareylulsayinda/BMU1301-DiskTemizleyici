// Testler SIRAYLA çalışır: ApiSayaci uygulama genelinde tek (statik) bir sayaçtır; paralel
// testler birbirinin API çağrılarını sayıp sonuçları bozardı.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
