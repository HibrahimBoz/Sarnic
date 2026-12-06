namespace Portal.Testleri;

using Portal.Cekirdek.Yonetim;
using Xunit;

/// <summary>Yol sınıflandırma ve eşlenmiş ağ sürücüsü çözme birim testleri.</summary>
public sealed class YolSinifTestleri
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sinifla_BosYollar_BosDondurur(string? yol)
    {
        var sonuc = YolSiniflandirici.Sinifla(yol, _ => null);

        Assert.Equal(YolTuru.Bos, sonuc.Tur);
        Assert.Equal(string.Empty, sonuc.Yol);
        Assert.Null(sonuc.Aciklama);
    }

    [Fact]
    public void Sinifla_UncYolu_AgYoluOlarakKorur()
    {
        const string unc = @"\\sunucu\paylasim\Dersler\video.mp4";
        var sonuc = YolSiniflandirici.Sinifla("  " + unc + "  ", _ => null);

        Assert.Equal(YolTuru.AgYolu, sonuc.Tur);
        Assert.Equal(unc, sonuc.Yol);
        Assert.Null(sonuc.Aciklama);
    }

    [Fact]
    public void Sinifla_EslenmisSurucu_UncYolunaCevirirVeAltYoluKorur()
    {
        var sonuc = YolSiniflandirici.Sinifla(
            @"Z:\Dersler\video.mp4",
            harf => harf == 'Z' ? @"\\sunucu\paylasim" : null);

        Assert.Equal(YolTuru.EslenmisSurucu, sonuc.Tur);
        Assert.Equal(@"\\sunucu\paylasim\Dersler\video.mp4", sonuc.Yol);
        Assert.Null(sonuc.Aciklama);
    }

    [Fact]
    public void Sinifla_YerelDisk_AciklamaDoluYerelDiskDondurur()
    {
        var sonuc = YolSiniflandirici.Sinifla(@"C:\Videolar\ders.mp4", _ => null);

        Assert.Equal(YolTuru.YerelDisk, sonuc.Tur);
        Assert.Equal(@"C:\Videolar\ders.mp4", sonuc.Yol);
        Assert.False(string.IsNullOrWhiteSpace(sonuc.Aciklama));
        Assert.Contains("ağ paylaşımına", sonuc.Aciklama);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("Z:goreceli.mp4")]
    [InlineData(@"\\sunucu")]
    [InlineData(@"\?\C:ilm.mp4")]
    public void Sinifla_GecersizBicim_GecersizVeAciklamaDondurur(string yol)
    {
        var sonuc = YolSiniflandirici.Sinifla(yol, _ => @"\\sunucu\paylasim");

        Assert.Equal(YolTuru.Gecersiz, sonuc.Tur);
        Assert.False(string.IsNullOrWhiteSpace(sonuc.Aciklama));
        Assert.Contains(@"\\sunucu\klasör", sonuc.Aciklama);
    }

    [Fact]
    public void Sinifla_EgikCizgiliUnc_ArkaCizgiyeCevirir()
    {
        var sonuc = YolSiniflandirici.Sinifla("//sunucu/paylasim/a.mp4", _ => null);
        Assert.Equal(YolTuru.AgYolu, sonuc.Tur);
        Assert.Equal(@"\\sunucu\paylasim\a.mp4", sonuc.Yol);
    }

    [Fact]
    public void Sinifla_SurucuBoslukluYol_BosluklariKoruyarakUncCevirir()
    {
        var eslenmis = YolSiniflandirici.Sinifla(
            @"z:\Ders Notları\1. Hafta\ders kaydı.mp4",
            harf => harf == 'Z' ? @"\\sunucu\arsiv\" : null);

        var surucuKoku = YolSiniflandirici.Sinifla(
            "  Z:  ",
            harf => harf == 'Z' ? @"\\sunucu\arsiv" : null);

        Assert.Equal(YolTuru.EslenmisSurucu, eslenmis.Tur);
        Assert.Equal(@"\\sunucu\arsiv\Ders Notları\1. Hafta\ders kaydı.mp4", eslenmis.Yol);

        Assert.Equal(YolTuru.EslenmisSurucu, surucuKoku.Tur);
        Assert.Equal(@"\\sunucu\arsiv", surucuKoku.Yol);
    }
}
