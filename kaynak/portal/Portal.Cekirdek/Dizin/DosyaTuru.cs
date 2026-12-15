namespace Portal.Cekirdek.Dizin;

using System;
using System.Collections.Generic;

/// <summary>
/// Sonuç satırında gösterilen dosya türü grubu.
/// </summary>
public enum DosyaTuruGrubu
{
    Diger,
    Pdf,
    Metin,
    Tablo,
    Sunum,
    Duz,
    Gorsel,
    Video,
    Ses,
    Arsiv,
    Klasor,
}

/// <summary>
/// Dosya uzantısından sonuç satırının simgesini ve türün okunur adını bulur.
/// Simgeler Segoe Fluent Icons / Segoe MDL2 Assets kod noktalarıdır.
/// </summary>
public static class DosyaTuru
{
    private static readonly Dictionary<string, DosyaTuruGrubu> Gruplar = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pdf"] = DosyaTuruGrubu.Pdf,

        ["doc"] = DosyaTuruGrubu.Metin,
        ["docx"] = DosyaTuruGrubu.Metin,
        ["odt"] = DosyaTuruGrubu.Metin,
        ["rtf"] = DosyaTuruGrubu.Metin,

        ["xls"] = DosyaTuruGrubu.Tablo,
        ["xlsx"] = DosyaTuruGrubu.Tablo,
        ["ods"] = DosyaTuruGrubu.Tablo,
        ["csv"] = DosyaTuruGrubu.Tablo,

        ["ppt"] = DosyaTuruGrubu.Sunum,
        ["pptx"] = DosyaTuruGrubu.Sunum,
        ["odp"] = DosyaTuruGrubu.Sunum,

        ["txt"] = DosyaTuruGrubu.Duz,
        ["md"] = DosyaTuruGrubu.Duz,
        ["srt"] = DosyaTuruGrubu.Duz,
        ["json"] = DosyaTuruGrubu.Duz,
        ["xml"] = DosyaTuruGrubu.Duz,
        ["log"] = DosyaTuruGrubu.Duz,

        ["jpg"] = DosyaTuruGrubu.Gorsel,
        ["jpeg"] = DosyaTuruGrubu.Gorsel,
        ["png"] = DosyaTuruGrubu.Gorsel,
        ["bmp"] = DosyaTuruGrubu.Gorsel,
        ["gif"] = DosyaTuruGrubu.Gorsel,
        ["tif"] = DosyaTuruGrubu.Gorsel,
        ["tiff"] = DosyaTuruGrubu.Gorsel,
        ["webp"] = DosyaTuruGrubu.Gorsel,

        ["mp4"] = DosyaTuruGrubu.Video,
        ["mkv"] = DosyaTuruGrubu.Video,
        ["mov"] = DosyaTuruGrubu.Video,
        ["avi"] = DosyaTuruGrubu.Video,
        ["wmv"] = DosyaTuruGrubu.Video,
        ["webm"] = DosyaTuruGrubu.Video,

        ["mp3"] = DosyaTuruGrubu.Ses,
        ["wav"] = DosyaTuruGrubu.Ses,
        ["m4a"] = DosyaTuruGrubu.Ses,
        ["flac"] = DosyaTuruGrubu.Ses,
        ["ogg"] = DosyaTuruGrubu.Ses,

        ["zip"] = DosyaTuruGrubu.Arsiv,
        ["7z"] = DosyaTuruGrubu.Arsiv,
        ["rar"] = DosyaTuruGrubu.Arsiv,
        ["tar"] = DosyaTuruGrubu.Arsiv,
        ["gz"] = DosyaTuruGrubu.Arsiv,
    };

    /// <summary>
    /// Uzantıyı (noktalı ya da noktasız, büyük/küçük harf fark etmez) türe çevirir.
    /// <paramref name="tur"/> "klasor" ise uzantıdan bağımsız olarak klasör döner.
    /// </summary>
    public static DosyaTuruGrubu Belirle(string? uzanti, string? tur = null)
    {
        if (string.Equals(tur, "klasor", StringComparison.OrdinalIgnoreCase))
        {
            return DosyaTuruGrubu.Klasor;
        }

        string temiz = (uzanti ?? string.Empty).Trim().TrimStart('.');
        return Gruplar.TryGetValue(temiz, out var grup) ? grup : DosyaTuruGrubu.Diger;
    }

    /// <summary>Türün simge karakteri (Segoe Fluent Icons).</summary>
    public static string Simge(DosyaTuruGrubu grup) => grup switch
    {
        DosyaTuruGrubu.Pdf => "\uEA90",
        DosyaTuruGrubu.Metin => "\uE8A5",
        DosyaTuruGrubu.Tablo => "\uE80A",
        DosyaTuruGrubu.Sunum => "\uE786",
        DosyaTuruGrubu.Duz => "\uE8A5",
        DosyaTuruGrubu.Gorsel => "\uE91B",
        DosyaTuruGrubu.Video => "\uE714",
        DosyaTuruGrubu.Ses => "\uE8D6",
        DosyaTuruGrubu.Arsiv => "\uE7B8",
        DosyaTuruGrubu.Klasor => "\uE8B7",
        _ => "\uE7C3",
    };

    /// <summary>Türün kullanıcıya gösterilen kısa adı.</summary>
    public static string Aciklama(DosyaTuruGrubu grup, string? uzanti = null)
    {
        string temiz = (uzanti ?? string.Empty).Trim().TrimStart('.').ToUpperInvariant();
        return grup switch
        {
            DosyaTuruGrubu.Pdf => "PDF belgesi",
            DosyaTuruGrubu.Metin => $"{temiz} metin belgesi",
            DosyaTuruGrubu.Tablo => $"{temiz} tablosu",
            DosyaTuruGrubu.Sunum => $"{temiz} sunumu",
            DosyaTuruGrubu.Duz => $"{temiz} düz metin",
            DosyaTuruGrubu.Gorsel => $"{temiz} görseli",
            DosyaTuruGrubu.Video => $"{temiz} videosu",
            DosyaTuruGrubu.Ses => $"{temiz} ses kaydı",
            DosyaTuruGrubu.Arsiv => $"{temiz} arşivi",
            DosyaTuruGrubu.Klasor => "Klasör",
            _ => temiz.Length > 0 ? $"{temiz} dosyası" : "Dosya",
        };
    }
}
