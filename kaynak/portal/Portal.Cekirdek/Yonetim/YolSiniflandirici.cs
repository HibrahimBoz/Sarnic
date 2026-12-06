namespace Portal.Cekirdek.Yonetim;

public enum YolTuru
{
    Bos,
    AgYolu,
    EslenmisSurucu,
    YerelDisk,
    Gecersiz,
}

/// <summary>Kullanıcının seçtiği dosya/klasör yolunu sınıflandırır ve eşlenmiş sürücüleri ağ yoluna çevirir.</summary>
public static class YolSiniflandirici
{
    private const string YerelDiskAciklamasi =
        "Bu yol yalnız sizin bilgisayarınızdadır. Atölye bilgisayarı göremez. Dosyayı ağ paylaşımına koyun.";

    private const string GecersizYolAciklamasi =
        "Yol \\\\sunucu\\klasör biçiminde olmalıdır.";

    public static (YolTuru Tur, string Yol, string? Aciklama) Sinifla(
        string? yol,
        Func<char, string?> surucuAgYolu)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return (YolTuru.Bos, string.Empty, null);
        }

        string temiz = yol.Trim().Replace('/', '\\');
        if (temiz.StartsWith(@"\\", StringComparison.Ordinal))
        {
            string[] parcalar = temiz[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
            bool aygitYolu = parcalar.Length > 0 && (parcalar[0] == "?" || parcalar[0] == ".");
            if (aygitYolu || parcalar.Length < 2)
            {
                return (YolTuru.Gecersiz, temiz, GecersizYolAciklamasi);
            }

            return (YolTuru.AgYolu, temiz, null);
        }

        bool surucuKoku = temiz.Length >= 2 &&
                          char.IsAsciiLetter(temiz[0]) &&
                          temiz[1] == ':' &&
                          (temiz.Length == 2 || temiz[2] == '\\' || temiz[2] == '/');

        if (surucuKoku)
        {
            string? unc = surucuAgYolu?.Invoke(char.ToUpperInvariant(temiz[0]));
            if (!string.IsNullOrWhiteSpace(unc))
            {
                string temizUnc = unc.Trim().TrimEnd('\\', '/');
                string kalan = temiz.Length > 2 ? temiz[2..].Replace('/', '\\') : string.Empty;
                string birlesik = string.IsNullOrEmpty(kalan) ? temizUnc : temizUnc + kalan;
                return (YolTuru.EslenmisSurucu, birlesik, null);
            }

            return (YolTuru.YerelDisk, temiz, YerelDiskAciklamasi);
        }

        return (YolTuru.Gecersiz, temiz, GecersizYolAciklamasi);
    }
}
