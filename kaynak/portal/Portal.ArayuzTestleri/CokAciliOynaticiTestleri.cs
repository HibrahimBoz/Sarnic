using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class CokAciliOynaticiTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void CokAciliOynaticiPenceresi_TaslakVarkenKlavyeSatirGecisiIptal_SecimEskiKalir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var (ders, kayit) = ortam.CokAciliDersEkle("cok_acili_test", [
                (1, 0.0, 5.0, "Birinci çok açılı segment"),
                (2, 5.0, 10.0, "İkinci çok açılı segment"),
                (3, 10.0, 15.0, "Üçüncü çok açılı segment")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = new CokAciliOynaticiPenceresi(ders, 0, kayit.JsonYolu)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            pencere.Show();
            DispatcherPompa.Bekle(() => pencere.IsLoaded, yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(pencere);
            GirdiYardimcisi.DugmeyeTikla(pencere.DuzenleDugmesi);
            pencere.UpdateLayout();

            Assert.Equal(Visibility.Visible, pencere.DuzenlemeKontrolu.Visibility);
            Assert.Equal(0, pencere.TranskriptListesi.SelectedIndex);
            Assert.Equal(1, pencere.DuzenlemeKontrolu.SeciliSegment?.No);

            pencere.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Çok açılı taslak metni";
            Assert.True(pencere.TaslakVarMi);

            var satir0 = (ListBoxItem)pencere.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir0);

            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            GirdiYardimcisi.TusaBas(pencere, satir0, Key.Down);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !SahteVeriOrtami.GecisOnayiSoruluyorMu(pencere),
                yanitlayici: yanitlayici,
                hataIletisi: "Çok açılı oynatıcıda geçiş onayı tamamlanmadı.");
            DispatcherPompa.KisaPompala(120, yanitlayici);

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            Assert.Equal(0, pencere.TranskriptListesi.SelectedIndex);
            Assert.Equal(1, pencere.DuzenlemeKontrolu.SeciliSegment?.No);
            Assert.True(pencere.TaslakVarMi);
            Assert.Equal("Çok açılı taslak metni", pencere.DuzenlemeKontrolu.SegmentMetinKutusu.Text);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }
}
