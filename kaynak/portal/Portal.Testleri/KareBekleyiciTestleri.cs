namespace Portal.Testleri;

using Portal.Cekirdek;
using Xunit;

public class KareBekleyiciTestleri
{
    [Fact]
    public void KareGeldi_Beklemiyorken_FalseDoner()
    {
        var bekleyici = new KareBekleyici();

        Assert.False(bekleyici.Bekliyor);
        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(10.5, goruntuVar: true));
    }

    [Fact]
    public void KareGeldi_EskiZaman_GeriVeIleriSarma_YokSayilir()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(50.0);

        // Geri sarma: oynatıcı henüz eski ileri konumda (> hedef + 5)
        Assert.False(bekleyici.KareGeldi(120.0, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(120.5, goruntuVar: true));

        // İleri sarma: oynatıcı henüz eski geri konumda (< hedef - 1)
        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(10.5, goruntuVar: true));
        Assert.True(bekleyici.Bekliyor);
    }

    [Fact]
    public void KareGeldi_PencereDisinaCikinca_IlkOkumayiUnutur()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(50.0);

        Assert.False(bekleyici.KareGeldi(50.0, goruntuVar: true));
        // Pencere dışına sapma ilk okumayı sıfırlar
        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: true));
        // Pencereye dönüş yeni ilk okuma olur, hemen true dönmez
        Assert.False(bekleyici.KareGeldi(50.5, goruntuVar: true));
        Assert.True(bekleyici.KareGeldi(50.6, goruntuVar: true));
        Assert.False(bekleyici.Bekliyor);
    }

    [Fact]
    public void KareGeldi_IlkOkumadaFalse_IlerleyinceTrueVeBekliyorFalse()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(20.0);

        Assert.True(bekleyici.Bekliyor);
        Assert.False(bekleyici.KareGeldi(20.0, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(20.05, goruntuVar: true));
        Assert.True(bekleyici.Bekliyor);

        Assert.True(bekleyici.KareGeldi(20.09, goruntuVar: true));
        Assert.False(bekleyici.Bekliyor);
        Assert.False(bekleyici.KareGeldi(20.2, goruntuVar: true));
    }

    [Fact]
    public void KareGeldi_DonukZamanda_HepFalseDoner()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(15.0);

        for (int i = 0; i < 10; i++)
        {
            Assert.False(bekleyici.KareGeldi(15.0, goruntuVar: true));
        }

        Assert.True(bekleyici.Bekliyor);
    }

    [Fact]
    public void KareGeldi_PencereIcindeGeriGidince_IlkOkumayiGunceller()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(30.0);

        Assert.False(bekleyici.KareGeldi(30.5, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(30.0, goruntuVar: true));
        Assert.False(bekleyici.KareGeldi(30.05, goruntuVar: true));
        Assert.True(bekleyici.KareGeldi(30.09, goruntuVar: true));
        Assert.False(bekleyici.Bekliyor);
    }

    [Fact]
    public void KareGeldi_Goruntusuz_BirSaniyeKuraliUygulanir()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(10.0);

        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: false));
        Assert.False(bekleyici.KareGeldi(10.5, goruntuVar: false));
        Assert.False(bekleyici.KareGeldi(10.99, goruntuVar: false));
        Assert.True(bekleyici.Bekliyor);

        Assert.True(bekleyici.KareGeldi(11.0, goruntuVar: false));
        Assert.False(bekleyici.Bekliyor);
    }

    [Fact]
    public void Iptal_BeklemeyiSonlandirir()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(10.0);
        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: true));

        bekleyici.Iptal();

        Assert.False(bekleyici.Bekliyor);
        Assert.False(bekleyici.KareGeldi(10.5, goruntuVar: true));
    }

    [Fact]
    public void Basla_YenidenCagrilinca_IlkOkumayiSifirlar()
    {
        var bekleyici = new KareBekleyici();
        bekleyici.Basla(10.0);
        Assert.False(bekleyici.KareGeldi(10.0, goruntuVar: true));

        bekleyici.Basla(10.0);

        // İlk okuma sıfırlandığı için bu okuma yeni başlangıç olur
        Assert.False(bekleyici.KareGeldi(10.5, goruntuVar: true));
        Assert.True(bekleyici.Bekliyor);
        Assert.True(bekleyici.KareGeldi(10.6, goruntuVar: true));
        Assert.False(bekleyici.Bekliyor);
    }
}
