namespace Portal.Uygulama;

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Portal.Cekirdek;
using Portal.Cekirdek.Yonetim;

/// <summary>Atölye kuyruğunu izler ve yönetir. Tüm yetki denetimi serviste yapılır.</summary>
public partial class YonetimPenceresi : Window
{
    /// <summary>Parola bir kez sorulur; anahtar Sarnıç kapanana kadar bellekte kalır (kullanıcı kararı).</summary>
    private static byte[]? _yoneticiAnahtari;

    private static readonly SolidColorBrush GriFirca = DondurulmusFirca(0x9A, 0xA0, 0xA8);
    private static readonly SolidColorBrush YesilFirca = DondurulmusFirca(0x3F, 0xB9, 0x50);
    private static readonly SolidColorBrush SariFirca = DondurulmusFirca(0xD2, 0x99, 0x22);
    private static readonly SolidColorBrush KirmiziFirca = DondurulmusFirca(0xF8, 0x51, 0x49);

    private readonly string _dizinKlasoru;
    private readonly DispatcherTimer _zamanlayici = new() { Interval = TimeSpan.FromSeconds(2) };
    private IYonetimBaglantisi? _baglanti;
    private bool _yenileniyor;
    private bool _kapandi;

    private sealed record Tur(string Kod, string Ad)
    {
        public override string ToString() => Ad;
    }

    private sealed record IsSatiri(long Id, string Kod, string TurMetni, string Durum, string DurumMetni, string Yol, string Ekleyen, string? SonSatir);

    public YonetimPenceresi(string dizinKlasoru)
    {
        InitializeComponent();
        _dizinKlasoru = dizinKlasoru;
        TurKutusu.ItemsSource = new[]
        {
            new Tur(IsSabitleri.TurIsle, "Video işle"),
            new Tur(IsSabitleri.TurBelge, "Belge işle"),
            new Tur(IsSabitleri.TurDizinle, "Dizinle"),
        };
        Loaded += async (_, _) => await BaglanAsync();
        Closed += (_, _) =>
        {
            _kapandi = true;
            _zamanlayici.Stop();
            _baglanti?.Dispose();
        };
        _zamanlayici.Tick += async (_, _) => await YenileAsync();
    }

    private async Task BaglanAsync()
    {
        IYonetimBaglantisi? baglanti = await YonetimBaglayici.BaglanAsync(_dizinKlasoru);
        if (_kapandi)
        {
            baglanti?.Dispose();
            return;
        }
        _baglanti = baglanti;
        if (_baglanti == null)
        {
            DurumMetni.Text = YonetimMetinleri.ServisYok(_dizinKlasoru);
            DurumRengiAyarla(DurumSeviyesi.Hata);
            return;
        }
        await YenileAsync();
        if (_kapandi)
        {
            return;
        }
        _zamanlayici.Start();
    }

    private async Task YenileAsync()
    {
        if (_baglanti == null || _yenileniyor)
        {
            return;
        }
        _yenileniyor = true;
        try
        {
            YonetimDurumu? durum = await _baglanti.DurumAsync();
            if (_kapandi)
            {
                return;
            }
            if (durum == null)
            {
                DurumMetni.Text = "Atölye henüz durum bildirmedi. Birkaç saniye bekleyin.";
                DurumRengiAyarla(null);
                return;
            }
            int bekleyen = durum.Isler.Count(i => i.Durum == IsSabitleri.Bekliyor);
            int calisan = durum.Isler.Count(i => i.Durum == IsSabitleri.Calisiyor);
            bool durumEski = _baglanti is DosyaYonetimBaglantisi && SaatEski(durum.Zaman);
            var (metin, seviye) = YonetimMetinleri.Ozet(
                durum.Makine,
                _baglanti.Ad,
                calisan,
                bekleyen,
                (long)durum.DiskBosGb,
                durumEski);
            DurumMetni.Text = metin;
            DurumRengiAyarla(seviye);

            long? secili = (IsTablosu.SelectedItem as IsSatiri)?.Id;
            var satirlar = durum.Isler.Select(Satir).ToList();
            IsTablosu.ItemsSource = satirlar;
            if (secili != null)
            {
                IsTablosu.SelectedItem = satirlar.FirstOrDefault(s => s.Id == secili);
            }
        }
        catch (ObjectDisposedException)
        {
            // Pencere istek sürerken kapandı.
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or System.IO.IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            DurumMetni.Text = YonetimMetinleri.BaglantiHatasi(e);
            DurumRengiAyarla(DurumSeviyesi.Hata);
        }
        finally
        {
            _yenileniyor = false;
        }
    }

    private static bool SaatEski(string zaman) =>
        DateTimeOffset.TryParse(zaman, out var z) && DateTimeOffset.UtcNow - z > TimeSpan.FromSeconds(30);

