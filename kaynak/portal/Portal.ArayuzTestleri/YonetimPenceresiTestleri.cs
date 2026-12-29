using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Cekirdek.Yonetim;
using Portal.Servis;
using Portal.Uygulama;
using Portal.Uygulama.Temalar;
using Xunit;

namespace Portal.ArayuzTestleri;

/// <summary>Atölye Yönetimi penceresi, gerçek servis parçalarıyla paylaşım klasörü üzerinden konuşur.</summary>
[Collection("WPF")]
public sealed class YonetimPenceresiTestleri(WpfOturumuFixture oturum)
{
    private sealed class CmdPlani : ISurecPlani
    {
        public ProcessStartInfo Olustur(IsKaydi kayit)
        {
            var b = new ProcessStartInfo("cmd.exe");
            b.ArgumentList.Add("/c");
            b.ArgumentList.Add(kayit.Tur == IsSabitleri.TurKontrol ? "echo [TAMAM] ffmpeg&echo SONUC: GECTI" : "echo isleniyor " + kayit.Id);
            return b;
        }
    }

    /// <summary>Kuyruk, işçi, çekirdek ve paylaşım kanalı; ağ kapısı açılmaz.</summary>
    private sealed class SahteAtolye : IDisposable
    {
        private readonly CancellationTokenSource _durdur = new();
        private readonly List<Task> _gorevler = [];
        public string Depo { get; }
        public IsKuyrugu Kuyruk { get; }
        private readonly IsIscisi _isci;

        public SahteAtolye(string kok)
        {
            Depo = Path.Combine(kok, "depo");
            string yonetim = Path.Combine(Depo, YonetimDosyalari.KlasorAdi);
            Kuyruk = new IsKuyrugu(Path.Combine(kok, "is", "kuyruk.db"));
            _isci = new IsIscisi(Kuyruk, new CmdPlani(), Path.Combine(kok, "is", "gunluk"), TimeSpan.FromMilliseconds(50));
            var cekirdek = new YonetimCekirdegi(Kuyruk, _isci, null, Path.Combine(kok, "is", "denetim.log"), kok);
            YonetimDosyalari.AtomikYaz(Path.Combine(yonetim, YonetimDosyalari.ServisDosyasi), Path.Combine(yonetim, "gecici"),
                new ServisBilgisi(), uzerineYaz: true);
            var kanal = new DosyaKanali(cekirdek, yonetim, TimeSpan.FromMilliseconds(100));
            _gorevler.Add(Task.Run(() => kanal.CalistirAsync(_durdur.Token)));
        }

        public void IsciyiBaslat() => _gorevler.Add(Task.Run(() => _isci.CalistirAsync(_durdur.Token)));

        public void Dispose()
        {
            _durdur.Cancel();
            Task.WaitAll([.. _gorevler], TimeSpan.FromSeconds(10));
        }
    }

    private static YonetimPenceresi Ac(string depo, MessageBoxYanitlayici yanitlayici)
    {
        var pencere = new YonetimPenceresi(depo);
        pencere.Show();
        DispatcherPompa.Bekle(() => pencere.DurumMetni.Text.StartsWith("Atölye hazır", StringComparison.Ordinal),
            yanitlayici: yanitlayici, hataIletisi: "Pencere Atölye durumunu göstermedi.");
        return pencere;
    }

    private static void Ekle(YonetimPenceresi pencere, MessageBoxYanitlayici yanitlayici)
    {
        GirdiYardimcisi.DugmeyeTikla(pencere.EkleDugmesi);
        DispatcherPompa.Bekle(() => pencere.EkleDugmesi.IsEnabled, 20000, yanitlayici, "İş ekleme bitmedi.");
    }

