namespace Portal.Cekirdek;

public enum KlasorDurumu { Bos, Uygun, Uyari, Hata }

/// <summary>Sihirbazda bir klasör seçiminin denetim sonucu. Hata ve Bos ilerlemeyi engeller.</summary>
public sealed record KlasorDenetimi(KlasorDurumu Durum, string Ileti)
{
    public bool Kullanilabilir => Durum is KlasorDurumu.Uygun or KlasorDurumu.Uyari;
}

/// <summary>
/// İlk açılış sihirbazının ve Ayarlar penceresinin klasör denetimleri.
/// Ağ yollarında uzun sürebilir; arayüzden arka planda çağrılmalıdır.
/// </summary>
public static class KurulumDenetimi
{
    public static KlasorDenetimi KokDenetle(string? kok)
    {
        if (KlasoruDenetle(kok) is { } sorun)
        {
            return sorun;
        }

        try
        {
            return Directory.EnumerateFileSystemEntries(kok!).Any()
                ? new(KlasorDurumu.Uygun, "Klasöre erişildi.")
                : new(KlasorDurumu.Uyari, "Klasör boş. Yine de seçebilirsiniz; içerik eklenince aranır.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(KlasorDurumu.Hata, "Klasörün içi okunamıyor. Erişim izninizi denetleyin.");
        }
    }

    /// <param name="dizin">Seçilen dizin klasörü.</param>
    /// <param name="varsayilan">Kökün içindeki varsayılan dizin mi? Öyleyse henüz oluşmamış olması sorun değildir.</param>
    public static KlasorDenetimi DizinDenetle(string? dizin, bool varsayilan)
    {
        if (KlasoruDenetle(dizin) is { } sorun)
        {
            return varsayilan && sorun.Durum == KlasorDurumu.Hata
                ? new(KlasorDurumu.Uyari, "Henüz dizin yok. Atölye ilk dizinlemeyi yapınca kendiliğinden kullanılır.")
                : sorun;
        }

        try
        {
            foreach (string yol in new[] { Path.Combine(dizin!, "yayin", "guncel.txt"), Path.Combine(dizin!, "guncel.txt") })
            {
                if (File.Exists(yol))
                {
                    return new(KlasorDurumu.Uygun, $"Hazır dizin bulundu ({File.GetLastWriteTime(yol):dd.MM.yyyy HH:mm}).");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(KlasorDurumu.Hata, "Klasörün içi okunamıyor. Erişim izninizi denetleyin.");
        }

        return new(KlasorDurumu.Uyari, "Klasör var ama içinde yayımlanmış dizin yok. Dosya ve belge araması dizin gelince çalışır.");
    }

    private static KlasorDenetimi? KlasoruDenetle(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return new(KlasorDurumu.Bos, string.Empty);
        }

        if (!SarnicAyarlari.TamYolMu(yol))
        {
            return new(KlasorDurumu.Hata, @"Tam yol yazın (örn. D:\Dersler veya \\sunucu\Dersler).");
        }

        return KokYapilandirma.KokErisilebilirMi(yol)
            ? null
            : new(KlasorDurumu.Hata, "Klasör bulunamadı ya da erişim izniniz yok.");
    }
}
