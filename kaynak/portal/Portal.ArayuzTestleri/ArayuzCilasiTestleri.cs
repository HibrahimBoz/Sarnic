using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Portal.Uygulama.Temalar;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class ArayuzCilasiTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void TemaYoneticisi_AcikVeKoyuGecis_FircalariDugmeSimgesiniVeGuncellemeMetniniGunceller()
    {
        oturum.StaCalistir(() =>
        {
            TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            try
            {
                using var ortam = new SahteVeriOrtami();
                ortam.DizinKur();
                using var dizin = ortam.DizinKaynagiOlusturVeYenile();
                using var yanitlayici = new MessageBoxYanitlayici();

                var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

                Assert.Equal(Color.FromRgb(0x0B, 0x1A, 0x24), FircaRengi("ArkaPlanFircasi"));
                Assert.Equal("\uE706", pencere.TemaDugmesi.Content);
                Assert.Equal("Açık temaya geç", pencere.TemaDugmesi.ToolTip);

                // Açık temaya geç: palet ve düğme simgesi anında güncellenmeli
                TemaYoneticisi.Uygula(KokYapilandirma.TemaAcik);
                DispatcherPompa.OlaylariIsle();

                Assert.True(TemaYoneticisi.AcikMi);
                Assert.Equal(Color.FromRgb(0xF7, 0xF4, 0xEC), FircaRengi("ArkaPlanFircasi"));
                Assert.Equal(Color.FromRgb(0xFF, 0xFF, 0xFF), FircaRengi("VurguUzeriMetinFircasi"));
                Assert.Equal("\uE708", pencere.TemaDugmesi.Content);
                Assert.Equal("Koyu temaya geç", pencere.TemaDugmesi.ToolTip);

                // Güncelleme düğmesi açık temada koyu yeşil üzerinde beyaz metin kullanmalı
                pencere.YeniliklerDugmesi.ClearValue(Control.ForegroundProperty);
                pencere.YeniliklerDugmesi.Style = (Style)pencere.FindResource("DurumGuncellemeDugmesi");
                pencere.YeniliklerDugmesi.ApplyTemplate();
                var guncellemeMetin = Assert.IsType<SolidColorBrush>(pencere.YeniliklerDugmesi.Foreground);
                Assert.Equal(Color.FromRgb(0xFF, 0xFF, 0xFF), guncellemeMetin.Color);

                // Koyu temaya geri dön
                TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
                DispatcherPompa.OlaylariIsle();

                Assert.False(TemaYoneticisi.AcikMi);
                Assert.Equal(Color.FromRgb(0x0B, 0x1A, 0x24), FircaRengi("ArkaPlanFircasi"));
                Assert.Equal("\uE706", pencere.TemaDugmesi.Content);
            }
            finally
            {
                TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            }
        });
    }

    [Fact]
    public void IletiPenceresi_YesNoVeYesNoCancel_TurkceDugmelerVeGuvenliKapatmaSonucuDoner()
    {
        oturum.StaCalistir(() =>
        {
            var evetHayir = new IletiPenceresi(
                "İşlem başlatılsın mı?",
                "Onay",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.Yes);
            evetHayir.Show();
            DispatcherPompa.OlaylariIsle();

            var dugmeler = evetHayir.DugmePaneli.Children.OfType<Button>().ToList();
            Assert.Equal(["Evet", "Hayır"], dugmeler.Select(d => d.Content?.ToString() ?? string.Empty).ToArray());
            Assert.Equal(Visibility.Visible, evetHayir.SimgeMetni.Visibility);

            // Doğrudan kapatmak YesNo sorusunda Hayır sayılmalı
            evetHayir.Close();
            Assert.Equal(MessageBoxResult.No, evetHayir.Sonuc);

            // Evet düğmesine tıklayınca Yes dönmeli
            var evetSecilen = new IletiPenceresi(
                "Devam edilsin mi?",
                "Onay",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.Yes);
            evetSecilen.Show();
            DispatcherPompa.OlaylariIsle();

            var evetDugmesi = evetSecilen.DugmePaneli.Children.OfType<Button>().First();
            GirdiYardimcisi.DugmeyeTikla(evetDugmesi);
            Assert.Equal(MessageBoxResult.Yes, evetSecilen.Sonuc);

            // YesNoCancel: üç Türkçe düğme ve kapatmada Cancel
            var uclu = new IletiPenceresi(
                "Seçim yapın",
                "Soru",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question,
                MessageBoxResult.Yes);
            uclu.Show();
            DispatcherPompa.OlaylariIsle();

            var ucluDugmeler = uclu.DugmePaneli.Children.OfType<Button>().ToList();
            Assert.Equal(["Evet", "Hayır", "Vazgeç"], ucluDugmeler.Select(d => d.Content?.ToString() ?? string.Empty).ToArray());
            uclu.Close();
            Assert.Equal(MessageBoxResult.Cancel, uclu.Sonuc);
        });
    }

    [Fact]
    public void IletiPenceresi_BaslikBosken_UrunAdiniKullanir_VeOkEscIleKapanir()
    {
        oturum.StaCalistir(() =>
        {
            var pencere = new IletiPenceresi(
                "Bilgi iletisi",
                string.Empty,
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                MessageBoxResult.None);
            pencere.Show();
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(UrunAdi.Etkin, pencere.Title);

            GirdiYardimcisi.TusaBas(pencere, pencere, Key.Escape);
            DispatcherPompa.OlaylariIsle();

            Assert.False(pencere.IsVisible);
            Assert.Equal(MessageBoxResult.OK, pencere.Sonuc);
        });
    }

    [Fact]
    public void AramaPenceresi_BosDurumKartGizleme_TemizleDugmesiVeEscCalisir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            string dosya = Path.Combine(ortam.KokKlasor, "ornek_belge.txt");
            File.WriteAllText(dosya, "icerik");

            ortam.DizinKur();
            ortam.DosyaEkle(dosya, "ornek_belge.txt", tur: "belge");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();
            using var yanitlayici = new MessageBoxYanitlayici();

            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

            // Başlangıç: karşılama görünür, boş kartlar gizli, kısayol ipucu görünür
            Assert.Equal(Visibility.Visible, pencere.TumuBosDurum.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.TumuDosyalarKarti.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.TumuBelgelerKarti.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.TumuVideolarKarti.Visibility);
            Assert.Equal(Visibility.Visible, pencere.AramaKisayolIpucu.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.AramaTemizleDugmesi.Visibility);

            // Eşleşen sorgu: yalnız dolu kart görünür, temizle düğmesi açılır
            pencere.AramaKutusu.Text = "ornek_belge";
            Assert.Equal(Visibility.Collapsed, pencere.AramaKisayolIpucu.Visibility);
            Assert.Equal(Visibility.Visible, pencere.AramaTemizleDugmesi.Visibility);

            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "ornek_belge" &&
                      pencere.TumuDosyalarKarti.Visibility == Visibility.Visible,
                yanitlayici: yanitlayici,
                hataIletisi: "Eşleşen dosya kartı görünür olmadı.");

            Assert.Equal(Visibility.Collapsed, pencere.TumuBosDurum.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.TumuBelgelerKarti.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.TumuVideolarKarti.Visibility);

            // Sonuçsuz sorgu: dizin hazırlığı bitince kartlar gizlenir ve "sonuç bulunamadı" görünür
            pencere.AramaKutusu.Text = "hic_olmayan_sorgu_xyz";
            DispatcherPompa.Bekle(
                () => pencere.IlerlemeCubugu.Visibility == Visibility.Collapsed &&
                      !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "hic_olmayan_sorgu_xyz" &&
                      pencere.TumuBosDurum.Visibility == Visibility.Visible &&
                      pencere.TumuBosDurumBaslik.Text.Contains("sonuç bulunamadı"),
                yanitlayici: yanitlayici,
                hataIletisi: "Sonuçsuz arama boş durumu görünür olmadı.");

            Assert.Equal(Visibility.Collapsed, pencere.TumuDosyalarKarti.Visibility);
            Assert.Contains("sonuç bulunamadı", pencere.TumuBosDurumBaslik.Text);

            // Esc tuşu ara kutusunu temizler
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Escape);
            Assert.Equal(string.Empty, pencere.AramaKutusu.Text);
            Assert.Equal(Visibility.Visible, pencere.AramaKisayolIpucu.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.AramaTemizleDugmesi.Visibility);

            // Temizle (×) düğmesi de ara kutusunu temizler
            pencere.AramaKutusu.Text = "ornek_belge";
            GirdiYardimcisi.DugmeyeTikla(pencere.AramaTemizleDugmesi);
            Assert.Equal(string.Empty, pencere.AramaKutusu.Text);

            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void Tema_PasifDugmeIpuclari_TumDugmeStillerindeAciktir()
    {
        oturum.StaCalistir(() =>
        {
            var varsayilan = new Button
            {
                Style = (Style)Application.Current.FindResource(typeof(Button))
            };
            Assert.True(ToolTipService.GetShowOnDisabled(varsayilan));

            string[] stilAnahtarlari = ["BirincilDugme", "SimgeDugme", "SimgeliDugme", "VlcDugme", "VlcOynatDugmesi"];
            foreach (string anahtar in stilAnahtarlari)
            {
                var dugme = new Button
                {
                    Style = (Style)Application.Current.FindResource(anahtar)
                };
                Assert.True(
                    ToolTipService.GetShowOnDisabled(dugme),
                    $"{anahtar} stilinde ToolTipService.ShowOnDisabled true olmalıdır.");
            }
        });
    }

    [Fact]
    public void Tema_OdakCercevesi_KlavyeyleGezilenStillerdeTanimli()
    {
        oturum.StaCalistir(() =>
        {
            var odak = (Style)Application.Current.FindResource("OdakCercevesi");
            var satirOdak = (Style)Application.Current.FindResource("SatirOdakCercevesi");

            var varsayilan = new Button { Style = (Style)Application.Current.FindResource(typeof(Button)) };
            Assert.Same(odak, varsayilan.FocusVisualStyle);

            string[] stilAnahtarlari = ["BirincilDugme", "SimgeDugme", "SimgeliDugme", "VlcDugme", "VlcOynatDugmesi"];
            foreach (string anahtar in stilAnahtarlari)
            {
                var dugme = new Button { Style = (Style)Application.Current.FindResource(anahtar) };
                Assert.Same(odak, dugme.FocusVisualStyle);
            }

            var satir = new ListBoxItem { Style = (Style)Application.Current.FindResource(typeof(ListBoxItem)) };
            Assert.Same(satirOdak, satir.FocusVisualStyle);
        });
    }

    [Fact]
    public void DosyaGorunumu_TurSimgesiVeAciklamasi_UzantiyaGoreGelir()
    {
        var pdf = new DosyaGorunumu(new Portal.Cekirdek.Dizin.DosyaSonucu(
            1, @"C:\ornek\rapor.pdf", "rapor.pdf", @"C:\ornek", "pdf", 2048,
            new DateTime(2026, 12, 15, 9, 30, 0), "belge", "tamam", 3, null, null));
        Assert.Equal("\uEA90", pdf.TurSimgesi);
        Assert.Equal("PDF belgesi", pdf.TurAciklamasi);
        Assert.Equal("15.12.2026", pdf.KisaTarih);

        var tablo = new DosyaGorunumu(new Portal.Cekirdek.Dizin.DosyaSonucu(
            2, @"C:\ornek\liste.xlsx", "liste.xlsx", @"C:\ornek", "xlsx", 10,
            DateTime.Now, "belge", "tamam", null, null, null));
        Assert.Equal("XLSX tablosu", tablo.TurAciklamasi);
    }

    [Fact]
    public void AyarlarPenceresi_TemaSecimiEtkinTemayiIzler_YollarVeSurumGorunur()
    {
        oturum.StaCalistir(() =>
        {
            TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            string kok = Path.Combine(Path.GetTempPath(), "SarnicAyarTesti_" + Guid.NewGuid().ToString("N"));
            string dizin = Path.Combine(kok, "_sarnic");
            try
            {
                var pencere = new AyarlarPenceresi(kok, () => dizin, () => Task.FromResult<string?>(null));
                pencere.Show();
                DispatcherPompa.OlaylariIsle();

                Assert.Equal(kok, pencere.KokYoluKutusu.Text);
                Assert.Equal(dizin, pencere.DizinYoluKutusu.Text);
                Assert.StartsWith(UrunAdi.Etkin, pencere.SurumMetni.Text);
                Assert.Contains("sürüm", pencere.SurumMetni.Text);
                Assert.True(pencere.KoyuTemaDugmesi.IsChecked);
                Assert.False(pencere.AcikTemaDugmesi.IsChecked);

                // Tema başka yerden değişse de seçim düğmeleri izlemeli (dosyaya yazmadan dene)
                TemaYoneticisi.Uygula(KokYapilandirma.TemaAcik);
                DispatcherPompa.OlaylariIsle();
                Assert.True(pencere.AcikTemaDugmesi.IsChecked);
                Assert.False(pencere.KoyuTemaDugmesi.IsChecked);

                // Esc pencereyi kapatır
                GirdiYardimcisi.TusaBas(pencere, pencere, Key.Escape);
                DispatcherPompa.OlaylariIsle();
                Assert.False(pencere.IsVisible);
            }
            finally
            {
                TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            }
        });
    }

    private static Color FircaRengi(string anahtar)
    {
        var firca = Assert.IsType<SolidColorBrush>(Application.Current.FindResource(anahtar));
        return firca.Color;
    }

    [Fact]
    public void TurRozeti_IkiPaletteTumGruplarFircali_VeWcagKontrastiYeterli()
    {
        oturum.StaCalistir(() =>
        {
            string[] temalar = [KokYapilandirma.TemaKoyu, KokYapilandirma.TemaAcik];
            try
            {
                foreach (string tema in temalar)
                {
                    TemaYoneticisi.Uygula(tema);
                    DispatcherPompa.OlaylariIsle();

                    foreach (var grup in Enum.GetValues<Portal.Cekirdek.Dizin.DosyaTuruGrubu>())
                    {
                        Color zemin = FircaRengi($"Tur{grup}ZeminFircasi");
                        Color simge = FircaRengi($"Tur{grup}SimgeFircasi");
                        double kontrast = WcagKontrastOrani(zemin, simge);
                        Assert.True(
                            kontrast >= 4.5,
                            $"Tema={tema}, Grup={grup}: kontrast {kontrast:F2} < 4.5 (zemin={zemin}, simge={simge})");
                    }
                }
            }
            finally
            {
                TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            }
        });
    }

    [Fact]
    public void TurRozeti_PdfGrubundaPdfSimgesiVerir()
    {
        oturum.StaCalistir(() =>
        {
            var rozet = new Portal.Uygulama.Kontroller.TurRozeti
            {
                Grup = Portal.Cekirdek.Dizin.DosyaTuruGrubu.Pdf,
            };
            Assert.Equal("\uEA90", rozet.Simge);
            Assert.False(rozet.Focusable);
            Assert.False(rozet.IsTabStop);
        });
    }

    private static double WcagKontrastOrani(Color a, Color b)
    {
        double l1 = BagilParlaklik(a);
        double l2 = BagilParlaklik(b);
        double acik = Math.Max(l1, l2);
        double koyu = Math.Min(l1, l2);
        return (acik + 0.05) / (koyu + 0.05);
    }

    private static double BagilParlaklik(Color c)
    {
        return 0.2126 * DogrusalKanal(c.R)
             + 0.7152 * DogrusalKanal(c.G)
             + 0.0722 * DogrusalKanal(c.B);
    }

    private static double DogrusalKanal(byte bilesen)
    {
        double s = bilesen / 255.0;
        return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
