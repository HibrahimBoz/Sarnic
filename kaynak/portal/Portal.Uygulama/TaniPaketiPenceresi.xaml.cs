namespace Portal.Uygulama;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Portal.Cekirdek;

/// <summary>
/// Tanı paketine girecek dosyaları içerikleriyle gösterir; kullanıcı istediğini çıkarıp zip olarak kaydeder.
/// </summary>
public partial class TaniPaketiPenceresi : Window
{
    /// <summary>Kayıt yeri seçme penceresi; arayüz testleri değiştirir.</summary>
    internal static Func<Window, string, string?> KayitYeriSec = KayitYeriSecVarsayilan;

    private readonly Func<IReadOnlyList<TaniOgesi>> _topla;
    private List<SecilebilirOge> _ogeler = [];

    /// <param name="topla">Öğeleri toplar; arka planda çağrılır.</param>
    internal TaniPaketiPenceresi(Func<IReadOnlyList<TaniOgesi>> topla)
    {
        InitializeComponent();
        _topla = topla;
        Loaded += async (_, _) => await ToplaAsync();
    }

    internal IReadOnlyList<SecilebilirOge> Ogeler => _ogeler;

    private static string? KayitYeriSecVarsayilan(Window sahip, string ad)
    {
        var pencere = new SaveFileDialog
        {
            Title = "Tanı paketini kaydet",
            FileName = ad,
            DefaultExt = ".zip",
            Filter = "Zip dosyası (*.zip)|*.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        return pencere.ShowDialog(sahip) == true ? pencere.FileName : null;
    }

    private async Task ToplaAsync()
    {
        try
        {
            var ogeler = await Task.Run(_topla);
            _ogeler = ogeler.Select(o => new SecilebilirOge(o)).ToList();
            foreach (var oge in _ogeler)
            {
                oge.PropertyChanged += (_, _) => DurumuGuncelle();
            }

            OgeListesi.ItemsSource = _ogeler;
            OgeListesi.SelectedIndex = _ogeler.Count > 0 ? 0 : -1;
            DurumuGuncelle();
        }
        catch (Exception ex)
        {
            Gunluk.Hata("Tanı", "Tanı bilgileri toplanamadı", ex);
            DurumMetni.Text = "Bilgiler toplanamadı: " + ex.Message;
        }
    }

    private void DurumuGuncelle()
    {
        int secili = _ogeler.Count(o => o.Secili);
        KaydetDugmesi.IsEnabled = secili > 0;
        DurumMetni.Text = $"{secili} / {_ogeler.Count} dosya pakete girecek";
    }

    private void OgeListesi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        OnizlemeKutusu.Text = (OgeListesi.SelectedItem as SecilebilirOge)?.Oge.Icerik ?? string.Empty;
        OnizlemeKutusu.ScrollToHome();
    }

    private async void KaydetDugmesi_Click(object sender, RoutedEventArgs e)
    {
        var secilenler = _ogeler.Where(o => o.Secili).Select(o => o.Oge).ToList();
        if (KayitYeriSec(this, TaniPaketi.OnerilenAd(DateTime.Now)) is not { } yol)
        {
            return;
        }

        KaydetDugmesi.IsEnabled = false;
        try
        {
            await Task.Run(() => TaniPaketi.Yaz(yol, secilenler));
            Gunluk.Bilgi("Tanı", $"Tanı paketi kaydedildi ({secilenler.Count} dosya)");
            DurumMetni.Text = $"Kaydedildi: {yol}";
            KlasordeGoster(yol);
        }
        catch (Exception ex)
        {
            Ileti.Goster(this,
                $"Tanı paketi kaydedilemedi.\n\n{ex.Message}",
                "Tanı paketi",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            KaydetDugmesi.IsEnabled = _ogeler.Any(o => o.Secili);
        }
    }

    private static void KlasordeGoster(string yol)
    {
        try
        {
            AramaPenceresi.SurecBaslat(new ProcessStartInfo("explorer.exe", $"/select,\"{yol}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Tanı", "Dosya Gezgini açılamadı", ex);
        }
    }

    internal sealed class SecilebilirOge(TaniOgesi oge) : INotifyPropertyChanged
    {
        private bool _secili = true;

        public event PropertyChangedEventHandler? PropertyChanged;

        public TaniOgesi Oge { get; } = oge;

        public string DosyaAdi => Oge.DosyaAdi;

        public string Aciklama => Oge.Aciklama;

        public bool Secili
        {
            get => _secili;
            set
            {
                if (_secili != value)
                {
                    _secili = value;
                    Bildir();
                }
            }
        }

        private void Bildir([CallerMemberName] string? ad = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad));
    }
}
