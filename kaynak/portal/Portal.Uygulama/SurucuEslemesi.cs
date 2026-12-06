namespace Portal.Uygulama;

using System.Runtime.InteropServices;
using System.Text;

/// <summary>Eşlenmiş ağ sürücülerinin UNC (ağ paylaşımı) yolunu Windows mpr.dll ile çözer.</summary>
public static class SurucuEslemesi
{
    private const int NoError = 0;
    private const int ErrorMoreData = 234;

    [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
    private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);

    public static string? AgYolu(char surucuHarfi)
    {
        if (!char.IsAsciiLetter(surucuHarfi))
        {
            return null;
        }

        string yerelAd = $"{char.ToUpperInvariant(surucuHarfi)}:";
        int uzunluk = 512;
        var uzakAd = new StringBuilder(uzunluk);
        int sonuc = WNetGetConnection(yerelAd, uzakAd, ref uzunluk);
        if (sonuc == ErrorMoreData && uzunluk > 0)
        {
            uzakAd = new StringBuilder(uzunluk);
            sonuc = WNetGetConnection(yerelAd, uzakAd, ref uzunluk);
        }

        if (sonuc != NoError)
        {
            return null;
        }

        string metin = uzakAd.ToString().Trim();
        return string.IsNullOrEmpty(metin) ? null : metin;
    }
}
