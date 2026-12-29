namespace Portal.Cekirdek;

/// <summary>
/// Çok açılı oynatıcıda kanal sesini açıp kapatmak için kullanılacak VLC ses izini seçer.
/// </summary>
public static class SesIziSecici
{
    public const int Kapali = -1;

    public static int? Sec(int simdikiIz, IEnumerable<int> izler, bool sesIstenir)
    {
        if (!sesIstenir)
        {
            return simdikiIz >= 0 ? Kapali : null;
        }

        if (simdikiIz >= 0)
        {
            return null;
        }

        if (izler is null)
        {
            return null;
        }

        foreach (int iz in izler)
        {
            if (iz >= 0)
            {
                return iz;
            }
        }

        return null;
    }
}
