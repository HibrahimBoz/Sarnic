namespace Portal.Testleri;

using Portal.Cekirdek;
using Xunit;

/// <summary>Günlük tek ve durağandır; bu koleksiyondaki testler birbirini beklesin.</summary>
[CollectionDefinition("Gunluk", DisableParallelization = true)]
public sealed class GunlukKoleksiyonu;

[Collection("Gunluk")]
public sealed class GunlukTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "SarnicGunluk_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Gunluk.Durdur();
        try { Directory.Delete(_klasor, true); } catch { }
    }

    private string Metin() => File.ReadAllText(Path.Combine(_klasor, Gunluk.DosyaAdi));

    [Fact]
    public void Baslatilmadan_HicbirSeyYazmaz()
    {
        Gunluk.Durdur();
        Gunluk.Hata("Test", "yazılmamalı", new InvalidOperationException());
        Assert.Null(Gunluk.Klasor);
        Assert.False(Directory.Exists(_klasor));
    }

    [Fact]
    public void Hata_DuzeyKaynakVeIstisnaylaYazilir()
    {
        Gunluk.Baslat(_klasor);
        Gunluk.Bilgi("Ayar", "Şifresiz Türkçe ileti ığüşöç");
        Gunluk.Hata("Dizin", "Açılamadı", new IOException("disk yok"));

        string metin = Metin();
        Assert.Contains("[BİLGİ] [Ayar] Şifresiz Türkçe ileti ığüşöç", metin);
        Assert.Contains("[HATA] [Dizin] Açılamadı", metin);
        Assert.Contains("System.IO.IOException: disk yok", metin);
    }

    [Fact]
    public void DosyaDolunca_Doner_VeEnEskiSilinir()
    {
        Gunluk.Baslat(_klasor, enCokBayt: 2000, dosyaSayisi: 3);
        for (int i = 0; i < 200; i++)
        {
            Gunluk.Bilgi("Test", $"kayıt {i:000}");
        }

        var dosyalar = Gunluk.Dosyalar();
        Assert.Equal(["sarnic.log", "sarnic.1.log", "sarnic.2.log"], dosyalar.Select(Path.GetFileName));
        Assert.All(dosyalar, d => Assert.True(new FileInfo(d).Length <= 2000));
        Assert.Contains("kayıt 199", Metin());
        Assert.DoesNotContain(dosyalar, d => File.ReadAllText(d).Contains("kayıt 000"));
    }

    [Fact]
    public void AyniKayit_KisaSuredeBirKezYazilir_SonraSayisiylaYazilir()
    {
        var onceki = Gunluk.TekrarAraligi;
        try
        {
            Gunluk.TekrarAraligi = TimeSpan.FromMilliseconds(300);
            Gunluk.Baslat(_klasor);
            for (int i = 0; i < 50; i++)
            {
                Gunluk.Uyari("Oynatıcı", "döngüde hata");
            }

            Assert.Single(File.ReadAllLines(Path.Combine(_klasor, Gunluk.DosyaAdi)));
            Thread.Sleep(400);
            Gunluk.Uyari("Oynatıcı", "döngüde hata");
            Assert.Contains("(bundan önce 49 kez daha)", Metin());
        }
        finally
        {
            Gunluk.TekrarAraligi = onceki;
        }
    }

    [Fact]
    public void YazilamayanKlasor_IstisnaFirlatmaz()
    {
        Directory.CreateDirectory(_klasor);
        string dosya = Path.Combine(_klasor, "klasor_degil");
        File.WriteAllText(dosya, "x");
        Gunluk.Baslat(dosya);
        Gunluk.Hata("Test", "ileti", new Exception("x"));
        Assert.Equal("x", File.ReadAllText(dosya));
    }

    [Fact]
    public void AyniDosyayaIkiYazarAyniAndaYazabilir()
    {
        Gunluk.Baslat(_klasor);
        Gunluk.Bilgi("Test", "ilk");
        using (new FileStream(Path.Combine(_klasor, Gunluk.DosyaAdi), FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            Gunluk.Bilgi("Test", "ikinci");
        }

        Assert.Contains("ikinci", Metin());
    }

    [Theory]
    [InlineData("parola=gizli123 kaldı", "parola=*** kaldı")]
    [InlineData("\"ParolaOzeti\": \"iki sözcük\", \"x\": 1", "\"ParolaOzeti\": ***, \"x\": 1")]
    [InlineData("--http-password=abc", "--http-password=***")]
    [InlineData("SQLite Error 1: 'near \"gizli sorgu\": syntax error'.", "SQLite Error 1: 'near \"***\": syntax error'.")]
    [InlineData("Parola penceresi açıldı", "Parola penceresi açıldı")]
    public void Maskele_ParolaVeSorguyuGizler(string girdi, string beklenen)
    {
        Assert.Equal(beklenen, GizliBilgi.Maskele(girdi));
    }

    [Fact]
    public void KullaniciKlasoru_DuzVeJsonYazimindaGizlenir()
    {
        Assert.Equal(@"%USERPROFILE%\Desktop | %USERPROFILE%\\x",
            GizliBilgi.KullaniciKlasorunuGizle(@"C:\Users\ali\Desktop | c:\\users\\ALI\\x", @"C:\Users\ali"));
    }
}
