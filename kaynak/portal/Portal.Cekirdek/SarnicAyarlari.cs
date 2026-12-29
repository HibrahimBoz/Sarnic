namespace Portal.Cekirdek;

using System.Text;
using System.Text.Json;

/// <summary>Etkin bir ayar değerinin nereden geldiği.</summary>
public enum AyarKaynagi { Varsayilan, Paket, Kullanici, KomutSatiri }

/// <summary>
/// Portalın bütün ayarlarının tek, doğrulanan modeli. Değerleri şu öncelikle birleştirir:
/// komut satırı, kullanıcı ayarı (kullanici.json), paket ayarı (ayar.json), varsayılan.
/// ayar.json yayın sırasında sarnic-ayar.props değerlerinden de üretilebilir; biçimi aynıdır.
/// Geçersiz değer uygulamayı durdurmaz: <see cref="Sorunlar"/> listesine yazılır.
/// </summary>
public sealed class SarnicAyarlari
{
    public const string KokAlani = "kok";
    public const string DizinAlani = "dizin";
    public const string KurumAlani = "kurum";
    public const string VlcAlani = "vlcSecenekleri";
    public const string CeviriAlani = "ceviri_goster";
    public const string TemaAlani = "tema";
    public const string SurumAlani = "son_gorulen_surum";

    private static readonly string[] PaketAlanlari = [KokAlani, DizinAlani, KurumAlani, VlcAlani];
    private static readonly string[] KullaniciAlanlari = [KokAlani, DizinAlani, CeviriAlani, TemaAlani, SurumAlani];

    private readonly List<AyarSorunu> _sorunlar = [];

    private SarnicAyarlari()
    {
    }

    /// <summary>Kök klasör; hiçbir kaynakta yoksa null (ilk açılış).</summary>
    public string? Kok { get; private init; }

    public AyarKaynagi KokKaynagi { get; private init; }

    /// <summary>Açıkça ayarlanmış dizin klasörü; null ise kökten türetilir (<see cref="EtkinDizin"/>).</summary>
    public string? Dizin { get; private init; }

    public AyarKaynagi DizinKaynagi { get; private init; }

    public string? Kurum { get; private init; }

    public IReadOnlyList<string>? VlcSecenekleri { get; private init; }

    public bool CeviriGoster { get; private init; }

    public string Tema { get; private init; } = KokYapilandirma.TemaKoyu;

    public string? SonGorulenSurum { get; private init; }

    public string PaketAyarYolu { get; private init; } = string.Empty;

    public string KullaniciAyarYolu { get; private init; } = string.Empty;

    public IReadOnlyList<AyarSorunu> Sorunlar => _sorunlar;

    /// <summary>İlk açılış sihirbazı gerekli mi? Yalnız kök hiçbir kaynakta yoksa true.</summary>
    public bool IlkKurulumGerekli => Kok is null;

    /// <summary>Kullanılacak dizin klasörü; kök yoksa null.</summary>
    public string? EtkinDizin => Dizin ?? (Kok is null ? null : VarsayilanDizin(Kok));

    /// <summary>
    /// Bütün kaynakları okur, birleştirir ve doğrular. İstisna fırlatmaz.
    /// </summary>
    /// <param name="args">Komut satırı (--kok).</param>
    /// <param name="kullaniciAyarYolu">Boşsa %LOCALAPPDATA%\Sarnic\kullanici.json.</param>
    /// <param name="paketAyarYolu">Boşsa uygulama klasöründeki ayar.json.</param>
    public static SarnicAyarlari Yukle(string[]? args = null, string? kullaniciAyarYolu = null, string? paketAyarYolu = null)
    {
        AyarDosyasi kullanici = KokYapilandirma.KullaniciDosyasiOku(kullaniciAyarYolu);
        AyarDosyasi paket = KokYapilandirma.PaketDosyasiOku(paketAyarYolu);

        string? kok;
        AyarKaynagi kokKaynagi;
        if (KokYapilandirma.ParseKokArgumani(args) is { } argKok)
        {
            (kok, kokKaynagi) = (argKok, AyarKaynagi.KomutSatiri);
        }
        else if (kullanici.DoluMetin(KokAlani) is { } kullaniciKok)
        {
            (kok, kokKaynagi) = (kullaniciKok, AyarKaynagi.Kullanici);
        }
        else if (paket.DoluMetin(KokAlani) is { } paketKok)
        {
            (kok, kokKaynagi) = (paketKok, AyarKaynagi.Paket);
        }
        else
        {
            (kok, kokKaynagi) = (null, AyarKaynagi.Varsayilan);
        }

        string? kullaniciDizin = KullaniciDizini(kullanici, kok);
        string? paketDizin = paket.DoluMetin(DizinAlani);

        var ayar = new SarnicAyarlari
        {
            Kok = kok,
            KokKaynagi = kokKaynagi,
            Dizin = kullaniciDizin ?? paketDizin,
            DizinKaynagi = kullaniciDizin is not null ? AyarKaynagi.Kullanici
                : paketDizin is not null ? AyarKaynagi.Paket
                : AyarKaynagi.Varsayilan,
            Kurum = paket.DoluMetin(KurumAlani)?.Trim(),
            VlcSecenekleri = VlcSecenekleriniOku(paket),
            CeviriGoster = kullanici.Mantiksal(CeviriAlani),
            Tema = KokYapilandirma.TemaAdiniDuzelt(kullanici.Metin(TemaAlani)),
            SonGorulenSurum = kullanici.DoluMetin(SurumAlani)?.Trim(),
            PaketAyarYolu = paket.Yol,
            KullaniciAyarYolu = kullanici.Yol
        };

        ayar.Dogrula(paket, PaketAlanlari);
        ayar.Dogrula(kullanici, KullaniciAlanlari);
        if (kokKaynagi == AyarKaynagi.KomutSatiri)
        {
            ayar.YolDogrula("Komut satırı", "--kok", kok);
        }

        return ayar;
    }

