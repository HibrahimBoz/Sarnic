namespace Portal.Testleri.Dizin;

using Portal.Cekirdek.Dizin;
using Xunit;

/// <summary>
/// Sonuç satırlarındaki dosya türü simgesi ve adı için testler.
/// </summary>
public sealed class DosyaTuruTestleri
{
    [Theory]
    [InlineData("pdf", DosyaTuruGrubu.Pdf)]
    [InlineData(".PDF", DosyaTuruGrubu.Pdf)]
    [InlineData("docx", DosyaTuruGrubu.Metin)]
    [InlineData("XLSX", DosyaTuruGrubu.Tablo)]
    [InlineData("pptx", DosyaTuruGrubu.Sunum)]
    [InlineData("txt", DosyaTuruGrubu.Duz)]
    [InlineData("png", DosyaTuruGrubu.Gorsel)]
    [InlineData("mp4", DosyaTuruGrubu.Video)]
    [InlineData("mp3", DosyaTuruGrubu.Ses)]
    [InlineData("zip", DosyaTuruGrubu.Arsiv)]
    [InlineData("xyz", DosyaTuruGrubu.Diger)]
    [InlineData("", DosyaTuruGrubu.Diger)]
    [InlineData(null, DosyaTuruGrubu.Diger)]
    public void Belirle_UzantiyaGoreGrupDoner(string? uzanti, DosyaTuruGrubu beklenen)
    {
        Assert.Equal(beklenen, DosyaTuru.Belirle(uzanti));
    }

    [Fact]
    public void Belirle_KlasorTuruUzantidanOnceGelir()
    {
        Assert.Equal(DosyaTuruGrubu.Klasor, DosyaTuru.Belirle("pdf", "klasor"));
        Assert.Equal(DosyaTuruGrubu.Pdf, DosyaTuru.Belirle("pdf", "belge"));
    }

    [Fact]
    public void Simge_HerGrupIcinTekKarakterDoner()
    {
        foreach (DosyaTuruGrubu grup in System.Enum.GetValues<DosyaTuruGrubu>())
        {
            string simge = DosyaTuru.Simge(grup);
            Assert.Single(simge);
            Assert.InRange(simge[0], '\uE000', '\uF8FF');
        }
    }

    [Theory]
    [InlineData(DosyaTuruGrubu.Pdf, "pdf", "PDF belgesi")]
    [InlineData(DosyaTuruGrubu.Tablo, "xlsx", "XLSX tablosu")]
    [InlineData(DosyaTuruGrubu.Video, ".mp4", "MP4 videosu")]
    [InlineData(DosyaTuruGrubu.Diger, "abc", "ABC dosyası")]
    [InlineData(DosyaTuruGrubu.Diger, "", "Dosya")]
    [InlineData(DosyaTuruGrubu.Klasor, "", "Klasör")]
    public void Aciklama_OkunurAdVerir(DosyaTuruGrubu grup, string uzanti, string beklenen)
    {
        Assert.Equal(beklenen, DosyaTuru.Aciklama(grup, uzanti));
    }
}
