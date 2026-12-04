namespace Portal.Testleri;

using System.Text;
using Portal.Cekirdek;
using Xunit;

/// <summary>
/// ClickOnce sessiz güncelleme denetimi (ortam çözümleme, manifest konumu, XML sürüm ayrıştırma ve denetim) testleri.
/// </summary>
public sealed class GuncellemeDenetimiTestleri : IDisposable
{
    private readonly string _geciciKlasor;

    public GuncellemeDenetimiTestleri()
    {
        _geciciKlasor = Path.Combine(Path.GetTempPath(), "Sarnic_GuncelTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_geciciKlasor);
    }

    public void Dispose()
    {
        if (Directory.Exists(_geciciKlasor))
        {
            try
            {
                Directory.Delete(_geciciKlasor, true);
            }
            catch
            {
                // Test temizliği hatasını yut
            }
        }
    }

    private static string ManifestXml(string surum, string? icBagimlilikSurumu = null)
    {
        string bagimlilik = icBagimlilikSurumu is null
            ? string.Empty
            : $@"  <dependency>
    <dependentAssembly>
      <assemblyIdentity name=""Sarnic.exe"" version=""{icBagimlilikSurumu}"" />
    </dependentAssembly>
  </dependency>";

        return $@"<?xml version=""1.0"" encoding=""utf-8""?>
<asmv1:assembly xsi:schemaLocation=""urn:schemas-microsoft-com:asm.v1 assembly.adaptive.xsd"" manifestVersion=""1.0""
    xmlns:asmv1=""urn:schemas-microsoft-com:asm.v1""
    xmlns=""urn:schemas-microsoft-com:asm.v2""
    xmlns:xsi=""http://www.w3.org/2001/XMLSchema-instance"">
  <assemblyIdentity name=""Sarnic.application"" version=""{surum}"" publicKeyToken=""0000000000000000"" language=""neutral"" processorArchitecture=""msil"" />
{bagimlilik}
</asmv1:assembly>";
    }

    [Fact]
    public void HedefCoz_OrtamDegiskeniYoksa_NullDondurur()
    {
        var hedef = GuncellemeDenetimi.HedefCoz(_ => null);

        Assert.Null(hedef);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("false")]
    [InlineData("1")]
    public void HedefCoz_IsNetworkDeployedTrueDegilse_NullDondurur(string? agDegeri)
    {
        var ortam = new Dictionary<string, string?>
        {
            ["ClickOnce_IsNetworkDeployed"] = agDegeri,
            ["ClickOnce_CurrentVersion"] = "1.0.0.0",
            ["ClickOnce_UpdateLocation"] = @"\\sunucu\Sarnic\Sarnic.application"
        };

        var hedef = GuncellemeDenetimi.HedefCoz(k => ortam.GetValueOrDefault(k));

        Assert.Null(hedef);
    }

    [Fact]
    public void HedefCoz_UpdateLocationVarIken_HedefDondurur()
    {
        var ortam = new Dictionary<string, string?>
        {
            ["ClickOnce_IsNetworkDeployed"] = " TRUE ",
            ["ClickOnce_CurrentVersion"] = " 1.0.0.0 ",
            ["ClickOnce_UpdateLocation"] = @" \\sunucu\Sarnic\Sarnic.application ",
            ["ClickOnce_ActivationUri"] = @"\\baska\Sarnic.application"
        };

        var hedef = GuncellemeDenetimi.HedefCoz(k => ortam.GetValueOrDefault(k));

        Assert.NotNull(hedef);
        Assert.Equal(new Version(1, 0, 0, 0), hedef!.Mevcut);
        Assert.Equal(@"\\sunucu\Sarnic\Sarnic.application", hedef.Konum);
    }

    [Fact]
    public void HedefCoz_UpdateLocationYoksa_ActivationUriKullanir()
    {
        var ortam = new Dictionary<string, string?>
        {
            ["ClickOnce_IsNetworkDeployed"] = "true",
            ["ClickOnce_CurrentVersion"] = "1.2.3.4",
            ["ClickOnce_ActivationUri"] = "file:///C:/yayin/Sarnic.application"
        };

        var hedef = GuncellemeDenetimi.HedefCoz(k => ortam.GetValueOrDefault(k));

        Assert.NotNull(hedef);
        Assert.Equal(new Version(1, 2, 3, 4), hedef!.Mevcut);
        Assert.Equal("file:///C:/yayin/Sarnic.application", hedef.Konum);
    }

    [Fact]
    public void HedefCoz_SurumGecersizVeyaKonumYoksa_NullDondurur()
    {
        var gecersizSurum = new Dictionary<string, string?>
        {
            ["ClickOnce_IsNetworkDeployed"] = "true",
            ["ClickOnce_CurrentVersion"] = "bozuk",
            ["ClickOnce_UpdateLocation"] = @"C:\yayin\Sarnic.application"
        };
        Assert.Null(GuncellemeDenetimi.HedefCoz(k => gecersizSurum.GetValueOrDefault(k)));

        var konumsuz = new Dictionary<string, string?>
        {
            ["ClickOnce_IsNetworkDeployed"] = "true",
            ["ClickOnce_CurrentVersion"] = "1.0.0.0"
        };
        Assert.Null(GuncellemeDenetimi.HedefCoz(k => konumsuz.GetValueOrDefault(k)));
    }

    [Fact]
    public void ManifestKonumu_FileUri_YerelYolaCevirir()
    {
        string dosya = Path.Combine(_geciciKlasor, "Sarnic.application");
        string uri = new Uri(dosya).AbsoluteUri;

        string? sonuc = GuncellemeDenetimi.ManifestKonumu(uri);

        Assert.Equal(dosya, sonuc);
    }

    [Fact]
    public void ManifestKonumu_FileUriUnc_UncYolaCevirir()
    {
        string? sonuc = GuncellemeDenetimi.ManifestKonumu("file://sunucu/Sarnic/Sarnic.application?kaynak=test");

        Assert.Equal(@"\\sunucu\Sarnic\Sarnic.application", sonuc);
    }

    [Fact]
    public void ManifestKonumu_KlasordeTekApplication_DosyaYolunuDondurur()
    {
        string dosya = Path.Combine(_geciciKlasor, "Sarnic.application");
        File.WriteAllText(dosya, ManifestXml("1.0.0.1"), Encoding.UTF8);

        string? sonuc = GuncellemeDenetimi.ManifestKonumu(_geciciKlasor);

        Assert.Equal(dosya, sonuc);
    }

    [Fact]
    public void ManifestKonumu_KlasordeIkiApplication_NullDondurur()
    {
        File.WriteAllText(Path.Combine(_geciciKlasor, "Sarnic.application"), ManifestXml("1.0.0.1"), Encoding.UTF8);
        File.WriteAllText(Path.Combine(_geciciKlasor, "Diger.application"), ManifestXml("1.0.0.1"), Encoding.UTF8);

        string? sonuc = GuncellemeDenetimi.ManifestKonumu(_geciciKlasor);

        Assert.Null(sonuc);
    }

    [Fact]
    public void ManifestKonumu_BosKlasorVeyaOlmayanKlasor_NullDondurur()
    {
        Assert.Null(GuncellemeDenetimi.ManifestKonumu(_geciciKlasor));
        Assert.Null(GuncellemeDenetimi.ManifestKonumu(Path.Combine(_geciciKlasor, "olmayan_klasor")));
        Assert.Null(GuncellemeDenetimi.ManifestKonumu("   "));
    }

    [Fact]
    public void ManifestKonumu_HttpAdresiVeGecersizSema_DogruIsler()
    {
        Assert.Equal(
            "https://icag.kurum/sarnic/Sarnic.application",
            GuncellemeDenetimi.ManifestKonumu("https://icag.kurum/sarnic/Sarnic.application?t=1"));
        Assert.Null(GuncellemeDenetimi.ManifestKonumu("https://icag.kurum/sarnic/index.html"));
        Assert.Null(GuncellemeDenetimi.ManifestKonumu("ftp://icag.kurum/Sarnic.application"));
    }

    [Fact]
    public void ManifestSurumu_IlkAssemblyIdentitySurumunuAlir_BozukXmlNullDondurur()
    {
        string xml = ManifestXml("1.0.0.1", icBagimlilikSurumu: "9.9.9.9");

        Assert.Equal(new Version(1, 0, 0, 1), GuncellemeDenetimi.ManifestSurumu(xml));
        Assert.Null(GuncellemeDenetimi.ManifestSurumu("<bozuk"));
        Assert.Null(GuncellemeDenetimi.ManifestSurumu("<root />"));
        Assert.Null(GuncellemeDenetimi.ManifestSurumu(""));
    }

    [Fact]
    public void YeniMi_BuyukYeni_EsitVeEskiDegil_NullFalse()
    {
        Assert.True(GuncellemeDenetimi.YeniMi(new Version(1, 0, 0, 0), new Version(1, 0, 0, 1)));
        Assert.False(GuncellemeDenetimi.YeniMi(new Version(1, 0, 0, 0), new Version(1, 0, 0, 0)));
        Assert.False(GuncellemeDenetimi.YeniMi(new Version(1, 0, 0, 1), new Version(1, 0, 0, 0)));
        Assert.False(GuncellemeDenetimi.YeniMi(null, new Version(1, 0, 0, 1)));
        Assert.False(GuncellemeDenetimi.YeniMi(new Version(1, 0, 0, 0), null));
    }

    [Fact]
    public async Task DenetleAsync_YeniSurumVarIken_SurumVeManifestDondurur()
    {
        string manifestYolu = Path.Combine(_geciciKlasor, "Sarnic.application");
        File.WriteAllText(manifestYolu, ManifestXml("1.0.0.1"), Encoding.UTF8);

        var hedef = new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 0), _geciciKlasor);
        var sonuc = await GuncellemeDenetimi.DenetleAsync(hedef, CancellationToken.None);

