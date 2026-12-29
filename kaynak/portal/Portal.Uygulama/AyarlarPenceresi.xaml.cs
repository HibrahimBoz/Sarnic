using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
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
    private readonly Action? _dizinDegisti;

    /// <summary>Dizin klasörü seçme penceresi; arayüz testleri değiştirir.</summary>
    internal static Func<Window, string?> DizinKlasoruSec = DizinKlasoruSecVarsayilan;

    /// <summary>Boşsa kullanıcının gerçek ayar dosyası; arayüz testleri değiştirir.</summary>
    internal static string? KullaniciAyarYolu;

    /// <param name="kokYolu">Şu anki kök klasör.</param>
    /// <param name="dizinYolu">Etkin dizin klasörünü verir (kök değişince yeniden okunur).</param>
    /// <param name="kokDegistir">Klasör seçtirip kökü değiştirir; yeni kökü ya da vazgeçilirse null döner.</param>
    /// <param name="dizinDegisti">Yeni dizin klasörünü hemen kullanıma alır; verilmezse sonraki açılışta kullanılır.</param>
    internal AyarlarPenceresi(string kokYolu, Func<string> dizinYolu, Func<Task<string?>> kokDegistir,
        Action? dizinDegisti = null)
    {
        InitializeComponent();
        _dizinYolu = dizinYolu;
        _kokDegistir = kokDegistir;
        _dizinDegisti = dizinDegisti;
        Kaydirici.MaxHeight = Math.Max(320, SystemParameters.WorkArea.Height - 130);

        KokYoluKutusu.Text = kokYolu;
        DizinYoluKutusu.Text = dizinYolu();
        CeviriKutusu.IsChecked = CeviriAyariniOku();
        SurumMetni.Text = SurumBilgisi();

        AyarDurumunuGuncelle();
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
        catch (Exception ex)
        {
            Gunluk.Uyari("Ayar", "Çeviri ayarı okunamadı", ex);
            return false;
        }
    }

    /// <summary>Dizinin nereden geldiğini ve ayar dosyalarındaki sorunları gösterir.</summary>
    private void AyarDurumunuGuncelle()
    {
        var ayar = SarnicAyarlari.Yukle(null, KullaniciAyarYolu);
        DizinSifirlaDugmesi.Visibility = ayar.DizinKaynagi == AyarKaynagi.Kullanici
            ? Visibility.Visible
            : Visibility.Collapsed;
        AyarSorunlari.Text = string.Join(Environment.NewLine, ayar.Sorunlar.Take(4));
        AyarSorunlari.Visibility = ayar.Sorunlar.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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
                AyarDurumunuGuncelle();
            }
        }
        finally
        {
            KokDegistirDugmesi.IsEnabled = true;
        }
    }

    private static string? DizinKlasoruSecVarsayilan(Window sahip)
    {
        var pencere = new OpenFolderDialog { Title = "Arama dizini klasörünü seçin", Multiselect = false };
        return pencere.ShowDialog(sahip) == true && !string.IsNullOrWhiteSpace(pencere.FolderName)
            ? pencere.FolderName
            : null;
    }

    private async void DizinDegistirDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (DizinKlasoruSec(this) is not { } secilen)
        {
            return;
        }

        DizinDegistirDugmesi.IsEnabled = false;
        try
        {
            var denetim = await Task.Run(() => KurulumDenetimi.DizinDenetle(secilen, varsayilan: false));
            if (!denetim.Kullanilabilir)
            {
                Ileti.Goster(this, $"{secilen}\n\n{denetim.Ileti}", "Ayarlar", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (denetim.Durum == KlasorDurumu.Uyari &&
                Ileti.Goster(this, $"{denetim.Ileti}\n\nYine de bu klasör kullanılsın mı?", "Ayarlar",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            DizinKaydet(secilen);
        }
        finally
        {
            DizinDegistirDugmesi.IsEnabled = true;
        }
    }

    private void DizinSifirlaDugmesi_Click(object sender, RoutedEventArgs e) => DizinKaydet(null);

    private void DizinKaydet(string? dizin)
    {
        try
        {
            KokYapilandirma.DizinKaydet(dizin, KullaniciAyarYolu);
        }
        catch (Exception ex)
        {
            Ileti.Goster(this,
                $"Dizin ayarı kaydedilemedi.\n\n{ex.Message}",
                "Ayarlar",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        _dizinDegisti?.Invoke();
        DizinYoluKutusu.Text = _dizinYolu();
        AyarDurumunuGuncelle();
    }

    private void GunlukAcDugmesi_Click(object sender, RoutedEventArgs e)
    {
        string klasor = Gunluk.Klasor ?? Gunluk.VarsayilanKlasor;
        try
        {
            Directory.CreateDirectory(klasor);
            AramaPenceresi.SurecBaslat(new ProcessStartInfo(klasor) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this,
                $"Günlük klasörü açılamadı.\n\n{ex.Message}",
                "Ayarlar",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void TaniPaketiDugmesi_Click(object sender, RoutedEventArgs e)
    {
        string kok = KokYoluKutusu.Text;
        string surum = SurumMetni.Text;
        string? ayarYolu = KullaniciAyarYolu;
        new TaniPaketiPenceresi(() => TaniPaketi.Topla(SarnicAyarlari.Yukle(null, ayarYolu), surum, kok))
        {
            Owner = this
        }.ShowDialog();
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
