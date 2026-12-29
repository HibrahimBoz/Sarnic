using System.Runtime.InteropServices;
using System.Windows;
using LibVLCSharp.Shared;
using Microsoft.Win32;
using Portal.Cekirdek;

namespace Portal.Uygulama;

/// <summary>
/// Sarnıç WPF uygulaması ana giriş sınıfı.
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--vlc-onbellek", StringComparer.Ordinal))
        {
            try
            {
                LibVlcAyarlari.EklentiOnbellegiOlustur();
                Shutdown(0);
            }
            catch
            {
                Shutdown(1);
            }
            return;
        }

        // Sihirbaz ana pencereden önce açılıp kapanır; uygulama o arada kapanmasın.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Yakalanmamış istisnalar için günlük ve genel dinleyiciler
        Gunluk.Baslat();
        SetupHataYakali();
        Gunluk.Bilgi("Uygulama",
            $"Açılıyor: {AyarlarPenceresi.SurumBilgisi()}, {RuntimeInformation.OSDescription}, {RuntimeInformation.FrameworkDescription}");
        Exit += (_, args) => Gunluk.Bilgi("Uygulama", $"Kapandı (çıkış kodu {args.ApplicationExitCode})");

        // Kayıtlı açık/koyu temayı pencereler açılmadan uygula
        Temalar.TemaYoneticisi.KayitliTemayiUygula();

        // LibVLCSharp Core.Initialize() uygulama başında bir kez
        try
        {
            Core.Initialize();
            LibVlcAyarlari.OnIsit();
        }
        catch (Exception ex)
        {
            HataKaydetVeGoster(ex, "LibVLC başlatılamadı");
        }

        // Kök klasörü çöz (1. --kok, 2. kullanici.json, 3. ayar.json, 4. ilk açılış sihirbazı)
        string? kokKlasor;
        try
        {
            kokKlasor = KokuBelirle(e.Args, SihirbaziGoster);
        }
        catch (Exception ex)
        {
            HataKaydetVeGoster(ex, "Ayarlar okunamadı veya kaydedilemedi");
            Shutdown();
            return;
        }

        if (string.IsNullOrWhiteSpace(kokKlasor))
        {
            Gunluk.Bilgi("Uygulama", "Kök klasör seçilmedi");
            Shutdown();
            return;
        }

        try
        {
            var anaPencere = new AramaPenceresi(kokKlasor);
            MainWindow = anaPencere;
            anaPencere.Show();
            ShutdownMode = ShutdownMode.OnLastWindowClose;
        }
        catch (Exception ex)
        {
            HataKaydetVeGoster(ex, "Arama penceresi açılamadı");
            Shutdown();
        }
    }

    /// <summary>
    /// Kökü ayarlardan çözer. Sihirbaz yalnız kök hiçbir kaynakta yoksa açılır; var olan ayar dosyaları
    /// okunur, değiştirilmez.
    /// </summary>
    internal static string? KokuBelirle(
        string[] args,
        Func<SarnicAyarlari, (string? Kok, string? Dizin)> sihirbaz,
        string? kullaniciAyarYolu = null,
        string? paketAyarYolu = null)
    {
        var ayar = SarnicAyarlari.Yukle(args, kullaniciAyarYolu, paketAyarYolu);
        foreach (var sorun in ayar.Sorunlar)
        {
            Gunluk.Uyari("Ayar", sorun.ToString());
        }

        string? secilenDizin = null;
        string? kok = KokYapilandirma.UygulamaKokuBelirle(
            args,
            uyariVeDegistirSor: erisilemeyenYol =>
            {
                var cevap = Ileti.Goster(
                    $"Kök klasöre erişilemiyor: {erisilemeyenYol}\n\nKlasörü değiştirmek ister misiniz?",
                    "Kök Klasör Hatası",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );
                return cevap == MessageBoxResult.Yes;
            },
            klasorSec: () =>
            {
                if (!ayar.IlkKurulumGerekli)
                {
                    return KlasorSecDialog();
                }

                (string? secilenKok, secilenDizin) = sihirbaz(ayar);
                return secilenKok;
            },
            kullaniciAyarYolu,
            paketAyarYolu
        );

        if (kok is not null && secilenDizin is not null)
        {
            try
            {
                KokYapilandirma.DizinKaydet(secilenDizin, kullaniciAyarYolu);
            }
            catch (Exception ex)
            {
                HataKaydetVeGoster(ex, "Dizin klasörü kaydedilemedi");
            }
        }

        if (kok is not null)
        {
            var etkin = SarnicAyarlari.Yukle(args, kullaniciAyarYolu, paketAyarYolu);
            Gunluk.Bilgi("Ayar",
                $"Kök: {kok} ({SarnicAyarlari.KaynakAdi(etkin.KokKaynagi)}), dizin: {etkin.EtkinDizin} ({SarnicAyarlari.KaynakAdi(etkin.DizinKaynagi)})");
        }

        return kok;
    }

    private static (string? Kok, string? Dizin) SihirbaziGoster(SarnicAyarlari ayar)
    {
        var sihirbaz = new IlkKurulumPenceresi(ayar.Dizin);
        return sihirbaz.ShowDialog() == true ? (sihirbaz.SecilenKok, sihirbaz.SecilenDizin) : (null, null);
    }

    /// <summary>
    /// Kullanıcıya klasör seçtirir ve geçerli seçimi kullanici.json dosyasına kaydeder.
    /// </summary>
    public static string? KokKlasoruSecVeKaydet()
    {
        string? secilen = KlasorSecDialog();
        if (!string.IsNullOrWhiteSpace(secilen) && KokYapilandirma.KokErisilebilirMi(secilen))
        {
            KokYapilandirma.Kaydet(secilen);
            return secilen;
        }

        return null;
    }

    private static string? KlasorSecDialog()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Ders videoları kök klasörünü seçin",
            Multiselect = false
        };

        bool? sonuc = dialog.ShowDialog();
        return (sonuc == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
            ? dialog.FolderName
            : null;
    }

    private void SetupHataYakali()
    {
        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                HataKaydetVeGoster(ex, "Kritik uygulama hatası");
            }
        };

        DispatcherUnhandledException += (s, args) =>
        {
            HataKaydetVeGoster(args.Exception, "Arayüz hatası");
            args.Handled = true;
        };

        TaskScheduler.UnobservedTaskException += (s, args) =>
        {
            HataKaydetVeGoster(args.Exception, "Arka plan işlem hatası");
            args.SetObserved();
        };
    }

    private static void HataKaydetVeGoster(Exception ex, string baslik)
    {
        Gunluk.Hata("Uygulama", baslik, ex);

        try
        {
            MessageBox.Show(
                $"Bir hata oluştu:\n{ex.Message}\n\nAyrıntılar günlüğe yazıldı:\n{Gunluk.VarsayilanKlasor}",
                $"Hata - {UrunAdi.Etkin}",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
        catch
        {
            // İleti kutusu gösterilemezse yut
        }
    }
}
