using Portal.Cekirdek;
using Xunit;

namespace Portal.Testleri;

public class DerlemeBilgisiTestleri
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    private static string? Bos(string ad) => null;

    [Fact]
    public void Surum_Tarih_Ve_Kisa_Commit_Yazilir()
    {
        Assert.Equal(
            "Sarnıç · sürüm 1.0.0 · derleme 05.03.2026 (0123456)",
            DerlemeBilgisi.Metin("Sarnıç", "1.0.0+" + Commit, "2026-03-05", Bos));
    }

    [Fact]
    public void ClickOnce_Yayin_Surumu_Derleme_Surumunun_Onune_Gecer()
    {
        Assert.Equal(
            "Sarnıç · sürüm 1.2.0.7 (0123456)",
            DerlemeBilgisi.Metin("Sarnıç", "1.0.0+" + Commit, null, ad => ad == "ClickOnce_CurrentVersion" ? " 1.2.0.7 " : null));
    }

    [Theory]
    [InlineData("1.0.0", "", "Sarnıç · sürüm 1.0.0")]
    [InlineData("1.0.0", "bozuk", "Sarnıç · sürüm 1.0.0")]
    [InlineData(null, null, "Sarnıç · sürüm -")]
    [InlineData("1.0.0+abc", null, "Sarnıç · sürüm 1.0.0 (abc)")]
    public void Eksik_Bilgi_Satira_Yazilmaz(string? surum, string? tarih, string beklenen)
    {
        Assert.Equal(beklenen, DerlemeBilgisi.Metin("Sarnıç", surum, tarih, Bos));
    }

    [Fact]
    public void Bozuk_ClickOnce_Surumu_Yok_Sayilir()
    {
        Assert.Equal("Sarnıç · sürüm 1.0.0", DerlemeBilgisi.Metin("Sarnıç", "1.0.0", null, _ => "bozuk"));
    }
}
