using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

/// <summary>
/// Ara kutusundan klavyeyle çalışma: her sekmede ↓ listeye geçer, Enter ilk ya da seçili sonucu açar.
/// </summary>
[Collection("WPF")]
public sealed class AramaKlavyeTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void DosyalarSekmesi_AsagiOkListeyeGecer_EnterIlkiniVeSeciliyiAcar()
    {
        Calistir((pencere, baslatilanlar, yanitlayici) =>
        {
            pencere.AnaSekmeler.SelectedItem = pencere.TabDosyalar;
            Ara(pencere, yanitlayici, "ortak");
            Assert.Equal(2, pencere.DosyaListesi.Items.Count);
            string ilk = ((DosyaGorunumu)pencere.DosyaListesi.Items[0]).Yol;
            string ikinci = ((DosyaGorunumu)pencere.DosyaListesi.Items[1]).Yol;

            Bas(pencere, Key.Enter);
            Assert.Equal(ilk, Assert.Single(baslatilanlar).FileName);
            Assert.Equal(0, pencere.DosyaListesi.SelectedIndex);

            pencere.DosyaListesi.SelectedIndex = 1;
            Bas(pencere, Key.Enter);
            Assert.Equal(ikinci, baslatilanlar[^1].FileName);

            pencere.DosyaListesi.SelectedIndex = -1;
            Bas(pencere, Key.Down);
            Assert.Equal(0, pencere.DosyaListesi.SelectedIndex);
            Assert.True(pencere.DosyaListesi.IsKeyboardFocusWithin);
        });
    }

    [Fact]
    public void BelgelerSekmesi_AsagiOkListeyeGecer_EnterBelgePenceresiniAcar()
    {
        Calistir((pencere, _, yanitlayici) =>
        {
            pencere.AnaSekmeler.SelectedItem = pencere.TabBelgeler;
            Ara(pencere, yanitlayici, "kuantum");
            Assert.Single(pencere.BelgeListesi.Items.Cast<object>());

            Bas(pencere, Key.Down);
            Assert.Equal(0, pencere.BelgeListesi.SelectedIndex);
            Assert.True(pencere.BelgeListesi.IsKeyboardFocusWithin);

            pencere.BelgeListesi.SelectedIndex = -1;
            Bas(pencere, Key.Enter);
            Assert.Single(Application.Current!.Windows.OfType<BelgePenceresi>());
        });
    }

    [Fact]
    public void VideolarSekmesi_AsagiOkIlkSatiraOdaklar_EnterOynaticiyiAcar()
    {
        Calistir((pencere, _, yanitlayici) =>
        {
            pencere.AnaSekmeler.SelectedItem = pencere.TabVideolar;
            Ara(pencere, yanitlayici, "kuantum");
            Assert.Single(pencere.SonucListesi.Items.Cast<object>());
            pencere.UpdateLayout();

            Bas(pencere, Key.Down);
            Assert.Equal(0, pencere.SonucListesi.SelectedIndex);
            Assert.IsType<ListViewItem>(Keyboard.FocusedElement);

            pencere.SonucListesi.SelectedIndex = -1;
            Bas(pencere, Key.Enter);
            Assert.Single(Application.Current!.Windows.OfType<OynaticiPenceresi>());
        });
    }

    [Fact]
    public void SonucYokken_AsagiOkVeEnterBirSeyAcmaz_OdakKutudaKalir()
    {
        Calistir((pencere, baslatilanlar, yanitlayici) =>
        {
            Ara(pencere, yanitlayici, "olmayan_sozcuk_xyz");
            foreach (var sekme in new[] { pencere.TabTumu, pencere.TabDosyalar, pencere.TabBelgeler, pencere.TabVideolar })
            {
                pencere.AnaSekmeler.SelectedItem = sekme;
                pencere.AramaKutusu.Focus();
                Bas(pencere, Key.Down);
                Bas(pencere, Key.Enter);
                Assert.True(pencere.AramaKutusu.IsKeyboardFocused);
            }

            Assert.Empty(baslatilanlar);
            Assert.Empty(Application.Current!.Windows.OfType<BelgePenceresi>());
            Assert.Empty(Application.Current.Windows.OfType<OynaticiPenceresi>());
        });
    }

    private void Calistir(Action<AramaPenceresi, List<ProcessStartInfo>, MessageBoxYanitlayici> dene)
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DersEkle("video_dersi", [(1, 0.0, 10.0, "Kuantum fizigi")]);
            ortam.DizinKur();
            foreach (string ad in new[] { "ortak_a.txt", "ortak_b.txt" })
            {
                string yol = Path.Combine(ortam.KokKlasor, ad);
                File.WriteAllText(yol, ad);
                ortam.DosyaEkle(yol, ad);
            }
            long belge = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "not.txt"), "not.txt", sayfaSayisi: 1);
            ortam.SayfaEkle(belge, 1, "Sayfa 1", "Kuantum mekanigi ilkeleri.");

            using var dizin = ortam.DizinKaynagiOlusturVeYenile();
            using var yanitlayici = new MessageBoxYanitlayici();
            var baslatilanlar = new List<ProcessStartInfo>();
            AramaPenceresi.SurecBaslat = baslatilanlar.Add;

            dene(ortam.AramaPenceresiHazirla(dizin, yanitlayici), baslatilanlar, yanitlayici);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    private static void Ara(AramaPenceresi pencere, MessageBoxYanitlayici yanitlayici, string sorgu)
    {
        pencere.AramaKutusu.Text = sorgu;
        DispatcherPompa.Bekle(
            () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && SahteVeriOrtami.SonAramaSorgusu(pencere) == sorgu,
            yanitlayici: yanitlayici,
            hataIletisi: $"Arama tamamlanmadı: {sorgu}");
        pencere.UpdateLayout();
    }

    private static void Bas(AramaPenceresi pencere, Key tus)
    {
        GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, tus);
        DispatcherPompa.OlaylariIsle();
    }
}
