using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;
using Portal.Uygulama;

namespace Portal.ArayuzTestleri.Altyapi;

/// <summary>
/// Geçici klasörde izole sahte ders, transkript JSON, çok açılı ders ve SQLite arama dizini kurar.
/// Gerçek kullanıcı ayarlarına (kullanici.json) ve kullanıcı dizinine dokunmaz.
/// </summary>
public sealed class SahteVeriOrtami : IDisposable
{
    private const BindingFlags OzelAlan = BindingFlags.Instance | BindingFlags.NonPublic;

    public string KokKlasor { get; }
    public string YayinKlasoru { get; }
    public string YerelDizinKlasoru { get; }
    public string IndeksOnbellekKlasoru { get; }
    public string DbYolu { get; }

    public SahteVeriOrtami()
    {
        KokKlasor = Path.Combine(Path.GetTempPath(), "sarnic_ui_test_" + Guid.NewGuid().ToString("N"));
        YayinKlasoru = Path.Combine(KokKlasor, "dizin_yayin");
        YerelDizinKlasoru = Path.Combine(KokKlasor, "dizin_yerel");
        IndeksOnbellekKlasoru = Path.Combine(KokKlasor, "indeks_onbellek");
        DbYolu = Path.Combine(YayinKlasoru, "dizin-20261204-000000-000001.db");

        Directory.CreateDirectory(KokKlasor);
        Directory.CreateDirectory(IndeksOnbellekKlasoru);
    }

    public void DizinKur(bool guncelYaz = true)
    {
        Directory.CreateDirectory(YayinKlasoru);
        Directory.CreateDirectory(YerelDizinKlasoru);
        SemaKur(DbYolu);
        if (guncelYaz)
        {
            File.WriteAllText(Path.Combine(YayinKlasoru, "guncel.txt"), Path.GetFileName(DbYolu), Encoding.UTF8);
        }
    }

    public DizinKaynagi DizinKaynagiOlusturVeYenile()
    {
        var kaynak = new DizinKaynagi(YayinKlasoru, YerelDizinKlasoru);
        var gorev = kaynak.YenileAsync();
        DispatcherPompa.Bekle(() => gorev.IsCompleted, hataIletisi: "Dizin kaynağı yenilenemedi.");
        gorev.GetAwaiter().GetResult();
        return kaynak;
    }

