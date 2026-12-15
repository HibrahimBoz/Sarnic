using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using Portal.Cekirdek;
using Portal.Uygulama.Temalar;

namespace Portal.Uygulama;

/// <summary>
/// Tema, çeviri ve klasör ayarlarını ayar dosyası düzenlemeden değiştirmeyi sağlar.
/// Seçimler anında uygulanır; ayrıca "Kaydet" adımı yoktur.
/// </summary>
public partial class AyarlarPenceresi : Window
{
    private readonly Func<Task<string?>> _kokDegistir;
    private readonly Func<string> _dizinYolu;

    /// <param name="kokYolu">Şu anki kök klasör.</param>
    /// <param name="dizinYolu">Etkin dizin klasörünü verir (kök değişince yeniden okunur).</param>
    /// <param name="kokDegistir">Klasör seçtirip kökü değiştirir; yeni kökü ya da vazgeçilirse null döner.</param>
    internal AyarlarPenceresi(string kokYolu, Func<string> dizinYolu, Func<Task<string?>> kokDegistir)
    {
        InitializeComponent();
        _dizinYolu = dizinYolu;
        _kokDegistir = kokDegistir;

        KokYoluKutusu.Text = kokYolu;
        DizinYoluKutusu.Text = dizinYolu();
        CeviriKutusu.IsChecked = CeviriAyariniOku();
        SurumMetni.Text = SurumBilgisi();

        TemaDugmeleriniGuncelle();
        TemaYoneticisi.Degisti += TemaYoneticisi_Degisti;
        Closed += (_, _) => TemaYoneticisi.Degisti -= TemaYoneticisi_Degisti;
    }

    private static bool CeviriAyariniOku()
    {
        try
        {
            return KokYapilandirma.CeviriGosterOku();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Ürün adı ve derleme sürümü; ClickOnce sürümü varsa o gösterilir.</summary>
    internal static string SurumBilgisi()
    {
        var asm = Assembly.GetExecutingAssembly();
        string? bilgi = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(bilgi))
        {
            // Derleyicinin eklediği "+commit" kısmı kullanıcıya gösterilmez.
            int arti = bilgi.IndexOf('+');
            if (arti > 0)
            {
                bilgi = bilgi[..arti];
            }
        }

        string surum = !string.IsNullOrWhiteSpace(bilgi)
            ? bilgi
            : asm.GetName().Version?.ToString() ?? "-";
        return $"{UrunAdi.Etkin} · sürüm {surum}";
    }

    private void TemaYoneticisi_Degisti(object? sender, EventArgs e) => TemaDugmeleriniGuncelle();

    private void TemaDugmeleriniGuncelle()
    {
        bool acik = TemaYoneticisi.AcikMi;
        AcikTemaDugmesi.IsChecked = acik;
        KoyuTemaDugmesi.IsChecked = !acik;
    }

    private void KoyuTemaDugmesi_Click(object sender, RoutedEventArgs e)
    {
        TemaYoneticisi.SecVeKaydet(KokYapilandirma.TemaKoyu);
        TemaDugmeleriniGuncelle();
    }

    private void AcikTemaDugmesi_Click(object sender, RoutedEventArgs e)
    {
        TemaYoneticisi.SecVeKaydet(KokYapilandirma.TemaAcik);
        TemaDugmeleriniGuncelle();
    }

    private void CeviriKutusu_Click(object sender, RoutedEventArgs e)
    {
        bool deger = CeviriKutusu.IsChecked == true;
        try
        {
            KokYapilandirma.CeviriGosterKaydet(deger);
        }
        catch (Exception ex)
        {
            CeviriKutusu.IsChecked = !deger;
            Ileti.Goster(this,
                $"Çeviri ayarı kaydedilemedi.\n\n{ex.Message}",
                "Ayarlar",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void KokDegistirDugmesi_Click(object sender, RoutedEventArgs e)
    {
        KokDegistirDugmesi.IsEnabled = false;
        try
        {
            string? yeniKok = await _kokDegistir();
            if (!string.IsNullOrWhiteSpace(yeniKok))
            {
                KokYoluKutusu.Text = yeniKok;
                DizinYoluKutusu.Text = _dizinYolu();
            }
        }
        finally
        {
            KokDegistirDugmesi.IsEnabled = true;
        }
    }

    private void DizinAcDugmesi_Click(object sender, RoutedEventArgs e)
    {
        string yol = DizinYoluKutusu.Text;
        if (string.IsNullOrWhiteSpace(yol) || !Directory.Exists(yol))
        {
            Ileti.Goster(this,
                "Dizin klasörü henüz oluşturulmamış.\n\nAtölye ilk dizinlemeyi yapınca klasör burada görünür.",
                "Ayarlar",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            AramaPenceresi.SurecBaslat(new ProcessStartInfo(yol) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this,
                $"Klasör açılamadı.\n\n{ex.Message}",
                "Ayarlar",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void KapatDugmesi_Click(object sender, RoutedEventArgs e) => Close();

    private void Pencere_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }
}
