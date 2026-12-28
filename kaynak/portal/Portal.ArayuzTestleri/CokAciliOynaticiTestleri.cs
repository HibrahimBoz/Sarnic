using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LibVLCSharp.WPF;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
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

    [Fact]
    public void CokAciliOynaticiPenceresi_GorunumDugmeleri_YalnizEtkinModIsaretliKalir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var (ders, kayit) = ortam.CokAciliDersEkle(
                "cok_acili_gorunum_dugme_test",
                [(1, 0.0, 5.0, "Birinci segment")],
                kanalAdlari: ["kamera1", "kamera2", "kamera3"]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = new CokAciliOynaticiPenceresi(ders, 0, kayit.JsonYolu)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            pencere.Show();
            try
            {
                DispatcherPompa.Bekle(() => pencere.IsLoaded, yanitlayici: yanitlayici);
                pencere.UpdateLayout();

                YalnizIsaretliDogrula(pencere, pencere.Izgara22Dugmesi);

                SecmeliDugmeyeTikla(pencere.OdakDugmesi);
                pencere.UpdateLayout();
                YalnizIsaretliDogrula(pencere, pencere.OdakDugmesi);

                SecmeliDugmeyeTikla(pencere.OdakDugmesi);
                pencere.UpdateLayout();
                YalnizIsaretliDogrula(pencere, pencere.OdakDugmesi);

                SecmeliDugmeyeTikla(pencere.Izgara13Dugmesi);
                pencere.UpdateLayout();
                YalnizIsaretliDogrula(pencere, pencere.Izgara13Dugmesi);
            }
            finally
            {
                pencere.Close();
            }
        });
    }

    [Fact]
    public void CokAciliOynaticiPenceresi_OdakGorunumunde_UcKaroYuksekligiKirktanBuyuk()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var (ders, kayit) = ortam.CokAciliDersEkle(
                "cok_acili_odak_yukseklik_test",
                [(1, 0.0, 5.0, "Birinci segment")],
                kanalAdlari: ["kamera1", "kamera2", "kamera3"]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = new CokAciliOynaticiPenceresi(ders, 0, kayit.JsonYolu)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            pencere.Show();
            try
            {
                DispatcherPompa.Bekle(() => pencere.IsLoaded, yanitlayici: yanitlayici);

                SecmeliDugmeyeTikla(pencere.OdakDugmesi);
                DispatcherPompa.OlaylariIsle(DispatcherPriority.Render);
                pencere.UpdateLayout();

                var videoGorunumleri = TumAltOgeleriBul<VideoView>(pencere.VideoIzgarasi);
                Assert.Equal(3, videoGorunumleri.Count);

                foreach (var video in videoGorunumleri)
                {
                    var karo = UstKaroBul(video, pencere.VideoIzgarasi);
                    Assert.NotNull(karo);
                    Assert.True(karo.ActualHeight > 40, $"Karo yüksekliği > 40 bekleniyordu, ölçülen: {karo.ActualHeight}");
                }
            }
            finally
            {
                pencere.Close();
            }
        });
    }

    [Fact]
    public void CokAciliOynaticiPenceresi_ShowOncesiMedyaAcilmaz_ShowSonrasiHwndVeMedyaHazir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle(
                "cok_acili_hwnd_test",
                [(1, 0.0, 5.0, "Birinci segment")]);

            string video1 = Path.Combine(kayit.KlasorYolu, "kamera1.mp4");
            string video2 = Path.Combine(kayit.KlasorYolu, "kamera2.mp4");
            File.WriteAllBytes(video1, new byte[64]);
            File.WriteAllBytes(video2, new byte[64]);

            var ders = new DersTanimi(
                1,
                kayit.Ad,
                "kamera1",
                [
                    new Kanal("kamera1", 0.0, 0.0, true, [new ParcaTanimi(video1, 0.0, 60.0, 0.0, "video")]),
                    new Kanal("kamera2", 0.0, 0.0, true, [new ParcaTanimi(video2, 0.0, 60.0, 0.0, "video")])
                ],
                new SenkronBilgisi("tekli", 0.0, 1.0, true),
                Array.Empty<ElleIsaret>(),
                Path.Combine(kayit.KlasorYolu, "ders.json"));

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = new CokAciliOynaticiPenceresi(ders, 0, kayit.JsonYolu)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };

            var kanallarAlani = typeof(CokAciliOynaticiPenceresi)
                .GetField("_kanallar", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var kanallar = (IDictionary)kanallarAlani.GetValue(pencere)!;
            Assert.Equal(2, kanallar.Count);

            var kanalDurumlari = kanallar.Values.Cast<object>().ToList();
            var aktifMedyaOzelligi = kanalDurumlari[0].GetType().GetProperty("AktifMedya")!;
            var oynaticiOzelligi = kanalDurumlari[0].GetType().GetProperty("Oynatici")!;

            try
            {
                foreach (var durum in kanalDurumlari)
                {
                    Assert.Null(aktifMedyaOzelligi.GetValue(durum));
                }

                pencere.Show();
                DispatcherPompa.Bekle(
                    () => pencere.IsLoaded && kanalDurumlari.All(durum =>
                    {
                        var oynatici = (LibVLCSharp.Shared.MediaPlayer)oynaticiOzelligi.GetValue(durum)!;
                        return oynatici.Hwnd != IntPtr.Zero && aktifMedyaOzelligi.GetValue(durum) != null;
                    }),
                    yanitlayici: yanitlayici,
                    hataIletisi: "Çok açılı oynatıcıda Hwnd hazırlandıktan sonra kanalların medyası açılmadı.");

                foreach (var durum in kanalDurumlari)
                {
                    var oynatici = (LibVLCSharp.Shared.MediaPlayer)oynaticiOzelligi.GetValue(durum)!;
                    Assert.NotEqual(IntPtr.Zero, oynatici.Hwnd);
                    Assert.NotNull(aktifMedyaOzelligi.GetValue(durum));
                }
            }
            finally
            {
                pencere.Close();
            }
        });
    }

    private static void SecmeliDugmeyeTikla(ToggleButton dugme)
    {
        dugme.IsChecked = !(dugme.IsChecked ?? false);
        GirdiYardimcisi.DugmeyeTikla(dugme);
    }

    private static void YalnizIsaretliDogrula(CokAciliOynaticiPenceresi pencere, ToggleButton beklenen)
    {
        ToggleButton[] dugmeler =
        [
            pencere.Izgara22Dugmesi,
            pencere.Izgara13Dugmesi,
            pencere.Izgara12Dugmesi,
            pencere.OdakDugmesi,
            pencere.TekDugmesi
        ];

        foreach (var dugme in dugmeler)
        {
            if (ReferenceEquals(dugme, beklenen))
            {
                Assert.True(dugme.IsChecked);
            }
            else
            {
                Assert.False(dugme.IsChecked);
            }
        }
    }

    private static List<T> TumAltOgeleriBul<T>(DependencyObject kok) where T : DependencyObject
    {
        var sonuc = new List<T>();
        int sayi = VisualTreeHelper.GetChildrenCount(kok);
        for (int i = 0; i < sayi; i++)
        {
            var cocuk = VisualTreeHelper.GetChild(kok, i);
            if (cocuk is T uygun)
            {
                sonuc.Add(uygun);
            }

            sonuc.AddRange(TumAltOgeleriBul<T>(cocuk));
        }

        return sonuc;
    }

    private static Grid? UstKaroBul(DependencyObject oge, DependencyObject sinir)
    {
        var mevcut = VisualTreeHelper.GetParent(oge);
        while (mevcut != null && !ReferenceEquals(mevcut, sinir))
        {
            if (mevcut is Grid grid)
            {
                return grid;
            }

            mevcut = VisualTreeHelper.GetParent(mevcut);
        }

        return null;
    }
}
