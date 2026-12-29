using System.Windows;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class IndekslemeSeridiTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void Durdur_OkunanDerslerdeAratir_DevamEtKalaniTamamlar()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            for (int i = 1; i <= 5; i++)
            {
                ortam.DersEkle($"ders{i}", [(1, 0.0, 10.0, $"anlatim{i}")]);
            }

            // Üçüncü ders, test izin verene kadar okunuyor kalır; indeksleme tam o anda durdurulur.
            using var kapi = new ManualResetEventSlim(false);
            int okunan = 0;
            Transkript Oku(string yol)
            {
                if (Interlocked.Increment(ref okunan) == 3)
                {
                    kapi.Wait(TimeSpan.FromSeconds(20));
                }
                return TranskriptOkuyucu.Oku(yol);
            }

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(
                yanitlayici: yanitlayici, transkriptOkuyucu: Oku, indekslemeyiBekle: false);

            DispatcherPompa.Bekle(
                () => Volatile.Read(ref okunan) == 3 && pencere.IndekslemeBasligi.Text.Contains("%40"),
                yanitlayici: yanitlayici,
                hataIletisi: "İndeksleme şeridi yüzdeyi göstermedi.");
            Assert.Equal(Visibility.Visible, pencere.IndekslemeSeridi.Visibility);
            Assert.Equal("Videolar indeksleniyor: %40 (5 ders)", pencere.IndekslemeBasligi.Text);
            Assert.False(pencere.IlerlemeCubugu.IsIndeterminate);
            Assert.Equal(40, pencere.IlerlemeCubugu.Value);
            Assert.Equal("Durdur", pencere.IndekslemeDugmesi.Content);

            GirdiYardimcisi.DugmeyeTikla(pencere.IndekslemeDugmesi);
            Assert.Equal("Durduruluyor…", pencere.IndekslemeBasligi.Text);
            Assert.False(pencere.IndekslemeDugmesi.IsEnabled);

            kapi.Set();
            DispatcherPompa.Bekle(
                () => Equals(pencere.IndekslemeDugmesi.Content, "Devam et"),
                yanitlayici: yanitlayici,
                hataIletisi: "İndeksleme durmadı.");
            Assert.Equal("İndeksleme durduruldu: 3 / 5 ders aranabilir", pencere.IndekslemeBasligi.Text);
            Assert.True(pencere.IndekslemeDugmesi.IsEnabled);
            Assert.Equal(Visibility.Collapsed, pencere.IlerlemeCubugu.Visibility);
            Assert.Equal("İndeksleme durduruldu", pencere.DurumBilgisi.Text);
            Assert.Equal(3, okunan);

            Ara(pencere, yanitlayici, "anlatim1");
            Assert.Single(pencere.TumuVideolarListesi.Items);

            Ara(pencere, yanitlayici, "anlatim5");
            Assert.Empty(pencere.TumuVideolarListesi.Items);
            Assert.Contains("yarıda durdurulduğu", pencere.TumuBosDurumAciklama.Text);

            GirdiYardimcisi.DugmeyeTikla(pencere.IndekslemeDugmesi);
            DispatcherPompa.Bekle(
                () => pencere.IndekslemeSeridi.Visibility == Visibility.Collapsed,
                yanitlayici: yanitlayici,
                hataIletisi: "Devam et indekslemeyi tamamlamadı.");
            Assert.Equal(5, okunan);
            Assert.Equal("Hazır", pencere.DurumBilgisi.Text);

            // Ekrandaki sorgu, yeni okunan derslerle kendiliğinden yenilenir
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && pencere.TumuVideolarListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "İndeksleme bitince ekrandaki sonuçlar yenilenmedi.");
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void AramaSururken_IndekslemeSeridiAcilmaz()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DersEkle("ders", [(1, 0.0, 10.0, "kuantum")]);
            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            Assert.Equal(Visibility.Collapsed, pencere.IndekslemeSeridi.Visibility);

            bool seritGoruldu = false;
            pencere.IndekslemeSeridi.IsVisibleChanged += (_, _) => seritGoruldu = true;
            bool cizgiGoruldu = false;
            pencere.AramaCubugu.IsVisibleChanged += (_, _) => cizgiGoruldu = true;

            Ara(pencere, yanitlayici, "kuantum");

            Assert.True(cizgiGoruldu);
            Assert.False(seritGoruldu);
            Assert.Equal(Visibility.Hidden, pencere.AramaCubugu.Visibility);
        });
    }

    private static void Ara(AramaPenceresi pencere, MessageBoxYanitlayici yanitlayici, string sorgu)
    {
        pencere.AramaKutusu.Text = sorgu;
        DispatcherPompa.Bekle(
            () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && SahteVeriOrtami.SonAramaSorgusu(pencere) == sorgu,
            yanitlayici: yanitlayici,
            hataIletisi: $"Arama tamamlanmadı: {sorgu}");
    }
}
