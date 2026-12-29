namespace Portal.Servis;

using System.Globalization;
using Microsoft.Data.Sqlite;
using Portal.Cekirdek.Yonetim;

/// <summary>Düzenli dizinleme kayıtları. Vadesi gelen klasör sıradan bir iş olarak kuyruğa girer.</summary>
public sealed partial class IsKuyrugu
{
    public const int EnCokDuzenli = 20;

    /// <summary>Klasörü ekler; zaten varsa aralığını değiştirir. Sınır aşılırsa false döner.</summary>
    public bool DuzenliKaydet(string yol, int aralikDk, string ekleyen)
    {
        yol = SonAyracsiz(yol);
        lock (_kilit)
        {
            using var db = Ac();
            using var say = db.CreateCommand();
            say.CommandText = "SELECT COUNT(*) FROM duzenli WHERE yol<>$y";
            say.Parameters.AddWithValue("$y", yol);
            if ((long)say.ExecuteScalar()! >= EnCokDuzenli)
            {
                return false;
            }
            // son_ekleme boş: ilk dizinleme beklemeden sıraya girer.
            Calistir(db, """
                INSERT INTO duzenli(yol, aralik_dk, ekleyen) VALUES($y,$a,$e)
                ON CONFLICT(yol) DO UPDATE SET aralik_dk=excluded.aralik_dk, ekleyen=excluded.ekleyen, son_ekleme=NULL
                """, ("$y", yol), ("$a", aralikDk), ("$e", ekleyen));
            return true;
        }
    }

    public bool DuzenliSil(long id)
    {
        lock (_kilit)
        {
            using var db = Ac();
            return Calistir(db, "DELETE FROM duzenli WHERE id=$i", ("$i", id)) > 0;
        }
    }

    public List<DuzenliDizinleme> Duzenliler()
    {
        lock (_kilit)
        {
            using var db = Ac();
            return DuzenliListele(db);
        }
    }

    /// <summary>Vadesi gelen klasörleri sıraya koyar; eklenen iş sayısını döndürür.</summary>
    public int VadesiGelenleriEkle(DateTime simdiUtc)
    {
        lock (_kilit)
        {
            List<DuzenliDizinleme> hepsi;
            HashSet<string> suren;
            using (var db = Ac())
            {
                hepsi = DuzenliListele(db);
                if (hepsi.Count == 0)
                {
                    return 0;
                }
                suren = Listele(db, "WHERE tur=$t AND durum IN ($b,$c)",
                        ("$t", IsSabitleri.TurDizinle), ("$b", IsSabitleri.Bekliyor), ("$c", IsSabitleri.Calisiyor))
                    .Select(i => SonAyracsiz(i.Yol)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            int eklenen = 0;
            foreach (var d in hepsi)
            {
                if (ZamanOku(d.SonEkleme) is DateTime son && simdiUtc >= son && simdiUtc - son < TimeSpan.FromMinutes(d.AralikDk))
                {
                    continue;
                }
                // Aynı klasör sırada ya da sürüyorsa yenisi eklenmez; süre yeniden sayılır, kuyruk dizinlemeyle dolmaz.
                if (!suren.Contains(d.Yol))
                {
                    if (Ekle(IsSabitleri.TurDizinle, d.Yol, null, "düzenli: " + d.Ekleyen) == null)
                    {
                        break;   // Kuyruk dolu: vade durur, sonraki turda yeniden denenir.
                    }
                    eklenen++;
                }
                using var db = Ac();
                Calistir(db, "UPDATE duzenli SET son_ekleme=$z WHERE id=$i",
                    ("$z", simdiUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)), ("$i", d.Id));
            }
            return eklenen;
        }
    }

    private static List<DuzenliDizinleme> DuzenliListele(SqliteConnection db)
    {
        using var k = db.CreateCommand();
        k.CommandText = "SELECT id,yol,aralik_dk,ekleyen,son_ekleme FROM duzenli ORDER BY id";
        var sonuc = new List<DuzenliDizinleme>();
        using var r = k.ExecuteReader();
        while (r.Read())
        {
            sonuc.Add(new DuzenliDizinleme
            {
                Id = r.GetInt64(0),
                Yol = r.GetString(1),
                AralikDk = r.GetInt32(2),
                Ekleyen = r.GetString(3),
                SonEkleme = r.IsDBNull(4) ? null : r.GetString(4),
            });
        }
        return sonuc;
    }

    /// <summary>Aynı klasör sondaki ters bölü yüzünden iki kez kaydedilmesin. Sürücü kökü ("D:\") korunur.</summary>
    private static string SonAyracsiz(string yol) => Path.TrimEndingDirectorySeparator(yol);

    private static DateTime? ZamanOku(string? metin) =>
        DateTime.TryParse(metin, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var z) ? z : null;
}

/// <summary>Vadesi gelen düzenli dizinlemeleri kuyruğa koyar.</summary>
public sealed class DuzenliZamanlayici
{
    private readonly IsKuyrugu _kuyruk;
    private readonly TimeSpan _aralik;

    public DuzenliZamanlayici(IsKuyrugu kuyruk, TimeSpan? aralik = null)
    {
        _kuyruk = kuyruk;
        _aralik = aralik ?? TimeSpan.FromSeconds(30);
    }

    public async Task CalistirAsync(CancellationToken durdur)
    {
        while (!durdur.IsCancellationRequested)
        {
            try
            {
                _kuyruk.VadesiGelenleriEkle(DateTime.UtcNow);
            }
            catch (SqliteException e)
            {
                // Bir turun hatası servisi durdurmasın; sonraki turda yeniden denenir.
                Console.Error.WriteLine("Düzenli dizinleme hatası: " + e.Message);
            }
            try
            {
                await Task.Delay(_aralik, durdur);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
