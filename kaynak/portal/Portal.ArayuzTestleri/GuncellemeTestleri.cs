using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

[Collection("WPF")]
public sealed class GuncellemeTestleri(WpfOturumuFixture oturum)
{
    private sealed class GuncellemeStatikKapsami : IDisposable
    {
        private readonly Func<string, string?> _oncekiOrtamOku = AramaPenceresi.OrtamOku;
        private readonly TimeSpan _oncekiIlkGecikme = AramaPenceresi.IlkDenetimGecikmesi;
        private readonly TimeSpan _oncekiAralik = AramaPenceresi.DenetimAraligi;
        private readonly Action _oncekiUygulamayiKapat = AramaPenceresi.UygulamayiKapat;
        private readonly Action<ProcessStartInfo> _oncekiSurecBaslat = AramaPenceresi.SurecBaslat;
        private readonly string? _oncekiKullaniciAyarYolu = AramaPenceresi.KullaniciAyarYolu;
        private readonly string? _oncekiSurumNotlariYolu = AramaPenceresi.SurumNotlariYolu;

        public void Dispose()
        {
            AramaPenceresi.OrtamOku = _oncekiOrtamOku;
            AramaPenceresi.IlkDenetimGecikmesi = _oncekiIlkGecikme;
            AramaPenceresi.DenetimAraligi = _oncekiAralik;
            AramaPenceresi.UygulamayiKapat = _oncekiUygulamayiKapat;
            AramaPenceresi.SurecBaslat = _oncekiSurecBaslat;
            AramaPenceresi.KullaniciAyarYolu = _oncekiKullaniciAyarYolu;
            AramaPenceresi.SurumNotlariYolu = _oncekiSurumNotlariYolu;
        }
    }

    private static string ManifestYaz(string klasor, string surum, string dosyaAdi = "Sarnic.application")
    {
        Directory.CreateDirectory(klasor);
        string yol = Path.Combine(klasor, dosyaAdi);
        string xml = $@"<?xml version=""1.0"" encoding=""utf-8""?>
<asmv1:assembly manifestVersion=""1.0"" xmlns:asmv1=""urn:schemas-microsoft-com:asm.v1"" xmlns=""urn:schemas-microsoft-com:asm.v2"">
  <assemblyIdentity name=""Sarnic.application"" version=""{surum}"" publicKeyToken=""0000000000000000"" language=""neutral"" processorArchitecture=""msil"" />
</asmv1:assembly>";
        File.WriteAllText(yol, xml, Encoding.UTF8);
        return yol;
    }

