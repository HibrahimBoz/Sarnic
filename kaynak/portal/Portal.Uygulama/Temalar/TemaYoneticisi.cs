using System.Windows;
using Portal.Cekirdek;

namespace Portal.Uygulama.Temalar;

/// <summary>
/// Açık ve koyu tema arasında geçişi yönetir.
/// Tema.xaml koyu paleti varsayılan olarak içerir; açık tema seçilince
/// Renkler.Acik.xaml uygulama kaynaklarının sonuna eklenir ve DynamicResource
/// ile bağlı her fırça anında yeni rengi alır.
/// </summary>
public static class TemaYoneticisi
{
    private const string PaletYoluOnEki = "/Temalar/Renkler.";

    /// <summary>Şu anda uygulanan tema ("koyu" veya "acik").</summary>
    public static string Etkin { get; private set; } = KokYapilandirma.TemaKoyu;

    /// <summary>Etkin tema açık mı?</summary>
    public static bool AcikMi => Etkin == KokYapilandirma.TemaAcik;

    /// <summary>Tema değiştiğinde tetiklenir.</summary>
    public static event EventHandler? Degisti;

    /// <summary>
    /// Kullanıcının kayıtlı temasını okuyup uygular. Okuma hatasında koyu tema kalır.
    /// </summary>
    public static void KayitliTemayiUygula()
    {
        string tema;
        try
        {
            tema = KokYapilandirma.TemaOku();
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Ayar", "Tema okunamadı", ex);
            tema = KokYapilandirma.TemaKoyu;
        }

        Uygula(tema);
    }

    /// <summary>
    /// Verilen temayı uygular. Kaydetmez; kalıcı yapmak için <see cref="DegistirVeKaydet"/> kullanılır.
    /// </summary>
    public static void Uygula(string tema)
    {
        tema = KokYapilandirma.TemaAdiniDuzelt(tema);
        var uygulama = Application.Current;
        if (uygulama is null)
        {
            return;
        }

        var sozlukler = uygulama.Resources.MergedDictionaries;
        var eskiPalet = sozlukler.FirstOrDefault(PaletMi);
        if (eskiPalet is not null)
        {
            sozlukler.Remove(eskiPalet);
        }

        if (tema == KokYapilandirma.TemaAcik)
        {
            string asm = typeof(TemaYoneticisi).Assembly.GetName().Name ?? "Sarnic";
            sozlukler.Add(new ResourceDictionary
            {
                Source = new Uri($"/{asm};component{PaletYoluOnEki}Acik.xaml", UriKind.Relative)
            });
        }

        bool degisti = Etkin != tema;
        Etkin = tema;
        if (degisti)
        {
            Degisti?.Invoke(null, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Açık ve koyu tema arasında geçiş yapar ve seçimi kullanici.json dosyasına yazar.
    /// Kaydetme hatası temayı geri almaz; yalnızca bir sonraki açılışta varsayılana dönülür.
    /// </summary>
    public static void DegistirVeKaydet()
    {
        SecVeKaydet(AcikMi ? KokYapilandirma.TemaKoyu : KokYapilandirma.TemaAcik);
    }

    /// <summary>
    /// Verilen temayı uygular ve kullanici.json dosyasına yazar (Ayarlar penceresi kullanır).
    /// </summary>
    public static void SecVeKaydet(string tema)
    {
        tema = KokYapilandirma.TemaAdiniDuzelt(tema);
        Uygula(tema);
        try
        {
            KokYapilandirma.TemaKaydet(tema);
        }
        catch (Exception ex)
        {
            // Ayar dosyasına yazılamazsa tema bu oturum için geçerli kalır.
            Gunluk.Uyari("Ayar", "Tema kaydedilemedi", ex);
        }
    }

    private static bool PaletMi(ResourceDictionary sozluk)
    {
        return sozluk.Source?.OriginalString.Contains(PaletYoluOnEki, StringComparison.OrdinalIgnoreCase) == true;
    }
}
