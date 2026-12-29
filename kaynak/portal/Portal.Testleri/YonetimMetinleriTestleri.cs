namespace Portal.Testleri;

using System.Net.Http;
using Portal.Cekirdek.Yonetim;
using Xunit;

/// <summary>Atölye Yönetimi durum ve hata metinleri birim testleri.</summary>
public sealed class YonetimMetinleriTestleri
{
    [Fact]
    public void Ozet_Tamam_NormalMetinVeTamamSeviyesiDondurur()
    {
        var (metin, seviye) = YonetimMetinleri.Ozet("ATOLYE-01", "Ağ servisi", 2, 3, 45, durumEski: false);

        Assert.Equal(DurumSeviyesi.Tamam, seviye);
        Assert.Equal("Atölye hazır — ATOLYE-01. Çalışan iş: 2, bekleyen iş: 3. Boş disk: 45 GB.", metin);
    }

    [Fact]
    public void Ozet_DurumEski_UyariVeGecikmeMetniDondurur()
    {
        var (metin, seviye) = YonetimMetinleri.Ozet("ATOLYE-01", "Paylaşım klasörü", 1, 4, 80, durumEski: true);

        Assert.Equal(DurumSeviyesi.Uyari, seviye);
        Assert.Equal(
            "Atölye 30 saniyedir yanıt vermiyor. Eklediğiniz işler kaybolmaz. Çok uzun sürerse programı veren kişiye haber verin. Son bilinen: ATOLYE-01, çalışan 1, bekleyen 4.",
            metin);
    }

    [Fact]
    public void Ozet_DiskAz_UyariVeDiskDoluyorEkiEkler()
    {
        var (metinAz, seviyeAz) = YonetimMetinleri.Ozet("ATOLYE-01", "Ağ servisi", 0, 1, 19, durumEski: false);
        var (metinSinir, seviyeSinir) = YonetimMetinleri.Ozet("ATOLYE-01", "Ağ servisi", 0, 1, 20, durumEski: false);

        Assert.Equal(DurumSeviyesi.Uyari, seviyeAz);
        Assert.Equal("Atölye hazır — ATOLYE-01. Çalışan iş: 0, bekleyen iş: 1. Boş disk: 19 GB. Disk dolmak üzere.", metinAz);
        Assert.Equal(DurumSeviyesi.Tamam, seviyeSinir);
        Assert.DoesNotContain("Disk dolmak üzere.", seviyeSinir == DurumSeviyesi.Tamam ? metinSinir : string.Empty);
    }

    [Fact]
    public void Ozet_DurumEskiVeDiskAz_EskiMetinKazanir()
    {
        var (metin, seviye) = YonetimMetinleri.Ozet("ATOLYE-01", "Ağ servisi", 1, 2, 5, durumEski: true);

        Assert.Equal(DurumSeviyesi.Uyari, seviye);
        Assert.Contains("Atölye 30 saniyedir yanıt vermiyor.", metin);
        Assert.DoesNotContain("Disk dolmak üzere.", metin);
    }

    [Fact]
    public void ServisYok_DizinYolunuVeF1YonlendirmesiniIcerir()
    {
        string dizinYolu = @"\\sunucu\arsiv\dizin";
        string metin = YonetimMetinleri.ServisYok(dizinYolu);

        Assert.Contains(dizinYolu, metin);
        Assert.Contains("F1", metin);
    }

    [Fact]
    public void BaglantiHatasi_UcDaliDogruAyirir()
    {
        string agHatasi = YonetimMetinleri.BaglantiHatasi(new HttpRequestException("bağlantı reddedildi"));
        string zamanAsimi = YonetimMetinleri.BaglantiHatasi(new TaskCanceledException("zaman aşımı"));
        string dosyaHatasi = YonetimMetinleri.BaglantiHatasi(new IOException("ağ yolu yok"));
        string yetkiHatasi = YonetimMetinleri.BaglantiHatasi(new UnauthorizedAccessException("erişim engellendi"));
        string digerHata = YonetimMetinleri.BaglantiHatasi(new InvalidOperationException("özel detay"));

        Assert.Equal("Atölye'ye ulaşılamadı. Ağ bağlantınızı denetleyin. Sürerse programı veren kişiye haber verin.", agHatasi);
        Assert.Equal(agHatasi, zamanAsimi);
        Assert.Equal("Ortak klasöre erişilemedi. Ağ bağlantınızı denetleyin. Sürerse programı veren kişiye haber verin.", dosyaHatasi);
        Assert.Equal(dosyaHatasi, yetkiHatasi);
        Assert.Equal("Beklenmeyen hata: özel detay", digerHata);
    }

    [Fact]
    public void KomutHatasi_OnEkIleBaglantiHatasiniDondurur()
    {
        string metin = YonetimMetinleri.KomutHatasi(new HttpRequestException("bağlantı kesildi"));

        Assert.StartsWith("Komut gönderilemedi. ", metin);
        Assert.Contains("Atölye'ye ulaşılamadı.", metin);
    }

    [Fact]
    public void Ozet_BaglantiAdindaUyariVarsa_UyariDondurur()
    {
        var (metin, seviye) = YonetimMetinleri.Ozet("ATOLYE", "Paylaşım klasörü (UYARI: servis adresi veya sertifikası değişti)", 0, 0, 100, false);
        Assert.Equal(DurumSeviyesi.Uyari, seviye);
        Assert.Contains("sertifikası değişti", metin);
    }

    [Theory]
    [InlineData(15, "15 dakikada bir")]
    [InlineData(60, "saatte bir")]
    [InlineData(90, "90 dakikada bir")]
    [InlineData(360, "6 saatte bir")]
    [InlineData(1440, "günde bir")]
    [InlineData(10080, "7 günde bir")]
    public void Aralik_OkunurMetinDondurur(int dakika, string beklenen) =>
        Assert.Equal(beklenen, YonetimMetinleri.Aralik(dakika));
}
