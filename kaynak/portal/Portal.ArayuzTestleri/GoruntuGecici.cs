using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Portal.ArayuzTestleri.Altyapi;
using Portal.Cekirdek;
using Portal.Uygulama;
using Portal.Uygulama.Temalar;
using Xunit;
namespace Portal.ArayuzTestleri;
[Collection("WPF")]
public sealed class GoruntuGecici(WpfOturumuFixture oturum)
{
    [Fact]
    public void Goruntule()
    {
        oturum.StaCalistir(() =>
        {
            using var ortam = new SahteVeriOrtami();
            for (int i = 1; i <= 30; i++) ortam.DersEkle($"Ders {i:00}", [(1, 0.0, 10.0, $"radar anlatimi {i}"), (2, 12.0, 20.0, "anten kazanci")]);
            using var kapi = new ManualResetEventSlim(false);
            int okunan = 0;
            Transkript Oku(string yol) { if (Interlocked.Increment(ref okunan) == 13) kapi.Wait(20000); return TranskriptOkuyucu.Oku(yol); }
            var p = ortam.AramaPenceresiHazirla(transkriptOkuyucu: Oku, indekslemeyiBekle: false);
            DispatcherPompa.Bekle(() => p.IndekslemeBasligi.Text.Contains("%40"));
            Cek(p, "1-suruyor-koyu");
            TemaYoneticisi.Uygula(KokYapilandirma.TemaAcik); DispatcherPompa.OlaylariIsle(); Cek(p, "2-suruyor-acik");
            GirdiYardimcisi.DugmeyeTikla(p.IndekslemeDugmesi); DispatcherPompa.OlaylariIsle(); Cek(p, "3-durduruluyor-acik");
            kapi.Set(); DispatcherPompa.Bekle(() => Equals(p.IndekslemeDugmesi.Content, "Devam et"));
            Cek(p, "4-durdu-acik");
            p.AramaKutusu.Text = "radar"; DispatcherPompa.Bekle(() => !SahteVeriOrtami.AramaSuruyorMu(p) && p.TumuVideolarListesi.Items.Count > 0);
            TemaYoneticisi.Uygula(KokYapilandirma.TemaKoyu); DispatcherPompa.OlaylariIsle(); Cek(p, "5-durdu-sonuclu-koyu");
            p.Width = 800; p.Height = 560; DispatcherPompa.OlaylariIsle(); Cek(p, "6-dar-koyu");
            GirdiYardimcisi.DugmeyeTikla(p.IndekslemeDugmesi); DispatcherPompa.Bekle(() => p.IndekslemeSeridi.Visibility == Visibility.Collapsed);
            p.Width = 1240; p.Height = 780; DispatcherPompa.KisaPompala(300); Cek(p, "7-bitti-koyu");
        });
    }
    private static void Cek(Window p, string ad)
    {
        DispatcherPompa.KisaPompala(250); p.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(p);
        var b = new RenderTargetBitmap((int)(p.ActualWidth * dpi.DpiScaleX), (int)(p.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        b.Render(p);
        var k = new PngBitmapEncoder(); k.Frames.Add(BitmapFrame.Create(b));
        string kl = Environment.GetEnvironmentVariable("GORUNTU") ?? Path.GetTempPath(); Directory.CreateDirectory(kl);
        using var d = File.Create(Path.Combine(kl, ad + ".png")); k.Save(d);
    }
}
