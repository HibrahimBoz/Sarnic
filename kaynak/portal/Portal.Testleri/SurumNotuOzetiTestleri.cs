namespace Portal.Testleri;

using System.Text;
using Portal.Cekirdek;
using Xunit;

/// <summary>
/// Sürüm notu ayrıştırma, dosya okuma ve yenilik rozeti mantığı testleri.
/// </summary>
public sealed class SurumNotuOzetiTestleri : IDisposable
{
    private readonly string _geciciKlasor;

    public SurumNotuOzetiTestleri()
    {
        _geciciKlasor = Path.Combine(Path.GetTempPath(), "Sarnic_SurumNotuTest_" + Guid.NewGuid().ToString("N"));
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

    [Fact]
    public void Ayristir_CokSurumluMetinde_YalnizIlkSurumunMaddeleriniAlir()
    {
        const string metin = "\uFEFF" +
            "[v1.0.0.1] - 2026-12-10\r\n" +
            "• Sessiz güncelleme denetimi eklendi. Açılış beklemez.\r\n" +
            "  Devam satırı aynı maddeye eklenir.\r\n" +
            "  ────────────────────────\r\n" +
            "• İkinci yenilik maddesi.\r\n" +
            "\r\n" +
            "[v1.0.0.0] - 2026-12-04\r\n" +
            "• Eski sürüm maddesi dahil edilmemeli.\r\n";

        var ozet = SurumNotuOzeti.Ayristir(metin);

        Assert.NotNull(ozet);
        Assert.Equal("1.0.0.1", ozet!.Surum);
        Assert.Equal("2026-12-10", ozet.Tarih);
        Assert.Equal("Sessiz güncelleme denetimi eklendi.", ozet.Baslik);
        Assert.Equal(2, ozet.Maddeler.Count);
        Assert.Equal("Sessiz güncelleme denetimi eklendi. Açılış beklemez. Devam satırı aynı maddeye eklenir.", ozet.Maddeler[0]);
        Assert.Equal("İkinci yenilik maddesi.", ozet.Maddeler[1]);
    }

    [Fact]
    public void Ayristir_BaslikYoksaVeyaBosIse_NullDondurur()
    {
        Assert.Null(SurumNotuOzeti.Ayristir(""));
        Assert.Null(SurumNotuOzeti.Ayristir("• Başlıksız madde"));
    }

    [Fact]
    public void Ayristir_MaddeYoksa_BosListeVeVarsayilanBaslikDondurur()
    {
        var ozet = SurumNotuOzeti.Ayristir("[v1.0.0.0] - 2026-12-04\n");

        Assert.NotNull(ozet);
        Assert.Equal("1.0.0.0", ozet!.Surum);
        Assert.Equal("(madde yok)", ozet.Baslik);
        Assert.Empty(ozet.Maddeler);
    }

    [Fact]
    public void Kisalt_UzunMaddeyi90KarakterdeKisaltir()
    {
        string uzun = new('a', 120);
        string kisaltilmis = SurumNotuOzeti.Kisalt(uzun);

        Assert.True(kisaltilmis.Length <= 90);
        Assert.EndsWith("…", kisaltilmis);
    }

    [Fact]
    public void Oku_VarOlanDosyadanOkur_OlmayanDosyadaNullDondurur()
    {
        string dosyaYolu = Path.Combine(_geciciKlasor, "surum_notlari.txt");
        File.WriteAllText(dosyaYolu, "[v1.0.0.0] - 2026-12-04\n• İlk sürüm.\n", Encoding.UTF8);

        var ozet = SurumNotuOzeti.Oku(dosyaYolu);
        Assert.NotNull(ozet);
        Assert.Equal("1.0.0.0", ozet!.Surum);
        Assert.Single(ozet.Maddeler);
        Assert.Equal("İlk sürüm.", ozet.Maddeler[0]);

        Assert.Null(SurumNotuOzeti.Oku(Path.Combine(_geciciKlasor, "yok.txt")));
    }

    [Fact]
    public void YeniMi_FarkliVeyaNullIseTrue_EsitIseFalse()
    {
        Assert.True(SurumNotuOzeti.YeniMi(null, "1.0.0.0"));
        Assert.True(SurumNotuOzeti.YeniMi("", "1.0.0.0"));
        Assert.True(SurumNotuOzeti.YeniMi("1.0.0.0", "1.0.0.1"));
        Assert.False(SurumNotuOzeti.YeniMi("1.0.0.0", "1.0.0.0"));
        Assert.False(SurumNotuOzeti.YeniMi(" 1.0.0.0 ", "1.0.0.0"));
    }
}
