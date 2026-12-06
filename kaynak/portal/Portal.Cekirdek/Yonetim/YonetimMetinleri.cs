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
                $"Atölye 30 saniyedir yanıt vermiyor. Atölye bilgisayarının açık olduğunu ve servisin çalıştığını Atölye yöneticisinden öğrenin. Son bilinen: {makine}, çalışan {calisan}, bekleyen {bekleyen}.",
                DurumSeviyesi.Uyari);
        }

        string metin = $"Atölye hazır — {makine}. Çalışan iş: {calisan}, bekleyen iş: {bekleyen}. Boş disk: {diskBosGb} GB.";
        if (baglantiAdi.Contains("UYARI", StringComparison.Ordinal))
        {
            return (metin + " Atölye adresi ya da sertifikası değişti. Atölye yöneticisine bildirin.", DurumSeviyesi.Uyari);
        }

        if (diskBosGb < 20)
        {
            return (metin + " Disk dolmak üzere.", DurumSeviyesi.Uyari);
        }

        return (metin, DurumSeviyesi.Tamam);
    }

    public static string ServisYok(string dizinKlasoru) =>
        $"Atölye servisi bulunamadı.\nNe yapmalı:\n1. Ayardaki depo klasörünün doğru olduğunu denetleyin: {dizinKlasoru}\n2. Atölye bilgisayarında servisin açık olduğunu Atölye yöneticisinden öğrenin.\nYardım için F1 tuşuna basın.";

    public static string BaglantiHatasi(Exception e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e switch
        {
            HttpRequestException or TaskCanceledException =>
                "Atölye bilgisayarına ulaşılamadı. Ağ bağlantınızı ve Atölye bilgisayarının açık olduğunu denetleyin.",
            IOException or UnauthorizedAccessException =>
                "Depo klasörüne erişilemedi. Klasör iznini ya da ağ bağlantısını denetleyin.",
            _ => "Beklenmeyen hata: " + e.Message,
        };
    }

    public static string KomutHatasi(Exception e) =>
        "Komut gönderilemedi. " + BaglantiHatasi(e);
}
