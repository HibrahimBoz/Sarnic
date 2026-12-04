using System.Diagnostics;
using System.Windows.Threading;

namespace Portal.ArayuzTestleri.Altyapi;

/// <summary>
/// WPF STA iş parçacığı üzerinde koşullu Dispatcher pompalama ve bekleme yardımcıları.
/// </summary>
public static class DispatcherPompa
{
    public static void Bekle(
        Func<bool> kosul,
        int zamanAsimiMs = 8000,
        MessageBoxYanitlayici? yanitlayici = null,
        string? hataIletisi = null)
    {
        ArgumentNullException.ThrowIfNull(kosul);

        var sw = Stopwatch.StartNew();
        while (true)
        {
            if (yanitlayici != null && yanitlayici.BeklenmeyenDiyaloglar.Count > 0)
            {
                yanitlayici.BeklenmeyenYokDogrula();
            }

            if (kosul())
            {
                return;
            }

            if (sw.ElapsedMilliseconds >= zamanAsimiMs)
            {
                yanitlayici?.BeklenmeyenYokDogrula();
                throw new TimeoutException(hataIletisi ?? $"Koşul {zamanAsimiMs} ms içinde sağlanmadı.");
            }

            BirTurPompala(DispatcherPriority.Background);

            if (yanitlayici != null && yanitlayici.BeklenmeyenDiyaloglar.Count > 0)
            {
                yanitlayici.BeklenmeyenYokDogrula();
            }

            if (kosul())
            {
                return;
            }

            Thread.Sleep(15);
        }
    }

    public static void OlaylariIsle(DispatcherPriority oncelik = DispatcherPriority.ApplicationIdle)
    {
        BirTurPompala(oncelik);
    }

    public static void KisaPompala(int sureMs, MessageBoxYanitlayici? yanitlayici = null)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < sureMs)
        {
            if (yanitlayici != null && yanitlayici.BeklenmeyenDiyaloglar.Count > 0)
            {
                yanitlayici.BeklenmeyenYokDogrula();
            }
            BirTurPompala(DispatcherPriority.Background);
            Thread.Sleep(15);
        }
    }

    private static void BirTurPompala(DispatcherPriority oncelik)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
        {
            return;
        }

        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(
            oncelik,
            new DispatcherOperationCallback(arg =>
            {
                ((DispatcherFrame)arg!).Continue = false;
                return null;
            }),
            frame);
        Dispatcher.PushFrame(frame);
    }
}
