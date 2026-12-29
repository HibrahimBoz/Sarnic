namespace Portal.Cekirdek;

using System.Globalization;

/// <summary>
/// Hakkında satırı: sürüm, derleme tarihi ve kaynak commit'i. ClickOnce ile çalışırken kullanıcının gördüğü sürüm
/// yayın sürümüdür (<c>ClickOnce_CurrentVersion</c>), derleme sürümü değil.
/// </summary>
public static class DerlemeBilgisi
{
    /// <summary>csproj'un derleme tarihini yazdığı AssemblyMetadata anahtarı (yyyy-MM-dd).</summary>
    public const string TarihAnahtari = "DerlemeTarihi";

    private const int KisaCommitUzunlugu = 7;

    /// <param name="urun">Ürün adı.</param>
    /// <param name="bilgiSurumu">AssemblyInformationalVersion ("1.0.0+commit"); commit yoksa satıra yazılmaz.</param>
    /// <param name="derlemeTarihi">yyyy-MM-dd; boş ya da bozuksa satıra yazılmaz.</param>
    /// <param name="ortam">Ortam değişkeni okuyucu.</param>
    public static string Metin(string urun, string? bilgiSurumu, string? derlemeTarihi, Func<string, string?> ortam)
    {
        ArgumentNullException.ThrowIfNull(ortam);

        string surum = bilgiSurumu?.Trim() ?? string.Empty;
        string commit = string.Empty;
        int arti = surum.IndexOf('+');
        if (arti >= 0)
        {
            commit = surum[(arti + 1)..];
            surum = surum[..arti];
        }

        if (Version.TryParse(ortam("ClickOnce_CurrentVersion")?.Trim(), out var yayin))
        {
            surum = yayin.ToString();
        }

        string metin = $"{urun} · sürüm {(surum.Length > 0 ? surum : "-")}";
        if (DateOnly.TryParseExact(derlemeTarihi?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tarih))
        {
            metin += $" · derleme {tarih.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}";
        }

        if (commit.Length > 0)
        {
            metin += $" ({commit[..Math.Min(KisaCommitUzunlugu, commit.Length)]})";
        }

        return metin;
    }
}
