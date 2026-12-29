using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Portal.Testleri")]

namespace Portal.Cekirdek;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

public enum GunlukDuzeyi { Bilgi, Uyari, Hata }

/// <summary>
/// Dönen dosyaya yazan uygulama günlüğü. <see cref="Baslat"/> çağrılana kadar hiçbir şey yazmaz;
/// bu yüzden testler ve Atölye servisi kullanıcının günlüğüne dokunmaz.
/// Hiçbir yöntem istisna fırlatmaz: günlük yazılamaması uygulamayı etkilememelidir.
/// Arama sorgusu, belge metni ve parola günlüğe yazılmaz.
/// </summary>
public static class Gunluk
{
    public const string DosyaAdi = "sarnic.log";

    /// <summary>Aynı kaydın yeniden yazılması için geçmesi gereken süre (döngüde üreyen hatalar günlüğü doldurmasın).</summary>
    internal static TimeSpan TekrarAraligi = TimeSpan.FromSeconds(60);

    private const int TekrarSozluguSiniri = 200;

    private static readonly object Kilit = new();
    private static readonly Dictionary<string, (DateTime Son, int Atlanan)> Tekrarlar = new(StringComparer.Ordinal);
    private static string? _klasor;
    private static long _enCokBayt;
    private static int _dosyaSayisi;

