namespace Portal.Uygulama.Kontroller;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Arama sonucu seçildiğinde pencere açmadan sayfa görüntüsü, üst bilgi ve vurgulu alıntı gösteren önizleme bölmesi.
/// </summary>
public partial class OnizlemeBolmesi : UserControl
{
    private readonly DispatcherTimer _gorselZamanlayici;
    private CancellationTokenSource? _iptal;
    private int _surum;
    private Func<int, CancellationToken, Task>? _bekleyenGorselIstegi;

    /// <summary>
    /// Şu anda önizlemede gösterilen görünüm modeli; boşsa null.
    /// </summary>
    public object? Oge { get; private set; }

    /// <summary>
    /// Kullanıcı "Aç" düğmesine bastığında tetiklenir.
    /// </summary>
    public event EventHandler? AcIstendi;

    /// <summary>
    /// Kullanıcı "Klasörünü aç" düğmesine bastığında tetiklenir.
    /// </summary>
    public event EventHandler? KlasorIstendi;

    public OnizlemeBolmesi()
    {
        InitializeComponent();

        _gorselZamanlayici = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _gorselZamanlayici.Tick += GorselZamanlayici_Tick;
    }

    /// <summary>
    /// Bir belge içeriği arama sonucunu önizlemede gösterir.
    /// </summary>
    public void BelgeGoster(DizinKaynagi kaynak, BelgeSonucGorunumu sonuc)
    {
        if (sonuc == null)
        {
            Temizle();
            return;
        }

        int surum = YeniSecimBaslat();
        Oge = sonuc;

        BosDurum.Visibility = Visibility.Collapsed;
        IcerikAlani.Visibility = Visibility.Visible;
        BuyukRozetAlani.Visibility = Visibility.Collapsed;
        KlasorDugmesi.Visibility = Visibility.Visible;

        UstTurRozeti.Grup = sonuc.TurGrubu;
        BaslikMetni.Text = sonuc.Ad;
        BaslikMetni.ToolTip = sonuc.Ad;

        string ustBilgi = $"Sayfa {sonuc.SayfaNo}";
        if (sonuc.OcrGorunur == Visibility.Visible)
        {
            ustBilgi = $"{ustBilgi} · {sonuc.OcrMetni}";
        }

        UstBilgiMetni.Text = ustBilgi;

        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, null);
        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, sonuc);
        AlintiMetni.Visibility = !string.IsNullOrWhiteSpace(sonuc.Alinti)
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (kaynak != null && SayfaGorseli.DestekleniyorMu(Path.GetExtension(sonuc.Yol), sonuc.Yol))
        {
            GorselYuklemeyiPlanla(
                surum,
                (s, ct) => BelgeGorseliYukleAsync(s, ct, kaynak, sonuc.DosyaId, sonuc.SayfaNo));
        }
        else
        {
            GorselAlaniniGizle();
        }
    }

    /// <summary>
    /// Bir dosya veya klasör sonucunu önizlemede gösterir.
    /// Belge ise 1. sayfa görüntüsü istenir; klasör ve diğer türlerde büyük rozet ve bilgi gösterilir.
    /// </summary>
    public void DosyaGoster(DizinKaynagi? kaynak, DosyaGorunumu dosya)
    {
        if (dosya == null)
        {
            Temizle();
            return;
        }

        int surum = YeniSecimBaslat();
        Oge = dosya;

        BosDurum.Visibility = Visibility.Collapsed;
        IcerikAlani.Visibility = Visibility.Visible;
        KlasorDugmesi.Visibility = Visibility.Visible;

        UstTurRozeti.Grup = dosya.TurGrubu;
        BaslikMetni.Text = dosya.Ad;
        BaslikMetni.ToolTip = dosya.Ad;

        UstBilgiMetni.Text = dosya.TurGrubu == DosyaTuruGrubu.Klasor && dosya.Boyut <= 0
            ? $"{dosya.TurAciklamasi} · {dosya.KisaTarih}"
            : $"{dosya.BoyutMetni} · {dosya.KisaTarih}";

        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, null);

        bool gorselUretilebilir = kaynak != null &&
                                  dosya.TurGrubu != DosyaTuruGrubu.Klasor &&
                                  SayfaGorseli.DestekleniyorMu(dosya.Uzanti, dosya.Yol);

        if (gorselUretilebilir)
        {
            BuyukRozetAlani.Visibility = Visibility.Collapsed;
            AlintiMetni.Text = dosya.Klasor;
            AlintiMetni.Visibility = !string.IsNullOrWhiteSpace(dosya.Klasor)
                ? Visibility.Visible
                : Visibility.Collapsed;

            GorselYuklemeyiPlanla(
                surum,
                (s, ct) => DosyaGorseliYukleAsync(s, ct, kaynak!, dosya.Sonuc, 1));
        }
        else
        {
            GorselAlaniniGizle();

            BuyukTurRozeti.Grup = dosya.TurGrubu;
            BuyukRozetTurMetni.Text = dosya.TurAciklamasi;
            BuyukRozetBilgiMetni.Text = dosya.SayfaSayisi is > 0
                ? $"{dosya.SayfaSayisi} sayfa"
                : dosya.DegismeMetni;
            BuyukRozetAlani.Visibility = Visibility.Visible;

            AlintiMetni.Text = dosya.Klasor;
            AlintiMetni.Visibility = !string.IsNullOrWhiteSpace(dosya.Klasor)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    /// <summary>
    /// Bir video arama sonucunu önizlemede gösterir (görüntü üretilmez, klasör düğmesi gizlenir).
    /// </summary>
    public void VideoGoster(SonucGorunumu sonuc)
    {
        if (sonuc == null)
        {
            Temizle();
            return;
        }

        YeniSecimBaslat();
        Oge = sonuc;

        BosDurum.Visibility = Visibility.Collapsed;
        IcerikAlani.Visibility = Visibility.Visible;
        GorselAlaniniGizle();
        BuyukRozetAlani.Visibility = Visibility.Collapsed;
        KlasorDugmesi.Visibility = Visibility.Collapsed;

        UstTurRozeti.Grup = DosyaTuruGrubu.Video;
        BaslikMetni.Text = sonuc.DersAd;
        BaslikMetni.ToolTip = sonuc.DersAd;
        UstBilgiMetni.Text = sonuc.ZamanMetni;

        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, null);
        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, sonuc);
        AlintiMetni.Visibility = !string.IsNullOrWhiteSpace(sonuc.Metin)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>
    /// Önizlemeyi temizler, bekleyen görüntü işini iptal eder ve boş duruma döner.
    /// </summary>
    public void Temizle()
    {
        YeniSecimBaslat();
        Oge = null;

        GorselAlaniniGizle();
        BuyukRozetAlani.Visibility = Visibility.Collapsed;
        IcerikAlani.Visibility = Visibility.Collapsed;
        BosDurum.Visibility = Visibility.Visible;

        BaslikMetni.Text = string.Empty;
        BaslikMetni.ToolTip = null;
        UstBilgiMetni.Text = string.Empty;
        VurguYardimcisi.SetVurguBilgisi(AlintiMetni, null);
        AlintiMetni.Text = string.Empty;
    }

    private int YeniSecimBaslat()
    {
        GorselIsteginiIptalEt();
        return _surum;
    }

    private void GorselIsteginiIptalEt()
    {
        _gorselZamanlayici.Stop();
        _bekleyenGorselIstegi = null;
        _surum++;

        var eskiIptal = _iptal;
        _iptal = null;
        if (eskiIptal != null)
        {
            try { eskiIptal.Cancel(); } catch { }
            eskiIptal.Dispose();
        }
    }

    private void GorselAlaniniGizle()
    {
        YuklemeCubugu.Visibility = Visibility.Collapsed;
        SayfaGoruntusu.Source = null;
        SayfaCercevesi.Visibility = Visibility.Collapsed;
        GorselAlani.Visibility = Visibility.Collapsed;
    }

    private void GorselYuklemeyiPlanla(int surum, Func<int, CancellationToken, Task> istek)
    {
        SayfaGoruntusu.Source = null;
        SayfaCercevesi.Visibility = Visibility.Collapsed;
        YuklemeCubugu.Visibility = Visibility.Visible;
        GorselAlani.Visibility = Visibility.Visible;

        _iptal = new CancellationTokenSource();
        _bekleyenGorselIstegi = (s, ct) => s == surum ? istek(s, ct) : Task.CompletedTask;
        _gorselZamanlayici.Start();
    }

    private void GorselZamanlayici_Tick(object? sender, EventArgs e)
    {
        _gorselZamanlayici.Stop();

        var istek = _bekleyenGorselIstegi;
        _bekleyenGorselIstegi = null;
        var cts = _iptal;
        int surum = _surum;

        if (istek == null || cts == null || cts.IsCancellationRequested)
        {
            return;
        }

        _ = istek(surum, cts.Token);
    }

    private async Task BelgeGorseliYukleAsync(
        int surum,
        CancellationToken iptal,
        DizinKaynagi kaynak,
        long dosyaId,
        int sayfaNo)
    {
        try
        {
            var dosya = await Task.Run(() => new SayfaDeposu(kaynak).Dosya(dosyaId), iptal);
            if (surum != _surum || iptal.IsCancellationRequested)
            {
                return;
            }

            if (dosya == null)
            {
                GorselAlaniniGizle();
                return;
            }

            await DosyaGorseliYukleAsync(surum, iptal, kaynak, dosya, sayfaNo);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Önizleme", "Önizleme için dosya bilgisi okunamadı", ex);
            if (surum == _surum)
            {
                GorselAlaniniGizle();
            }
        }
    }

    private async Task DosyaGorseliYukleAsync(
        int surum,
        CancellationToken iptal,
        DizinKaynagi kaynak,
        DosyaSonucu dosya,
        int sayfaNo)
    {
        try
        {
            int genislik = HedefGorselGenisligi();
            var bitmap = await SayfaGorseli.UretAsync(kaynak, dosya, sayfaNo, genislik, iptal);
            if (surum != _surum || iptal.IsCancellationRequested)
            {
                return;
            }

            YuklemeCubugu.Visibility = Visibility.Collapsed;
            if (bitmap != null)
            {
                SayfaGoruntusu.Source = bitmap;
                SayfaCercevesi.Visibility = Visibility.Visible;
                GorselAlani.Visibility = Visibility.Visible;
            }
            else
            {
                GorselAlaniniGizle();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Önizleme", $"Önizleme üretilemedi: {dosya.Ad}, sayfa {sayfaNo}", ex);
            if (surum == _surum)
            {
                GorselAlaniniGizle();
            }
        }
    }

    private int HedefGorselGenisligi()
    {
        double mantiksalGenislik = ActualWidth > 80 ? ActualWidth - 40 : 360;
        double dpiOlcek = 1.0;
        try
        {
            dpiOlcek = Math.Max(1.0, VisualTreeHelper.GetDpi(this).DpiScaleX);
        }
        catch
        {
        }

        return (int)Math.Clamp(Math.Round(mantiksalGenislik * dpiOlcek), 240, 1200);
    }

    private void OnizlemeBolmesi_Unloaded(object sender, RoutedEventArgs e)
    {
        GorselIsteginiIptalEt();
    }

    private void AcDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AcIstendi?.Invoke(this, EventArgs.Empty);
    }

    private void KlasorDugmesi_Click(object sender, RoutedEventArgs e)
    {
        KlasorIstendi?.Invoke(this, EventArgs.Empty);
    }
}
