namespace Portal.Testleri;

using System.IO.Compression;
using Portal.Cekirdek;
using Xunit;

public sealed class TaniPaketiTestleri : IDisposable
{
    private readonly string _klasor = Directory.CreateTempSubdirectory("SarnicTani_").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_klasor, true); } catch { }
    }

    private IReadOnlyList<TaniOgesi> Hazirla()
    {
        string gunluk = Path.Combine(_klasor, "gunluk");
        Directory.CreateDirectory(gunluk);
        File.WriteAllText(Path.Combine(gunluk, "sarnic.log"), "satır parola: cokgizli\n" + _klasor + @"\rapor.pdf");
        File.WriteAllText(Path.Combine(gunluk, "sarnic.1.log"), "eski kayıt");
        File.WriteAllText(Path.Combine(gunluk, "baska.txt"), "pakete girmemeli");
        string eski = Path.Combine(_klasor, "hata.log");
        File.WriteAllText(eski, "[2026-01-01] eski hata");

        string kok = Path.Combine(_klasor, "kok");
        string yayin = Path.Combine(kok, "_sarnic", "yayin");
        Directory.CreateDirectory(yayin);
        File.WriteAllText(Path.Combine(yayin, "guncel.txt"), "dizin-1.db");
        File.WriteAllText(Path.Combine(kok, "gizli_belge.txt"), "BELGE ICERIGI");

        string kullanici = Path.Combine(_klasor, "kullanici.json");
        KokYapilandirma.Kaydet(kok, kullanici);
        var ayar = SarnicAyarlari.Yukle(null, kullanici, Path.Combine(_klasor, "ayar.json"));
        return TaniPaketi.Topla(ayar, "Sarnıç · sürüm 1.2.3", null, gunluk, eski, _klasor);
    }

    [Fact]
    public void Topla_GunlukSistemAyarVeKlasorBilgisiVerir_IcerikVeParolaVermez()
    {
        var ogeler = Hazirla();

        Assert.Equal(["sistem.txt", "ayarlar.txt", "klasorler.txt", "sarnic.log", "sarnic.1.log", "hata.log"],
            ogeler.Select(o => o.DosyaAdi));
        string hepsi = string.Join('\n', ogeler.Select(o => o.Icerik));
        Assert.Contains("sürüm 1.2.3", hepsi);
        Assert.Contains("Hazır dizin bulundu", hepsi);
        Assert.Contains("guncel.txt", hepsi);
        Assert.Contains("parola: ***", hepsi);
        Assert.DoesNotContain("cokgizli", hepsi);
        Assert.DoesNotContain("BELGE ICERIGI", hepsi);
        Assert.DoesNotContain("pakete girmemeli", hepsi);
        Assert.DoesNotContain(_klasor, hepsi);
        Assert.Contains("%USERPROFILE%", hepsi);
    }

    [Fact]
    public void Yaz_YalnizSecilenleriGosterilenMetinleYazar()
    {
        var ogeler = Hazirla();
        var secilen = ogeler.Where(o => o.DosyaAdi is "sistem.txt" or "sarnic.log").ToList();
        string hedef = Path.Combine(_klasor, "paket.zip");
        File.WriteAllText(hedef, "eski dosya");

        TaniPaketi.Yaz(hedef, secilen);

        using var zip = ZipFile.OpenRead(hedef);
        Assert.Equal([TaniPaketi.OkuBeniAdi, "sistem.txt", "sarnic.log"], zip.Entries.Select(e => e.FullName));
        using var okuyucu = new StreamReader(zip.GetEntry("sarnic.log")!.Open());
        Assert.Equal(secilen[1].Icerik, okuyucu.ReadToEnd());
        Assert.Empty(Directory.GetFiles(_klasor, "*.tmp"));
    }
}
