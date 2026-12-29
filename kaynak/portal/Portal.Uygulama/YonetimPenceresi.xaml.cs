namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Portal.Cekirdek;
using Portal.Cekirdek.Yonetim;

/// <summary>Atölye kuyruğunu izler ve yönetir. Tüm yetki denetimi serviste yapılır.</summary>
public partial class YonetimPenceresi : Window
{
    /// <summary>Parola bir kez sorulur; anahtar Sarnıç kapanana kadar bellekte kalır (kullanıcı kararı).</summary>
    private static byte[]? _yoneticiAnahtari;

    private readonly string _dizinKlasoru;
    private readonly DispatcherTimer _zamanlayici = new() { Interval = TimeSpan.FromSeconds(2) };
    private IYonetimBaglantisi? _baglanti;
    private bool _yenileniyor;
    private bool _kapandi;
    private readonly ObservableCollection<Tur> _turler = new();
    private List<DuzenliSatiri> _duzenliler = new();
    private bool _yeniServis;
    private string? _atolyeMakinesi;
    private string? _gosterilenCikti;
    private bool _ciktiYukleniyor;

    private const string AgIpucu = "Dosya ya da klasörü düğmelerle seçin. Dosya ortak ağ klasöründe olmalıdır (\\\\sunucu\\...).";
    private const string YerelIpucu = "Dosya ya da klasörü düğmelerle seçin. Atölye bu bilgisayarda çalışıyor; yerel diskteki dosyalar da seçilebilir.";
    private const string GrupIpucu = "Aynı dersin bütün kamera kayıtlarını içeren klasörü seçin. Sonuçlar klasörün içine yazılır.";
    private const string TestIpucu = "Atölye'deki örnek ses kaydı baştan sona işlenir. Sonuç, işin son satırında GEÇTİ ya da KALDI olarak yazar.";

    private sealed record Tur(string Kod, string Ad)
    {
        public override string ToString() => Ad;
    }

    private sealed record Yineleme(int? Dakika)
    {
        public override string ToString() => Dakika is int d
            ? char.ToUpper(YonetimMetinleri.Aralik(d)[0], CultureInfo.GetCultureInfo("tr-TR")) + YonetimMetinleri.Aralik(d)[1..]
            : "Bir kez";
    }

    private sealed record IsSatiri(long Id, string Kod, string TurMetni, string Durum, string DurumMetni, string Yol, string? Cikis,
        string Ekleyen, string? Baslama, int? CikisKodu, string? SonSatir);

    private sealed record DuzenliSatiri(long Id, string Yol, string Aciklama);

    public YonetimPenceresi(string dizinKlasoru)
    {
        InitializeComponent();
        _dizinKlasoru = dizinKlasoru;
        _turler.Add(new Tur(IsSabitleri.TurIsle, "Video işle"));
        _turler.Add(new Tur(IsSabitleri.TurBelge, "Belge işle"));
        _turler.Add(new Tur(IsSabitleri.TurDizinle, "Dizinle"));
        TurKutusu.ItemsSource = _turler;
        YinelemeKutusu.ItemsSource = new[] { new Yineleme(null), new Yineleme(60), new Yineleme(360), new Yineleme(1440) };
        YinelemeKutusu.SelectedIndex = 0;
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
            _atolyeMakinesi = durum.Makine;
            YeteneklereGoreAyarla(durum.Protokol >= 2);
            DurumMetni.Text = _yeniServis || durumEski ? metin : metin + " " + YonetimMetinleri.EskiServis;
            DurumRengiAyarla(seviye);
            DuzenlileriGoster(durum.Duzenli);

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
        // Beklenmez: paylaşım kanalında çıktı birkaç saniyede gelir, iş ekleme onu beklemesin.
        _ = CiktiyiYenileAsync();
    }

