namespace Portal.Cekirdek;

using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>Tanı paketindeki tek dosya. İçerik, pakete yazılacak metnin tam kendisidir.</summary>
public sealed record TaniOgesi(string DosyaAdi, string Aciklama, string Icerik);

/// <summary>
/// Sorun bildirmek için günlük, sistem ve ayar bilgisini toplar. Belge, video ve transkript içeriği,
/// arama sorguları ve parolalar pakete girmez. Öğeler önce kullanıcıya gösterilir, seçtikleri yazılır.
/// </summary>
public static class TaniPaketi
{
    /// <summary>Paketteki günlük dosyası başına en çok okunan boyut (sondan).</summary>
    private const int GunlukSiniri = 2 * 1024 * 1024;

    public const string OkuBeniAdi = "OKU-BENI.txt";

    /// <summary>Eski sürümlerin döndürmeden yazdığı hata dosyası (%LOCALAPPDATA%\Sarnic\hata.log).</summary>
    public static string EskiHataGunlugu => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Sarnic",
        "hata.log");

    /// <summary>
    /// Pakete girebilecek öğeleri toplar. Ağ klasörlerine baktığı için arka planda çağrılmalıdır.
    /// </summary>
    /// <param name="ayar">Etkin ayarlar.</param>
    /// <param name="surum">Uygulama adı ve sürümü.</param>
    /// <param name="etkinKok">O an açık olan kök (ayardakinden farklı olabilir).</param>
    /// <param name="gunlukKlasoru">Boşsa etkin ya da varsayılan günlük klasörü.</param>
    /// <param name="eskiHataGunlugu">Boşsa <see cref="EskiHataGunlugu"/>.</param>
    /// <param name="kullaniciKlasoru">Yollarda gizlenecek klasör; boşsa Windows kullanıcı klasörü.</param>
    public static IReadOnlyList<TaniOgesi> Topla(
        SarnicAyarlari ayar,
        string surum,
        string? etkinKok = null,
        string? gunlukKlasoru = null,
        string? eskiHataGunlugu = null,
        string? kullaniciKlasoru = null)
    {
        ArgumentNullException.ThrowIfNull(ayar);
        kullaniciKlasoru ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        string Temizle(string metin)
            => GizliBilgi.KullaniciKlasorunuGizle(GizliBilgi.Maskele(metin), kullaniciKlasoru);

        string kok = etkinKok ?? ayar.Kok ?? string.Empty;
        string? dizin = ayar.Dizin ?? (kok.Length > 0 ? SarnicAyarlari.VarsayilanDizin(kok) : null);

        var ogeler = new List<TaniOgesi>
        {
            new("sistem.txt", "Sarnıç, Windows ve bellek bilgisi", Temizle(SistemBilgisi(surum))),
            new("ayarlar.txt", "Etkin ayarlar ve ayar sorunları", Temizle(ayar.Ozet())),
            new("klasorler.txt", "Kök ve dizin klasörüne erişim, yayımlanan dizin dosyaları", Temizle(KlasorBilgisi(kok, dizin)))
        };

        foreach (string yol in Gunluk.Dosyalar(gunlukKlasoru ?? Gunluk.Klasor ?? Gunluk.VarsayilanKlasor))
        {
            if (SondanOku(yol) is { Length: > 0 } metin)
            {
                ogeler.Add(new(Path.GetFileName(yol), "Uygulama günlüğü", Temizle(metin)));
            }
        }

        string eskiYol = eskiHataGunlugu ?? EskiHataGunlugu;
        if (File.Exists(eskiYol) && SondanOku(eskiYol) is { Length: > 0 } eski)
        {
            ogeler.Add(new("hata.log", "Önceki sürümlerin hata dosyası", Temizle(eski)));
        }

        return ogeler;
    }

    /// <summary>Seçilen öğeleri zip dosyasına atomik yazar; başa içindekiler dosyası ekler.</summary>
    public static void Yaz(string hedefYol, IReadOnlyCollection<TaniOgesi> ogeler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hedefYol);
        ArgumentNullException.ThrowIfNull(ogeler);

        string geciciYol = $"{hedefYol}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var zip = ZipFile.Open(geciciYol, ZipArchiveMode.Create))
            {
                Ekle(zip, OkuBeniAdi, Icindekiler(ogeler));
                foreach (var oge in ogeler)
                {
                    Ekle(zip, oge.DosyaAdi, oge.Icerik);
                }
            }

            File.Move(geciciYol, hedefYol, overwrite: true);
        }
        finally
        {
            if (File.Exists(geciciYol))
            {
                try
                {
                    File.Delete(geciciYol);
                }
                catch
                {
                    // Geçici dosya silinemezse asıl hatanın önüne geçme.
                }
            }
        }
    }

    public static string OnerilenAd(DateTime zaman)
        => $"Sarnic-tani-{zaman.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}.zip";

    private static string Icindekiler(IEnumerable<TaniOgesi> ogeler)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sarnıç tanı paketi").AppendLine();
        foreach (var oge in ogeler)
        {
            sb.AppendLine($"- {oge.DosyaAdi}: {oge.Aciklama}");
        }

        sb.AppendLine();
        sb.AppendLine("Belge, video ve transkript içeriği, arama sorguları ve parolalar pakete konmaz.");
        sb.AppendLine("Klasör ve dosya adları günlükte geçebilir.");
        return sb.ToString();
    }

    private static void Ekle(ZipArchive zip, string ad, string icerik)
    {
        using var akis = zip.CreateEntry(ad, CompressionLevel.Optimal).Open();
        using var yazici = new StreamWriter(akis, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        yazici.Write(icerik);
    }

    private static string SistemBilgisi(string surum)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Uygulama     : {surum}");
        sb.AppendLine($"Klasörü      : {AppContext.BaseDirectory}");
        sb.AppendLine($"Oluşturma    : {DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Windows      : {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET         : {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture})");
        sb.AppendLine($"Dil          : {CultureInfo.CurrentCulture.Name} / {CultureInfo.CurrentUICulture.Name}");
        sb.AppendLine($"İşlemci      : {Environment.ProcessorCount} iş parçacığı");
        var bellek = GC.GetGCMemoryInfo();
        sb.AppendLine($"Bellek       : {Boyut(bellek.TotalAvailableMemoryBytes)} toplam, Sarnıç {Boyut(Environment.WorkingSet)}");
        sb.AppendLine($"Yerel disk   : {YerelDisk()}");
        return sb.ToString();
    }

    private static string YerelDisk()
    {
        try
        {
            string? kok = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            return string.IsNullOrEmpty(kok) ? "bilinmiyor" : $"{Boyut(new DriveInfo(kok).AvailableFreeSpace)} boş";
        }
        catch (Exception ex)
        {
            return $"okunamadı ({ex.Message})";
        }
    }

    private static string KlasorBilgisi(string kok, string? dizin)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Kök klasör   : {(kok.Length == 0 ? "(yok)" : kok)}");
        sb.AppendLine($"  {KurulumDenetimi.KokDenetle(kok).Ileti}");
        sb.AppendLine($"Dizin klasörü: {dizin ?? "(yok)"}");
        sb.AppendLine($"  {KurulumDenetimi.DizinDenetle(dizin, varsayilan: false).Ileti}");
        if (dizin is not null)
        {
            DosyalariYaz(sb, "Yayın klasörü", Path.Combine(dizin, "yayin"));
        }

        DosyalariYaz(sb, "Yerel dizin kopyası", Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sarnic", "dizin"));
        return sb.ToString();
    }

    private static void DosyalariYaz(StringBuilder sb, string baslik, string klasor)
    {
        sb.AppendLine().AppendLine($"{baslik}: {klasor}");
        try
        {
            if (!Directory.Exists(klasor))
            {
                sb.AppendLine("  (klasör yok)");
                return;
            }

            foreach (var dosya in new DirectoryInfo(klasor).EnumerateFiles().OrderByDescending(d => d.LastWriteTime).Take(20))
            {
                sb.AppendLine($"  {dosya.LastWriteTime:yyyy-MM-dd HH:mm}  {Boyut(dosya.Length),10}  {dosya.Name}");
            }
        }
        catch (Exception ex)
        {
            sb.AppendLine($"  okunamadı: {ex.Message}");
        }
    }

    private static string Boyut(long bayt) => bayt switch
    {
        >= 1L << 30 => $"{(bayt / (double)(1L << 30)).ToString("0.0", CultureInfo.InvariantCulture)} GB",
        >= 1L << 20 => $"{(bayt / (double)(1L << 20)).ToString("0.0", CultureInfo.InvariantCulture)} MB",
        >= 1L << 10 => $"{(bayt / (double)(1L << 10)).ToString("0.0", CultureInfo.InvariantCulture)} KB",
        _ => $"{bayt} B"
    };

    private static string? SondanOku(string yol)
    {
        try
        {
            using var akis = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            bool kesik = akis.Length > GunlukSiniri;
            if (kesik)
            {
                akis.Seek(-GunlukSiniri, SeekOrigin.End);
            }

            using var okuyucu = new StreamReader(akis, Encoding.UTF8);
            if (kesik)
            {
                okuyucu.ReadLine(); // Yarım kalan ilk satır
            }

            return okuyucu.ReadToEnd();
        }
        catch (Exception ex)
        {
            return $"Dosya okunamadı: {ex.Message}";
        }
    }
}