    private static IsSatiri Satir(IsKaydi k) => new(k.Id, k.Tur, k.Tur switch
    {
        IsSabitleri.TurIsle => "Video",
        IsSabitleri.TurBelge => "Belge",
        IsSabitleri.TurDizinle => "Dizinleme",
        _ => k.Tur,
    }, k.Durum, k.Durum switch
    {
        IsSabitleri.Bekliyor => "Bekliyor",
        IsSabitleri.Calisiyor => "Çalışıyor",
        IsSabitleri.Bitti => "Bitti",
        IsSabitleri.Hata => "Hata",
        IsSabitleri.Iptal => "İptal",
        _ => k.Durum,
    }, k.Yol, k.Ekleyen, k.SonSatir);

    private static YonetimKomutu YeniKomut(string eylem) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        Zaman = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        Eylem = eylem,
        Kullanici = Kimlik.Varsayilan.KullaniciAdi(),
    };

    private async Task<KomutSonucu?> GonderAsync(YonetimKomutu komut)
    {
        if (_baglanti == null)
        {
            SonucMetni.Text = "Atölye bağlantısı yok. Pencereyi kapatıp yeniden açın.";
            return null;
        }
        try
        {
            KomutSonucu sonuc = await _baglanti.GonderAsync(komut);
            if (_kapandi)
            {
                return sonuc;
            }
            SonucMetni.Text = sonuc.Mesaj;
            await YenileAsync();
            return sonuc;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or System.IO.IOException or UnauthorizedAccessException)
        {
            SonucMetni.Text = YonetimMetinleri.KomutHatasi(e);
            return null;
        }
    }

    private async void Ekle_Click(object sender, RoutedEventArgs e)
    {
        var yolSonuc = YolSiniflandirici.Sinifla(YolKutusu.Text, SurucuEslemesi.AgYolu);
        if (yolSonuc.Tur == YolTuru.Bos)
        {
            SonucMetni.Text = "Önce bir dosya ya da klasör seçin.";
            return;
        }
        if (yolSonuc.Tur is YolTuru.YerelDisk or YolTuru.Gecersiz)
        {
            SonucMetni.Text = yolSonuc.Aciklama ?? string.Empty;
            return;
        }

        string? cikisYolu = null;
        if (CikisKutusu.IsEnabled)
        {
            var cikisSonuc = YolSiniflandirici.Sinifla(CikisKutusu.Text, SurucuEslemesi.AgYolu);
            if (cikisSonuc.Tur is YolTuru.YerelDisk or YolTuru.Gecersiz)
            {
                SonucMetni.Text = cikisSonuc.Aciklama ?? string.Empty;
                return;
            }
            if (cikisSonuc.Tur is YolTuru.AgYolu or YolTuru.EslenmisSurucu)
            {
                cikisYolu = cikisSonuc.Yol;
            }
        }

        var komut = YeniKomut(Eylemler.IsEkle);
        komut.Tur = (TurKutusu.SelectedItem as Tur)?.Kod;
        komut.Yol = yolSonuc.Yol;
        komut.Cikis = cikisYolu;
        KomutSonucu? sonuc = await GonderAsync(komut);
        if (sonuc?.Basarili == true)
        {
            YolKutusu.Clear();
        }
    }

    private void TurKutusu_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Dizinleme servisin deposuna yazar, çıktı klasörü almaz.
        bool dizinle = (TurKutusu.SelectedItem as Tur)?.Kod == IsSabitleri.TurDizinle;
        CikisKutusu.IsEnabled = !dizinle;
        CikisKlasorDugmesi.IsEnabled = !dizinle;
        YolDosyaDugmesi.IsEnabled = !dizinle;
    }

    private void YolDosya_Click(object sender, RoutedEventArgs e)
    {
        string filtre = (TurKutusu.SelectedItem as Tur)?.Kod == IsSabitleri.TurBelge
            ? "Belge/görüntü|*.pdf;*.docx;*.pptx;*.xlsx;*.odt;*.rtf;*.txt;*.html;*.eml;*.msg;*.doc;*.xls;*.ppt;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.bmp|Tüm dosyalar|*.*"
            : "Video|*.mp4;*.mkv;*.mov;*.avi;*.m4a;*.wav;*.mp3|Tüm dosyalar|*.*";

        var dialog = new OpenFileDialog
        {
            Title = "İşlenecek dosyayı seçin",
            Filter = filtre,
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FileName))
        {
            SecilenYoluUygula(YolKutusu, dialog.FileName);
        }
    }

    private void YolKlasor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "İşlenecek klasörü seçin",
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            SecilenYoluUygula(YolKutusu, dialog.FolderName);
        }
    }

    private void CikisKlasor_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Çıktı klasörünü seçin",
            Multiselect = false,
        };
        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            SecilenYoluUygula(CikisKutusu, dialog.FolderName);
        }
    }

    private void SecilenYoluUygula(TextBox hedefKutu, string secilenYol)
    {
        var (tur, yol, aciklama) = YolSiniflandirici.Sinifla(secilenYol, SurucuEslemesi.AgYolu);
        if (tur is YolTuru.AgYolu or YolTuru.EslenmisSurucu)
        {
            hedefKutu.Text = yol;
            SonucMetni.Text = string.Empty;
        }
        else if (tur is YolTuru.YerelDisk or YolTuru.Gecersiz)
        {
            MessageBox.Show(
                this,
                aciklama ?? "Seçilen yol kullanılamıyor.",
                "Geçersiz Yol",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void Yardim_Click(object sender, RoutedEventArgs e)
    {
        YardimAcici.Ac(this, "atolye");
    }

    private void Pencere_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!e.IsRepeat && e.Key == Key.F1)
        {
            YardimAcici.Ac(this, "atolye");
            e.Handled = true;
        }
    }

    private void DurumRengiAyarla(DurumSeviyesi? seviye)
    {
        DurumNoktasi.Fill = seviye switch
        {
            DurumSeviyesi.Tamam => YesilFirca,
            DurumSeviyesi.Uyari => SariFirca,
            DurumSeviyesi.Hata => KirmiziFirca,
            _ => GriFirca,
        };
    }

    private static SolidColorBrush DondurulmusFirca(byte r, byte g, byte b)
    {
        var firca = new SolidColorBrush(Color.FromRgb(r, g, b));
        firca.Freeze();
        return firca;
    }

    private void IsTablosu_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var satir = IsTablosu.SelectedItem as IsSatiri;
        IptalDugmesi.IsEnabled = satir?.Durum is IsSabitleri.Bekliyor or IsSabitleri.Calisiyor;
        TekrarDugmesi.IsEnabled = satir?.Durum is IsSabitleri.Hata or IsSabitleri.Iptal;
    }

    private async void Iptal_Click(object sender, RoutedEventArgs e)
    {
        if (IsTablosu.SelectedItem is IsSatiri satir)
        {
            var komut = YeniKomut(Eylemler.Iptal);
            komut.IsId = satir.Id;
            await GonderAsync(komut);
        }
    }

    private async void Tekrar_Click(object sender, RoutedEventArgs e)
    {
        if (IsTablosu.SelectedItem is IsSatiri satir)
        {
            var komut = YeniKomut(Eylemler.YenidenDene);
            komut.IsId = satir.Id;
            await GonderAsync(komut);
        }
    }

    private async void Temizle_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Bekleyen ve biten kayıtlar kuyruktan silinir. Çalışan iş devam eder. Kaynak ve çıktı dosyaları silinmez.\n\nDevam edilsin mi?",
                "Kuyruğu temizle", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }
        if (_yoneticiAnahtari == null && !await ParolaAlAsync())
        {
            return;
        }
        var komut = YeniKomut(Eylemler.Temizle);
        komut.Imza = YonetimImza.Imzala(komut, _yoneticiAnahtari!);
        KomutSonucu? sonuc = await GonderAsync(komut);
        if (sonuc?.YetkiGerekli == true)
        {
            _yoneticiAnahtari = null;
        }
    }

    /// <summary>Parolayı serviste doğrular. Parola ağa ve dosyaya yazılmaz; yalnız imza gider.</summary>
    private async Task<bool> ParolaAlAsync()
    {
        ServisBilgisi? bilgi = YonetimBaglayici.BilgiOku(_dizinKlasoru);
        if (bilgi == null || string.IsNullOrEmpty(bilgi.Tuz) || bilgi.Iter <= 0)
        {
            SonucMetni.Text = "Yönetim parolası henüz ayarlanmamış. Atölye yöneticisinden parola kurmasını isteyin.";
            return false;
        }
        var pencere = new YonetimParolaPenceresi { Owner = this };
        if (pencere.ShowDialog() != true)
        {
            return false;
        }
        byte[] tuz = Convert.FromBase64String(bilgi.Tuz);
        string parola = pencere.Parola;
        int iter = bilgi.Iter;
        byte[] anahtar = await Task.Run(() => YonetimImza.AnahtarTuret(parola, tuz, iter));
        var komut = YeniKomut(Eylemler.Dogrula);
        komut.Imza = YonetimImza.Imzala(komut, anahtar);
        KomutSonucu? sonuc = await GonderAsync(komut);
        if (sonuc?.Basarili != true)
        {
            return false;
        }
        _yoneticiAnahtari = anahtar;
        return true;
    }
}
