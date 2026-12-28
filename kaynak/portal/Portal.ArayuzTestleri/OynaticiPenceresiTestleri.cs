using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Portal.Uygulama.Temalar;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class OynaticiPenceresiTestleri(WpfOturumuFixture oturum)
{
    [Fact]
    public void TranskriptListesiOdaktayken_AsagiOkSecimiIlerletir_SesDegismez()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("ses_testi", [
                (1, 0.0, 5.0, "Birinci segment"),
                (2, 5.0, 10.0, "İkinci segment"),
                (3, 10.0, 15.0, "Üçüncü segment")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            oynatici.TranskriptListesi.SelectedIndex = 0;
            oynatici.UpdateLayout();
            var satir0 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir0);

            int oncekiSes = oynatici.Oynatici.SesSeviyesi;
            double oncekiKaydiracSesi = oynatici.Kontrol.SesKaydiraci.Value;

            GirdiYardimcisi.TusaBas(oynatici, satir0, Key.Down);

            Assert.Equal(1, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(oncekiSes, oynatici.Oynatici.SesSeviyesi);
            Assert.Equal(oncekiKaydiracSesi, oynatici.Kontrol.SesKaydiraci.Value);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void KaydirmaCubuguUzerinde_MouseLeftButtonUpAtlamaz_KonumGostergesiDegismez()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var segmentler = Enumerable.Range(1, 30)
                .Select(i => (i, (i - 1) * 2.0, i * 2.0, $"Segment satırı {i}"))
                .ToList();
            var kayit = ortam.DersEkle("kaydirma_testi", segmentler);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                Height = 500,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            oynatici.TranskriptListesi.SelectedIndex = 0;
            oynatici.UpdateLayout();

            // Zaman göstergesini seçili segmentin başlangıcından (0.0 sn) farklı bir değere (1.0 sn) ayarla
            oynatici.Kontrol.ZamanBilgisiniGuncelle(1.0, 1.0);
            Assert.Equal(1.0, oynatici.Kontrol.AramaZamani);
            Assert.Equal("00:01", oynatici.Kontrol.GecenSure.Text);

            var kaydirmaCubugu = GirdiYardimcisi.AltOgeBul<ScrollBar>(
                oynatici.TranskriptListesi,
                sb => sb.Orientation == Orientation.Vertical && sb.Visibility == Visibility.Visible && sb.ActualHeight > 0);
            Assert.NotNull(kaydirmaCubugu);

            var cubukHedefi = (UIElement?)GirdiYardimcisi.AltOgeBul<Thumb>(kaydirmaCubugu!) ?? kaydirmaCubugu!;
            GirdiYardimcisi.FareBirakRaiseEvent(cubukHedefi);
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.Equal(1.0, oynatici.Kontrol.AramaZamani);
            Assert.Equal("00:01", oynatici.Kontrol.GecenSure.Text);

            // Kontrol doğrulaması: gerçek satır öğesi üzerinde tam tıklama 0.0 sn'ye atlar
            var satir0 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir0);
            GirdiYardimcisi.SolTiklaRaiseEvent(satir0);

            Assert.Equal(0.0, oynatici.Kontrol.AramaZamani);
            Assert.Equal("00:00", oynatici.Kontrol.GecenSure.Text);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void TaslakVarkenBaskaSatiraGercekFareTiklamasi_IptalAtKaydetDavranisiniUygular()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("gercek_tiklama_testi", [
                (1, 0.0, 5.0, "Birinci metin"),
                (2, 5.0, 10.0, "İkinci metin"),
                (3, 10.0, 15.0, "Üçüncü metin")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(oynatici);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenleDugmesi);
            oynatici.UpdateLayout();

            Assert.Equal(Visibility.Visible, oynatici.DuzenlemeKontrolu.Visibility);
            Assert.Equal(0, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(1, oynatici.DuzenlemeKontrolu.SeciliSegment?.No);

            // 1. İptal → tek diyalog, seçim ve taslak korunur
            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Taslak metin iptal";
            Assert.True(oynatici.TaslakVarMi);

            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            var satir1 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(1);
            GirdiYardimcisi.GercekSolTikla(oynatici, satir1);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !SahteVeriOrtami.GecisOnayiSoruluyorMu(oynatici),
                yanitlayici: yanitlayici,
                hataIletisi: "İptal geçiş onayı tamamlanmadı.");

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            Assert.Equal(0, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(1, oynatici.DuzenlemeKontrolu.SeciliSegment?.No);
            Assert.True(oynatici.TaslakVarMi);
            Assert.Equal("Taslak metin iptal", oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text);

            // 2. At (Hayır) → tek diyalog, yeni satıra geçer, dosya yazılmaz
            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdNo);
            satir1 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(1);
            GirdiYardimcisi.GercekSolTikla(oynatici, satir1);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 2 && !SahteVeriOrtami.GecisOnayiSoruluyorMu(oynatici),
                yanitlayici: yanitlayici,
                hataIletisi: "At geçiş onayı tamamlanmadı.");

            Assert.Equal(2, yanitlayici.AcilanDiyalogSayisi);
            Assert.Equal(1, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(2, oynatici.DuzenlemeKontrolu.SeciliSegment?.No);
            Assert.False(oynatici.TaslakVarMi);

            string duzKlasor = oynatici.DuzenlemeKontrolu.DuzeltmelerKlasoruBul();
            Assert.False(Directory.Exists(duzKlasor) && Directory.GetFiles(duzKlasor, "*.json").Length > 0);

            // 3. Kaydet (Evet) → tek diyalog, düzeltme dosyası yazılır, yeni satıra geçer
            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Kaydedilen kalıcı metin";
            Assert.True(oynatici.TaslakVarMi);

            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdYes);
            var satir2 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(2);
            GirdiYardimcisi.GercekSolTikla(oynatici, satir2);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 3 && !SahteVeriOrtami.GecisOnayiSoruluyorMu(oynatici),
                yanitlayici: yanitlayici,
                hataIletisi: "Kaydet geçiş onayı tamamlanmadı.");

            Assert.Equal(3, yanitlayici.AcilanDiyalogSayisi);
            Assert.Equal(2, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(3, oynatici.DuzenlemeKontrolu.SeciliSegment?.No);
            Assert.False(oynatici.TaslakVarMi);

            Assert.True(Directory.Exists(duzKlasor));
            Assert.Single(Directory.GetFiles(duzKlasor, "*.json"));
            var guncelSatir2 = (TranskriptSatirGorunumu)oynatici.TranskriptListesi.Items[1];
            Assert.Equal("Kaydedilen kalıcı metin", guncelSatir2.Metin);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void TaslakVarkenKlavyeAsagiOk_TekDiyalogAcar()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("klavye_taslak_testi", [
                (1, 0.0, 5.0, "Birinci metin"),
                (2, 5.0, 10.0, "İkinci metin"),
                (3, 10.0, 15.0, "Üçüncü metin")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(oynatici);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenleDugmesi);
            oynatici.UpdateLayout();

            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Klavye taslağı";
            Assert.True(oynatici.TaslakVarMi);

            var satir0 = (ListBoxItem)oynatici.TranskriptListesi.ItemContainerGenerator.ContainerFromIndex(0);
            Assert.NotNull(satir0);

            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            GirdiYardimcisi.TusaBas(oynatici, satir0, Key.Down);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !SahteVeriOrtami.GecisOnayiSoruluyorMu(oynatici),
                yanitlayici: yanitlayici,
                hataIletisi: "Klavye ile geçiş onayı tamamlanmadı.");
            DispatcherPompa.KisaPompala(120, yanitlayici);

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            Assert.Equal(0, oynatici.TranskriptListesi.SelectedIndex);
            Assert.Equal(1, oynatici.DuzenlemeKontrolu.SeciliSegment?.No);
            Assert.True(oynatici.TaslakVarMi);
            Assert.Equal("Klavye taslağı", oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void TaslakVarkenKapatma_OynaticiIptalAtVeAnaPencereIptalDavranisi()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("kapatma_testi", [
                (1, 0.0, 5.0, "Birinci metin"),
                (2, 5.0, 10.0, "İkinci metin")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var anaPencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);

            bool anaKapandi = false;
            anaPencere.Closed += (_, _) => anaKapandi = true;

            var oynatici = new OynaticiPenceresi(kayit)
            {
                Owner = anaPencere,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            bool oynaticiKapandi = false;
            oynatici.Closed += (_, _) => oynaticiKapandi = true;

            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(oynatici);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenleDugmesi);
            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Kapatılmaması gereken taslak";
            Assert.True(oynatici.TaslakVarMi);

            // 1. Oynatıcı kapat → İptal → pencere açık ve taslak duruyor
            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            oynatici.Close();
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            Assert.False(oynaticiKapandi);
            Assert.True(oynatici.IsVisible);
            Assert.True(oynatici.TaslakVarMi);
            Assert.Equal("Kapatılmaması gereken taslak", oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text);

            // 2. Ana pencere kapat → İptal → ana pencere ve oynatıcı açık kalır
            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            anaPencere.Close();
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(2, yanitlayici.AcilanDiyalogSayisi);
            Assert.False(anaKapandi);
            Assert.True(anaPencere.IsVisible);
            Assert.False(oynaticiKapandi);
            Assert.True(oynatici.TaslakVarMi);

            // 3. Oynatıcı kapat → At (Hayır) → oynatıcı kapanır
            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdNo);
            oynatici.Close();
            DispatcherPompa.OlaylariIsle();

            Assert.Equal(3, yanitlayici.AcilanDiyalogSayisi);
            Assert.True(oynaticiKapandi);

            // Artık taslak yok, ana pencere diyalogsuz kapanır
            anaPencere.Close();
            DispatcherPompa.OlaylariIsle();
            Assert.True(anaKapandi);
            Assert.Equal(3, yanitlayici.AcilanDiyalogSayisi);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void TaslakVarkenGeriAl_HayirSecilirseTaslakDurur()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("geri_al_testi", [
                (1, 0.0, 5.0, "Ham metin"),
                (2, 5.0, 10.0, "İkinci metin")
            ]);

            string duzKlasor = Path.Combine(kayit.KlasorYolu, $"{kayit.Ad}.duzeltmeler");
            var depo = new DuzeltmeDeposu(duzKlasor);
            var oncekiDuzeltme = Duzeltme.DuzenlemeOlustur(
                kayit.Ad,
                1,
                "Ham metin",
                "Önceki kayıtlı düzeltme",
                0.0,
                "ozet_test");
            depo.Yaz(duzKlasor, oncekiDuzeltme);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(oynatici);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenleDugmesi);
            oynatici.UpdateLayout();

            Assert.True(oynatici.DuzenlemeKontrolu.GeriAlDugmesi.IsEnabled);

            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Korunacak taslak metni";
            Assert.True(oynatici.TaslakVarMi);

            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdNo);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenlemeKontrolu.GeriAlDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Geri Al taslak uyarısı açılmadı.");
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            Assert.True(oynatici.TaslakVarMi);
            Assert.Equal("Korunacak taslak metni", oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text);
            Assert.Single(Directory.GetFiles(duzKlasor, "*.json"));
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void KontrolCubugu_HicbirGenislikteTasmaz()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("kontrol_genislik_testi", [
                (1, 0.0, 5.0, "Birinci segment"),
                (2, 5.0, 10.0, "İkinci segment")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Width = 1400
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            var kontrol = oynatici.Kontrol;
            kontrol.HorizontalAlignment = HorizontalAlignment.Left;

            FrameworkElement[] dugmeler =
            [
                kontrol.OynatDuraklatDugmesi,
                kontrol.DurDugmesi,
                kontrol.GeriDugmesi,
                kontrol.IleriDugmesi,
                kontrol.SonrakiKareDugmesi,
                kontrol.SesDugmesi,
                kontrol.SesKaydiraci,
                kontrol.SesParcasiDugmesi,
                kontrol.AltyaziDugmesi,
                kontrol.EnBoyDugmesi,
                kontrol.HizDugmesi,
                kontrol.DonguDugmesi,
                kontrol.ABDugmesi,
                kontrol.AnlikGoruntuDugmesi,
                kontrol.DigerDugmesi,
                kontrol.TamEkranDugmesi
            ];

            double[] genislikler = [390, 479, 480, 600, 689, 690, 800];
            foreach (double genislik in genislikler)
            {
                kontrol.Width = genislik;
                oynatici.UpdateLayout();
                DispatcherPompa.OlaylariIsle();
                oynatici.UpdateLayout();

                if (genislik < 690)
                {
                    Assert.Equal(Visibility.Visible, kontrol.DigerDugmesi.Visibility);
                }
                else
                {
                    Assert.Equal(Visibility.Collapsed, kontrol.DigerDugmesi.Visibility);
                }

                var gorunurler = new List<(string Ad, Rect Dikdortgen)>();
                foreach (FrameworkElement oge in dugmeler)
                {
                    if (oge.Visibility != Visibility.Visible)
                    {
                        continue;
                    }

                    Rect dikdortgen = oge.TransformToAncestor(kontrol)
                        .TransformBounds(new Rect(new Point(0, 0), oge.RenderSize));
                    Assert.True(
                        dikdortgen.Left >= 0 && dikdortgen.Right <= kontrol.ActualWidth,
                        $"Genişlik={genislik}: {oge.Name} taştı ({dikdortgen.Left:0.0}..{dikdortgen.Right:0.0}, ActualWidth={kontrol.ActualWidth:0.0}).");
                    gorunurler.Add((oge.Name, dikdortgen));
                }

                Assert.NotEmpty(gorunurler);
                gorunurler.Sort((a, b) => a.Dikdortgen.Left.CompareTo(b.Dikdortgen.Left));

                for (int i = 1; i < gorunurler.Count; i++)
                {
                    var onceki = gorunurler[i - 1];
                    var sonraki = gorunurler[i];
                    Assert.True(
                        onceki.Dikdortgen.Right <= sonraki.Dikdortgen.Left + 0.5,
                        $"Genişlik={genislik}: {onceki.Ad} (Right={onceki.Dikdortgen.Right:0.0}) ile {sonraki.Ad} (Left={sonraki.Dikdortgen.Left:0.0}) çakıştı.");
                }

                double enKucukMerkezY = gorunurler.Min(x => x.Dikdortgen.Top + (x.Dikdortgen.Height / 2.0));
                double enBuyukMerkezY = gorunurler.Max(x => x.Dikdortgen.Top + (x.Dikdortgen.Height / 2.0));
                Assert.True(
                    enBuyukMerkezY - enKucukMerkezY < 3.0,
                    $"Genişlik={genislik}: Dikey merkez farkı {enBuyukMerkezY - enKucukMerkezY:0.00} px (>= 3 px).");
            }

            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void TamEkran_TranskriptiGizler_CikistaDuzeniGeriYukler()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("tam_ekran_testi", [
                (1, 0.0, 5.0, "Birinci segment"),
                (2, 5.0, 10.0, "İkinci segment"),
                (3, 10.0, 15.0, "Üçüncü segment")
            ]);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            oynatici.Show();
            DispatcherPompa.Bekle(() => oynatici.IsLoaded, yanitlayici: yanitlayici);

            oynatici.TranskriptListesi.SelectedIndex = 1;
            oynatici.TranskriptSutunu.Width = new GridLength(420);
            oynatici.UpdateLayout();
            DispatcherPompa.OlaylariIsle();

            GirdiYardimcisi.TusaBas(oynatici, oynatici.TranskriptAramaKutusu, Key.F11);
            oynatici.UpdateLayout();
            DispatcherPompa.OlaylariIsle();
            oynatici.UpdateLayout();

            Assert.True(PencereYerlesimi.GetTamEkran(oynatici));
            Assert.Equal(Visibility.Collapsed, oynatici.TranskriptPaneli.Visibility);
            Assert.Equal(0.0, oynatici.TranskriptSutunu.ActualWidth);
            Assert.Equal(new Thickness(0), oynatici.AnaIzgara.Margin);

            GirdiYardimcisi.TusaBas(oynatici, oynatici, Key.Escape);
            oynatici.UpdateLayout();
            DispatcherPompa.OlaylariIsle();
            oynatici.UpdateLayout();

            Assert.False(PencereYerlesimi.GetTamEkran(oynatici));
            Assert.Equal(Visibility.Visible, oynatici.TranskriptPaneli.Visibility);
            Assert.Equal(new GridLength(420), oynatici.TranskriptSutunu.Width);
            Assert.Equal(new Thickness(12), oynatici.AnaIzgara.Margin);
            Assert.Equal(1, oynatici.TranskriptListesi.SelectedIndex);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void ShowOncesiVideoBaslatmaBekler_ShowSonrasiHwndHazirOluncaBaslar()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            var temelKayit = ortam.DersEkle("tekli_hwnd_test", [
                (1, 0.0, 5.0, "Birinci segment")
            ]);

            string videoYolu = Path.Combine(temelKayit.KlasorYolu, $"{temelKayit.Ad}.mp4");
            File.WriteAllBytes(videoYolu, new byte[64]);
            var kayit = new DersKaydi(temelKayit.Ad, temelKayit.KlasorYolu, temelKayit.JsonYolu, videoYolu);

            using var yanitlayici = new MessageBoxYanitlayici();
            var oynatici = new OynaticiPenceresi(kayit)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };

            var bekliyorAlani = typeof(OynaticiPenceresi)
                .GetField("_videoBaslatmaBekliyor", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var mediaPlayer = (LibVLCSharp.Shared.MediaPlayer)oynatici.Oynatici
                .GetType()
                .GetProperty("MediaPlayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .GetValue(oynatici.Oynatici)!;

            try
            {
                Assert.True((bool)bekliyorAlani.GetValue(oynatici)!);

                oynatici.Show();
                DispatcherPompa.Bekle(
                    () => oynatici.IsLoaded &&
                          !(bool)bekliyorAlani.GetValue(oynatici)! &&
                          mediaPlayer.Hwnd != IntPtr.Zero,
                    yanitlayici: yanitlayici,
                    hataIletisi: "Tekli oynatıcıda Hwnd hazırlandıktan sonra video başlatılmadı.");

                Assert.False((bool)bekliyorAlani.GetValue(oynatici)!);
                Assert.NotEqual(IntPtr.Zero, mediaPlayer.Hwnd);
            }
            finally
            {
                oynatici.Close();
            }
        });
    }
}