    /// <summary>%LOCALAPPDATA%\Sarnic\gunluk</summary>
    public static string VarsayilanKlasor => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Sarnic",
        "gunluk");

    /// <summary>Günlüğün yazıldığı klasör; günlük başlatılmadıysa null.</summary>
    public static string? Klasor
    {
        get { lock (Kilit) { return _klasor; } }
    }

    /// <summary>
    /// Günlüğü başlatır. Dosya <paramref name="enCokBayt"/> boyutuna gelince sarnic.1.log olur;
    /// en çok <paramref name="dosyaSayisi"/> dosya tutulur, en eskisi silinir.
    /// </summary>
    public static void Baslat(string? klasor = null, long enCokBayt = 1024 * 1024, int dosyaSayisi = 5)
    {
        lock (Kilit)
        {
            _klasor = string.IsNullOrWhiteSpace(klasor) ? VarsayilanKlasor : klasor;
            _enCokBayt = Math.Max(1024, enCokBayt);
            _dosyaSayisi = Math.Max(1, dosyaSayisi);
            Tekrarlar.Clear();
        }
    }

    /// <summary>Günlüğü durdurur (testler için).</summary>
    public static void Durdur()
    {
        lock (Kilit)
        {
            _klasor = null;
            Tekrarlar.Clear();
        }
    }

    public static void Bilgi(string kaynak, string ileti) => Yaz(GunlukDuzeyi.Bilgi, kaynak, ileti, null);

    public static void Uyari(string kaynak, string ileti, Exception? hata = null)
        => Yaz(GunlukDuzeyi.Uyari, kaynak, ileti, hata);

    public static void Hata(string kaynak, string ileti, Exception? hata = null)
        => Yaz(GunlukDuzeyi.Hata, kaynak, ileti, hata);

    /// <summary>Var olan günlük dosyaları, yeniden eskiye.</summary>
    public static IReadOnlyList<string> Dosyalar(string? klasor = null)
    {
        klasor ??= Klasor;
        if (string.IsNullOrWhiteSpace(klasor))
        {
            return [];
        }

        try
        {
            return Directory.Exists(klasor)
                ? Directory.GetFiles(klasor, "sarnic*.log")
                    .OrderBy(yol => SiraNo(Path.GetFileName(yol)))
                    .ToList()
                : [];
        }
        catch
        {
            return [];
        }
    }

    private static int SiraNo(string dosyaAdi)
    {
        string[] parcalar = dosyaAdi.Split('.');
        return parcalar.Length == 3 && int.TryParse(parcalar[1], NumberStyles.None, CultureInfo.InvariantCulture, out int no)
            ? no
            : 0;
    }

    private static void Yaz(GunlukDuzeyi duzey, string kaynak, string ileti, Exception? hata)
    {
        try
        {
            lock (Kilit)
            {
                if (_klasor is null)
                {
                    return;
                }

                DateTime simdi = DateTime.Now;
                string anahtar = $"{duzey}|{kaynak}|{ileti}|{hata?.GetType().FullName}|{hata?.Message}";
                int atlanan = 0;
                if (Tekrarlar.TryGetValue(anahtar, out var onceki))
                {
                    if (simdi - onceki.Son < TekrarAraligi && simdi >= onceki.Son)
                    {
                        Tekrarlar[anahtar] = (onceki.Son, onceki.Atlanan + 1);
                        return;
                    }

                    atlanan = onceki.Atlanan;
                }
                else if (Tekrarlar.Count >= TekrarSozluguSiniri)
                {
                    Tekrarlar.Clear();
                }

                Tekrarlar[anahtar] = (simdi, 0);
                DosyayaEkle(_klasor, Bicimle(simdi, duzey, kaynak, ileti, hata, atlanan));
            }
        }
        catch
        {
            // Günlük yazılamıyorsa (disk dolu, izin yok) uygulama çalışmaya devam eder.
        }
    }

    private static string Bicimle(DateTime zaman, GunlukDuzeyi duzey, string kaynak, string ileti, Exception? hata, int atlanan)
    {
        string etiket = duzey switch
        {
            GunlukDuzeyi.Hata => "HATA",
            GunlukDuzeyi.Uyari => "UYARI",
            _ => "BİLGİ"
        };

        var sb = new StringBuilder();
        sb.Append(zaman.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(" [").Append(etiket).Append("] [").Append(kaynak).Append("] ")
            .Append(GizliBilgi.Maskele(ileti));
        if (atlanan > 0)
        {
            sb.Append(" (bundan önce ").Append(atlanan).Append(" kez daha)");
        }

        sb.AppendLine();
        if (hata is not null)
        {
            foreach (string satir in GizliBilgi.Maskele(hata.ToString()).Split('\n'))
            {
                sb.Append("    ").AppendLine(satir.TrimEnd('\r'));
            }
        }

        return sb.ToString();
    }

    private static void DosyayaEkle(string klasor, string metin)
    {
        Directory.CreateDirectory(klasor);
        string yol = Path.Combine(klasor, DosyaAdi);
        byte[] veri = Encoding.UTF8.GetBytes(metin);

        var bilgi = new FileInfo(yol);
        if (bilgi.Exists && bilgi.Length > 0 && bilgi.Length + veri.Length > _enCokBayt)
        {
            Dondur(klasor, yol);
        }

        // İkinci bir Sarnıç penceresi aynı dosyaya yazıyor olabilir: kısa süre yeniden dene.
        for (int deneme = 0; ; deneme++)
        {
            try
            {
                using var akis = new FileStream(yol, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                akis.Write(veri);
                return;
            }
            catch (IOException) when (deneme < 3)
            {
                Thread.Sleep(10);
            }
        }
    }

    private static void Dondur(string klasor, string yol)
    {
        try
        {
            if (_dosyaSayisi == 1)
            {
                File.Delete(yol);
                return;
            }

            string Eski(int no) => Path.Combine(klasor, $"sarnic.{no}.log");
            File.Delete(Eski(_dosyaSayisi - 1));
            for (int no = _dosyaSayisi - 2; no >= 1; no--)
            {
                if (File.Exists(Eski(no)))
                {
                    File.Move(Eski(no), Eski(no + 1), overwrite: true);
                }
            }

            File.Move(yol, Eski(1), overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Dosya başka bir programda açıksa bu kez dönmeden devam edilir.
        }
    }
}

/// <summary>Günlük ve tanı paketi metinlerinde parola benzeri değerleri ve arama sözcüklerini gizler.</summary>
public static partial class GizliBilgi
{
    public const string Maske = "***";

    [GeneratedRegex("""(?<ad>[\w\-]*(?:parola|şifre|sifre|password|passwd|pwd|token|secret|jeton)[\w\-]*)(?<ayrac>["']?\s*[:=]\s*)(?:"(?:[^"\\]|\\.)*"|'[^']*'|[^\s"',;}]+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ParolaDeseni();

    // SQLite söz dizimi hataları aranan sözcüğü iletinin içinde yineler: near "sözcük": syntax error
    [GeneratedRegex("""near "[^"]*("|$)""", RegexOptions.CultureInvariant)]
    private static partial Regex SqliteDeseni();

    public static string Maskele(string? metin)
    {
        if (string.IsNullOrEmpty(metin))
        {
            return string.Empty;
        }

        metin = ParolaDeseni().Replace(metin, m => $"{m.Groups["ad"].Value}{m.Groups["ayrac"].Value}{Maske}");
        return SqliteDeseni().Replace(metin, $"near \"{Maske}\"");
    }

    /// <summary>Yollardaki Windows kullanıcı klasörünü %USERPROFILE% ile değiştirir.</summary>
    public static string KullaniciKlasorunuGizle(string metin, string? kullaniciKlasoru)
    {
        if (string.IsNullOrEmpty(metin) || string.IsNullOrWhiteSpace(kullaniciKlasoru) || kullaniciKlasoru.Length < 4)
        {
            return metin;
        }

        return metin
            .Replace(kullaniciKlasoru, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase)
            .Replace(kullaniciKlasoru.Replace(@"\", @"\\"), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
    }
}
