namespace Portal.Cekirdek;

/// <summary>
/// Sarnıç ürün adı ve kurum ön eki yardımcı sınıfı.
/// </summary>
public static class UrunAdi
{
    private static readonly Lazy<string> _etkin = new(() => Baslik(KurumOku()));

    public const string Ad = "Sarnıç";

    /// <summary>
    /// Kurum bilgisi varsa başına ekleyerek başlık üretir.
    /// Kurum boş veya boşluksa "Sarnıç", değilse "{kurum.Trim()} Sarnıç".
    /// </summary>
    public static string Baslik(string? kurum)
    {
        return string.IsNullOrWhiteSpace(kurum)
            ? Ad
            : $"{kurum.Trim()} {Ad}";
    }

    /// <summary>
    /// Paket ayar.json içindeki "kurum" metin alanını okur.
    /// Dosya yok, bozuk JSON, alan yok veya metin değilse null döner. Asla istisna fırlatmaz.
    /// </summary>
    public static string? KurumOku(string? paketAyarYolu = null)
        => KokYapilandirma.PaketDosyasiOku(paketAyarYolu).Metin(SarnicAyarlari.KurumAlani);

    /// <summary>
    /// Uygulama ömründe bir kez hesaplanan etkin ürün başlığı.
    /// </summary>
    public static string Etkin => _etkin.Value;
}
