namespace Portal.Testleri;

using System.Text;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;
using Xunit;

public sealed class SarnicAyarlariTestleri : IDisposable
{
    private readonly string _klasor = Directory.CreateTempSubdirectory("SarnicAyar_").FullName;
    private readonly string _kullanici;
    private readonly string _paket;

    public SarnicAyarlariTestleri()
    {
        _kullanici = Path.Combine(_klasor, "kullanici.json");
        _paket = Path.Combine(_klasor, "ayar.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_klasor, true); } catch { }
    }

    private SarnicAyarlari Yukle(params string[] args) => SarnicAyarlari.Yukle(args, _kullanici, _paket);

    [Fact]
    public void HicAyarYok_IlkKurulumGerekir_SorunYok()
    {
        var ayar = Yukle();
        Assert.True(ayar.IlkKurulumGerekli);
        Assert.Null(ayar.EtkinDizin);
        Assert.Empty(ayar.Sorunlar);
    }

    [Fact]
    public void DepodakiBosPaketAyari_IlkKurulumGerekir_SorunYok()
    {
        File.WriteAllText(_paket, """{ "kok": "", "dizin": "", "kurum": "" }""");
        var ayar = Yukle();
        Assert.True(ayar.IlkKurulumGerekli);
        Assert.Empty(ayar.Sorunlar);
    }

    [Fact]
    public void ClickOnceUretimiPaketAyari_OlduguGibiCalisir()
    {
        // Portal.Uygulama.csproj ClickOnceAyarJsonUret hedefinin yazdığı biçim (BOM'lu UTF-8).
        File.WriteAllText(_paket, """
            {
              "kok": "\\\\sunucu\\Dersler",
              "dizin": "\\\\sunucu\\Sarnic-Veri",
              "kurum": "Örnek Kurum"
            }
            """, new UTF8Encoding(true));

        var ayar = Yukle();
        Assert.False(ayar.IlkKurulumGerekli);
        Assert.Equal(@"\\sunucu\Dersler", ayar.Kok);
        Assert.Equal(@"\\sunucu\Sarnic-Veri", ayar.EtkinDizin);
        Assert.Equal("Örnek Kurum", ayar.Kurum);
        Assert.Equal(AyarKaynagi.Paket, ayar.KokKaynagi);
        Assert.Empty(ayar.Sorunlar);
    }

    [Fact]
    public void Oncelik_KomutSatiriKullaniciPaket()
    {
        File.WriteAllText(_paket, """{ "kok": "C:\\Paket", "dizin": "C:\\PaketDizin" }""");
        Assert.Equal(@"C:\Paket", Yukle().Kok);

        File.WriteAllText(_kullanici, """{ "kok": "C:\\Kullanici", "dizin": "D:\\KullaniciDizin", "tema": "acik", "ceviri_goster": true }""");
        var ayar = Yukle();
        Assert.Equal((@"C:\Kullanici", AyarKaynagi.Kullanici), (ayar.Kok, ayar.KokKaynagi));
        Assert.Equal((@"D:\KullaniciDizin", AyarKaynagi.Kullanici), (ayar.EtkinDizin, ayar.DizinKaynagi));
        Assert.Equal(KokYapilandirma.TemaAcik, ayar.Tema);
        Assert.True(ayar.CeviriGoster);

        Assert.Equal((@"C:\Arg", AyarKaynagi.KomutSatiri), (Yukle("--kok", @"C:\Arg").Kok, Yukle("--kok", @"C:\Arg").KokKaynagi));
        Assert.Equal(ayar.EtkinDizin, DizinAyari.Coz(@"C:\Kullanici", _paket, _kullanici));
    }

    [Fact]
    public void GecersizDegerler_YokSayilirAmaBildirilir()
    {
        File.WriteAllText(_paket, """{ "kok": "Dersler", "kurum": 5, "dizn": "C:\\x", "vlcSecenekleri": ["--a", 3] }""");
        File.WriteAllText(_kullanici, """{ "tema": "mor", "ceviri_goster": "evet", "dizin": "C:\\a|b", "eski_alan": 1 }""");

        var ayar = Yukle();
        Assert.Equal("Dersler", ayar.Kok); // eskiden çalışan göreli yol çalışmaya devam eder
        Assert.Null(ayar.Kurum);
        Assert.Equal(["--a"], ayar.VlcSecenekleri!);
        Assert.Equal(KokYapilandirma.TemaKoyu, ayar.Tema);
        Assert.False(ayar.CeviriGoster);
        Assert.Equal(["kok", "kurum", "vlcSecenekleri", "dizn", "dizin", "ceviri_goster", "tema"],
            ayar.Sorunlar.Select(s => s.Alan));
        Assert.Contains("Ayar sorunları:", ayar.Ozet());
    }

    [Fact]
    public void BozukJson_SorunOlur_UzerineYazilincaYedeklenir()
    {
        const string bozuk = "{\n \"kok\": \"C:\\\\x\",\n bozuk";
        File.WriteAllText(_kullanici, bozuk);

        var sorun = Assert.Single(Yukle().Sorunlar);
        Assert.Contains("JSON bozuk (satır 3)", sorun.Aciklama);

        KokYapilandirma.TemaKaydet(KokYapilandirma.TemaAcik, _kullanici);
        Assert.Equal(bozuk, File.ReadAllText(_kullanici + ".bozuk"));
        Assert.Equal(KokYapilandirma.TemaAcik, KokYapilandirma.TemaOku(_kullanici));
        Assert.Empty(Yukle().Sorunlar);
    }

    [Fact]
    public void YanlisTurdeBirAlan_OtekiAyarlariSildirmez()
    {
        File.WriteAllText(_kullanici, """{ "KOK": "C:\\Dersler", "ceviri_goster": "evet", "yabanci": { "a": [1, 2] } }""");
        KokYapilandirma.TemaKaydet(KokYapilandirma.TemaAcik, _kullanici);

        Assert.Equal(@"C:\Dersler", KokYapilandirma.KullaniciKokuOku(_kullanici));
        Assert.Contains("yabanci", File.ReadAllText(_kullanici));

        KokYapilandirma.Kaydet(@"D:\Yeni", _kullanici);
        string metin = File.ReadAllText(_kullanici);
        Assert.Contains("\"kok\"", metin);
        Assert.DoesNotContain("KOK", metin);
    }

    [Fact]
    public void KokDegisince_KokunIcindekiDizinSecimiSilinir_OrtakDepoKalir()
    {
        KokYapilandirma.Kaydet(@"D:\Dersler", _kullanici);
        KokYapilandirma.DizinKaydet(@"d:\dersler\_ozel", _kullanici);
        Assert.Equal(@"d:\dersler\_ozel", Yukle().EtkinDizin);

        // --kok ile geçici olarak başka kök açılınca eski kökün dizini kullanılmaz
        Assert.Equal(AyarKaynagi.Varsayilan, Yukle("--kok", @"E:\Baska").DizinKaynagi);
        Assert.Equal(AyarKaynagi.Kullanici, Yukle().DizinKaynagi);

        KokYapilandirma.Kaydet(@"D:\Dersler2", _kullanici);
        Assert.Equal(AyarKaynagi.Varsayilan, Yukle().DizinKaynagi);

        KokYapilandirma.DizinKaydet(@"\\sunucu\Veri", _kullanici);
        KokYapilandirma.Kaydet(@"E:\Dersler3", _kullanici);
        Assert.Equal(@"\\sunucu\Veri", Yukle().EtkinDizin);

        KokYapilandirma.DizinKaydet(null, _kullanici);
        Assert.Equal(AyarKaynagi.Varsayilan, Yukle().DizinKaynagi);
        Assert.Equal(@"E:\Dersler3", Yukle().Kok);
    }

    [Theory]
    [InlineData(@"D:\Dersler", true)]
    [InlineData(@"\\sunucu\Dersler", true)]
    [InlineData("//sunucu/Dersler", true)]
    [InlineData("Dersler", false)]
    [InlineData("D:Dersler", false)]
    [InlineData("  ", false)]
    [InlineData(null, false)]
    public void TamYolMu(string? yol, bool beklenen) => Assert.Equal(beklenen, SarnicAyarlari.TamYolMu(yol));

    [Fact]
    public void KurulumDenetimi_KokVeDizinDurumlari()
    {
        Assert.Equal(KlasorDurumu.Bos, KurulumDenetimi.KokDenetle(" ").Durum);
        Assert.Equal(KlasorDurumu.Hata, KurulumDenetimi.KokDenetle("Dersler").Durum);
        Assert.Equal(KlasorDurumu.Hata, KurulumDenetimi.KokDenetle(Path.Combine(_klasor, "yok")).Durum);
        Assert.Equal(KlasorDurumu.Uyari, KurulumDenetimi.KokDenetle(_klasor).Durum);
        File.WriteAllText(Path.Combine(_klasor, "a.txt"), "x");
        Assert.Equal(KlasorDurumu.Uygun, KurulumDenetimi.KokDenetle(_klasor).Durum);

        string dizin = Path.Combine(_klasor, "_sarnic");
        Assert.Equal(KlasorDurumu.Uyari, KurulumDenetimi.DizinDenetle(dizin, varsayilan: true).Durum);
        Assert.Equal(KlasorDurumu.Hata, KurulumDenetimi.DizinDenetle(dizin, varsayilan: false).Durum);
        Directory.CreateDirectory(Path.Combine(dizin, "yayin"));
        Assert.Equal(KlasorDurumu.Uyari, KurulumDenetimi.DizinDenetle(dizin, varsayilan: false).Durum);
        File.WriteAllText(Path.Combine(dizin, "yayin", "guncel.txt"), "a.db");
        Assert.Equal(KlasorDurumu.Uygun, KurulumDenetimi.DizinDenetle(dizin, varsayilan: false).Durum);
    }
}
