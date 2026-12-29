namespace Portal.Cekirdek;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

/// <summary>Ayar dosyasında bulunan ve uygulamayı durdurmayan bir sorun.</summary>
public sealed record AyarSorunu(string Dosya, string Alan, string Aciklama)
{
    public override string ToString()
        => Alan.Length == 0 ? $"{Dosya}: {Aciklama}" : $"{Dosya}, \"{Alan}\": {Aciklama}";
}

/// <summary>
/// ayar.json ve kullanici.json için ortak, hoşgörülü JSON okuyucu ve atomik yazıcı.
/// Alan adında büyük/küçük harf, yorum satırı ve sondaki virgül sorun sayılmaz; tanınmayan alanlar korunur.
/// </summary>
internal sealed class AyarDosyasi
{
    private static readonly JsonDocumentOptions OkumaAyari = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    private static readonly JsonWriterOptions YazmaAyari = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Indented = true
    };

    private readonly List<KeyValuePair<string, JsonElement>> _alanlar = [];

    private AyarDosyasi(string yol) => Yol = yol;

    public string Yol { get; }

    public string Ad => Path.GetFileName(Yol);

    public bool Var { get; private init; }

    /// <summary>Dosya var ama okunamadı ya da geçerli bir JSON nesnesi değil.</summary>
    public string? Bozukluk { get; private set; }

    public Exception? OkumaHatasi { get; private set; }

    public IEnumerable<string> AlanAdlari => _alanlar.Select(a => a.Key);

    public static AyarDosyasi Oku(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol) || !File.Exists(yol))
        {
            return new AyarDosyasi(yol ?? string.Empty);
        }

        var dosya = new AyarDosyasi(yol) { Var = true };
        try
        {
            string metin;
            using (var akis = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var okuyucu = new StreamReader(akis, Encoding.UTF8))
            {
                metin = okuyucu.ReadToEnd();
            }

            if (string.IsNullOrWhiteSpace(metin))
            {
                return dosya;
            }

            using var belge = JsonDocument.Parse(metin, OkumaAyari);
            if (belge.RootElement.ValueKind != JsonValueKind.Object)
            {
                dosya.Bozukluk = "Dosya bir JSON nesnesi değil, yok sayıldı.";
                return dosya;
            }

            foreach (var alan in belge.RootElement.EnumerateObject())
            {
                if (!dosya.Al(alan.Name, out _))
                {
                    dosya._alanlar.Add(new(alan.Name, alan.Value.Clone()));
                }
            }
        }
        catch (JsonException ex)
        {
            dosya.Bozukluk = $"JSON bozuk (satır {(ex.LineNumber ?? 0) + 1}), dosya yok sayıldı.";
        }
        catch (Exception ex)
        {
            dosya.Bozukluk = $"Dosya okunamadı: {ex.Message}";
            dosya.OkumaHatasi = ex;
        }

        return dosya;
    }

    public bool Al(string ad, out JsonElement deger)
    {
        foreach (var alan in _alanlar)
        {
            if (string.Equals(alan.Key, ad, StringComparison.OrdinalIgnoreCase))
            {
                deger = alan.Value;
                return true;
            }
        }

        deger = default;
        return false;
    }

    /// <summary>Metin alanını olduğu gibi okur; alan yoksa veya metin değilse null.</summary>
    public string? Metin(string ad)
        => Al(ad, out var deger) && deger.ValueKind == JsonValueKind.String ? deger.GetString() : null;

    /// <summary>Metin alanını okur; boş veya boşluktan oluşan değer null sayılır.</summary>
    public string? DoluMetin(string ad)
    {
        string? deger = Metin(ad);
        return string.IsNullOrWhiteSpace(deger) ? null : deger;
    }

    public bool Mantiksal(string ad) => Al(ad, out var deger) && deger.ValueKind == JsonValueKind.True;

    /// <summary>
    /// Alanı değiştirip dosyayı <paramref name="hedefYol"/> konumuna atomik yazar (.tmp + Move).
    /// Diğer alanlar olduğu gibi kalır. null değer alanı kaldırır.
    /// Bozuk bir dosyanın üzerine yazılacaksa özgün hâli .bozuk ekiyle saklanır.
    /// </summary>
    public void Yaz(string hedefYol, params (string Ad, object? Deger)[] degisiklikler)
    {
        if (OkumaHatasi is not null)
        {
            // Dosya kilitliyse üzerine yazmak öteki ayarları silerdi.
            throw new IOException($"Ayar dosyası okunamadığı için değiştirilmedi: {Yol}", OkumaHatasi);
        }

        string? klasor = Path.GetDirectoryName(hedefYol);
        if (!string.IsNullOrEmpty(klasor))
        {
            Directory.CreateDirectory(klasor);
        }

        if (Bozukluk is not null && File.Exists(Yol))
        {
            File.Copy(Yol, hedefYol + ".bozuk", overwrite: true);
        }

        string geciciYol = Path.Combine(klasor ?? ".", $"{Path.GetFileName(hedefYol)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var akis = new FileStream(geciciYol, FileMode.CreateNew, FileAccess.Write))
            using (var yazici = new Utf8JsonWriter(akis, YazmaAyari))
            {
                yazici.WriteStartObject();
                var kalanlar = degisiklikler.ToList();
                foreach (var alan in _alanlar)
                {
                    int sira = kalanlar.FindIndex(d => string.Equals(d.Ad, alan.Key, StringComparison.OrdinalIgnoreCase));
                    if (sira >= 0)
                    {
                        AlanYaz(yazici, kalanlar[sira].Ad, kalanlar[sira].Deger);
                        kalanlar.RemoveAt(sira);
                        continue;
                    }

                    yazici.WritePropertyName(alan.Key);
                    alan.Value.WriteTo(yazici);
                }

                foreach (var (ad, deger) in kalanlar)
                {
                    AlanYaz(yazici, ad, deger);
                }

                yazici.WriteEndObject();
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

    private static void AlanYaz(Utf8JsonWriter yazici, string ad, object? deger)
    {
        switch (deger)
        {
            case null:
                break;
            case bool mantiksal:
                yazici.WriteBoolean(ad, mantiksal);
                break;
            default:
                yazici.WriteString(ad, deger.ToString());
                break;
        }
    }
}
