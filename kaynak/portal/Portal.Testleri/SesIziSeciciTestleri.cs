namespace Portal.Testleri;

using Portal.Cekirdek;
using Xunit;

public class SesIziSeciciTestleri
{
    [Fact]
    public void Sec_SesIstenmiyorVeIzAcik_KapaliDoner()
    {
        Assert.Equal(SesIziSecici.Kapali, SesIziSecici.Sec(0, [-1, 0, 1], sesIstenir: false));
        Assert.Equal(SesIziSecici.Kapali, SesIziSecici.Sec(2, [-1, 2], sesIstenir: false));
    }

    [Fact]
    public void Sec_SesIstenmiyorVeIzZatenKapali_NullDoner()
    {
        Assert.Null(SesIziSecici.Sec(SesIziSecici.Kapali, [-1, 0, 1], sesIstenir: false));
    }

    [Fact]
    public void Sec_SesIsteniyorVeIzZatenAcik_NullDoner()
    {
        Assert.Null(SesIziSecici.Sec(0, [-1, 0, 1], sesIstenir: true));
        Assert.Null(SesIziSecici.Sec(1, [], sesIstenir: true));
    }

    [Fact]
    public void Sec_SesIsteniyorVeIzKapali_IlkGecerliIziSecer()
    {
        Assert.Equal(0, SesIziSecici.Sec(SesIziSecici.Kapali, [0, 1], sesIstenir: true));
        Assert.Equal(2, SesIziSecici.Sec(SesIziSecici.Kapali, [2, 3], sesIstenir: true));
    }

    [Fact]
    public void Sec_SesIsteniyorVeListedeEksiBirIlkSirada_AtlayipGecerliIziSecer()
    {
        // VLC listesinde ilk öğe genellikle -1 ("Disable") olur.
        Assert.Equal(1, SesIziSecici.Sec(SesIziSecici.Kapali, [-1, 1, 2], sesIstenir: true));
    }

    [Fact]
    public void Sec_SesIsteniyorVeSesIziYok_NullDoner()
    {
        Assert.Null(SesIziSecici.Sec(SesIziSecici.Kapali, [], sesIstenir: true));
        Assert.Null(SesIziSecici.Sec(SesIziSecici.Kapali, [-1], sesIstenir: true));
    }
}