    /// <summary>SARNIC_GORUNTU_KLASORU verilirse pencere resmi oraya yazılır; verilmezse yalnız çizim denenir.</summary>
    private static void Goruntule(Window pencere, string ad)
    {
        pencere.UpdateLayout();
        DispatcherPompa.OlaylariIsle();
        var resim = new RenderTargetBitmap((int)pencere.ActualWidth, (int)pencere.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        resim.Render(pencere);
        string? klasor = Environment.GetEnvironmentVariable("SARNIC_GORUNTU_KLASORU");
        if (string.IsNullOrEmpty(klasor))
        {
            return;
        }
        Directory.CreateDirectory(klasor);
        var kodlayici = new PngBitmapEncoder();
        kodlayici.Frames.Add(BitmapFrame.Create(resim));
        using var fs = File.Create(Path.Combine(klasor, ad + ".png"));
        kodlayici.Save(fs);
    }

    [Fact]
    public void CokluDosyaSecenekliIsDuzenliDizinlemeVeTest_PenceredenEklenirVeCiktisiGorulur()
    {
        oturum.StaCalistir(() =>
        {
            TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            using var ortam = new SahteVeriOrtami();
            using var atolye = new SahteAtolye(ortam.KokKlasor);
            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = Ac(atolye.Depo, yanitlayici);

            Assert.Equal(new[] { "Video işle", "Belge işle", "Dizinle", "Çok kameralı ders", "Atölye testi" },
                pencere.TurKutusu.Items.Cast<object>().Select(t => t.ToString()));
            Assert.Equal(Visibility.Visible, pencere.VideoSecenekleri.Visibility);
            Assert.DoesNotContain("eski sürüm", pencere.DurumMetni.Text);

            // İki video, ağır ses seçili: iki ayrı iş
            pencere.YolKutusu.Text = @"\\sunucu\Arsiv\ders1.mp4 | \\sunucu\Arsiv\ders2.mp4";
            pencere.AgirSesKutusu.IsChecked = true;
            Ekle(pencere, yanitlayici);
            Assert.Equal("2 iş sıraya girdi.", pencere.SonucMetni.Text);
            Assert.Equal(string.Empty, pencere.YolKutusu.Text);
            var isler = atolye.Kuyruk.SonIsler();
            Assert.Equal(new[] { @"\\sunucu\Arsiv\ders2.mp4", @"\\sunucu\Arsiv\ders1.mp4" }, isler.Select(i => i.Yol));
            Assert.All(isler, i => Assert.True(i.AgirSes && !i.Goruntu));

            // Atölye bu bilgisayarda: yerel disk kabul edilir
            pencere.YolKutusu.Text = @"C:\Kayitlar\yerel.mp4";
            Ekle(pencere, yanitlayici);
            Assert.Equal(@"C:\Kayitlar\yerel.mp4", atolye.Kuyruk.SonIsler()[0].Yol);

            // Çok kameralı ders: yalnız klasör
            pencere.TurKutusu.SelectedIndex = 3;
            DispatcherPompa.OlaylariIsle();
            Assert.False(pencere.YolDosyaDugmesi.IsEnabled);
            Assert.False(pencere.CikisKutusu.IsEnabled);
            Assert.True(pencere.YolKlasorDugmesi.IsEnabled);
            pencere.YolKutusu.Text = @"\\sunucu\Arsiv\Ders 12";
            Ekle(pencere, yanitlayici);
            Assert.Equal(IsSabitleri.TurGrup, atolye.Kuyruk.SonIsler()[0].Tur);

            // Düzenli dizinleme
            pencere.TurKutusu.SelectedIndex = 2;
            DispatcherPompa.OlaylariIsle();
            Assert.Equal(Visibility.Visible, pencere.YinelemeSecenekleri.Visibility);
            Assert.Equal(new[] { "Bir kez", "Saatte bir", "6 saatte bir", "Günde bir" },
                pencere.YinelemeKutusu.Items.Cast<object>().Select(t => t.ToString()));
            pencere.YinelemeKutusu.SelectedIndex = 2;
            pencere.YolKutusu.Text = @"\\sunucu\Arsiv";
            Ekle(pencere, yanitlayici);
            Assert.Equal(360, Assert.Single(atolye.Kuyruk.Duzenliler()).AralikDk);
            DispatcherPompa.Bekle(() => pencere.DuzenliPaneli.Visibility == Visibility.Visible, yanitlayici: yanitlayici,
                hataIletisi: "Düzenli dizinleme listede görünmedi.");
            Goruntule(pencere, "1_dizinle");

            // Test işi ve çıktısı
            pencere.TurKutusu.SelectedIndex = 4;
            DispatcherPompa.OlaylariIsle();
            Assert.False(pencere.YolKutusu.IsEnabled);
            Assert.False(pencere.YolKlasorDugmesi.IsEnabled);
            Ekle(pencere, yanitlayici);
            atolye.IsciyiBaslat();
            DispatcherPompa.Bekle(() => atolye.Kuyruk.SonIsler().All(i => i.Durum == IsSabitleri.Bitti), 30000, yanitlayici, "İşler bitmedi.");
            pencere.CiktiDugmesi.IsChecked = true;
            GirdiYardimcisi.DugmeyeTikla(pencere.CiktiDugmesi);
            pencere.IsTablosu.SelectedIndex = 0;
            DispatcherPompa.Bekle(() => pencere.CiktiKutusu.Text.Contains("SONUC: GECTI", StringComparison.Ordinal), 20000, yanitlayici,
                "Test çıktısı pencerede görünmedi.");
            Goruntule(pencere, "2_test_ciktisi");

            // Sonuç klasörü: yalnız var olan klasör açılır
            var acilanlar = new List<ProcessStartInfo>();
            AramaPenceresi.SurecBaslat = acilanlar.Add;
            Assert.False(pencere.KlasorAcDugmesi.IsEnabled);
            long yerelId = atolye.Kuyruk.SonIsler().Single(i => i.Yol.EndsWith("yerel.mp4", StringComparison.Ordinal)).Id;
            DispatcherPompa.Bekle(() =>
            {
                pencere.IsTablosu.SelectedItem = pencere.IsTablosu.Items.Cast<object>().First(s => s.ToString()!.Contains($"Id = {yerelId},", StringComparison.Ordinal));
                return pencere.KlasorAcDugmesi.IsEnabled;
            }, yanitlayici: yanitlayici);
            GirdiYardimcisi.DugmeyeTikla(pencere.KlasorAcDugmesi);
            DispatcherPompa.Bekle(() => pencere.SonucMetni.Text.StartsWith("Klasör bulunamadı", StringComparison.Ordinal), yanitlayici: yanitlayici);
            Assert.Empty(acilanlar);

            // En küçük pencerede bütün paneller açıkken alttaki düğmeler görünür kalmalı
            pencere.TurKutusu.SelectedIndex = 0;
            pencere.Width = pencere.MinWidth;
            pencere.Height = pencere.MinHeight;
            DispatcherPompa.OlaylariIsle();
            Assert.Equal(Visibility.Visible, pencere.CiktiPaneli.Visibility);
            Assert.Equal(Visibility.Visible, pencere.DuzenliPaneli.Visibility);
            Assert.True(pencere.TemizleDugmesi.TranslatePoint(new Point(0, pencere.TemizleDugmesi.ActualHeight), pencere).Y <= pencere.ActualHeight,
                "Alt düğmeler pencerenin dışında kaldı.");
            Goruntule(pencere, "3_en_kucuk");

            // Düzenli dizinlemeyi kaldır
            var kaldir = GirdiYardimcisi.AltOgeBul<Button>(pencere.DuzenliListesi);
            Assert.NotNull(kaldir);
            GirdiYardimcisi.DugmeyeTikla(kaldir!);
            DispatcherPompa.Bekle(() => pencere.DuzenliPaneli.Visibility == Visibility.Collapsed, 10000, yanitlayici, "Düzenli dizinleme kalkmadı.");
            Assert.Empty(atolye.Kuyruk.Duzenliler());

            TemaYoneticisi.Uygula(KokYapilandirma.TemaAcik);
            DispatcherPompa.OlaylariIsle();
            Goruntule(pencere, "5_acik_tema");
            TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void EskiServis_YeniSeceneklerGizliKalirVeEskiIslerEklenir()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            string yonetim = Path.Combine(ortam.KokKlasor, YonetimDosyalari.KlasorAdi);
            string gecici = Path.Combine(yonetim, "gecici");
            YonetimDosyalari.AtomikYaz(Path.Combine(yonetim, YonetimDosyalari.ServisDosyasi), gecici, new ServisBilgisi(), uzerineYaz: true);
            // 28 Aralık 2026 paketindeki servisin yazdığı biçim: protokol ve düzenli alanları yok.
            File.WriteAllText(Path.Combine(yonetim, YonetimDosyalari.DurumDosyasi),
                $$"""{"zaman":"{{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}}","makine":"BASKA-PC","disk_bos_gb":120.5,"isler":[{"id":7,"tur":"isle","yol":"\\\\s\\a.mp4","cikis":null,"durum":"bitti","ekleyen":"x","eklenme":"","baslama":null,"bitis":null,"son_satir":"Bitti","cikis_kodu":0}]}""");

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = Ac(ortam.KokKlasor, yanitlayici);
            Assert.Contains("eski sürüm", pencere.DurumMetni.Text);
            Assert.Equal(3, pencere.TurKutusu.Items.Count);
            Assert.Equal(Visibility.Collapsed, pencere.VideoSecenekleri.Visibility);
            Assert.Equal(Visibility.Collapsed, pencere.CiktiDugmesi.Visibility);
            Goruntule(pencere, "4_eski_servis");

            // Atölye başka bilgisayarda: yerel disk reddedilir
            pencere.YolKutusu.Text = @"C:\Kayitlar\yerel.mp4";
            Ekle(pencere, yanitlayici);
            Assert.Contains("yalnız sizin bilgisayarınızdadır", pencere.SonucMetni.Text);

            pencere.TurKutusu.SelectedIndex = 2;
            DispatcherPompa.OlaylariIsle();
            Assert.Equal(Visibility.Collapsed, pencere.YinelemeSecenekleri.Visibility);

            pencere.TurKutusu.SelectedIndex = 0;
            pencere.YolKutusu.Text = @"\\s\b.mp4";
            GirdiYardimcisi.DugmeyeTikla(pencere.EkleDugmesi);
            string komutlar = Path.Combine(yonetim, "komut");
            DispatcherPompa.Bekle(() => Directory.Exists(komutlar) && Directory.GetFiles(komutlar, "*.json").Length == 1, yanitlayici: yanitlayici);
            var komut = JsonSerializer.Deserialize<YonetimKomutu>(File.ReadAllText(Directory.GetFiles(komutlar, "*.json")[0]))!;
            Assert.Equal(IsSabitleri.TurIsle, komut.Tur);
            Assert.False(komut.AgirSes || komut.Goruntu || komut.AralikDk != null);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }
}
