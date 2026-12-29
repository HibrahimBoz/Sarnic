namespace Portal.Uygulama;

using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Portal.Cekirdek;

/// <summary>
/// İlk açılış sihirbazı: önce kök klasörü, sonra dizin klasörünü sorar. Kendisi ayar yazmaz;
/// sonucu <see cref="SecilenKok"/> ve <see cref="SecilenDizin"/> ile verir.
/// </summary>
public partial class IlkKurulumPenceresi : Window
{
    /// <summary>Klasör seçme penceresi; arayüz testleri değiştirir.</summary>
    internal static Func<Window, string, string?, string?> KlasorSec = KlasorSecVarsayilan;

    internal static TimeSpan DenetimGecikmesi = TimeSpan.FromMilliseconds(300);

    private readonly string? _paketDizin;
    private string _baskaDizin;
    private bool _dizinDolduruluyor;
    private int _denetimNo;
    private KlasorDenetimi _kokDenetimi = new(KlasorDurumu.Bos, string.Empty);
    private KlasorDenetimi _dizinDenetimi = new(KlasorDurumu.Bos, string.Empty);

    /// <param name="paketDizin">Paket ayarında yazan dizin klasörü; varsa ikinci adımda hazır gelir.</param>
    public IlkKurulumPenceresi(string? paketDizin = null)
    {
        InitializeComponent();
        _paketDizin = string.IsNullOrWhiteSpace(paketDizin) ? null : paketDizin.Trim();
        _baskaDizin = _paketDizin ?? string.Empty;
        KokIciDugmesi.IsChecked = _paketDizin is null;
        BaskaKlasorDugmesi.IsChecked = _paketDizin is not null;
        Loaded += (_, _) => KokKutusu.Focus();
        Closed += (_, _) => _denetimNo++;
    }

    /// <summary>Onaylanan kök klasör; sihirbaz tamamlanmadıysa null.</summary>
    public string? SecilenKok { get; private set; }

    /// <summary>Kaydedilmesi gereken dizin klasörü; paket ayarı ya da varsayılan yetiyorsa null.</summary>
    public string? SecilenDizin { get; private set; }

    internal bool DizinAdimindaMi => DizinAdimi.Visibility == Visibility.Visible;

    private string Kok => KokKutusu.Text.Trim().Trim('"');

    private string Dizin => DizinKutusu.Text.Trim().Trim('"');

    private bool KokIci => KokIciDugmesi.IsChecked == true;

    private static string? KlasorSecVarsayilan(Window sahip, string baslik, string? baslangic)
    {
        var pencere = new OpenFolderDialog { Title = baslik, Multiselect = false };
        if (!string.IsNullOrWhiteSpace(baslangic) && KokYapilandirma.KokErisilebilirMi(baslangic))
        {
            pencere.InitialDirectory = baslangic;
        }

        return pencere.ShowDialog(sahip) == true && !string.IsNullOrWhiteSpace(pencere.FolderName)
            ? pencere.FolderName
            : null;
    }

