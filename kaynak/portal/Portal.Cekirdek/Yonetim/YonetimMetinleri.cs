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
