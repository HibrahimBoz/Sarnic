using System.IO.Compression;
using System.Windows;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Xunit;

namespace Portal.ArayuzTestleri;

/// <summary>İlk açılış sihirbazı, var olan ayarla açılış, Ayarlar'daki dizin seçimi ve tanı paketi penceresi.</summary>
[Collection("WPF")]
public sealed class KurulumVeTaniTestleri : IDisposable
{
    private readonly WpfOturumuFixture _oturum;
    private readonly string _klasor = Directory.CreateTempSubdirectory("SarnicKurulum_").FullName;
    private readonly string _kullanici;
    private readonly string _paket;

    public KurulumVeTaniTestleri(WpfOturumuFixture oturum)
    {
        _oturum = oturum;
        _kullanici = Path.Combine(_klasor, "kullanici.json");
        _paket = Path.Combine(_klasor, "ayar.json");
        IlkKurulumPenceresi.DenetimGecikmesi = TimeSpan.Zero;
        AyarlarPenceresi.KullaniciAyarYolu = _kullanici;
    }

    public void Dispose()
    {
        AyarlarPenceresi.KullaniciAyarYolu = null;
        try { Directory.Delete(_klasor, true); } catch { }
    }

    private string KlasorKur(string ad, bool dizinli = false)
    {
        string yol = Path.Combine(_klasor, ad);
        Directory.CreateDirectory(yol);
        File.WriteAllText(Path.Combine(yol, "ders.txt"), "x");
        if (dizinli)
        {
            Directory.CreateDirectory(Path.Combine(yol, "yayin"));
            File.WriteAllText(Path.Combine(yol, "yayin", "guncel.txt"), "a.db");
        }

        return yol;
    }

    private static (string?, string?) SihirbazAcilmamali(SarnicAyarlari ayar)
        => throw new InvalidOperationException("Sihirbaz var olan ayarla açılmamalı.");

    [Fact]
    public void VarOlanKullaniciAyari_SihirbazAcilmaz_DosyaDegismez()
    {
        string kok = KlasorKur("Dersler");
        string json = $$"""
            {
              "kok": {{System.Text.Json.JsonSerializer.Serialize(kok)}},
              "ceviri_goster": true,
              "son_gorulen_surum": "1.0.0.0",
              "tema": "acik",
              "bilinmeyen": 7
            }
            """;
        File.WriteAllText(_kullanici, json);

        Assert.Equal(kok, App.KokuBelirle([], SihirbazAcilmamali, _kullanici, _paket));
        Assert.Equal(json, File.ReadAllText(_kullanici));
    }

    [Fact]
    public void VarOlanPaketAyari_SihirbazAcilmaz_KullaniciDosyasiOlusmaz()
    {
        string kok = KlasorKur("Dersler");
        File.WriteAllText(_paket, $$"""{ "kok": {{System.Text.Json.JsonSerializer.Serialize(kok)}}, "dizin": "", "kurum": "K" }""");

        Assert.Equal(kok, App.KokuBelirle([], SihirbazAcilmamali, _kullanici, _paket));
        Assert.False(File.Exists(_kullanici));
    }

    [Fact]
    public void IlkAcilis_SihirbazSonucuKaydedilir_VazgecilirseYazilmaz()
    {
        Assert.Null(App.KokuBelirle([], _ => (null, null), _kullanici, _paket));
        Assert.False(File.Exists(_kullanici));

        string kok = KlasorKur("Dersler");
        string depo = KlasorKur("Depo", dizinli: true);
        Assert.Equal(kok, App.KokuBelirle([], _ => (kok, depo), _kullanici, _paket));

        var ayar = SarnicAyarlari.Yukle(null, _kullanici, _paket);
        Assert.Equal((kok, depo), (ayar.Kok, ayar.EtkinDizin));
        Assert.Equal(kok, App.KokuBelirle([], SihirbazAcilmamali, _kullanici, _paket));
    }