    /// <summary>Eski servis yeni işleri tanımaz; yeni seçenekler yalnız servis desteklediğinde görünür.</summary>
    private void YeteneklereGoreAyarla(bool yeniServis)
    {
        if (yeniServis != _yeniServis)
        {
            _yeniServis = yeniServis;
            if (yeniServis)
            {
                _turler.Add(new Tur(IsSabitleri.TurGrup, "Çok kameralı ders"));
                _turler.Add(new Tur(IsSabitleri.TurKontrol, "Atölye testi"));
            }
            else
            {
                if (TurKutusu.SelectedIndex > 2)
                {
                    TurKutusu.SelectedIndex = 0;
                }
                while (_turler.Count > 3)
                {
                    _turler.RemoveAt(_turler.Count - 1);
                }
                CiktiPaneliniGoster(false);
            }
            CiktiDugmesi.Visibility = yeniServis ? Visibility.Visible : Visibility.Collapsed;
        }
        FormuAyarla();
    }

    private string SeciliTur => (TurKutusu.SelectedItem as Tur)?.Kod ?? IsSabitleri.TurIsle;

    private bool AtolyeBurada =>
        !string.IsNullOrEmpty(_atolyeMakinesi) && string.Equals(_atolyeMakinesi, Environment.MachineName, StringComparison.OrdinalIgnoreCase);

    private void FormuAyarla()
    {
        string tur = SeciliTur;
        bool test = tur == IsSabitleri.TurKontrol;
        // Dizinleme servisin deposuna, çok kameralı ders kendi klasörüne yazar; çıktı klasörü almazlar.
        bool cikisVar = tur is IsSabitleri.TurIsle or IsSabitleri.TurBelge;
        CikisKutusu.IsEnabled = cikisVar;
        CikisKlasorDugmesi.IsEnabled = cikisVar;
        YolDosyaDugmesi.IsEnabled = cikisVar;
        YolKutusu.IsEnabled = !test;
        YolKlasorDugmesi.IsEnabled = !test;
        VideoSecenekleri.Visibility = _yeniServis && IsSabitleri.SecenekAlir(tur) ? Visibility.Visible : Visibility.Collapsed;
        YinelemeSecenekleri.Visibility = _yeniServis && tur == IsSabitleri.TurDizinle ? Visibility.Visible : Visibility.Collapsed;
        IpucuMetni.Text = test ? TestIpucu : tur == IsSabitleri.TurGrup ? GrupIpucu : AtolyeBurada ? YerelIpucu : AgIpucu;
    }