    /// <summary>
    /// Ayarda dizin yazmıyorsa kullanılacak klasör: "_sarnic" varsa o, yoksa "_veridedektifi",
    /// yoksa "_bulgu", hiçbiri yoksa "_sarnic".
    /// </summary>
    public static string VarsayilanDizin(string? kok)
    {
        string kokDizin = kok ?? string.Empty;
        foreach (string ad in new[] { "_sarnic", "_veridedektifi", "_bulgu" })
        {
            string yol = Path.Combine(kokDizin, ad);
            try
            {
                if (Directory.Exists(yol))
                {
                    return yol;
                }
            }
            catch
            {
                break;
            }
        }

        return Path.Combine(kokDizin, "_sarnic");
    }

    /// <summary>
    /// Kullanıcının seçtiği dizin. Kendi kökünün içindeyse yalnız o kökle birlikte geçerlidir:
    /// --kok ile başka bir kök açılınca eski kökün dizini kullanılmaz.
    /// </summary>
    internal static string? KullaniciDizini(AyarDosyasi kullanici, string? etkinKok)
    {
        string? dizin = kullanici.DoluMetin(DizinAlani);
        string? kayitliKok = kullanici.DoluMetin(KokAlani);
        return dizin is not null && kayitliKok is not null && etkinKok is not null &&
               !AyniYol(kayitliKok, etkinKok) && IcindeMi(dizin, kayitliKok)
            ? null
            : dizin;
    }

    internal static IReadOnlyList<string>? VlcSecenekleriniOku(AyarDosyasi paket)
    {
        return paket.Al(VlcAlani, out var dizi) && dizi.ValueKind == JsonValueKind.Array
            ? dizi.EnumerateArray()
                .Where(oge => oge.ValueKind == JsonValueKind.String)
                .Select(oge => oge.GetString()!)
                .ToArray()
            : null;
    }

    internal static bool AyniYol(string a, string b)
        => string.Equals(Sadelestir(a), Sadelestir(b), StringComparison.OrdinalIgnoreCase);

    internal static bool IcindeMi(string yol, string klasor)
        => (Sadelestir(yol) + "\\").StartsWith(Sadelestir(klasor) + "\\", StringComparison.OrdinalIgnoreCase);

    private static string Sadelestir(string yol) => yol.Trim().Replace('/', '\\').TrimEnd('\\');

    /// <summary>Sürücü harfiyle ya da \\sunucu ile başlayan tam yol mu?</summary>
    public static bool TamYolMu(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return false;
        }