        Assert.NotNull(sonuc);
        Assert.Equal(new Version(1, 0, 0, 1), sonuc!.Value.Surum);
        Assert.Equal(manifestYolu, sonuc.Value.Manifest);
    }

    [Fact]
    public async Task DenetleAsync_AyniVeyaEskiSurumde_NullDondurur()
    {
        string manifestYolu = Path.Combine(_geciciKlasor, "Sarnic.application");
        File.WriteAllText(manifestYolu, ManifestXml("1.0.0.0"), Encoding.UTF8);

        var ayni = await GuncellemeDenetimi.DenetleAsync(
            new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 0), manifestYolu),
            CancellationToken.None);
        var eski = await GuncellemeDenetimi.DenetleAsync(
            new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 2), manifestYolu),
            CancellationToken.None);

        Assert.Null(ayni);
        Assert.Null(eski);
    }

    [Fact]
    public async Task DenetleAsync_ErisilemeyenKonumVeyaBozukManifest_SessizceNullDondurur()
    {
        string olmayan = Path.Combine(_geciciKlasor, "olmayan", "Sarnic.application");
        var erisilemez = await GuncellemeDenetimi.DenetleAsync(
            new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 0), olmayan),
            CancellationToken.None);
        Assert.Null(erisilemez);

        string bozukYol = Path.Combine(_geciciKlasor, "bozuk.application");
        File.WriteAllText(bozukYol, "bu xml degil", Encoding.UTF8);
        var bozuk = await GuncellemeDenetimi.DenetleAsync(
            new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 0), bozukYol),
            CancellationToken.None);
        Assert.Null(bozuk);
    }

    [Fact]
    public async Task DenetleAsync_FileUriIle_YeniSurumuBulur()
    {
        string manifestYolu = Path.Combine(_geciciKlasor, "Sarnic.application");
        File.WriteAllText(manifestYolu, ManifestXml("1.0.1.0"), Encoding.UTF8);

        var hedef = new GuncellemeDenetimi.Hedef(new Version(1, 0, 0, 0), new Uri(manifestYolu).AbsoluteUri);
        var sonuc = await GuncellemeDenetimi.DenetleAsync(hedef, CancellationToken.None);

        Assert.NotNull(sonuc);
        Assert.Equal(new Version(1, 0, 1, 0), sonuc!.Value.Surum);
        Assert.Equal(manifestYolu, sonuc.Value.Manifest);
    }
}
