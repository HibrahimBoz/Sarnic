namespace Portal.Uygulama;

using System;
using System.IO;
using System.Windows;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Dosya kataloğu sonucu satırının görünüm modeli.
/// </summary>
public sealed class DosyaGorunumu(DosyaSonucu sonuc)
{
    public DosyaSonucu Sonuc { get; } = sonuc;
    public long Id => Sonuc.Id;
    public string Yol => Sonuc.Yol;
    public string Ad => Sonuc.Ad;
    public string Klasor => Sonuc.Klasor;
    public string Uzanti => Sonuc.Uzanti;
    public long Boyut => Sonuc.Boyut;
    public string BoyutMetni => BoyutBicimle(Sonuc.Boyut);
    public DateTime Degisme => Sonuc.Degisme;
    public string DegismeMetni => Sonuc.Degisme.ToString("dd.MM.yyyy HH:mm");
    public string Tur => Sonuc.Tur;
    public DosyaTuruGrubu TurGrubu => DosyaTuru.Belirle(Sonuc.Uzanti, Sonuc.Tur);
    public string TurSimgesi => DosyaTuru.Simge(TurGrubu);
    public string TurAciklamasi => DosyaTuru.Aciklama(TurGrubu, Sonuc.Uzanti);
    public string KisaTarih => Sonuc.Degisme.ToString("dd.MM.yyyy");
    public string Durum => Sonuc.Durum;
    public int? SayfaSayisi => Sonuc.SayfaSayisi;
    public string? Ders => Sonuc.Ders;
    public string? Sha => Sonuc.Sha;

    private static string BoyutBicimle(long bayt)
    {
        if (bayt < 1024) return $"{bayt} B";
        if (bayt < 1024 * 1024) return $"{(bayt / 1024.0):F1} KB";
        if (bayt < 1024 * 1024 * 1024) return $"{(bayt / (1024.0 * 1024.0)):F1} MB";
        return $"{(bayt / (1024.0 * 1024.0 * 1024.0)):F2} GB";
    }
}

/// <summary>
/// Belge içeriği sonucu satırının görünüm modeli.
/// </summary>
public sealed class BelgeSonucGorunumu(IcerikSonucu sonuc)
{
    public IcerikSonucu Sonuc { get; } = sonuc;
    public long DosyaId => Sonuc.DosyaId;
    public string Yol => Sonuc.Yol;
    public string Ad => Sonuc.Ad;
    public string Klasor { get; } = Path.GetDirectoryName(sonuc.Yol) ?? string.Empty;
    public int SayfaNo => Sonuc.SayfaNo;
    public string Etiket => Sonuc.Etiket;
    public string Kaynak => Sonuc.Kaynak;
    public double? Guven => Sonuc.Guven;
    public string Alinti => Sonuc.Alinti;
    public (int Bas, int Uzunluk)[] Vurgular => Sonuc.Vurgular;
    public string? Ders => Sonuc.Ders;
    public string? Sha => Sonuc.Sha;
    public DosyaTuruGrubu TurGrubu => DosyaTuru.Belirle(Path.GetExtension(Sonuc.Yol));
    public string TurSimgesi => DosyaTuru.Simge(TurGrubu);
    public string TurAciklamasi => DosyaTuru.Aciklama(TurGrubu, Path.GetExtension(Sonuc.Yol));

    public Visibility DersRozetiGorunurluk => !string.IsNullOrWhiteSpace(Ders) ? Visibility.Visible : Visibility.Collapsed;
    public Visibility CeviriRozetiGorunurluk => Sonuc.CevirideEslesti ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OcrGorunur => string.Equals(Kaynak, "ocr", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
    public string OcrMetni
    {
        get
        {
            if (!Guven.HasValue) return "OCR";
            int yuzde = Guven.Value <= 1.0 ? (int)Math.Round(Guven.Value * 100) : (int)Math.Round(Guven.Value);
            return $"OCR %{yuzde}";
        }
    }
}

/// <summary>
/// Video arama sonucu satırının görünüm modeli.
/// </summary>
public sealed class SonucGorunumu(AramaSonucu sonuc)
{
    public AramaSonucu Sonuc { get; } = sonuc;
    public string DersAd => Sonuc.DersAd;
    public double BasSn => Sonuc.BasSn;
    public string ZamanMetni => ZamanBicim.Bicimle(Sonuc.BasSn);
    public string Metin => Sonuc.Metin;
    public (int Bas, int Uzunluk)[] Vurgular => Sonuc.Vurgular;
    public Visibility CeviriRozetiGorunurluk => Sonuc.CevirideEslesti ? Visibility.Visible : Visibility.Collapsed;
}