    private void DuzenlileriGoster(IEnumerable<DuzenliDizinleme> kayitlar)
    {
        var yeni = kayitlar.Select(d => new DuzenliSatiri(d.Id, d.Yol,
            $"{d.Yol}  ·  {YonetimMetinleri.Aralik(d.AralikDk)}{SonEkleme(d.SonEkleme)}")).ToList();
        // Liste yalnız değişince yenilenir; yoksa tam o anda basılan "Kaldır" düğmesi kaybolur.
        if (!yeni.SequenceEqual(_duzenliler))
        {
            _duzenliler = yeni;
            DuzenliListesi.ItemsSource = yeni;
            DuzenliPaneli.Visibility = yeni.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static string SonEkleme(string? zaman) =>
        DateTimeOffset.TryParse(zaman, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var z)
            ? "  ·  son: " + z.ToLocalTime().ToString("dd.MM HH:mm", CultureInfo.InvariantCulture)
            : string.Empty;

    private static bool SaatEski(string zaman) =>
        DateTimeOffset.TryParse(zaman, out var z) && DateTimeOffset.UtcNow - z > TimeSpan.FromSeconds(30);

    private static IsSatiri Satir(IsKaydi k) => new(k.Id, k.Tur, YonetimMetinleri.TurAdi(k.Tur), k.Durum, k.Durum switch
    {
        IsSabitleri.Bekliyor => "Bekliyor",
        IsSabitleri.Calisiyor => "Çalışıyor",
        IsSabitleri.Bitti => "Bitti",
        IsSabitleri.Hata => "Hata",
        IsSabitleri.Iptal => "İptal",
        _ => k.Durum,
    }, k.Tur == IsSabitleri.TurKontrol ? "Örnek ses kaydı" : k.Yol, k.Cikis, k.Ekleyen, k.Baslama, k.CikisKodu, k.SonSatir);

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

    private (YolTuru Tur, string Yol, string? Aciklama) YoluSinifla(string? yol) =>
        YolSiniflandirici.Sinifla(yol, SurucuEslemesi.AgYolu, AtolyeBurada);

    private async void Ekle_Click(object sender, RoutedEventArgs e)
    {
        string tur = SeciliTur;
        var yollar = new List<string>();
        string? cikis = null;
        if (tur != IsSabitleri.TurKontrol)
        {
            foreach (string parca in CokluSecim.Ayir(YolKutusu.Text))
            {
                var yol = YoluSinifla(parca);
                if (!YolSiniflandirici.AtolyeGorur(yol.Tur))
                {
                    SonucMetni.Text = yol.Aciklama ?? string.Empty;
                    return;
                }
                yollar.Add(yol.Yol);
            }
            if (yollar.Count == 0)
            {
                SonucMetni.Text = "Önce bir dosya ya da klasör seçin.";
                return;
            }
            if (yollar.Count > 1 && !YolDosyaDugmesi.IsEnabled)
            {
                SonucMetni.Text = "Bu iş türünde tek klasör seçin.";
                return;
            }
        }

        if (CikisKutusu.IsEnabled)
        {
            var cikisSonuc = YoluSinifla(CikisKutusu.Text);
            if (YolSiniflandirici.AtolyeGorur(cikisSonuc.Tur))
            {
                cikis = cikisSonuc.Yol;
            }
            else if (cikisSonuc.Tur != YolTuru.Bos)
            {
                SonucMetni.Text = cikisSonuc.Aciklama ?? string.Empty;
                return;
            }
        }

        YonetimKomutu Hazirla(string? yol, string? cikisYolu)
        {
            var komut = YeniKomut(Eylemler.IsEkle);
            komut.Tur = tur;
            komut.Yol = yol;
            komut.Cikis = cikisYolu;
            if (_yeniServis && IsSabitleri.SecenekAlir(tur))
            {
                komut.AgirSes = AgirSesKutusu.IsChecked == true;
                komut.Goruntu = GoruntuKutusu.IsChecked == true;
            }
            if (_yeniServis && tur == IsSabitleri.TurDizinle)
            {
                komut.AralikDk = (YinelemeKutusu.SelectedItem as Yineleme)?.Dakika;
            }
            return komut;
        }

        // Komutlar baştan hazırlanır: gönderim sürerken değişen seçim kalan dosyaları etkilemesin.
        var komutlar = yollar.Count == 0
            ? new List<YonetimKomutu> { Hazirla(null, null) }
            : yollar.Zip(CokluSecim.CikisKlasorleri(tur, yollar, cikis), Hazirla).ToList();
        EkleDugmesi.IsEnabled = false;
        try
        {
            for (int i = 0; i < komutlar.Count; i++)
            {
                // Uzun gönderimde servis eski zamanlı komutu reddetmesin.
                komutlar[i].Zaman = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                KomutSonucu? sonuc = await GonderAsync(komutlar[i]);
                if (_kapandi)
                {
                    return;
                }
                if (sonuc?.Basarili != true)
                {
                    if (i > 0)
                    {
                        // Eklenenler kutudan çıkar; düğmeye yeniden basınca yalnız kalanlar gider.
                        YolKutusu.Text = CokluSecim.Birlestir(yollar.Skip(i));
                        SonucMetni.Text = $"{i} iş eklendi, {komutlar.Count - i} dosya kaldı. {SonucMetni.Text}";
                    }
                    return;
                }
            }
            if (komutlar.Count > 1)
            {
                SonucMetni.Text = $"{komutlar.Count} iş sıraya girdi.";
            }
            YolKutusu.Clear();
        }
        finally
        {
            EkleDugmesi.IsEnabled = true;
        }
    }

    private void TurKutusu_SelectionChanged(object sender, SelectionChangedEventArgs e) => FormuAyarla();

    private void YolDosya_Click(object sender, RoutedEventArgs e)
    {
        string filtre = (TurKutusu.SelectedItem as Tur)?.Kod == IsSabitleri.TurBelge
            ? "Belge/görüntü|*.pdf;*.docx;*.pptx;*.xlsx;*.odt;*.rtf;*.txt;*.html;*.eml;*.msg;*.doc;*.xls;*.ppt;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.bmp|Tüm dosyalar|*.*"
            : "Video|*.mp4;*.mkv;*.mov;*.avi;*.m4a;*.wav;*.mp3|Tüm dosyalar|*.*";

        var dialog = new OpenFileDialog
        {
            Title = "İşlenecek dosyaları seçin",
            Filter = filtre,
            Multiselect = true,
        };
        if (dialog.ShowDialog(this) == true && dialog.FileNames.Length > 0)
        {
            SecilenYoluUygula(YolKutusu, CokluSecim.Birlestir(dialog.FileNames));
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
        var yollar = new List<string>();
        foreach (string parca in CokluSecim.Ayir(secilenYol))
        {
            var (tur, yol, aciklama) = YoluSinifla(parca);
            if (!YolSiniflandirici.AtolyeGorur(tur))
            {
                Ileti.Goster(
                    this,
                    aciklama ?? "Seçilen yol kullanılamıyor.",
                    "Geçersiz Yol",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            yollar.Add(yol);
        }
        hedefKutu.Text = CokluSecim.Birlestir(yollar);
        SonucMetni.Text = string.Empty;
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
        string anahtar = seviye switch
        {
            DurumSeviyesi.Tamam => "BasariFircasi",
            DurumSeviyesi.Uyari => "UyariFircasi",
            DurumSeviyesi.Hata => "HataFircasi",
            _ => "SolukMetinFircasi",
        };
        DurumNoktasi.SetResourceReference(Shape.FillProperty, anahtar);
    }

    private void IsTablosu_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var satir = IsTablosu.SelectedItem as IsSatiri;
        IptalDugmesi.IsEnabled = satir?.Durum is IsSabitleri.Bekliyor or IsSabitleri.Calisiyor;
        TekrarDugmesi.IsEnabled = satir?.Durum is IsSabitleri.Hata or IsSabitleri.Iptal;
        KlasorAcDugmesi.IsEnabled = satir is { Durum: IsSabitleri.Bitti, Kod: IsSabitleri.TurIsle or IsSabitleri.TurBelge or IsSabitleri.TurGrup };
        // Yenileme sırasında tablo seçimi kısa süre boşalır; çıktı yenileme bitince bir kez güncellenir.
        if (!_yenileniyor)
        {
            _ = CiktiyiYenileAsync();
        }
    }

    /// <summary>Panel açıkken tabloyla alanı yarı yarıya paylaşır; küçük pencerede alttaki düğmeler görünür kalır.</summary>
    private void CiktiPaneliniGoster(bool goster)
    {
        CiktiDugmesi.IsChecked = goster;
        CiktiPaneli.Visibility = goster ? Visibility.Visible : Visibility.Collapsed;
        CiktiSatiri.Height = goster ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
    }

    private static string CiktiBasligiMetni(IsSatiri satir) =>
        $"İş {satir.Id} — {satir.TurMetni}, {satir.DurumMetni.ToLower(CultureInfo.GetCultureInfo("tr-TR"))}";

    private void Cikti_Click(object sender, RoutedEventArgs e)
    {
        CiktiPaneliniGoster(CiktiDugmesi.IsChecked == true);
        _gosterilenCikti = null;
        _ = CiktiyiYenileAsync();
    }

    /// <summary>Seçili işin çıktısını okur. İş kaydı değişmediyse servise yeniden sormaz.</summary>
    private async Task CiktiyiYenileAsync()
    {
        if (_kapandi || _baglanti == null || _ciktiYukleniyor || CiktiPaneli.Visibility != Visibility.Visible)
        {
            return;
        }
        if (IsTablosu.SelectedItem is not IsSatiri satir)
        {
            _gosterilenCikti = null;
            CiktiBasligi.Text = "Çıktısını görmek için listeden bir iş seçin.";
            CiktiKutusu.Clear();
            return;
        }
        string anahtar = $"{satir.Id}|{satir.Durum}|{satir.Baslama}|{satir.CikisKodu}|{satir.SonSatir}";
        if (_gosterilenCikti?.StartsWith(satir.Id + "|", StringComparison.Ordinal) == true)
        {
            CiktiBasligi.Text = CiktiBasligiMetni(satir);
        }
        if (anahtar == _gosterilenCikti)
        {
            return;
        }
        _ciktiYukleniyor = true;
        try
        {
            var komut = YeniKomut(Eylemler.Gunluk);
            komut.IsId = satir.Id;
            KomutSonucu sonuc = await _baglanti.GonderAsync(komut);
            if (_kapandi)
            {
                return;
            }
            // Kullanıcı yukarı kaydırdıysa yeri korunur; sondaysa yeni satırlar izlenir.
            bool ayniIs = _gosterilenCikti?.StartsWith(satir.Id + "|", StringComparison.Ordinal) == true;
            bool sonda = !ayniIs || CiktiKutusu.VerticalOffset + CiktiKutusu.ViewportHeight >= CiktiKutusu.ExtentHeight - 20;
            double konum = CiktiKutusu.VerticalOffset;
            // İstek sürerken tablo yenilenmiş olabilir; başlık işin son durumunu yazar.
            CiktiBasligi.Text = CiktiBasligiMetni(IsTablosu.SelectedItem is IsSatiri son && son.Id == satir.Id ? son : satir);
            CiktiKutusu.Text = string.IsNullOrEmpty(sonuc.Metin) ? sonuc.Mesaj : sonuc.Metin;
            if (sonda)
            {
                CiktiKutusu.ScrollToEnd();
            }
            else
            {
                CiktiKutusu.ScrollToVerticalOffset(konum);
            }
            _gosterilenCikti = anahtar;
        }
        catch (ObjectDisposedException)
        {
            // Pencere istek sürerken kapandı.
        }
        catch (Exception e) when (e is System.Net.Http.HttpRequestException or TaskCanceledException or IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            CiktiBasligi.Text = "Çıktı okunamadı. " + YonetimMetinleri.BaglantiHatasi(e);
        }
        finally
        {
            _ciktiYukleniyor = false;
        }
        // Okuma sürerken başka iş seçildiyse onun çıktısına geçilir.
        if (!_yenileniyor && IsTablosu.SelectedItem is IsSatiri simdiki && simdiki.Id != satir.Id)
        {
            await CiktiyiYenileAsync();
        }
    }

    private async void KlasorAc_Click(object sender, RoutedEventArgs e)
    {
        if (IsTablosu.SelectedItem is not IsSatiri satir)
        {
            return;
        }
        string aday = string.IsNullOrWhiteSpace(satir.Cikis) ? satir.Yol : satir.Cikis;
        if (!YolSiniflandirici.AtolyeGorur(YoluSinifla(aday).Tur))
        {
            SonucMetni.Text = "Sonuç Atölye bilgisayarının kendi diskinde. O bilgisayardan açın: " + aday;
            return;
        }
        // Kapalı bir sunucu saniyelerce bekletebilir; pencere donmasın.
        string? klasor = await Task.Run(() => Directory.Exists(aday) ? aday : System.IO.Path.GetDirectoryName(aday) is string ust && Directory.Exists(ust) ? ust : null);
        if (_kapandi)
        {
            return;
        }
        if (klasor == null)
        {
            SonucMetni.Text = "Klasör bulunamadı: " + aday;
            return;
        }
        try
        {
            AramaPenceresi.SurecBaslat(new ProcessStartInfo("explorer.exe", $"\"{klasor}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            SonucMetni.Text = "Klasör açılamadı: " + ex.Message;
        }
    }

    private async void DuzenliKaldir_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is long id)
        {
            var komut = YeniKomut(Eylemler.DuzenliSil);
            komut.IsId = id;
            await GonderAsync(komut);
        }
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
        if (Ileti.Goster(this, "Bekleyen ve biten kayıtlar kuyruktan silinir. Çalışan iş devam eder. Kaynak ve çıktı dosyaları silinmez.\n\nDevam edilsin mi?",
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
            SonucMetni.Text = "Yönetim parolası henüz ayarlanmamış. Programı veren kişiye haber verin.";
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
