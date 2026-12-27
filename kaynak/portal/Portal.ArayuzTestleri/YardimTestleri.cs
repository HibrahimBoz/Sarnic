using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class YardimTestleri(WpfOturumuFixture oturum)
{
    private sealed class YardimStatikKapsami : IDisposable
    {
        private readonly Func<string, bool> _oncekiAcici = YardimAcici.Acici;
        private readonly string? _oncekiDosyaYolu = YardimAcici.DosyaYolu;
        private readonly Func<string, string?> _oncekiOrtamOku = AramaPenceresi.OrtamOku;
        private readonly TimeSpan _oncekiIlkGecikme = AramaPenceresi.IlkDenetimGecikmesi;
        private readonly TimeSpan _oncekiAralik = AramaPenceresi.DenetimAraligi;
        private readonly Action _oncekiUygulamayiKapat = AramaPenceresi.UygulamayiKapat;
        private readonly Action<ProcessStartInfo> _oncekiSurecBaslat = AramaPenceresi.SurecBaslat;
        private readonly string? _oncekiKullaniciAyarYolu = AramaPenceresi.KullaniciAyarYolu;
        private readonly string? _oncekiSurumNotlariYolu = AramaPenceresi.SurumNotlariYolu;

        public void Dispose()
        {
            YardimAcici.Acici = _oncekiAcici;
            YardimAcici.DosyaYolu = _oncekiDosyaYolu;
            AramaPenceresi.OrtamOku = _oncekiOrtamOku;
            AramaPenceresi.IlkDenetimGecikmesi = _oncekiIlkGecikme;
            AramaPenceresi.DenetimAraligi = _oncekiAralik;
            AramaPenceresi.UygulamayiKapat = _oncekiUygulamayiKapat;
            AramaPenceresi.SurecBaslat = _oncekiSurecBaslat;
            AramaPenceresi.KullaniciAyarYolu = _oncekiKullaniciAyarYolu;
            AramaPenceresi.SurumNotlariYolu = _oncekiSurumNotlariYolu;
        }
    }

    private static AramaPenceresi AramaPenceresiniKur(SahteVeriOrtami ortam, MessageBoxYanitlayici yanitlayici)
    {
        AramaPenceresi.SurecBaslat = _ => { };
        AramaPenceresi.UygulamayiKapat = () => { };
        AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
        AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
        AramaPenceresi.OrtamOku = _ => null;
        AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMinutes(30);
        AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);
        return ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
    }

    [Fact]
    public void AramaPenceresi_YardimButonuVeF1_AciciBirKezCagrilir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new YardimStatikKapsami();
            using var ortam = new SahteVeriOrtami();

            string yardimYolu = Path.Combine(ortam.KokKlasor, "yardim.html");
            File.WriteAllText(yardimYolu, "<html><body>Yardım</body></html>");
            YardimAcici.DosyaYolu = yardimYolu;

            var acilanlar = new List<string>();
            YardimAcici.Acici = url =>
            {
                acilanlar.Add(url);
                return true;
            };

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = AramaPenceresiniKur(ortam, yanitlayici);

            Assert.NotNull(pencere.YardimButonu);
            Assert.Equal("Yardım sayfasını açar (F1)", pencere.YardimButonu.ToolTip?.ToString());

            GirdiYardimcisi.DugmeyeTikla(pencere.YardimButonu);
            Assert.Single(acilanlar);
            Assert.StartsWith("file:///", acilanlar[0], StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("yardim.html", acilanlar[0], StringComparison.OrdinalIgnoreCase);

            acilanlar.Clear();
            GirdiYardimcisi.TusaBas(pencere, pencere.AramaKutusu, Key.F1);
            Assert.Single(acilanlar);
            Assert.StartsWith("file:///", acilanlar[0], StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith("yardim.html", acilanlar[0], StringComparison.OrdinalIgnoreCase);

            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void YardimDosyasiYoksa_UyariKutusuGosterilirVeAciciCagrilmaz()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new YardimStatikKapsami();
            using var ortam = new SahteVeriOrtami();

            YardimAcici.DosyaYolu = Path.Combine(ortam.KokKlasor, "olmayan_yardim.html");
            var acilanlar = new List<string>();
            YardimAcici.Acici = url =>
            {
                acilanlar.Add(url);
                return true;
            };

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = AramaPenceresiniKur(ortam, yanitlayici);

            yanitlayici.KuralEkle("Yardım", MessageBoxYanitlayici.IdOk);
            GirdiYardimcisi.DugmeyeTikla(pencere.YardimButonu);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Eksik yardım dosyası uyarısı açılmadı.");

            Assert.Empty(acilanlar);
            Assert.Contains("Yardım dosyası bulunamadı.", yanitlayici.GorulenDiyaloglar[0].Metin);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void YonetimPenceresi_YardimDugmesiVeDizinleDurumu_BeklendigiGibiCalisir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new YardimStatikKapsami();
            using var ortam = new SahteVeriOrtami();

            string yardimYolu = Path.Combine(ortam.KokKlasor, "yardim.html");
            File.WriteAllText(yardimYolu, "<html><body><section id='atolye'></section></body></html>");
            YardimAcici.DosyaYolu = yardimYolu;

            var acilanlar = new List<string>();
            YardimAcici.Acici = url =>
            {
                acilanlar.Add(url);
                return true;
            };

            using var yanitlayici = new MessageBoxYanitlayici();
            var yonetim = new YonetimPenceresi(ortam.KokKlasor);
            yonetim.Show();

            DispatcherPompa.Bekle(
                () => yonetim.IsLoaded && yonetim.DurumMetni.Text.Contains("Atölye servisi bulunamadı.", StringComparison.Ordinal),
                yanitlayici: yanitlayici,
                hataIletisi: "Yönetim penceresi başlangıç durumunu yazmadı.");

            var beklenenFirca = Assert.IsType<SolidColorBrush>(Application.Current.FindResource("HataFircasi"));
            var noktaFircasi = Assert.IsType<SolidColorBrush>(yonetim.DurumNoktasi.Fill);
            Assert.Equal(beklenenFirca.Color, noktaFircasi.Color);

            GirdiYardimcisi.DugmeyeTikla(yonetim.YardimDugmesi);
            Assert.Single(acilanlar);
            Assert.EndsWith("yardim.html#atolye", acilanlar[0], StringComparison.OrdinalIgnoreCase);

            acilanlar.Clear();
            GirdiYardimcisi.TusaBas(yonetim, yonetim.YolKutusu, Key.F1);
            Assert.Single(acilanlar);
            Assert.EndsWith("yardim.html#atolye", acilanlar[0], StringComparison.OrdinalIgnoreCase);

            Assert.True(yonetim.YolDosyaDugmesi.IsEnabled);
            yonetim.TurKutusu.SelectedIndex = 2; // Dizinle
            DispatcherPompa.OlaylariIsle();
            Assert.False(yonetim.YolDosyaDugmesi.IsEnabled);
            Assert.False(yonetim.CikisKutusu.IsEnabled);
            Assert.False(yonetim.CikisKlasorDugmesi.IsEnabled);

            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }
}
