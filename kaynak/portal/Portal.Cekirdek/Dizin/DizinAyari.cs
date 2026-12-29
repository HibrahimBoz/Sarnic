namespace Portal.Cekirdek.Dizin;

using Portal.Cekirdek;

/// <summary>
/// Sarnıç dizin klasör yolunu kullanıcı ayarı, ayar.json veya varsayılan kurallara göre çözen sınıf.
/// </summary>
public static class DizinAyari
{
    /// <summary>
    /// Etkin dizin klasör yolunu belirler: kullanici.json "dizin", ayar.json "dizin", yoksa kökün içindeki
    /// klasör (<see cref="SarnicAyarlari.VarsayilanDizin"/>).
    /// Yalnız <paramref name="paketAyarYolu"/> verilirse kullanıcının gerçek ayar dosyası okunmaz.
    /// </summary>
    public static string Coz(string kok, string? paketAyarYolu = null, string? kullaniciAyarYolu = null)
    {
        string? kullaniciDizin = paketAyarYolu is not null && kullaniciAyarYolu is null
            ? null
            : SarnicAyarlari.KullaniciDizini(KokYapilandirma.KullaniciDosyasiOku(kullaniciAyarYolu), kok);

        return kullaniciDizin
            ?? KokYapilandirma.PaketDosyasiOku(paketAyarYolu).DoluMetin(SarnicAyarlari.DizinAlani)
            ?? SarnicAyarlari.VarsayilanDizin(kok);
    }
}