    private static Func<string, string?> ClickOnceOrtami(string mevcutSurum, string konum)
    {
        var sozluk = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ClickOnce_IsNetworkDeployed"] = "true",
            ["ClickOnce_CurrentVersion"] = mevcutSurum,
            ["ClickOnce_UpdateLocation"] = konum
        };
        return ad => sozluk.GetValueOrDefault(ad);
    }

    private static void YesilDugmeDogrula(System.Windows.Controls.Button dugme)
    {
        var firca = Assert.IsType<SolidColorBrush>(dugme.Background);
        Assert.True(
            firca.Color.G > firca.Color.R && firca.Color.G > firca.Color.B,
            $"Düğme arka planı yeşil bekleniyordu; gelen renk={firca.Color}.");
    }

    [Fact]
    public void YeniSurumBulununca_DugmeYesilOlurVeSurumuGosterir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            ManifestYaz(yayinKlasoru, "1.0.0.1");

            var baslatilanlar = new List<ProcessStartInfo>();
            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);

            DispatcherPompa.Bekle(
                () => string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici,
                hataIletisi: "Yeni sürüm düğme metni güncellenmedi.");

            YesilDugmeDogrula(pencere.YeniliklerDugmesi);
            Assert.Empty(baslatilanlar);
            Assert.Equal(0, kapatmaSayisi);
            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void AyniVeyaEskiSurumde_DugmeYeniliklerKalir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            ManifestYaz(yayinKlasoru, "1.0.0.0");

            int kapatmaSayisi = 0;
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();

            // Aynı sürüm
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            var pencereAyni = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            DispatcherPompa.Bekle(
                () => pencereAyni.GuncellemeDenetimSayisi >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Aynı sürüm denetimi tamamlanmadı.");
            DispatcherPompa.KisaPompala(60, yanitlayici);
            Assert.Equal("Yenilikler", pencereAyni.YeniliklerDugmesi.Content?.ToString());
            pencereAyni.Close();
            DispatcherPompa.OlaylariIsle();

            // Eski sürüm (uzak 1.0.0.0 < mevcut 1.0.0.2)
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.2", yayinKlasoru);
            var pencereEski = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            DispatcherPompa.Bekle(
                () => pencereEski.GuncellemeDenetimSayisi >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Eski sürüm denetimi tamamlanmadı.");
            DispatcherPompa.KisaPompala(60, yanitlayici);
            Assert.Equal("Yenilikler", pencereEski.YeniliklerDugmesi.Content?.ToString());
            Assert.Equal(0, kapatmaSayisi);
            yanitlayici.BeklenmeyenYokDogrula();
        });
    }

    [Fact]
    public void GuncellemeOnayinda_HayirSecilirse_SurecBaslamazVePencereAcikKalir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            ManifestYaz(yayinKlasoru, "1.0.0.1");

            var baslatilanlar = new List<ProcessStartInfo>();
            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            bool kapandi = false;
            pencere.Closed += (_, _) => kapandi = true;

            DispatcherPompa.Bekle(
                () => string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdNo);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !pencere.GuncellemeOnayiSuruyor,
                yanitlayici: yanitlayici);
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.False(kapandi);
            Assert.True(pencere.IsVisible);
            Assert.Empty(baslatilanlar);
            Assert.Equal(0, kapatmaSayisi);
            Assert.Equal("Güncelleme var · v1.0.0.1", pencere.YeniliklerDugmesi.Content?.ToString());
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void GuncellemeOnayinda_EvetSecilirse_TumPencerelerKapanirVeManifestBirKezBaslar()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            ortam.DizinKur();
            long dosyaId = ortam.DosyaEkle(Path.Combine(ortam.KokKlasor, "not.txt"), "not.txt", tur: "belge", sayfaSayisi: 1);
            ortam.SayfaEkle(dosyaId, 1, "Sayfa 1", "Örnek belge içeriği.");
            using var dizin = ortam.DizinKaynagiOlusturVeYenile();

            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            string manifestYolu = ManifestYaz(yayinKlasoru, "1.0.0.1");

            var baslatilanlar = new List<ProcessStartInfo>();
            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(dizin, yanitlayici);
            bool anaKapandi = false;
            pencere.Closed += (_, _) => anaKapandi = true;

            // Sahipli belge penceresi ve sahipsiz yönetim penceresi birlikte açık
            var belge = new BelgePenceresi(dizin, dosyaId, 1, null) { Owner = pencere };
            bool belgeKapandi = false;
            belge.Closed += (_, _) => belgeKapandi = true;
            belge.Show();

            var yonetim = new YonetimPenceresi(ortam.YayinKlasoru);
            bool yonetimKapandi = false;
            yonetim.Closed += (_, _) => yonetimKapandi = true;
            yonetim.Show();

            DispatcherPompa.Bekle(
                () => belge.IsLoaded &&
                      yonetim.IsLoaded &&
                      string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdYes);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => anaKapandi && baslatilanlar.Count >= 1 && kapatmaSayisi >= 1,
                yanitlayici: yanitlayici,
                hataIletisi: "Güncelleme onayı sonrası kapatma ve süreç başlatma tamamlanmadı.");

            Assert.True(belgeKapandi);
            Assert.True(yonetimKapandi);
            Assert.Empty(Application.Current!.Windows.Cast<Window>());
            Assert.Single(baslatilanlar);
            Assert.Equal(manifestYolu, baslatilanlar[0].FileName);
            Assert.True(baslatilanlar[0].UseShellExecute);
            Assert.Equal(1, kapatmaSayisi);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void TaslakVarkenGuncellemeOnayinda_IptalSureciEngellerVeDugmeYesilKalir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            var kayit = ortam.DersEkle("guncelleme_taslak", [
                (1, 0.0, 5.0, "Birinci metin"),
                (2, 5.0, 10.0, "İkinci metin")
            ]);

            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            ManifestYaz(yayinKlasoru, "1.0.0.1");

            var baslatilanlar = new List<ProcessStartInfo>();
            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            bool anaKapandi = false;
            pencere.Closed += (_, _) => anaKapandi = true;

            var oynatici = new OynaticiPenceresi(kayit)
            {
                Owner = pencere,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            bool oynaticiKapandi = false;
            oynatici.Closed += (_, _) => oynaticiKapandi = true;
            oynatici.Show();

            DispatcherPompa.Bekle(
                () => oynatici.IsLoaded &&
                      string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici);

            SahteVeriOrtami.ParolaDogrulanmisYap(oynatici);
            GirdiYardimcisi.DugmeyeTikla(oynatici.DuzenleDugmesi);
            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = "Kaydedilmemiş taslak metni";
            Assert.True(oynatici.TaslakVarMi);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdYes);
            yanitlayici.KuralEkle("Kaydedilmemiş değişiklikler", MessageBoxYanitlayici.IdCancel);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 2 && !pencere.GuncellemeOnayiSuruyor,
                yanitlayici: yanitlayici,
                hataIletisi: "Taslak iptal akışı tamamlanmadı.");
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.False(anaKapandi);
            Assert.True(pencere.IsVisible);
            Assert.False(oynaticiKapandi);
            Assert.True(oynatici.TaslakVarMi);
            Assert.Empty(baslatilanlar);
            Assert.Equal(0, kapatmaSayisi);
            Assert.Equal("Güncelleme var · v1.0.0.1", pencere.YeniliklerDugmesi.Content?.ToString());
            YesilDugmeDogrula(pencere.YeniliklerDugmesi);

            // İptal sonrası güncelleme niyeti silinmiş olmalı: normal kapanışta süreç başlamamalı
            oynatici.DuzenlemeKontrolu.SegmentMetinKutusu.Text = oynatici.DuzenlemeKontrolu.SeciliSegment?.Metin ?? string.Empty;
            pencere.Close();
            DispatcherPompa.OlaylariIsle();

            Assert.True(anaKapandi);
            Assert.Empty(baslatilanlar);
            Assert.Equal(0, kapatmaSayisi);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void OnayAnindaManifestSilinmisse_PencereAcikKalirIletiCikarVeSurecBaslamaz()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            string manifestYolu = ManifestYaz(yayinKlasoru, "1.0.0.1");

            var baslatilanlar = new List<ProcessStartInfo>();
            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = psi => baslatilanlar.Add(psi);
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            bool anaKapandi = false;
            pencere.Closed += (_, _) => anaKapandi = true;

            DispatcherPompa.Bekle(
                () => string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici);

            // Onay anında paylaşım erişilemez / manifest silinmiş
            File.Delete(manifestYolu);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdYes);
            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdOk);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 2 && !pencere.GuncellemeOnayiSuruyor,
                yanitlayici: yanitlayici,
                hataIletisi: "Erişilemeyen konum iletisi çıkmadı.");

            Assert.False(anaKapandi);
            Assert.True(pencere.IsVisible);
            Assert.Empty(baslatilanlar);
            Assert.Equal(0, kapatmaSayisi);
            Assert.Contains("Güncelleme konumuna erişilemiyor.", yanitlayici.GorulenDiyaloglar[1].Metin);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void SurumNotlariRozeti_TiklanincaKaydedilir_BozukJsonVeEksikNotGuvenleAcilir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string kullaniciJson = Path.Combine(ortam.KokKlasor, "kullanici.json");
            string notYolu = Path.Combine(ortam.KokKlasor, "surum_notlari.txt");

            File.WriteAllText(kullaniciJson, "{ bozuk json %%%", Encoding.UTF8);
            File.WriteAllText(notYolu, "[v1.0.0.0] - 2026-12-04\n• İlk sürüm yenilikleri.\n", Encoding.UTF8);

            AramaPenceresi.OrtamOku = _ => null;
            AramaPenceresi.KullaniciAyarYolu = kullaniciJson;
            AramaPenceresi.SurumNotlariYolu = notYolu;
            AramaPenceresi.UygulamayiKapat = () => { };

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);

            Assert.Equal("Yenilikler •", pencere.YeniliklerDugmesi.Content?.ToString());

            yanitlayici.KuralEkle("Yenilikler", MessageBoxYanitlayici.IdOk);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !pencere.GuncellemeOnayiSuruyor,
                yanitlayici: yanitlayici);

            Assert.Equal("Yenilikler", pencere.YeniliklerDugmesi.Content?.ToString());
            Assert.Equal("1.0.0.0", KokYapilandirma.SonGorulenSurumOku(kullaniciJson));
            Assert.Contains("İlk sürüm yenilikleri.", yanitlayici.GorulenDiyaloglar[0].Metin);
            pencere.Close();
            DispatcherPompa.OlaylariIsle();

            // surum_notlari.txt yoksa uygulama rozetsiz güvenle açılır
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "olmayan_not.txt");
            var pencereNotsuz = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            Assert.Equal("Yenilikler", pencereNotsuz.YeniliklerDugmesi.Content?.ToString());
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void SurecBaslatmaHatasinda_ManifestYoluIletideGosterilirVeUygulamaKapatilir()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            string manifestYolu = ManifestYaz(yayinKlasoru, "1.0.0.1");

            int kapatmaSayisi = 0;
            AramaPenceresi.SurecBaslat = _ => throw new InvalidOperationException("Örnek başlatma hatası");
            AramaPenceresi.UygulamayiKapat = () => kapatmaSayisi++;
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(20);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMinutes(30);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);
            bool anaKapandi = false;
            pencere.Closed += (_, _) => anaKapandi = true;

            DispatcherPompa.Bekle(
                () => string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdYes);
            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdOk);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => anaKapandi && kapatmaSayisi >= 1 && yanitlayici.AcilanDiyalogSayisi >= 2,
                yanitlayici: yanitlayici,
                hataIletisi: "Süreç başlatma hata iletisi tamamlanmadı.");

            Assert.Contains(manifestYolu, yanitlayici.GorulenDiyaloglar[1].Metin);
            Assert.Equal(1, kapatmaSayisi);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }

    [Fact]
    public void IkinciDenetim_OnayKutusuAcmazVeTekTiklamaTekKutuAcar()
    {
        oturum.StaCalistir(() =>
        {
            using var kapsam = new GuncellemeStatikKapsami();
            using var ortam = new SahteVeriOrtami();
            string yayinKlasoru = Path.Combine(ortam.KokKlasor, "yayin");
            ManifestYaz(yayinKlasoru, "1.0.0.1");

            AramaPenceresi.UygulamayiKapat = () => { };
            AramaPenceresi.KullaniciAyarYolu = Path.Combine(ortam.KokKlasor, "kullanici.json");
            AramaPenceresi.SurumNotlariYolu = Path.Combine(ortam.KokKlasor, "yok_surum_notlari.txt");
            AramaPenceresi.OrtamOku = ClickOnceOrtami("1.0.0.0", yayinKlasoru);
            AramaPenceresi.IlkDenetimGecikmesi = TimeSpan.FromMilliseconds(15);
            AramaPenceresi.DenetimAraligi = TimeSpan.FromMilliseconds(25);

            using var yanitlayici = new MessageBoxYanitlayici();
            var pencere = ortam.AramaPenceresiHazirla(yanitlayici: yanitlayici);

            DispatcherPompa.Bekle(
                () => pencere.GuncellemeDenetimSayisi >= 3 &&
                      string.Equals(pencere.YeniliklerDugmesi.Content?.ToString(), "Güncelleme var · v1.0.0.1", StringComparison.Ordinal),
                yanitlayici: yanitlayici,
                hataIletisi: "Tekrarlayan güncelleme denetimi çalışmadı.");

            Assert.Equal(0, yanitlayici.AcilanDiyalogSayisi);

            yanitlayici.KuralEkle("Güncelleme", MessageBoxYanitlayici.IdNo);
            GirdiYardimcisi.DugmeyeTikla(pencere.YeniliklerDugmesi);

            DispatcherPompa.Bekle(
                () => yanitlayici.AcilanDiyalogSayisi >= 1 && !pencere.GuncellemeOnayiSuruyor,
                yanitlayici: yanitlayici);
            DispatcherPompa.KisaPompala(80, yanitlayici);

            Assert.Equal(1, yanitlayici.AcilanDiyalogSayisi);
            yanitlayici.TumKurallarIslendiDogrula();
        });
    }
}