    public long DosyaEkle(
        string yol,
        string ad,
        string? klasor = null,
        string? uzanti = null,
        long boyut = 1024,
        DateTime? degisme = null,
        string tur = "belge",
        string durum = "tamam",
        string? sha = null,
        int? sayfaSayisi = null,
        string? ders = null)
    {
        klasor ??= Path.GetDirectoryName(yol) ?? string.Empty;
        if (uzanti == null)
        {
            string ext = Path.GetExtension(ad);
            uzanti = ext.StartsWith('.') ? ext[1..].ToLowerInvariant() : ext.ToLowerInvariant();
        }

        long degismeUnix = degisme.HasValue
            ? new DateTimeOffset(degisme.Value.ToUniversalTime()).ToUnixTimeSeconds()
            : DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using var conn = new SqliteConnection($"Data Source={DbYolu}");
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO dosya (yol, ad, klasor, uzanti, boyut, degisme, tur, durum, hata, sha, sayfa_sayisi, ocr_sayfa, ders, norm_ad, norm_yol)
            VALUES (@yol, @ad, @klasor, @uzanti, @boyut, @degisme, @tur, @durum, NULL, @sha, @sayfa_sayisi, NULL, @ders, @norm_ad, @norm_yol);
            SELECT last_insert_rowid();";

        cmd.Parameters.AddWithValue("@yol", yol);
        cmd.Parameters.AddWithValue("@ad", ad);
        cmd.Parameters.AddWithValue("@klasor", klasor);
        cmd.Parameters.AddWithValue("@uzanti", uzanti);
        cmd.Parameters.AddWithValue("@boyut", boyut);
        cmd.Parameters.AddWithValue("@degisme", degismeUnix);
        cmd.Parameters.AddWithValue("@tur", tur);
        cmd.Parameters.AddWithValue("@durum", durum);
        cmd.Parameters.AddWithValue("@sha", (object?)sha ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@sayfa_sayisi", (object?)sayfaSayisi ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ders", (object?)ders ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@norm_ad", DosyaNormalizasyon.Normalle(ad));
        cmd.Parameters.AddWithValue("@norm_yol", DosyaNormalizasyon.Normalle(yol));

        return (long)cmd.ExecuteScalar()!;
    }

    public long SayfaEkle(
        long dosyaId,
        int no,
        string etiket,
        string metin,
        string kaynak = "metin",
        double? guven = null)
    {
        using var conn = new SqliteConnection($"Data Source={DbYolu}");
        conn.Open();
        using var tx = conn.BeginTransaction();

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
            INSERT INTO sayfa (dosya_id, no, etiket, kaynak, guven, metin)
            VALUES (@dosya_id, @no, @etiket, @kaynak, @guven, @metin);
            SELECT last_insert_rowid();";

        cmd.Parameters.AddWithValue("@dosya_id", dosyaId);
        cmd.Parameters.AddWithValue("@no", no);
        cmd.Parameters.AddWithValue("@etiket", etiket);
        cmd.Parameters.AddWithValue("@kaynak", kaynak);
        cmd.Parameters.AddWithValue("@guven", (object?)guven ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@metin", metin);

        long sayfaId = (long)cmd.ExecuteScalar()!;

        using var ftsCmd = conn.CreateCommand();
        ftsCmd.Transaction = tx;
        ftsCmd.CommandText = "INSERT INTO sayfa_fts(rowid, norm) VALUES (@rowid, @norm);";
        ftsCmd.Parameters.AddWithValue("@rowid", sayfaId);
        ftsCmd.Parameters.AddWithValue("@norm", TrNormalizasyon.Normalle(metin));
        ftsCmd.ExecuteNonQuery();

        tx.Commit();
        return sayfaId;
    }

    public DersKaydi DersEkle(
        string ad,
        IReadOnlyList<(int No, double Bas, double Son, string Metin)> segmentler,
        string kaynakOzet = "ozet_test",
        double? sureSn = null)
    {
        string dersKlasoru = Path.Combine(KokKlasor, $"{ad}_islenmis");
        Directory.CreateDirectory(dersKlasoru);

        string jsonYolu = Path.Combine(dersKlasoru, $"{ad}.json");
        double hesaplananSure = sureSn ?? (segmentler.Count > 0 ? segmentler[^1].Son : 30.0);

        var veri = new
        {
            sema_surumu = 2,
            ad,
            kaynak_ozet = kaynakOzet,
            sure_sn = hesaplananSure,
            segmentler = segmentler.Select(s => new
            {
                no = s.No,
                bas = s.Bas,
                son = s.Son,
                metin = s.Metin
            }).ToArray()
        };

        File.WriteAllText(jsonYolu, JsonSerializer.Serialize(veri), Encoding.UTF8);
        return new DersKaydi(ad, dersKlasoru, jsonYolu, null);
    }

    public (DersTanimi Ders, DersKaydi Kayit) CokAciliDersEkle(
        string ad,
        IReadOnlyList<(int No, double Bas, double Son, string Metin)> segmentler,
        string kaynakOzet = "ozet_cok_acili",
        IReadOnlyList<string>? kanalAdlari = null)
    {
        var kayit = DersEkle(ad, segmentler, kaynakOzet);
        string dersJsonYolu = Path.Combine(kayit.KlasorYolu, "ders.json");

        var adlar = kanalAdlari is { Count: > 0 } ? kanalAdlari : ["kamera1"];
        var dersJson = new
        {
            sema_surumu = 1,
            ad,
            referans_kanal = adlar[0],
            kanallar = adlar.Select(kanalAdi => new
            {
                ad = kanalAdi,
                ofset_sn = 0.0,
                drift_ppm = 0.0,
                guvenilir = true,
                parcalar = Array.Empty<object>()
            }).ToArray(),
            senkron = new
            {
                yontem = "tekli",
                drift_ppm = 0.0,
                guven = 1.0,
                guvenilir = true
            },
            elle_isaretler = Array.Empty<object>()
        };

        File.WriteAllText(dersJsonYolu, JsonSerializer.Serialize(dersJson), Encoding.UTF8);
        var tanim = DersTanimiOkuyucu.Oku(dersJsonYolu);
        return (tanim, kayit);
    }

    public AramaPenceresi AramaPenceresiHazirla(
        DizinKaynagi? ozelDizin = null,
        MessageBoxYanitlayici? yanitlayici = null,
        Func<string, Transkript>? transkriptOkuyucu = null,
        bool indekslemeyiBekle = true)
    {
        var pencere = new AramaPenceresi(KokKlasor)
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        // Test indeks önbelleğini %LOCALAPPDATA% yerine geçici klasörde tut
        var motorAlani = typeof(AramaPenceresi).GetField("_aramaMotoru", OzelAlan)!;
        if (motorAlani.GetValue(pencere) is IDisposable eskiMotor)
        {
            eskiMotor.Dispose();
        }
        motorAlani.SetValue(
            pencere,
            new MetinAramaMotoru(new IndeksOnbellek(IndeksOnbellekKlasoru), new DuzeltmeDeposu(KokKlasor), transkriptOkuyucu));

        pencere.Show();
        if (!indekslemeyiBekle)
        {
            return pencere;
        }

        var indeksGorevAlani = typeof(AramaPenceresi).GetField("_indekslemeGorevi", OzelAlan)!;
        DispatcherPompa.Bekle(
            () =>
            {
                if (!pencere.IsLoaded || pencere.IlerlemeCubugu.Visibility != Visibility.Collapsed)
                {
                    return false;
                }

                string durum = pencere.DurumBilgisi.Text;
                if (durum.StartsWith("Dersler taranıyor", StringComparison.Ordinal) ||
                    durum.StartsWith("İndeksleniyor", StringComparison.Ordinal))
                {
                    return false;
                }

                if (indeksGorevAlani.GetValue(pencere) is Task g && !g.IsCompleted)
                {
                    return false;
                }

                // Kurucudaki ilk arka plan DizinKaynagiKur görevinin bitmesini bekle
                return !string.Equals(pencere.DurumDizin.Text, "Dizin yükleniyor", StringComparison.Ordinal);
            },
            yanitlayici: yanitlayici,
            hataIletisi: "AramaPenceresi başlangıç yüklemesi tamamlanmadı.");

        if (ozelDizin != null)
        {
            DizinKaynaginiAta(pencere, ozelDizin);
        }

        pencere.UpdateLayout();
        return pencere;
    }

    public static void DizinKaynaginiAta(AramaPenceresi pencere, DizinKaynagi kaynak)
    {
        var alan = typeof(AramaPenceresi).GetField("_dizinKaynagi", OzelAlan)!;
        if (alan.GetValue(pencere) is DizinKaynagi eski && !ReferenceEquals(eski, kaynak))
        {
            eski.Dispose();
        }
        alan.SetValue(pencere, kaynak);
        typeof(AramaPenceresi).GetMethod("DizinDurumunuGuncelle", OzelAlan)!.Invoke(pencere, null);
    }

    public static bool AramaSuruyorMu(AramaPenceresi pencere)
    {
        var zamanlayici = (DispatcherTimer)typeof(AramaPenceresi).GetField("_aramaZamanlayici", OzelAlan)!.GetValue(pencere)!;
        var cts = typeof(AramaPenceresi).GetField("_aramaCts", OzelAlan)!.GetValue(pencere);
        var gorev = typeof(AramaPenceresi).GetField("_devamEdenAramaGorevi", OzelAlan)!.GetValue(pencere);
        bool enterBekliyor = (bool)typeof(AramaPenceresi).GetField("_enterAcmaBekliyor", OzelAlan)!.GetValue(pencere)!;
        return zamanlayici.IsEnabled || cts != null || gorev != null || enterBekliyor;
    }

    public static string SonAramaSorgusu(AramaPenceresi pencere) =>
        (string)typeof(AramaPenceresi).GetField("_sonAramaSorgusu", OzelAlan)!.GetValue(pencere)!;

    public static bool SonAramaHataVarMi(AramaPenceresi pencere) =>
        (bool)typeof(AramaPenceresi).GetField("_sonAramaHataVar", OzelAlan)!.GetValue(pencere)!;

    public static void ParolaDogrulanmisYap(OynaticiPenceresi pencere)
    {
        typeof(OynaticiPenceresi).GetField("_oturumParolaDogrulandi", OzelAlan)!.SetValue(pencere, true);
    }

    public static void ParolaDogrulanmisYap(CokAciliOynaticiPenceresi pencere)
    {
        typeof(CokAciliOynaticiPenceresi).GetField("_parolaDogrulandi", OzelAlan)!.SetValue(pencere, true);
    }

    public static bool GecisOnayiSoruluyorMu(Window pencere) => pencere switch
    {
        OynaticiPenceresi tekli => (bool)typeof(OynaticiPenceresi).GetField("_gecisOnayiSoruluyor", OzelAlan)!.GetValue(tekli)!,
        CokAciliOynaticiPenceresi cokAcili => (bool)typeof(CokAciliOynaticiPenceresi).GetField("_gecisOnayiSoruluyor", OzelAlan)!.GetValue(cokAcili)!,
        _ => false
    };

    private static void SemaKur(string dbYolu)
    {
        string semaSql = SemaDosyasiOku();
        using var conn = new SqliteConnection($"Data Source={dbYolu}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = semaSql;
        cmd.ExecuteNonQuery();
    }

    private static string SemaDosyasiOku()
    {
        string ciktiYolu = Path.Combine(AppContext.BaseDirectory, "ortak", "dizin_sema.sql");
        if (File.Exists(ciktiYolu))
        {
            return File.ReadAllText(ciktiYolu, Encoding.UTF8);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 8 && dir != null; i++)
        {
            string aday1 = Path.Combine(dir.FullName, "ortak", "dizin_sema.sql");
            if (File.Exists(aday1))
            {
                return File.ReadAllText(aday1, Encoding.UTF8);
            }

            string aday2 = Path.Combine(dir.FullName, "kaynak", "ortak", "dizin_sema.sql");
            if (File.Exists(aday2))
            {
                return File.ReadAllText(aday2, Encoding.UTF8);
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException("dizin_sema.sql bulunamadı: " + ciktiYolu);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        for (int i = 0; i < 5; i++)
        {
            try
            {
                if (Directory.Exists(KokKlasor))
                {
                    Directory.Delete(KokKlasor, true);
                }
                break;
            }
            catch
            {
                Thread.Sleep(50);
            }
        }
    }
}
