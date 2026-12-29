namespace Portal.Uygulama;

using Portal.Cekirdek;
using LibVLCSharp.Shared;

public static class LibVlcAyarlari
{


    private static readonly object BaslatmaKilidi = new();
    private static bool _coreBaslatildi;

    public static LibVLC Olustur()
    {
        CoreBaslat();
        string[] secenekler = SecenekleriBirlestir(SarnicAyarlari.Yukle().VlcSecenekleri);
        try
        {
            return new LibVLC(secenekler);
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Oynatıcı", "LibVLC donanım hızlandırmayla açılamadı, onsuz deneniyor", ex);
            return new LibVLC(DonanimsizSecenekler(secenekler));
        }
    }

    private static readonly Lazy<LibVLC> _paylasilan = new(Olustur, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Uygulama genelinde tek LibVLC örneği; her pencerede yeniden kurulmaz.</summary>
    public static LibVLC Paylasilan => _paylasilan.Value;

    /// <summary>LibVLC'yi arka planda önceden kurar.</summary>
    public static void OnIsit()
    {
        _ = Task.Run(() =>
        {
            try { _ = _paylasilan.Value; }
            catch (Exception ex)
            {
                // İlk gerçek kullanımda hata yeniden fırlatılır.
                Gunluk.Uyari("Oynatıcı", "LibVLC önceden hazırlanamadı", ex);
            }
        });
    }

    public static string[] SecenekleriBirlestir(IEnumerable<string>? ek) => VlcSecenekleri.Birlestir(ek);

    /// <summary>Yayın klasöründe, kullanıcı arayüzü açmadan eklenti önbelleğini üretir.</summary>
    public static void EklentiOnbellegiOlustur()
    {
        CoreBaslat();
        using var vlc = new LibVLC("--intf=dummy", "--ignore-config", "--reset-plugins-cache",
            "--no-video-title-show", "--no-osd", "--no-stats");
    }

    private static string[] DonanimsizSecenekler(IEnumerable<string> secenekler)
    {
        return secenekler
            .Select(secenek => secenek.StartsWith("--avcodec-hw=", StringComparison.Ordinal)
                ? "--avcodec-hw=none"
                : secenek)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static void CoreBaslat()
    {
        lock (BaslatmaKilidi)
        {
            if (_coreBaslatildi)
            {
                return;
            }

            Core.Initialize();
            _coreBaslatildi = true;
        }
    }
}
