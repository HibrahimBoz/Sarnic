namespace Portal.Cekirdek.Yonetim;

using System.Net.Http;

public enum DurumSeviyesi
{
    Tamam,
    Uyari,
    Hata,
}

/// <summary>Atölye Yönetimi penceresi için sade Türkçe durum ve hata metinleri.</summary>
public static class YonetimMetinleri
{
    public static (string Metin, DurumSeviyesi Seviye) Ozet(
        string makine,
        string baglantiAdi,
        int calisan,
        int bekleyen,
        long diskBosGb,
        bool durumEski)
    {
        if (durumEski)
        {
            return (
                $"Atölye 30 saniyedir yanıt vermiyor. Eklediğiniz işler kaybolmaz. Çok uzun sürerse programı veren kişiye haber verin. Son bilinen: {makine}, çalışan {calisan}, bekleyen {bekleyen}.",
                DurumSeviyesi.Uyari);
        }

        string metin = $"Atölye hazır — {makine}. Çalışan iş: {calisan}, bekleyen iş: {bekleyen}. Boş disk: {diskBosGb} GB.";
        if (baglantiAdi.Contains("UYARI", StringComparison.Ordinal))
        {
            return (metin + " Atölyenin adresi ya da sertifikası değişti. Programı veren kişiye haber verin.", DurumSeviyesi.Uyari);
        }

        if (diskBosGb < 20)
        {
            return (metin + " Disk dolmak üzere.", DurumSeviyesi.Uyari);
        }

        return (metin, DurumSeviyesi.Tamam);
    }

    public const string EskiServis =
        "Atölye servisi eski sürüm. Test, çok kameralı ders, düzenli dizinleme ve iş çıktısı için Atölye paketinin güncellenmesi gerekir.";

    public static string TurAdi(string tur) => tur switch
    {
        IsSabitleri.TurIsle => "Video",
        IsSabitleri.TurBelge => "Belge",
        IsSabitleri.TurDizinle => "Dizinleme",
        IsSabitleri.TurGrup => "Çok kameralı",
        IsSabitleri.TurKontrol => "Atölye testi",
        _ => tur,
    };

    public static string Aralik(int dakika) => dakika switch
    {
        60 => "saatte bir",
        1440 => "günde bir",
        > 0 when dakika % 1440 == 0 => $"{dakika / 1440} günde bir",
        > 0 when dakika % 60 == 0 => $"{dakika / 60} saatte bir",
        _ => $"{dakika} dakikada bir",
    };

    public static string ServisYok(string dizinKlasoru) =>
        $"Atölye servisi bulunamadı.\nNe yapmalı:\n1. Bir süre sonra yeniden deneyin.\n2. Sürerse programı veren kişiye haber verin.\nYardım için F1 tuşuna basın.\nAranan yer: {dizinKlasoru}";

    public static string BaglantiHatasi(Exception e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e switch
        {
            HttpRequestException or TaskCanceledException =>
                "Atölye'ye ulaşılamadı. Ağ bağlantınızı denetleyin. Sürerse programı veren kişiye haber verin.",
            IOException or UnauthorizedAccessException =>
                "Ortak klasöre erişilemedi. Ağ bağlantınızı denetleyin. Sürerse programı veren kişiye haber verin.",
            _ => "Beklenmeyen hata: " + e.Message,
        };
    }

    public static string KomutHatasi(Exception e) =>
        "Komut gönderilemedi. " + BaglantiHatasi(e);
}
