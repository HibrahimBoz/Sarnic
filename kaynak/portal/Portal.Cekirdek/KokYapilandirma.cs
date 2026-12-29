namespace Portal.Cekirdek;

/// <summary>
/// Kök klasör yapılandırmasını çözen ve kullanıcı ayarlarını kaydeden saf mantık sınıfı.
/// Dosya biçimi <see cref="AyarDosyasi"/>, birleşik ve doğrulanan görünüm <see cref="SarnicAyarlari"/> içindedir.
/// </summary>
public class KokYapilandirma
{
    private readonly string? _kullaniciAyarYolu;
    private readonly string? _paketAyarYolu;

    /// <summary>
    /// Varsayılan kullanıcı ayar dosyası yolu (%LOCALAPPDATA%\Sarnic\kullanici.json).
    /// </summary>
    public static string VarsayilanKullaniciAyarYolu => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Sarnic",
        "kullanici.json"
    );

    /// <summary>
    /// Varsayılan paketlenen ayar dosyası yolu (uygulama klasöründe ayar.json).
    /// </summary>
    public static string VarsayilanPaketAyarYolu => Path.Combine(
        AppContext.BaseDirectory,
        "ayar.json"
    );

    /// <summary>
    /// Testler ve özel yollar için enjekte edilebilir yapıcı.
    /// </summary>
    public KokYapilandirma(string? kullaniciAyarYolu = null, string? paketAyarYolu = null)
    {
        _kullaniciAyarYolu = kullaniciAyarYolu;
        _paketAyarYolu = paketAyarYolu;
    }

    /// <summary>
    /// Kök dizinini öncelik sırasına göre çözer (örnek metot):
    /// 1. Komut satırı argümanı (--kok)
    /// 2. Kullanıcı ayarı (kullanici.json)
    /// 3. Paketlenen ayar (ayar.json)
    /// 4. Hiçbiri yoksa null
    /// </summary>
    public string? Coz(string[]? args = null) => Coz(args, _kullaniciAyarYolu, _paketAyarYolu);

    /// <summary>
    /// Kullanıcı ayarına kök yolunu atomik olarak kaydeder (örnek metot).
    /// </summary>
    public void Kaydet(string kok) => KullaniciKokuKaydet(kok, _kullaniciAyarYolu);

    /// <summary>
    /// Kullanıcı ayarından kök yolunu okur (örnek metot).
    /// </summary>
    public string? KullaniciKokuOku() => KullaniciKokuOku(_kullaniciAyarYolu);

    /// <summary>
    /// Paketlenen ayardan kök yolunu okur (örnek metot).
    /// </summary>
    public string? PaketlenenKokuOku() => PaketlenenKokuOku(_paketAyarYolu);

    /// <summary>
    /// Uygulama başlatma akışını örnek ayarlarıyla yürütür.
    /// </summary>
    public string? UygulamaKokuBelirle(
        string[]? args,
        Func<string, bool> uyariVeDegistirSor,
        Func<string?> klasorSec,
        Func<string?, bool>? erisilebilirMi = null)
        => UygulamaKokuBelirle(args, uyariVeDegistirSor, klasorSec, _kullaniciAyarYolu, _paketAyarYolu, erisilebilirMi);

    /// <summary>
    /// Kök dizinini öncelik sırasına göre çözer:
    /// 1. Komut satırı --kok &lt;yol&gt; (varsa)
    /// 2. Kullanıcı ayarı (%LOCALAPPDATA%\Sarnic\kullanici.json)
    /// 3. Paketlenen ayar.json (uygulama klasöründe, AppContext.BaseDirectory)
    /// 4. Hiçbiri yoksa null
    /// Not: Yolun diskte var olup olmadığı burada denetlenmez.
    /// </summary>
    public static string? Coz(string[]? args = null, string? kullaniciAyarYolu = null, string? paketAyarYolu = null)
        => SarnicAyarlari.Yukle(args, kullaniciAyarYolu, paketAyarYolu).Kok;

    /// <summary>
    /// Komut satırı argümanları arasından --kok değerini ayrıştırır.
    /// Desteklenen biçimler: --kok &lt;yol&gt; ve --kok=&lt;yol&gt;
    /// </summary>
    public static string? ParseKokArgumani(string[]? args)
    {
        if (args == null || args.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--kok", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length)
                {
                    string deger = args[i + 1].Trim().Trim('"', '\'');
                    return string.IsNullOrWhiteSpace(deger) ? null : deger;
                }
            }
            else if (arg.StartsWith("--kok=", StringComparison.OrdinalIgnoreCase))
            {
                string deger = arg.Substring("--kok=".Length).Trim().Trim('"', '\'');
                return string.IsNullOrWhiteSpace(deger) ? null : deger;
            }
        }

        return null;
    }

    /// <summary>
    /// Kullanıcı ayar dosyasından kök yolunu okur.
    /// Bozuk veya boş JSON sessizce yok sayılır.
    /// </summary>
    public static string? KullaniciKokuOku(string? kullaniciAyarYolu = null)
        => KullaniciDosyasiOku(kullaniciAyarYolu).DoluMetin(SarnicAyarlari.KokAlani);

    /// <summary>
    /// Paketlenen ayar.json dosyasından kök yolunu okur.
    /// Bozuk veya boş JSON sessizce yok sayılır.
    /// </summary>
    public static string? PaketlenenKokuOku(string? paketAyarYolu = null)
        => PaketDosyasiOku(paketAyarYolu).DoluMetin(SarnicAyarlari.KokAlani);

    /// <summary>
    /// JSON dosyasından "kok" anahtarının değerini okur.
    /// Bozuk, boş veya geçersiz dosyalarda hata fırlatmaz, null döner.
    /// </summary>
    public static string? JsonDosyasindanKokOku(string dosyaYolu)
        => AyarDosyasi.Oku(dosyaYolu).DoluMetin(SarnicAyarlari.KokAlani);

    /// <summary>
    /// Kullanıcı ayar dosyasını okur. Yol verilmemişse ve yeni dosya yoksa eski kurulumun
    /// (VideoPortali) dosyası okunur; yazma her zaman yeni yola yapılır.
    /// </summary>
    internal static AyarDosyasi KullaniciDosyasiOku(string? kullaniciAyarYolu)
    {
        if (!string.IsNullOrWhiteSpace(kullaniciAyarYolu))
        {
            return AyarDosyasi.Oku(kullaniciAyarYolu);
        }

        if (!File.Exists(VarsayilanKullaniciAyarYolu))
        {
            var eski = AyarDosyasi.Oku(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VideoPortali",
                "kullanici.json"));
            if (eski.Var)
            {
                return eski;
            }
        }

        return AyarDosyasi.Oku(VarsayilanKullaniciAyarYolu);
    }

    internal static AyarDosyasi PaketDosyasiOku(string? paketAyarYolu)
        => AyarDosyasi.Oku(string.IsNullOrWhiteSpace(paketAyarYolu) ? VarsayilanPaketAyarYolu : paketAyarYolu);

    private static void AlanKaydet(string? kullaniciAyarYolu, params (string Ad, object? Deger)[] degisiklikler)
    {
        string hedefYol = string.IsNullOrWhiteSpace(kullaniciAyarYolu)
            ? VarsayilanKullaniciAyarYolu
            : kullaniciAyarYolu;
        KullaniciDosyasiOku(kullaniciAyarYolu).Yaz(hedefYol, degisiklikler);
    }

    /// <summary>
    /// Kullanıcı ayar dosyasına kök yolunu atomik olarak kaydeder (.tmp + Move).
    /// UNC yollarını ve Türkçe karakterleri olduğu gibi korur.
    /// </summary>
    public static void KullaniciKokuKaydet(string kok, string? kullaniciAyarYolu = null)
    {
        Kaydet(kok, kullaniciAyarYolu);
    }

    /// <summary>
    /// Kullanıcı ayar dosyasından çeviri gösterim tercihini okur.
    /// </summary>
    public static bool CeviriGosterOku(string? kullaniciAyarYolu = null)
        => KullaniciDosyasiOku(kullaniciAyarYolu).Mantiksal(SarnicAyarlari.CeviriAlani);

    /// <summary>
    /// Kullanıcı ayar dosyasına çeviri gösterim tercihini atomik olarak kaydeder.
    /// Diğer ayar alanlarını korur.
    /// </summary>
    public static void CeviriGosterKaydet(bool deger, string? kullaniciAyarYolu = null)
        => AlanKaydet(kullaniciAyarYolu, (SarnicAyarlari.CeviriAlani, deger));

    /// <summary>Koyu arayüz teması (varsayılan).</summary>
    public const string TemaKoyu = "koyu";

    /// <summary>Açık arayüz teması.</summary>
    public const string TemaAcik = "acik";

    /// <summary>
    /// Kullanıcı ayar dosyasından arayüz temasını okur.
    /// Dosya yoksa, alan yoksa veya değer tanınmıyorsa koyu tema döner.
    /// </summary>
    public static string TemaOku(string? kullaniciAyarYolu = null)
        => TemaAdiniDuzelt(KullaniciDosyasiOku(kullaniciAyarYolu).Metin(SarnicAyarlari.TemaAlani));

    /// <summary>
    /// Kullanıcı ayar dosyasına arayüz temasını atomik olarak kaydeder.
    /// Diğer ayar alanlarını ve bilinmeyen JSON alanlarını korur.
    /// </summary>
    public static void TemaKaydet(string tema, string? kullaniciAyarYolu = null)
        => AlanKaydet(kullaniciAyarYolu, (SarnicAyarlari.TemaAlani, TemaAdiniDuzelt(tema)));

    /// <summary>
    /// Tema adını bilinen iki değerden birine çevirir; tanınmayan her değer koyu temadır.
    /// </summary>
    public static string TemaAdiniDuzelt(string? tema)
    {
        return string.Equals(tema?.Trim(), TemaAcik, StringComparison.OrdinalIgnoreCase)
            ? TemaAcik
            : TemaKoyu;
    }

    /// <summary>
    /// Kullanıcı ayar dosyasından son görülen sürüm bilgisini okur.
    /// Dosya yoksa veya JSON bozuksa null döner.
    /// </summary>
    public static string? SonGorulenSurumOku(string? yol = null)
        => KullaniciDosyasiOku(yol).DoluMetin(SarnicAyarlari.SurumAlani)?.Trim();

    /// <summary>
    /// Kullanıcı ayar dosyasına son görülen sürüm bilgisini atomik olarak kaydeder.
    /// Diğer ayar alanlarını ve bilinmeyen JSON alanlarını korur.
    /// </summary>
    public static void SonGorulenSurumKaydet(string surum, string? yol = null)
    {
        ArgumentNullException.ThrowIfNull(surum);
        AlanKaydet(yol, (SarnicAyarlari.SurumAlani, surum.Trim()));
    }

    /// <summary>
    /// Kök yolunu belirtilen ayar dosyasına atomik olarak kaydeder (.tmp + Move).
    /// Diğer ayar alanlarını korur.
    /// </summary>
    public static void Kaydet(string kok, string? kullaniciAyarYolu = null)
    {
        ArgumentNullException.ThrowIfNull(kok);

        // Dizin eski kökün içinden seçildiyse yeni kökte geçersizdir; ortak bir depoysa korunur.
        var dosya = KullaniciDosyasiOku(kullaniciAyarYolu);
        bool dizinEskidi = dosya.DoluMetin(SarnicAyarlari.DizinAlani) is not null &&
                           SarnicAyarlari.KullaniciDizini(dosya, kok) is null;
        if (dizinEskidi)
        {
            AlanKaydet(kullaniciAyarYolu, (SarnicAyarlari.KokAlani, kok), (SarnicAyarlari.DizinAlani, null));
        }
        else
        {
            AlanKaydet(kullaniciAyarYolu, (SarnicAyarlari.KokAlani, kok));
        }
    }

    /// <summary>
    /// Kullanıcının dizin klasörü seçimini kaydeder. null veya boş değer seçimi kaldırır;
    /// o zaman paket ayarı, o da yoksa kökün içindeki dizin kullanılır.
    /// </summary>
    public static void DizinKaydet(string? dizin, string? kullaniciAyarYolu = null)
        => AlanKaydet(kullaniciAyarYolu,
            (SarnicAyarlari.DizinAlani, string.IsNullOrWhiteSpace(dizin) ? null : dizin.Trim()));

    /// <summary>
    /// Verilen kök klasör yolunun erişilebilir olup olmadığını denetler.
    /// Directory.Exists false veya istisna durumunda false döner.
    /// </summary>
    public static bool KokErisilebilirMi(string? kok)
    {
        if (string.IsNullOrWhiteSpace(kok))
        {
            return false;
        }

        try
        {
            return Directory.Exists(kok);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Uygulama başlatma akışını yürütür:
    /// 1. Coz ile aday kök belirlenir (1. --kok, 2. kullanici.json, 3. ayar.json).
    /// 2. Aday kök yoksa kullanıcıya klasör seçtirilir ve seçim kullanici.json'a kaydedilir.
    /// 3. Aday kök erişilemiyorsa sonraki kaynağa DÜŞMEZ; kullanıcıya uyarı gösterilip değiştirme seçeneği sunulur.
    ///    Kullanıcı kabul ederse yeni klasör seçtirilir, erişilebilirse kullanici.json'a kaydedilir.
    /// </summary>
    public static string? UygulamaKokuBelirle(
        string[]? args,
        Func<string, bool> uyariVeDegistirSor,
        Func<string?> klasorSec,
        string? kullaniciAyarYolu = null,
        string? paketAyarYolu = null,
        Func<string?, bool>? erisilebilirMi = null)
    {
        ArgumentNullException.ThrowIfNull(uyariVeDegistirSor);
        ArgumentNullException.ThrowIfNull(klasorSec);

        erisilebilirMi ??= KokErisilebilirMi;

        string? kok = Coz(args, kullaniciAyarYolu, paketAyarYolu);

        if (string.IsNullOrWhiteSpace(kok))
        {
            string? secilen = klasorSec();
            if (string.IsNullOrWhiteSpace(secilen))
            {
                return null;
            }

            if (erisilebilirMi(secilen))
            {
                Kaydet(secilen, kullaniciAyarYolu);
                return secilen;
            }

            kok = secilen;
        }

        while (!erisilebilirMi(kok))
        {
            bool degistir = uyariVeDegistirSor(kok);
            if (!degistir)
            {
                return null;
            }

            string? yeniSecim = klasorSec();
            if (string.IsNullOrWhiteSpace(yeniSecim))
            {
                return null;
            }

            if (erisilebilirMi(yeniSecim))
            {
                Kaydet(yeniSecim, kullaniciAyarYolu);
                return yeniSecim;
            }

            kok = yeniSecim;
        }

        return kok;
    }
}
