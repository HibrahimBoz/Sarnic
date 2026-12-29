namespace Portal.Uygulama;

using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Portal.Cekirdek;

public partial class AramaPenceresi
{
    internal static Func<string, string?> OrtamOku = Environment.GetEnvironmentVariable;
    internal static TimeSpan IlkDenetimGecikmesi = TimeSpan.FromSeconds(60);
    internal static TimeSpan DenetimAraligi = TimeSpan.FromMinutes(30);
    internal static Action UygulamayiKapat = () => Application.Current?.Shutdown();
    internal static string? KullaniciAyarYolu;
    internal static string? SurumNotlariYolu;

    private SurumNotuOzeti? _surumNotu;
    private bool _surumNotuYeni;
    private GuncellemeDenetimi.Hedef? _guncellemeHedefi;
    private (Version Surum, string Manifest)? _bulunanGuncelleme;
    private string? _guncellemeManifestYolu;
    private CancellationTokenSource? _guncellemeCts;
    private bool _guncellemeOnayiSuruyor;
    private bool _pencereKapandi;
    private int _guncellemeDenetimSayisi;

    internal int GuncellemeDenetimSayisi => Volatile.Read(ref _guncellemeDenetimSayisi);
    internal bool GuncellemeOnayiSuruyor => _guncellemeOnayiSuruyor;

    private bool GuncellemeBekliyorMu => !string.IsNullOrWhiteSpace(_guncellemeManifestYolu);

    private void SurumNotuHazirla()
    {
        try
        {
            _surumNotu = SurumNotuOzeti.Oku(SurumNotlariYolu);
            string? sonGorulen = KokYapilandirma.SonGorulenSurumOku(KullaniciAyarYolu);
            _surumNotuYeni = _surumNotu is not null && SurumNotuOzeti.YeniMi(sonGorulen, _surumNotu.Surum);
        }
        catch
        {
            _surumNotu = null;
            _surumNotuYeni = false;
        }

        YeniliklerDugmesiniGuncelle();
    }

    private void GuncellemeDongusunuBaslat()
    {
        if (_guncellemeCts is not null || _pencereKapandi)
        {
            return;
        }

        GuncellemeDenetimi.Hedef? hedef;
        try
        {
            hedef = GuncellemeDenetimi.HedefCoz(OrtamOku);
        }
        catch
        {
            return;
        }

        if (hedef is null)
        {
            return;
        }

        _guncellemeHedefi = hedef;
        _guncellemeCts = new CancellationTokenSource();
        _ = GuncellemeDongusuAsync(hedef, _guncellemeCts.Token);
    }

    private async Task GuncellemeDongusuAsync(GuncellemeDenetimi.Hedef hedef, CancellationToken ct)
    {
        try
        {
            var ilkGecikme = IlkDenetimGecikmesi;
            if (ilkGecikme > TimeSpan.Zero)
            {
                await Task.Delay(ilkGecikme, ct).ConfigureAwait(false);
            }

            while (!ct.IsCancellationRequested)
            {
                var sonuc = await Task.Run(() => GuncellemeDenetimi.DenetleAsync(hedef, ct), ct).ConfigureAwait(false);
                Interlocked.Increment(ref _guncellemeDenetimSayisi);
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                if (sonuc is not null)
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (!ct.IsCancellationRequested && !_pencereKapandi && !_guncellemeOnayiSuruyor)
                        {
                            _bulunanGuncelleme = sonuc;
                            YeniliklerDugmesiniGuncelle();
                        }
                    });
                }

                var aralik = DenetimAraligi;
                if (aralik <= TimeSpan.Zero)
                {
                    aralik = TimeSpan.FromMilliseconds(50);
                }

