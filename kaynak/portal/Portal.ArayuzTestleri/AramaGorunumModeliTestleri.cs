using System.Windows;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

/// <summary>
/// Arama akışını pencere açmadan dener; model yalnız arayüz iş parçacığı ister.
/// </summary>
[Collection("WPF")]
public sealed class AramaGorunumModeliTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void Metin_YazincaArar_SilinceSonuclariBosaltirVeKarsilamayaDoner()
    {
        Calistir(ortam => ortam.DersEkle("ders", [(1, 0.0, 10.0, "kuantum fizigi")]), (model, _) =>
        {
            Assert.Same(AramaBosDurumu.Karsilama, model.BosDurum);
            int bildirim = 0;
            model.SonuclarDegisti += (_, _) => bildirim++;

            Ara(model, "kuantum");
            Assert.Single(model.Videolar);
            Assert.Single(model.TumuVideolar);
            Assert.Equal("Videolar (1)", model.VideolarBasligi);
            Assert.Equal("Tümü (1)", model.TumuBasligi);
            Assert.Equal(Visibility.Visible, model.VideolarKartiGorunurluk);
            Assert.Null(model.BosDurum);
            Assert.True(model.SonuclarGuncel);
            Assert.Equal(1, bildirim);

            model.Metin = "";
            Assert.Equal(Visibility.Collapsed, model.TemizleGorunurluk);
            Bekle(() => !model.AramaBekliyor, "Boş sorgu işlenmedi.");
            Assert.Empty(model.Videolar);
            Assert.Empty(model.TumuVideolar);
            Assert.Equal("Tümü (0)", model.TumuBasligi);
            Assert.Same(AramaBosDurumu.Karsilama, model.BosDurum);
        });
    }

    [Fact]
    public void Enter_AramaSurerkenMetinDegisirse_EskiSorgununSonucunuAcmaz()
    {
        Calistir(ortam => ortam.DersEkle("ders", [(1, 0.0, 10.0, "kuantum fizigi")]), (model, _) =>
        {
            int acilan = 0;
            model.Metin = "kuantum";
            Task enter = model.EnterIleAraAsync(() => acilan++);
            model.Metin = "fizigi";
            Bekle(() => enter.IsCompleted && !model.AramaBekliyor, "Arama tamamlanmadı.");
            Assert.Equal(0, acilan);
            Assert.Equal("fizigi", model.SonSorgu);

            model.Metin = "kuantum";
            enter = model.EnterIleAraAsync(() => acilan++);
            // Aynı sorguda ikinci Enter sonucu iki kez açmaz
            Task ikinci = model.EnterIleAraAsync(() => acilan++);
            Bekle(() => enter.IsCompleted && ikinci.IsCompleted, "Enter araması tamamlanmadı.");
            Assert.Equal(1, acilan);
        });
    }

    [Fact]
    public void DosyalariSirala_AyniAlandaYonuCevirir()
    {
        Calistir(ortam =>
        {
            ortam.DizinKur();
            ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "rapor_a.txt"), "rapor_a.txt", boyut: 10);
            ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "rapor_b.txt"), "rapor_b.txt", boyut: 20);
        }, (model, ortam) =>
        {
            model.DiziniDegistir(ortam.DizinKaynagiOlusturVeYenile());
            Assert.False(model.DizinHatali);
            Ara(model, "rapor");

            Bekle(model.DosyalariSiralaAsync(SiralamaAlani.Boyut));
            Assert.Equal(["rapor_a.txt", "rapor_b.txt"], model.Dosyalar.Select(d => d.Ad).ToArray());

            Bekle(model.DosyalariSiralaAsync(SiralamaAlani.Boyut));
            Assert.Equal(["rapor_b.txt", "rapor_a.txt"], model.Dosyalar.Select(d => d.Ad).ToArray());

            Bekle(model.DosyalariSiralaAsync(SiralamaAlani.Ad));
            Assert.Equal(["rapor_a.txt", "rapor_b.txt"], model.Dosyalar.Select(d => d.Ad).ToArray());
        });
    }

    [Fact]
    public void KokDegistir_SorguyuSonuclariVeDersleriSifirlar()
    {
        Calistir(ortam => ortam.DersEkle("ders", [(1, 0.0, 10.0, "kuantum fizigi")]), (model, ortam) =>
        {
            Ara(model, "kuantum");
            Assert.Single(model.Dersler);

            string yeniKok = Path.Combine(ortam.KokKlasor, "bos_kok");
            Directory.CreateDirectory(yeniKok);
            Bekle(model.KokDegistirAsync(yeniKok));

            Assert.Equal(yeniKok, model.KokKlasor);
            Assert.Equal($"Kök: {yeniKok}", model.KokMetni);
            Assert.Equal(string.Empty, model.Metin);
            Assert.False(model.AramaBekliyor);
            Assert.Empty(model.Videolar);
            Assert.Empty(model.Dersler);
            Assert.Null(model.IndekslemeSeridi);
            Assert.Equal("Kök klasörde ders kaydı bulunamadı.", model.DurumMetni);
        });
    }

    private void Calistir(Action<SahteVeriOrtami> hazirla, Action<AramaGorunumModeli, SahteVeriOrtami> dene)
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            hazirla(ortam);
            using var model = new AramaGorunumModeli(ortam.KokKlasor);
            model.MotoruDegistir(new MetinAramaMotoru(
                new IndeksOnbellek(ortam.IndeksOnbellekKlasoru), new DuzeltmeDeposu(ortam.KokKlasor)));
            Bekle(model.IndeksleAsync());
            dene(model, ortam);
        });
    }

    private static void Ara(AramaGorunumModeli model, string sorgu)
    {
        model.Metin = sorgu;
        Bekle(() => !model.AramaBekliyor && model.SonSorgu == sorgu, $"Arama tamamlanmadı: {sorgu}");
    }

    private static void Bekle(Task gorev)
    {
        Bekle(() => gorev.IsCompleted, "Model işlemi tamamlanmadı.");
        gorev.GetAwaiter().GetResult();
    }

    private static void Bekle(Func<bool> kosul, string hataIletisi) =>
        DispatcherPompa.Bekle(kosul, hataIletisi: hataIletisi);
}