    /// <summary>Sihirbazı gerçek modal döngüsünde açar; eylem pencere yüklenince çalışır.</summary>
    private bool? SihirbazdaCalistir(string? paketDizin, Action<IlkKurulumPenceresi> eylem, out string? kok, out string? dizin)
    {
        bool? sonuc = null;
        string? k = null, d = null;
        _oturum.StaCalistir(() =>
        {
            var pencere = new IlkKurulumPenceresi(paketDizin);
            Exception? hata = null;
            pencere.ContentRendered += (_, _) =>
            {
                try
                {
                    eylem(pencere);
                }
                catch (Exception ex)
                {
                    hata = ex;
                }
                finally
                {
                    if (pencere.IsVisible)
                    {
                        pencere.Close();
                    }
                }
            };
            sonuc = pencere.ShowDialog();
            if (hata is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(hata).Throw();
            }

            (k, d) = (pencere.SecilenKok, pencere.SecilenDizin);
        });
        (kok, dizin) = (k, d);
        return sonuc;
    }

    private static void IleriBekle(IlkKurulumPenceresi pencere)
        => DispatcherPompa.Bekle(() => pencere.IleriDugmesi.IsEnabled, hataIletisi: "İleri düğmesi açılmadı.");

    [Fact]
    public void Sihirbaz_GecersizYoldaIlerlemez_VarsayilanDizinleBiter()
    {
        string kok = KlasorKur("Dersler");
        bool? sonuc = SihirbazdaCalistir(null, p =>
        {
            Assert.False(p.IleriDugmesi.IsEnabled);
            p.KokKutusu.Text = Path.Combine(_klasor, "yok");
            DispatcherPompa.Bekle(() => p.KokDurumu.Text.Contains("bulunamadı"));
            Assert.False(p.IleriDugmesi.IsEnabled);

            p.KokKutusu.Text = kok;
            IleriBekle(p);
            Assert.Equal("Klasöre erişildi.", p.KokDurumu.Text);
            GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);

            Assert.True(p.DizinAdimindaMi);
            Assert.True(p.KokIciDugmesi.IsChecked);
            Assert.Equal(Path.Combine(kok, "_sarnic"), p.DizinKutusu.Text);
            IleriBekle(p);
            Assert.Contains("Henüz dizin yok", p.DizinDurumu.Text);
            Assert.Equal("Başla", p.IleriDugmesi.Content);
            GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);
        }, out string? secilenKok, out string? secilenDizin);

        Assert.True(sonuc);
        Assert.Equal(kok, secilenKok);
        Assert.Null(secilenDizin);
    }

    [Fact]
    public void Sihirbaz_BaskaDizinSecilir_GeriDonulunceSecimKorunur()
    {
        string kok = KlasorKur("Dersler");
        string depo = KlasorKur("Depo", dizinli: true);
        var onceki = IlkKurulumPenceresi.KlasorSec;
        try
        {
            string donecek = kok;
            IlkKurulumPenceresi.KlasorSec = (_, _, _) => donecek;
            bool? sonuc = SihirbazdaCalistir(null, p =>
            {
                GirdiYardimcisi.DugmeyeTikla(p.KokGozatDugmesi);
                IleriBekle(p);
                GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);

                donecek = depo;
                GirdiYardimcisi.DugmeyeTikla(p.BaskaKlasorDugmesi);
                DispatcherPompa.OlaylariIsle();
                Assert.False(p.IleriDugmesi.IsEnabled);
                GirdiYardimcisi.DugmeyeTikla(p.DizinGozatDugmesi);
                IleriBekle(p);
                Assert.StartsWith("Hazır dizin bulundu", p.DizinDurumu.Text);

                GirdiYardimcisi.DugmeyeTikla(p.GeriDugmesi);
                Assert.False(p.DizinAdimindaMi);
                Assert.True(p.IleriDugmesi.IsEnabled);
                GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);
                Assert.Equal(depo, p.DizinKutusu.Text);
                IleriBekle(p);
                GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);
            }, out string? secilenKok, out string? secilenDizin);

            Assert.True(sonuc);
            Assert.Equal((kok, depo), (secilenKok, secilenDizin));
        }
        finally
        {
            IlkKurulumPenceresi.KlasorSec = onceki;
        }
    }

    [Fact]
    public void Sihirbaz_PaketDizini_HazirGelir_AyricaKaydedilmez()
    {
        string kok = KlasorKur("Dersler");
        string depo = KlasorKur("Depo", dizinli: true);
        bool? sonuc = SihirbazdaCalistir(depo, p =>
        {
            p.KokKutusu.Text = kok;
            IleriBekle(p);
            GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);
            Assert.True(p.BaskaKlasorDugmesi.IsChecked);
            Assert.Equal(depo, p.DizinKutusu.Text);
            IleriBekle(p);
            GirdiYardimcisi.DugmeyeTikla(p.IleriDugmesi);
        }, out _, out string? secilenDizin);

        Assert.True(sonuc);
        Assert.Null(secilenDizin);
    }

    [Fact]
    public void Ayarlar_DizinDegistirVeVarsayilanaDon_KaydedilirVeHemenBildirilir()
    {
        string kok = KlasorKur("Dersler");
        string depo = KlasorKur("Depo", dizinli: true);
        KokYapilandirma.Kaydet(kok, _kullanici);
        var onceki = AyarlarPenceresi.DizinKlasoruSec;
        try
        {
            AyarlarPenceresi.DizinKlasoruSec = _ => depo;
            _oturum.StaCalistir(() =>
            {
                int bildirim = 0;
                var pencere = new AyarlarPenceresi(
                    kok,
                    () => SarnicAyarlari.Yukle(null, _kullanici, _paket).EtkinDizin!,
                    () => Task.FromResult<string?>(null),
                    () => bildirim++);
                pencere.Show();
                DispatcherPompa.OlaylariIsle();
                Assert.Equal(Visibility.Collapsed, pencere.DizinSifirlaDugmesi.Visibility);

                GirdiYardimcisi.DugmeyeTikla(pencere.DizinDegistirDugmesi);
                DispatcherPompa.Bekle(() => bildirim == 1);
                Assert.Equal(depo, pencere.DizinYoluKutusu.Text);
                Assert.Equal(Visibility.Visible, pencere.DizinSifirlaDugmesi.Visibility);

                GirdiYardimcisi.DugmeyeTikla(pencere.DizinSifirlaDugmesi);
                Assert.Equal(2, bildirim);
                Assert.Equal(Path.Combine(kok, "_sarnic"), pencere.DizinYoluKutusu.Text);
                Assert.Equal(kok, KokYapilandirma.KullaniciKokuOku(_kullanici));
                pencere.Close();
            });
        }
        finally
        {
            AyarlarPenceresi.DizinKlasoruSec = onceki;
        }
    }

    [Fact]
    public void TaniPaketi_IcerikGosterilir_IsaretiKaldirilanYazilmaz()
    {
        string hedef = Path.Combine(_klasor, "paket.zip");
        var onceki = TaniPaketiPenceresi.KayitYeriSec;
        try
        {
            TaniPaketiPenceresi.KayitYeriSec = (_, ad) => ad.StartsWith("Sarnic-tani-") ? hedef : null;
            _oturum.StaCalistir(() =>
            {
                AramaPenceresi.SurecBaslat = _ => { };
                var pencere = new TaniPaketiPenceresi(() =>
                    [new("sistem.txt", "Sistem", "sistem metni"), new("sarnic.log", "Günlük", "günlük metni")]);
                pencere.Show();
                DispatcherPompa.Bekle(() => pencere.KaydetDugmesi.IsEnabled);
                Assert.Equal("sistem metni", pencere.OnizlemeKutusu.Text);
                pencere.OgeListesi.SelectedIndex = 1;
                Assert.Equal("günlük metni", pencere.OnizlemeKutusu.Text);

                pencere.Ogeler[1].Secili = false;
                Assert.Equal("1 / 2 dosya pakete girecek", pencere.DurumMetni.Text);
                GirdiYardimcisi.DugmeyeTikla(pencere.KaydetDugmesi);
                DispatcherPompa.Bekle(() => pencere.DurumMetni.Text.StartsWith("Kaydedildi"));
                pencere.Close();
            });

            using var zip = ZipFile.OpenRead(hedef);
            Assert.Equal([TaniPaketi.OkuBeniAdi, "sistem.txt"], zip.Entries.Select(e => e.FullName));
        }
        finally
        {
            TaniPaketiPenceresi.KayitYeriSec = onceki;
        }
    }
}