                await Task.Delay(aralik, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Pencere kapanınca döngü normal şekilde durur
        }
        catch (Exception ex)
        {
            // Denetimdeki hata kullanıcıya gösterilmez, yalnız günlüğe yazılır
            Gunluk.Uyari("Güncelleme", "Güncelleme denetimi başarısız", ex);
        }
    }

    private void YeniliklerDugmesiniGuncelle()
    {
        if (_bulunanGuncelleme is { } bulunan)
        {
            YeniliklerDugmesi.ClearValue(ForegroundProperty);
            YeniliklerDugmesi.ClearValue(FontWeightProperty);
            YeniliklerDugmesi.Style = (Style)FindResource("DurumGuncellemeDugmesi");
            YeniliklerDugmesi.Content = $"Güncelleme var · v{bulunan.Surum}";
            YeniliklerDugmesi.ToolTip = $"Yeni sürüm hazır: v{bulunan.Surum}. Güncellemek için tıklayın.";
            return;
        }

        YeniliklerDugmesi.Style = (Style)FindResource("DurumYeniliklerDugmesi");
        if (_surumNotuYeni)
        {
            YeniliklerDugmesi.Content = "Yenilikler •";
            YeniliklerDugmesi.SetResourceReference(ForegroundProperty, "VurguFircasi");
            YeniliklerDugmesi.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            YeniliklerDugmesi.ClearValue(ForegroundProperty);
            YeniliklerDugmesi.ClearValue(FontWeightProperty);
            YeniliklerDugmesi.Content = "Yenilikler";
        }

        YeniliklerDugmesi.ToolTip = _surumNotu is not null
            ? $"v{_surumNotu.Surum} ({_surumNotu.Tarih}): {_surumNotu.Baslik}"
            : "Sürüm notları";
    }

    private async void YeniliklerDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_guncellemeOnayiSuruyor)
        {
            return;
        }

        _guncellemeOnayiSuruyor = true;
        try
        {
            if (_bulunanGuncelleme is not { } bulunan)
            {
                SurumNotlariniGoster();
                return;
            }

            var cevap = Ileti.Goster(
                this,
                $"Yeni sürüm hazır: v{bulunan.Surum}\n\nUygulama kapatılıp güncelleme başlatılsın mı?",
                "Güncelleme",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (cevap != MessageBoxResult.Yes)
            {
                return;
            }

            var hedef = _guncellemeHedefi;
            (Version Surum, string Manifest)? taze = null;
            if (hedef is not null)
            {
                var iptal = _guncellemeCts?.Token ?? CancellationToken.None;
                taze = await Task.Run(() => GuncellemeDenetimi.DenetleAsync(hedef, iptal));
            }

            if (_pencereKapandi)
            {
                return;
            }

            if (taze is null)
            {
                Ileti.Goster(
                    this,
                    "Güncelleme konumuna erişilemiyor.",
                    "Güncelleme",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _bulunanGuncelleme = taze;
            YeniliklerDugmesiniGuncelle();
            _guncellemeManifestYolu = taze.Value.Manifest;
            Close();
        }
        finally
        {
            _guncellemeOnayiSuruyor = false;
        }
    }

    private void SurumNotlariniGoster()
    {
        string metin;
        if (_surumNotu is not null)
        {
            string baslikSatiri = string.IsNullOrWhiteSpace(_surumNotu.Tarih)
                ? $"Sürüm v{_surumNotu.Surum}"
                : $"Sürüm v{_surumNotu.Surum} ({_surumNotu.Tarih})";
            string maddeler = _surumNotu.Maddeler.Count > 0
                ? string.Join("\n", _surumNotu.Maddeler.Select(m => $"• {m}"))
                : _surumNotu.Baslik;
            metin = $"{baslikSatiri}\n\n{maddeler}";
        }
        else
        {
            metin = "Sürüm notları bulunamadı.";
        }

        Ileti.Goster(
            this,
            metin,
            "Yenilikler",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        if (_surumNotu is not null)
        {
            try
            {
                KokYapilandirma.SonGorulenSurumKaydet(_surumNotu.Surum, KullaniciAyarYolu);
            }
            catch
            {
                // Ayar yazma hatası arayüzü engellemez
            }

            _surumNotuYeni = false;
            if (!_pencereKapandi)
            {
                YeniliklerDugmesiniGuncelle();
            }
        }
    }

    private void GuncellemeNiyetiniTemizle()
    {
        _guncellemeManifestYolu = null;
    }

    private void GuncellemeDongusunuDurdur()
    {
        _pencereKapandi = true;
        if (_guncellemeCts is not null)
        {
            _guncellemeCts.Cancel();
            _guncellemeCts.Dispose();
            _guncellemeCts = null;
        }
    }

    private void GuncellemeSureciniBaslatVeKapat()
    {
        string? manifest = _guncellemeManifestYolu;
        _guncellemeManifestYolu = null;
        if (string.IsNullOrWhiteSpace(manifest))
        {
            return;
        }

        try
        {
            SurecBaslat(new ProcessStartInfo(manifest) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(
                $"Güncelleme başlatılamadı:\n{ex.Message}\n\nGüncelleme dosyası:\n{manifest}",
                "Güncelleme",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            UygulamayiKapat();
        }
    }
}
