namespace Portal.Cekirdek;

using System.Xml.Linq;

/// <summary>
/// Açılış sonrası sessiz güncelleme denetimi (ClickOnce). Saf mantık: WPF tipi yok, yan etki yalnız manifest okuma.
/// ClickOnce başlatıcısı ortam değişkenlerini verir (<c>ClickOnce_IsNetworkDeployed</c>, <c>ClickOnce_CurrentVersion</c>,
/// <c>ClickOnce_UpdateLocation</c> ya da <c>ClickOnce_ActivationUri</c>). Değişken yoksa denetim hiç çalışmaz.
/// Karşılaştırma ClickOnce sürümüyle yapılır (.application <c>assemblyIdentity version</c>), derleme sürümüyle değil.
/// </summary>
public static class GuncellemeDenetimi
{
    public sealed record Hedef(Version Mevcut, string Konum);

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>Ortam değişkenlerinden denetim hedefi; ClickOnce ile çalışmıyorsa ya da bilgi eksikse null.</summary>
    public static Hedef? HedefCoz(Func<string, string?> ortam)
    {
        ArgumentNullException.ThrowIfNull(ortam);

        var ag = ortam("ClickOnce_IsNetworkDeployed");
        if (!string.Equals(ag?.Trim(), "true", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!Version.TryParse(ortam("ClickOnce_CurrentVersion")?.Trim(), out var mevcut))
        {
            return null;
        }

        var konum = ortam("ClickOnce_UpdateLocation");
        if (string.IsNullOrWhiteSpace(konum))
        {
            konum = ortam("ClickOnce_ActivationUri");
        }

        if (string.IsNullOrWhiteSpace(konum))
        {
            return null;
        }

        return new Hedef(mevcut, konum.Trim());
    }

    /// <summary>Konumu (dosya yolu, file: URI, http(s) adresi ya da .application içeren klasör) bir .application adresine çevirir; çözülemezse null.</summary>
    public static string? ManifestKonumu(string konum)
    {
        if (string.IsNullOrWhiteSpace(konum))
        {
            return null;
        }

        string k = konum.Trim();
        if (Uri.TryCreate(k, UriKind.Absolute, out var uri) && uri.Scheme.Length > 1) // tek harfli şema = "C:\" sürücü yolu
        {
            if (uri.IsFile)
            {
                k = uri.LocalPath;
            }
            else if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            {
                return uri.AbsolutePath.EndsWith(".application", StringComparison.OrdinalIgnoreCase)
                    ? uri.GetLeftPart(UriPartial.Path)
                    : null;
            }
            else
            {
                return null;
            }
        }

        int q = k.IndexOf('?');
        if (q >= 0)
        {
            k = k[..q];
        }

        if (k.EndsWith(".application", StringComparison.OrdinalIgnoreCase))
        {
            return k;
        }

        try
        {
            if (!Directory.Exists(k))
            {
                return null;
            }

            var dosyalar = Directory.GetFiles(k, "*.application");
            return dosyalar.Length == 1 ? dosyalar[0] : null; // birden çoksa hangisinin bizim olduğu bilinmez
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Güncelleme", $"Güncelleme klasörü okunamadı: {k}", ex);
            return null;
        }
    }

    /// <summary>.application XML'indeki ilk assemblyIdentity sürümü (dağıtımın kendi kimliği); bozuk XML ya da sürüm yoksa null.</summary>
    public static Version? ManifestSurumu(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return null;
        }

        try
        {
            var kimlik = XDocument.Parse(xml).Descendants().FirstOrDefault(e => e.Name.LocalName == "assemblyIdentity");
            return Version.TryParse((string?)kimlik?.Attribute("version"), out var v) ? v : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Uzak sürüm mevcuttan kesin yeniyse true (aynı ya da eski: false; biri yoksa false).</summary>
    public static bool YeniMi(Version? mevcut, Version? uzak) =>
        mevcut is not null && uzak is not null && uzak > mevcut;

    /// <summary>Tek denetim: yeni sürüm varsa onu ve .application adresini döndürür; her hata sessizce null.</summary>
    public static async Task<(Version Surum, string Manifest)?> DenetleAsync(Hedef hedef, CancellationToken ct = default)
    {
        try
        {
            if (hedef is null)
            {
                return null;
            }

            var man = ManifestKonumu(hedef.Konum);
            if (man is null)
            {
                return null;
            }

            string xml;
            if (man.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                xml = await Http.GetStringAsync(man, ct).ConfigureAwait(false);
            }
            else
            {
                using var fs = new FileStream(man, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs);
                xml = await sr.ReadToEndAsync(ct).ConfigureAwait(false);
            }

            var uzak = ManifestSurumu(xml);
            return YeniMi(hedef.Mevcut, uzak) ? (uzak!, man) : null;
        }
        catch
        {
            return null;
        }
    }
}
