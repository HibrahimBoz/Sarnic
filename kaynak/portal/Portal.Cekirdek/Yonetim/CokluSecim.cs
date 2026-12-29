namespace Portal.Cekirdek.Yonetim;

/// <summary>Birden çok dosya seçimi: her dosya ayrı iş olur, ayrı izlenir ve ayrı iptal edilir.</summary>
public static class CokluSecim
{
    /// <summary>Windows dosya adlarında bulunamayan ayraç.</summary>
    private const char Ayrac = '|';

    public static List<string> Ayir(string? metin) =>
        (metin ?? string.Empty).Split(Ayrac, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static string Birlestir(IEnumerable<string> yollar) => string.Join($" {Ayrac} ", yollar);

    /// <summary>
    /// Her dosyanın çıktı klasörü. Tek dosyada kullanıcının verdiği klasör aynen kalır. Çok dosyada sonuçlar
    /// birbirinin üzerine yazılmasın diye her dosya kendi klasörünü alır; null, Atölye'nin varsayılan yeridir.
    /// </summary>
    public static List<string?> CikisKlasorleri(string tur, IReadOnlyList<string> yollar, string? cikis)
    {
        if (yollar.Count <= 1)
        {
            return yollar.Select(_ => cikis).ToList();
        }
        string ek = tur == IsSabitleri.TurBelge ? "_belge" : "_islenmis";
        var kullanilan = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sonuc = new List<string?>();
        foreach (string yol in yollar)
        {
            string taban = cikis ?? Path.GetDirectoryName(yol) ?? yol;
            string ad = Path.GetFileNameWithoutExtension(yol);
            string hedef = Path.Combine(taban, ad + ek);
            bool varsayilan = cikis == null;
            for (int i = 0; !kullanilan.Add(hedef); i++)
            {
                varsayilan = false;
                string uzanti = Path.GetExtension(yol).TrimStart('.');
                hedef = Path.Combine(taban, i == 0 ? $"{ad}_{uzanti}{ek}" : $"{ad}_{uzanti}_{i}{ek}");
            }
            sonuc.Add(varsayilan ? null : hedef);
        }
        return sonuc;
    }
}