    private void KokGozatDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (KlasorSec(this, "Ders ve belgelerin kök klasörünü seçin", Kok) is { } secilen)
        {
            KokKutusu.Text = secilen;
        }
    }

    private void DizinGozatDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (KlasorSec(this, "Arama dizini klasörünü seçin", Dizin) is { } secilen)
        {
            DizinKutusu.Text = secilen;
        }
    }

    private async void KokKutusu_TextChanged(object sender, TextChangedEventArgs e)
    {
        string kok = Kok;
        _kokDenetimi = new(KlasorDurumu.Bos, string.Empty);
        await DenetleAsync(KokDurumu, kok, () => KurulumDenetimi.KokDenetle(kok), sonuc => _kokDenetimi = sonuc);
    }

    private async void DizinKutusu_TextChanged(object sender, TextChangedEventArgs e)
    {
        string dizin = Dizin;
        bool varsayilan = KokIci;
        if (!varsayilan && !_dizinDolduruluyor)
        {
            _baskaDizin = dizin;
        }

        _dizinDenetimi = new(KlasorDurumu.Bos, string.Empty);
        await DenetleAsync(DizinDurumu, dizin, () => KurulumDenetimi.DizinDenetle(dizin, varsayilan),
            sonuc => _dizinDenetimi = sonuc);
    }

    /// <summary>Ağ klasörü yavaş yanıt verebildiği için denetim arka planda, son yazılan yol için yapılır.</summary>
    private async Task DenetleAsync(TextBlock metin, string yol, Func<KlasorDenetimi> denetle, Action<KlasorDenetimi> yaz)
    {
        int no = ++_denetimNo;
        DugmeleriGuncelle();
        metin.Text = yol.Length == 0 ? string.Empty : "Denetleniyor…";
        metin.SetResourceReference(TextBlock.ForegroundProperty, "SolukMetinFircasi");

        await Task.Delay(DenetimGecikmesi);
        if (no != _denetimNo)
        {
            return;
        }

        KlasorDenetimi sonuc;
        try
        {
            sonuc = await Task.Run(denetle);
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Kurulum", "Klasör denetlenemedi", ex);
            sonuc = new(KlasorDurumu.Hata, "Klasör denetlenemedi: " + ex.Message);
        }

        if (no != _denetimNo)
        {
            return;
        }

        yaz(sonuc);
        metin.Text = sonuc.Ileti;
        metin.SetResourceReference(TextBlock.ForegroundProperty, sonuc.Durum switch
        {
            KlasorDurumu.Uygun => "BasariFircasi",
            KlasorDurumu.Uyari => "UyariFircasi",
            KlasorDurumu.Hata => "HataFircasi",
            _ => "SolukMetinFircasi"
        });
        DugmeleriGuncelle();
    }

    private void DugmeleriGuncelle()
    {
        IleriDugmesi.IsEnabled = (DizinAdimindaMi ? _dizinDenetimi : _kokDenetimi).Kullanilabilir;
    }

    private void AdimaGec(bool dizinAdimi)
    {
        KokAdimi.Visibility = dizinAdimi ? Visibility.Collapsed : Visibility.Visible;
        DizinAdimi.Visibility = dizinAdimi ? Visibility.Visible : Visibility.Collapsed;
        GeriDugmesi.Visibility = DizinAdimi.Visibility;
        AdimMetni.Text = dizinAdimi ? "Adım 2 / 2" : "Adım 1 / 2";
        IleriDugmesi.Content = dizinAdimi ? "Başla" : "İleri";
        if (dizinAdimi)
        {
            DizinKutusunuDoldur();
        }
        else
        {
            _denetimNo++;
            KokKutusu.Focus();
        }

        DugmeleriGuncelle();
    }

    private void DizinKutusunuDoldur()
    {
        bool kokIci = KokIci;
        KokIciDugmesi.IsChecked = kokIci;
        BaskaKlasorDugmesi.IsChecked = !kokIci;
        DizinKutusu.IsReadOnly = kokIci;
        DizinGozatDugmesi.IsEnabled = !kokIci;

        string yeni = kokIci ? SarnicAyarlari.VarsayilanDizin(Kok) : _baskaDizin;
        if (DizinKutusu.Text == yeni)
        {
            // Metin aynıysa TextChanged gelmez; denetim yine de yenilenmeli.
            DizinKutusu_TextChanged(this, null!);
            return;
        }

        _dizinDolduruluyor = true;
        try
        {
            DizinKutusu.Text = yeni;
        }
        finally
        {
            _dizinDolduruluyor = false;
        }
    }

    private void KokIciDugmesi_Click(object sender, RoutedEventArgs e)
    {
        KokIciDugmesi.IsChecked = true;
        BaskaKlasorDugmesi.IsChecked = false;
        DizinKutusunuDoldur();
    }

    private void BaskaKlasorDugmesi_Click(object sender, RoutedEventArgs e)
    {
        KokIciDugmesi.IsChecked = false;
        BaskaKlasorDugmesi.IsChecked = true;
        DizinKutusunuDoldur();
        DizinKutusu.Focus();
    }

    private void GeriDugmesi_Click(object sender, RoutedEventArgs e) => AdimaGec(dizinAdimi: false);

    private void IleriDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (!DizinAdimindaMi)
        {
            AdimaGec(dizinAdimi: true);
            return;
        }

        string kok = Kok;
        string ayarsizDizin = _paketDizin ?? SarnicAyarlari.VarsayilanDizin(kok);
        SecilenKok = kok;
        SecilenDizin = string.Equals(Dizin, ayarsizDizin, StringComparison.OrdinalIgnoreCase) ? null : Dizin;
        DialogResult = true;
    }
}
