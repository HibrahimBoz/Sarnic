using Portal.Cekirdek.Yonetim;
// Aynı kaynak eski ve yeni Portal.Cekirdek ile derlenir; yalnız iki sürümde de bulunan arayüzü kullanır.
string depo = args[0], parola = args[1];
int hata = 0;
void Bak(bool kosul, string ad) { Console.WriteLine((kosul ? "TAMAM " : "HATA  ") + ad); if (!kosul) hata++; }
YonetimKomutu Komut(string eylem) => new() { Id = Guid.NewGuid().ToString("N"), Zaman = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Eylem = eylem, Kullanici = "uyum" };
var bilgi = YonetimBaglayici.BilgiOku(depo)!;
byte[] anahtar = YonetimImza.AnahtarTuret(parola, Convert.FromBase64String(bilgi.Tuz!), bilgi.Iter);
var ilk = (await YonetimBaglayici.BaglanAsync(depo, default, Path.GetTempFileName() + ".yok"))!;
Console.WriteLine("Seçilen kanal: " + ilk.Ad);
var kanallar = new List<IYonetimBaglantisi> { ilk };
if (ilk is not DosyaYonetimBaglantisi) kanallar.Add(new DosyaYonetimBaglantisi(Path.Combine(depo, YonetimDosyalari.KlasorAdi)));
foreach (var b in kanallar)
{
    Console.WriteLine("== " + b.Ad);
    foreach (string tur in new[] { "isle", "belge", "dizinle" })
    {
        var k = Komut("is_ekle"); k.Tur = tur; k.Yol = @"C:\uyum\a"; if (tur != "dizinle") k.Cikis = @"C:\uyum\c";
        var s = await b.GonderAsync(k);
        Bak(s.Basarili, tur + " ekleme: " + s.Mesaj);
    }
    await Task.Delay(6000);
    var d = (await b.DurumAsync())!;
    Bak(d.Isler.Count >= 3 && d.Makine.Length > 0, $"durum okundu: {d.Isler.Count} iş, makine {d.Makine}");
    Bak(d.Isler.All(i => i.Durum == "hata"), "işler çalıştırıldı (Python yok, hata beklenir): " + d.Isler[0].SonSatir);
    var t = Komut("yeniden_dene"); t.IsId = d.Isler[0].Id;
    Bak((await b.GonderAsync(t)).Basarili, "yeniden deneme");
    Bak(!(await b.GonderAsync(Komut("temizle"))).Basarili, "imzasız temizleme reddedildi");
    var y = Komut("temizle"); y.Imza = YonetimImza.Imzala(y, YonetimImza.AnahtarTuret("yanlis-parola-1", Convert.FromBase64String(bilgi.Tuz!), bilgi.Iter));
    Bak(!(await b.GonderAsync(y)).Basarili, "yanlış parola reddedildi");
    await Task.Delay(3000);
    var z = Komut("temizle"); z.Imza = YonetimImza.Imzala(z, anahtar);
    var zs = await b.GonderAsync(z);
    Bak(zs.Basarili, "imzalı temizleme: " + zs.Mesaj);
    var g = Komut("gunluk"); g.IsId = 1;
    var gs = await b.GonderAsync(g);
    Console.WriteLine("bilgi gunluk: " + gs.Basarili + " " + gs.Mesaj);
}
return hata;
