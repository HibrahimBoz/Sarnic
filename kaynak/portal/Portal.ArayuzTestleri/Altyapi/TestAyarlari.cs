using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Portal.Uygulama;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Portal.ArayuzTestleri.Altyapi;

[CollectionDefinition("WPF")]
public sealed class WpfKoleksiyonu : ICollectionFixture<WpfOturumuFixture>
{
}

/// <summary>
/// Tüm WPF arayüz testleri için tek STA iş parçacığı, tek Application ve tek LibVLC başlatması sağlar.
/// App.OnStartup asla çalıştırılmaz; ShutdownMode OnExplicitShutdown olarak ayarlanır.
/// </summary>
public sealed class WpfOturumuFixture : IDisposable
{
    private readonly Thread _staIsParcacigi;
    private readonly ManualResetEventSlim _hazir = new(false);
    private Dispatcher? _dispatcher;
    private Exception? _baslatmaHatasi;
    private bool _disposed;

    public WpfOturumuFixture()
    {
        _staIsParcacigi = new Thread(StaDongusu)
        {
            IsBackground = true,
            Name = "Portal.ArayuzTestleri.STA"
        };
        _staIsParcacigi.SetApartmentState(ApartmentState.STA);
        _staIsParcacigi.Start();
        _hazir.Wait();

        if (_baslatmaHatasi != null)
        {
            ExceptionDispatchInfo.Capture(_baslatmaHatasi).Throw();
        }
    }

    private void StaDongusu()
    {
        try
        {
            var uygulamaAsm = typeof(AramaPenceresi).Assembly;
            // Test konağında giriş derlemesi testhost'tur. Uygulamadaki "pack://application:,,,/..." adresleri
            // Sarnic derlemesine çözülsün diye ResourceAssembly ilk okumadan önce atanır.
            try
            {
                Application.ResourceAssembly = uygulamaAsm;
            }
            catch (InvalidOperationException)
            {
                typeof(Application)
                    .GetField("_resourceAssembly", BindingFlags.Static | BindingFlags.NonPublic)!
                    .SetValue(null, uygulamaAsm);
            }

            if (Application.Current == null)
            {
                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };

                string asmAdi = uygulamaAsm.GetName().Name ?? "Sarnic";
                var tema = new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/{asmAdi};component/Temalar/Tema.xaml", UriKind.Absolute)
                };
                var kabuk = new Portal.Uygulama.Temalar.PencereKabugu();
                app.Resources.MergedDictionaries.Add(tema);
                app.Resources.MergedDictionaries.Add(kabuk);
            }

            Core.Initialize();
            _dispatcher = Dispatcher.CurrentDispatcher;
        }
        catch (Exception ex)
        {
            _baslatmaHatasi = ex;
        }
        finally
        {
            _hazir.Set();
        }

        if (_baslatmaHatasi == null)
        {
            Dispatcher.Run();
        }
    }

    public void StaCalistir(Action eylem)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(eylem);

        var dispatcher = _dispatcher ?? throw new InvalidOperationException("WPF Dispatcher başlatılamadı.");
        if (dispatcher.CheckAccess())
        {
            TestGovdesiCalistir(eylem);
            return;
        }

        Exception? hata = null;
        dispatcher.Invoke(() =>
        {
            try
            {
                TestGovdesiCalistir(eylem);
            }
            catch (Exception ex)
            {
                hata = ex;
            }
        });

        if (hata != null)
        {
            ExceptionDispatchInfo.Capture(hata).Throw();
        }
    }

    private static void TestGovdesiCalistir(Action eylem)
    {
        try
        {
            eylem();
        }
        finally
        {
            AcikPencereleriTemizle();
        }
    }

    private static void AcikPencereleriTemizle()
    {
        AramaPenceresi.SurecBaslat = psi => Process.Start(psi);

        var acikPencereler = Application.Current?.Windows.Cast<Window>().ToList() ?? [];
        foreach (var pencere in acikPencereler)
        {
            try
            {
                // Hata durumunda kalan taslak varsa kapanışta onay diyaloğu açılmasın
                if (pencere is OynaticiPenceresi tekli && tekli.TaslakVarMi)
                {
                    tekli.DuzenlemeKontrolu.SegmentMetinKutusu.Text =
                        tekli.DuzenlemeKontrolu.SeciliSegment?.Metin ?? string.Empty;
                }
                else if (pencere is CokAciliOynaticiPenceresi cokAcili && cokAcili.TaslakVarMi)
                {
                    cokAcili.DuzenlemeKontrolu.SegmentMetinKutusu.Text =
                        cokAcili.DuzenlemeKontrolu.SeciliSegment?.Metin ?? string.Empty;
                }

                if (pencere.IsLoaded || pencere.IsVisible)
                {
                    pencere.Close();
                }
            }
            catch
            {
                // Temizleme hatasını yut
            }
        }

        DispatcherPompa.OlaylariIsle();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        if (_dispatcher != null && !_dispatcher.HasShutdownStarted)
        {
            try
            {
                _dispatcher.Invoke(() =>
                {
                    AcikPencereleriTemizle();
                    Application.Current?.Shutdown();
                });
                _dispatcher.InvokeShutdown();
            }
            catch
            {
                // Kapanış hatalarını yut
            }
        }

        _staIsParcacigi.Join(TimeSpan.FromSeconds(5));
        _hazir.Dispose();
    }
}