        return yol.StartsWith(@"\\", StringComparison.Ordinal) ||
               yol.StartsWith("//", StringComparison.Ordinal) ||
               (yol.Length >= 3 && char.IsAsciiLetter(yol[0]) && yol[1] == ':' && yol[2] is '\\' or '/') ||
               Path.IsPathFullyQualified(yol);
    }

    /// <summary>Tanı paketi ve günlük için etkin ayarların okunur özeti.</summary>
    public string Ozet()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Kök klasör      : {Kok ?? "(yok)"}  [{KaynakAdi(KokKaynagi)}]");
        sb.AppendLine($"Dizin klasörü   : {EtkinDizin ?? "(yok)"}  [{KaynakAdi(DizinKaynagi)}]");
        sb.AppendLine($"Kurum           : {Kurum ?? "(boş)"}");
        sb.AppendLine($"Tema            : {Tema}");
        sb.AppendLine($"Çeviriyle aç    : {(CeviriGoster ? "evet" : "hayır")}");
        sb.AppendLine($"Son görülen sürüm: {SonGorulenSurum ?? "(yok)"}");
        sb.AppendLine($"VLC seçenekleri : {(VlcSecenekleri is { Count: > 0 } ? string.Join(' ', VlcSecenekleri) : "(varsayılan)")}");
        sb.AppendLine($"Paket ayarı     : {DosyaDurumu(PaketAyarYolu)}");
        sb.AppendLine($"Kullanıcı ayarı : {DosyaDurumu(KullaniciAyarYolu)}");
        sb.AppendLine();
        if (_sorunlar.Count == 0)
        {
            sb.AppendLine("Ayarlarda sorun bulunmadı.");
        }
        else
        {
            sb.AppendLine("Ayar sorunları:");
            foreach (var sorun in _sorunlar)
            {
                sb.AppendLine($"- {sorun}");
            }
        }

        return sb.ToString();
    }

    public static string KaynakAdi(AyarKaynagi kaynak) => kaynak switch
    {
        AyarKaynagi.KomutSatiri => "komut satırı",
        AyarKaynagi.Kullanici => "kullanıcı ayarı",
        AyarKaynagi.Paket => "paket ayarı",
        _ => "varsayılan"
    };

    private static string DosyaDurumu(string yol)
        => string.IsNullOrEmpty(yol) ? "(yok)" : File.Exists(yol) ? yol : $"{yol} (dosya yok)";

    private void Dogrula(AyarDosyasi dosya, string[] tanidikAlanlar)
    {
        if (!dosya.Var)
        {
            return;
        }

        if (dosya.Bozukluk is not null)
        {
            _sorunlar.Add(new(dosya.Ad, string.Empty, dosya.Bozukluk));
            return;
        }

        foreach (string alan in tanidikAlanlar)
        {
            if (!dosya.Al(alan, out var deger) || deger.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            switch (alan)
            {
                case CeviriAlani:
                    if (deger.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    {
                        _sorunlar.Add(new(dosya.Ad, alan, "true veya false olmalı, false sayıldı."));
                    }
                    break;

                case VlcAlani:
                    if (deger.ValueKind != JsonValueKind.Array)
                    {
                        _sorunlar.Add(new(dosya.Ad, alan, "Metin dizisi olmalı, yok sayıldı."));
                    }
                    else if (deger.EnumerateArray().Any(o => o.ValueKind != JsonValueKind.String))
                    {
                        _sorunlar.Add(new(dosya.Ad, alan, "Metin olmayan öğeler yok sayıldı."));
                    }
                    break;

                default:
                    if (deger.ValueKind != JsonValueKind.String)
                    {
                        _sorunlar.Add(new(dosya.Ad, alan, "Metin olmalı, yok sayıldı."));
                    }
                    else if (alan is KokAlani or DizinAlani)
                    {
                        YolDogrula(dosya.Ad, alan, deger.GetString());
                    }
                    else if (alan == TemaAlani && !TemaTaniniyorMu(deger.GetString()))
                    {
                        _sorunlar.Add(new(dosya.Ad, alan, "\"koyu\" veya \"acik\" olmalı, koyu tema kullanıldı."));
                    }
                    break;
            }
        }

        // Yazım hatası (ör. "dizn") sessizce kaybolmasın. Kullanıcı dosyasındaki yabancı alanlar
        // başka bir sürümden kalmış olabilir; onlar sorun sayılmaz.
        if (ReferenceEquals(tanidikAlanlar, PaketAlanlari))
        {
            foreach (string ad in dosya.AlanAdlari)
            {
                if (!tanidikAlanlar.Contains(ad, StringComparer.OrdinalIgnoreCase))
                {
                    _sorunlar.Add(new(dosya.Ad, ad, "Tanınmayan alan, yok sayıldı."));
                }
            }
        }
    }

    private static bool TemaTaniniyorMu(string? tema)
        => string.IsNullOrWhiteSpace(tema) ||
           tema.Trim().Equals(KokYapilandirma.TemaAcik, StringComparison.OrdinalIgnoreCase) ||
           tema.Trim().Equals(KokYapilandirma.TemaKoyu, StringComparison.OrdinalIgnoreCase);

    private void YolDogrula(string dosya, string alan, string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return;
        }

        if (!TamYolMu(yol))
        {
            _sorunlar.Add(new(dosya, alan, @"Tam yol değil (örn. D:\Dersler veya \\sunucu\Dersler)."));
        }
        else if (yol.IndexOfAny(['"', '<', '>', '|', '*', '?', '\n', '\r', '\t'], yol.StartsWith(@"\\?\", StringComparison.Ordinal) ? 4 : 0) >= 0)
        {
            _sorunlar.Add(new(dosya, alan, "Yolda geçersiz karakter var."));
        }
    }
}
