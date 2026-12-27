using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class AramaPenceresiTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void AramaKutusu_SonucEkrandaykenMetniDegistiripHemenEnter_YeniIlkSonucuAcar()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            string eskiDosya = Path.Combine(ortam.KokKlasor, "eski_sorgu_dosyasi.txt");
            string yeniDosya = Path.Combine(ortam.KokKlasor, "yeni_sorgu_dosyasi.txt");
            File.WriteAllText(eskiDosya, "eski");
            File.WriteAllText(yeniDosya, "yeni");

            ortam.DizinKur();
            ortam.DosyaEkle(eskiDosya, "eski_sorgu_dosyasi.txt", tur: "belge");
            ortam.DosyaEkle(yeniDosya, "yeni_sorgu_dosyasi.txt", tur: "belge");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            using var yanitlayici = new MessageBoxYanitlayici();
            var baslatilanlar = new List<ProcessStartInfo>();
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);

            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

            pencere.AramaKutusu.Text = "eski_sorgu";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "eski_sorgu" &&
                      pencere.TumuDosyalarListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "İlk arama sonucu yüklenmedi.");

            Assert.Equal("eski_sorgu_dosyasi.txt", ((DosyaGorunumu)pencere.TumuDosyalarListesi.Items[0]).Ad);

            // Sonuç ekrandayken metni değiştir ve beklemeden hemen Enter gönder
            pencere.AramaKutusu.Text = "yeni_sorgu";
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Enter);

            DispatcherPompa.Bekle(
                () => baslatilanlar.Count >= 1 &&
                      !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "yeni_sorgu",
                yanitlayici: yanitlayici,
                hataIletisi: "Yeni sorgu sonucu açılmadı.");

            yanitlayici.BeklenmeyenYokDogrula();
            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
            Assert.Single(baslatilanlar);
            Assert.Equal(yeniDosya, baslatilanlar[0].FileName);
        });
    }

    [Fact]
    public void KlasorSonucu_DosyaAc_HataDiyalogsuzExplorerVeKlasorBaslatir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            string hedefKlasor = Path.Combine(ortam.KokKlasor, "HedefDersKlasoru");
            Directory.CreateDirectory(hedefKlasor);

            ortam.DizinKur();
            ortam.DosyaEkle(hedefKlasor, "HedefDersKlasoru", boyut: 0, tur: "klasor", durum: "yok");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            using var yanitlayici = new MessageBoxYanitlayici();
            var baslatilanlar = new List<ProcessStartInfo>();
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);

            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);
            pencere.AnaSekmeler.SelectedItem = pencere.TabDosyalar;

            pencere.AramaKutusu.Text = "HedefDersKlasoru";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && pencere.DosyaListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Klasör arama sonucu listelenmedi.");

            pencere.DosyaListesi.SelectedIndex = 0;
            pencere.DosyaListesi.UpdateLayout();
            var satir = (ListViewItem)pencere.DosyaListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir);

            GirdiYardimcisi.TusaBas(pencere, satir, Key.Enter);

            DispatcherPompa.Bekle(
                () => baslatilanlar.Count >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Klasör sonucu için SurecBaslat çağrılmadı.");

            yanitlayici.BeklenmeyenYokDogrula();
            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
            Assert.Single(baslatilanlar);
            Assert.Equal("explorer.exe", baslatilanlar[0].FileName);
            Assert.True(baslatilanlar[0].UseShellExecute);
            Assert.Equal([hedefKlasor], baslatilanlar[0].ArgumentList.ToArray());
        });
    }

    [Fact]
    public void BelgeListesi_TekTikAcmaz_SatirCiftTikAcar_BosAlanVeKaydirmaCubuguAcmaz()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DizinKur();
            long dosyaId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "kilavuz.txt"), "kilavuz.txt", tur: "belge", sayfaSayisi: 1);
            ortam.SayfaEkle(dosyaId, 1, "Sayfa 1", "Bu sayfada tekil_belge_anahtari terimi yer alır.");
            // Belge araması dosya başına sonuç sayısını sınırlar; kaydırma çubuğu için 30 ayrı belge kurulur.
            for (int i = 1; i <= 30; i++)
            {
                long id = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, $"bolum{i:00}.txt"), $"bolum{i:00}.txt", tur: "belge", sayfaSayisi: 1);
                ortam.SayfaEkle(id, 1, "Sayfa 1", $"Bu bölümde kuantum mekanigi kavramı anlatılır {i}.");
            }

            using var dizin = ortam.DizinKaynagiOlusturVeYenile();
            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);
            pencere.Height = 500;
            pencere.AnaSekmeler.SelectedItem = pencere.TabBelgeler;
            pencere.UpdateLayout();

            // Bölüm A: Tek sonuç varken tek tık, boş alan çift tık ve satır çift tık
            pencere.AramaKutusu.Text = "tekil_belge_anahtari";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && pencere.BelgeListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Tekil belge sonucu yüklenmedi.");

            pencere.BelgeListesi.SelectedIndex = 0;
            pencere.BelgeListesi.UpdateLayout();
            var satir = (ListViewItem)pencere.BelgeListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir);

            var satirHedef = satir.InputHitTest(new Point(satir.ActualWidth / 2.0, satir.ActualHeight / 2.0)) as UIElement ?? satir;

            GirdiYardimcisi.SolTiklaRaiseEvent(satirHedef);
            DispatcherPompa.KisaPompala(80, yanitlayici);
            Assert.Empty(Application.Current!.Windows.OfType<BelgePenceresi>());

            var bosNokta = new Point(pencere.BelgeListesi.ActualWidth / 2.0, pencere.BelgeListesi.ActualHeight - 15.0);
            var bosHedef = pencere.BelgeListesi.InputHitTest(bosNokta) as DependencyObject;
            Assert.NotNull(bosHedef);
            Assert.Null(ItemsControl.ContainerFromElement(pencere.BelgeListesi, bosHedef!));

            GirdiYardimcisi.CiftTiklaRaiseEvent(pencere.BelgeListesi, bosHedef!);
            DispatcherPompa.KisaPompala(80, yanitlayici);
            Assert.Empty(Application.Current.Windows.OfType<BelgePenceresi>());

            GirdiYardimcisi.CiftTiklaRaiseEvent(pencere.BelgeListesi, satirHedef);
            DispatcherPompa.Bekle(
                () => Application.Current.Windows.OfType<BelgePenceresi>().Count() == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "ListViewItem çift tıkla BelgePenceresi açılmadı.");

            foreach (var bp in Application.Current.Windows.OfType<BelgePenceresi>().ToList())
            {
                bp.Close();
            }
            DispatcherPompa.OlaylariIsle();

            // Bölüm B: Çok sonuçta kaydırma çubuğu üzerinde çift tık açmaz
            pencere.AramaKutusu.Text = "kuantum";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) && pencere.BelgeListesi.Items.Count == 30,
                yanitlayici: yanitlayici,
                hataIletisi: "Çoklu belge sonuçları yüklenmedi.");

            pencere.BelgeListesi.SelectedIndex = 0;
            pencere.BelgeListesi.UpdateLayout();

            var kaydirmaCubugu = GirdiYardimcisi.AltOgeBul<ScrollBar>(
                pencere.BelgeListesi,
                sb => sb.Orientation == Orientation.Vertical && sb.Visibility == Visibility.Visible && sb.ActualHeight > 0);
            Assert.NotNull(kaydirmaCubugu);

            DependencyObject cubukHedefi = (DependencyObject?)GirdiYardimcisi.AltOgeBul<Thumb>(kaydirmaCubugu!) ?? kaydirmaCubugu!;
            GirdiYardimcisi.CiftTiklaRaiseEvent(pencere.BelgeListesi, cubukHedefi);
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.Empty(Application.Current.Windows.OfType<BelgePenceresi>());
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void TumuSekmesi_EnterIlkDoluGrubunIlkSonucunuAcar_AsagiOkOdagiOnizlemeyeTasir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DersEkle("kuantum_video", [(1, 0.0, 10.0, "Kuantum fizigi video anlatımı")]);

            ortam.DizinKur();
            // Dosya adında "kuantum" geçmez → TumuDosyalarListesi boş kalır, ilk dolu grup TumuBelgelerListesi olur
            long dosyaId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "ders_notu.txt"), "ders_notu.txt", tur: "belge", sayfaSayisi: 2);
            ortam.SayfaEkle(dosyaId, 1, "Sayfa 1", "Kuantum mekanigi temel ilkeleri.");
            ortam.SayfaEkle(dosyaId, 2, "Sayfa 2", "Kuantum alan kurami özeti.");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);
            Assert.Equal(pencere.TabTumu, pencere.AnaSekmeler.SelectedItem);

            pencere.AramaKutusu.Text = "kuantum";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      pencere.TumuDosyalarListesi.Items.Count == 0 &&
                      pencere.TumuBelgelerListesi.Items.Count == 2 &&
                      pencere.TumuVideolarListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Tümü sekmesi beklenen grup dağılımıyla dolmadı.");

            // Enter → ilk dolu grup (Belgeler) ilk sonucunu açar
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Enter);
            DispatcherPompa.Bekle(
                () => Application.Current!.Windows.OfType<BelgePenceresi>().Count() == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Tümü sekmesinde Enter ilk dolu grubun ilk sonucunu açmadı.");

            Assert.Empty(Application.Current!.Windows.OfType<OynaticiPenceresi>());

            foreach (var bp in Application.Current.Windows.OfType<BelgePenceresi>().ToList())
            {
                bp.Close();
            }
            DispatcherPompa.OlaylariIsle();

            // ↓ → odağı ilk dolu önizleme grubunun ilk satırına taşır
            pencere.TumuBelgelerListesi.SelectedIndex = -1;
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Down);

            Assert.Equal(0, pencere.TumuBelgelerListesi.SelectedIndex);
            Assert.True(pencere.TumuBelgelerListesi.IsKeyboardFocusWithin);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void HataVarSonucta_EnterOtomatikAcmaz()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DersEkle("deney_dersi", [(1, 0.0, 10.0, "Deney sonucu burada anlatılıyor")]);

            ortam.DizinKur();
            ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "deney.pdf"), "deney.pdf", tur: "belge");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            // Arama sırasında dizin motorunun SQLite hatası fırlatıp BirlesikArama.HataVar = true döndürmesi için etkin kopyayı boz
            File.WriteAllText(dizin.EtkinDosya!, "bozuk veritabani icerigi");

            using var yanitlayici = new MessageBoxYanitlayici();
            var baslatilanlar = new List<ProcessStartInfo>();
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);

            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

            pencere.AramaKutusu.Text = "deney";
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Enter);

            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "deney",
                yanitlayici: yanitlayici,
                hataIletisi: "HataVar araması tamamlanmadı.");

            Assert.True(SahteVeriOrtami.SonAramaHataVarMi(pencere));
            Assert.Equal(1, pencere.TumuVideolarListesi.Items.Count);
            Assert.Contains("Aramanın bir bölümü başarısız oldu", pencere.DurumBilgisi.Text);
            Assert.Empty(Application.Current!.Windows.OfType<OynaticiPenceresi>());
            Assert.Empty(Application.Current.Windows.OfType<BelgePenceresi>());
            Assert.Empty(baslatilanlar);

            // Sonuçlar ekrandayken ve HataVar=true iken tekrar Enter basıldığında da otomatik açmaz
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.Enter);
            DispatcherPompa.KisaPompala(120, yanitlayici);

            Assert.Empty(Application.Current.Windows.OfType<OynaticiPenceresi>());
            Assert.Empty(Application.Current.Windows.OfType<BelgePenceresi>());
            Assert.Empty(baslatilanlar);
            yanitlayici.BeklenmeyenYokDogrula();
            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
        });
    }

    [Fact]
    public void OnizlemeBolmesi_SonucYokkenGizli_AramaSonrasiGorunur_VideolarSekmesindeGizlenir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DizinKur();
            long dosyaId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "rapor.txt"), "rapor.txt", tur: "belge", sayfaSayisi: 1);
            ortam.SayfaEkle(dosyaId, 1, "Sayfa 1", "Bu raporda onizleme_gorunurluk_terimi yer alır.");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

            Assert.Equal(Visibility.Collapsed, pencere.Onizleme.Visibility);
            Assert.Equal(0, pencere.OnizlemeKolonu.Width.Value);
            Assert.Equal(0, pencere.OnizlemeKolonu.MinWidth);

            pencere.AramaKutusu.Text = "onizleme_gorunurluk_terimi";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "onizleme_gorunurluk_terimi" &&
                      pencere.TumuBelgelerListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Önizleme görünürlük testi için arama sonucu yüklenmedi.");

            Assert.Equal(Visibility.Visible, pencere.Onizleme.Visibility);
            Assert.True(pencere.OnizlemeKolonu.Width.Value >= 260);
            Assert.Equal(260, pencere.OnizlemeKolonu.MinWidth);

            pencere.AnaSekmeler.SelectedItem = pencere.TabVideolar;
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(Visibility.Collapsed, pencere.Onizleme.Visibility);
            Assert.Equal(0, pencere.OnizlemeKolonu.Width.Value);
            Assert.Equal(0, pencere.OnizlemeKolonu.MinWidth);

            pencere.AnaSekmeler.SelectedItem = pencere.TabTumu;
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(Visibility.Visible, pencere.Onizleme.Visibility);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void OnizlemeBolmesi_TumuBelgeSecimiOgeVeBasligiGosterir_YeniAramaTemizler()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            ortam.DizinKur();
            long ilkId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "ilk_rapor.txt"), "ilk_rapor.txt", tur: "belge", sayfaSayisi: 1);
            ortam.SayfaEkle(ilkId, 1, "Sayfa 1", "İlk belgede alfa_onizleme_terimi geçer.");
            long ikinciId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "ikinci_rapor.txt"), "ikinci_rapor.txt", tur: "belge", sayfaSayisi: 1);
            ortam.SayfaEkle(ikinciId, 1, "Sayfa 1", "İkinci belgede beta_onizleme_terimi geçer.");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);

            pencere.AramaKutusu.Text = "alfa_onizleme_terimi";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "alfa_onizleme_terimi" &&
                      pencere.TumuBelgelerListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "İlk belge sonucu yüklenmedi.");

            pencere.TumuBelgelerListesi.SelectedIndex = 0;
            DispatcherPompa.OlaylariIsle();

            var beklenen = Assert.IsType<BelgeSonucGorunumu>(pencere.TumuBelgelerListesi.Items[0]);
            Assert.Same(beklenen, pencere.Onizleme.Oge);
            Assert.Equal("ilk_rapor.txt", pencere.Onizleme.BaslikMetni.Text);

            pencere.AramaKutusu.Text = "beta_onizleme_terimi";
            DispatcherPompa.Bekle(
                () => !SahteVeriOrtami.AramaSuruyorMu(pencere) &&
                      SahteVeriOrtami.SonAramaSorgusu(pencere) == "beta_onizleme_terimi" &&
                      pencere.TumuBelgelerListesi.Items.Count == 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Yeni arama sonucu yüklenmedi.");

            Assert.Null(pencere.Onizleme.Oge);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }
}
