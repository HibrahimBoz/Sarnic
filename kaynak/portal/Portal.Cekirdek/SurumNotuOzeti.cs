namespace Portal.Cekirdek;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// <c>surum_notlari.txt</c> içindeki en son sürümün özeti (alt çubuk «Yenilikler»).
/// Sürüm başlığı <c>[vX.Y.Z.W] - tarih</c>, madde satırı «• » ile başlar, devam satırı girintilidir.
/// </summary>
public sealed record SurumNotuOzeti(string Surum, string Tarih, string Baslik, IReadOnlyList<string> Maddeler)
{
    private static readonly Regex BaslikDeseni = new(@"^\[v(?<s>\d+(?:\.\d+){1,3})\]\s*-\s*(?<t>\S+)", RegexOptions.Compiled);

    /// <summary>Varsayılan sürüm notu dosya yolu (<c>AppContext.BaseDirectory\surum_notlari.txt</c>).</summary>
    public static string VarsayilanDosyaYolu => Path.Combine(AppContext.BaseDirectory, "surum_notlari.txt");

    /// <summary>Metindeki ilk (en yeni) sürümü ayrıştırır; sürüm başlığı yoksa null.</summary>
    public static SurumNotuOzeti? Ayristir(string metin)
    {
        if (string.IsNullOrEmpty(metin))
        {
            return null;
        }

        string? surum = null;
        string? tarih = null;
        var maddeler = new List<string>();

        foreach (var ham in metin.Replace("\r\n", "\n").Split('\n'))
        {
            var m = BaslikDeseni.Match(ham.TrimStart('\uFEFF'));
            if (m.Success)
            {
                if (surum is not null)
                {
                    break; // ikinci başlık: ilk sürüm bitti
                }

                surum = m.Groups["s"].Value;
                tarih = m.Groups["t"].Value;
                continue;
            }

            if (surum is null)
            {
                continue;
            }

            var satir = ham.TrimEnd();
            if (satir.StartsWith("•"))
            {
                maddeler.Add(satir.TrimStart('•', ' '));
            }
            else if (satir.Length > 0 && char.IsWhiteSpace(satir[0]) && !satir.TrimStart().StartsWith("───") && maddeler.Count > 0)
            {
                maddeler[^1] += " " + satir.Trim();
            }
        }

        if (surum is null)
        {
            return null;
        }

        string baslik = maddeler.Count > 0 ? Kisalt(maddeler[0]) : "(madde yok)";
        return new SurumNotuOzeti(surum, tarih ?? "", baslik, maddeler);
    }

    /// <summary>İlk cümle ya da en çok 90 karakter.</summary>
    public static string Kisalt(string madde)
    {
        int nokta = madde.IndexOf(". ", StringComparison.Ordinal);
        string s = nokta > 0 ? madde[..(nokta + 1)] : madde;
        return s.Length <= 90 ? s : s[..87].TrimEnd() + "…";
    }

    /// <summary>Dosyayı okuyup ayrıştırır; dosya yoksa ya da okunamazsa null.</summary>
    public static SurumNotuOzeti? Oku(string? yol = null)
    {
        try
        {
            string dosyaYolu = string.IsNullOrWhiteSpace(yol) ? VarsayilanDosyaYolu : yol;
            if (!File.Exists(dosyaYolu))
            {
                return null;
            }

            return Ayristir(File.ReadAllText(dosyaYolu, Encoding.UTF8));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>«Yenilikler» rozeti: kullanıcının son gördüğü sürüm bu sürümden farklıysa (ilk açılış dâhil) true.</summary>
    public static bool YeniMi(string? sonGorulen, string guncelSurum) =>
        !string.Equals((sonGorulen ?? "").Trim(), (guncelSurum ?? "").Trim(), StringComparison.Ordinal);
}
