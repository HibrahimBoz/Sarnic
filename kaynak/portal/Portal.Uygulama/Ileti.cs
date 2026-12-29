using System.Windows;
using Portal.Cekirdek;

namespace Portal.Uygulama;

/// <summary>
/// Uygulamanın tüm ileti kutuları buradan açılır. <see cref="MessageBox.Show(string)"/> ile aynı
/// imzaları taşır; tema yüklüyse uygulama temasında bir pencere gösterir, değilse Windows'un
/// yerel ileti kutusuna düşer.
/// </summary>
public static class Ileti
{
    /// <summary>
    /// Doğruysa her zaman yerel Windows ileti kutusu kullanılır. Arayüz testleri, ileti kutularını
    /// Win32 düzeyinde yakalayıp yanıtladığı için bunu açar.
    /// </summary>
    internal static bool YerelKutuKullan { get; set; }

    public static MessageBoxResult Goster(string metin)
        => Goster(null, metin, string.Empty, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(string metin, string baslik)
        => Goster(null, metin, baslik, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(string metin, string baslik, MessageBoxButton dugmeler)
        => Goster(null, metin, baslik, dugmeler, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(string metin, string baslik, MessageBoxButton dugmeler, MessageBoxImage simge)
        => Goster(null, metin, baslik, dugmeler, simge, MessageBoxResult.None);

    public static MessageBoxResult Goster(string metin, string baslik, MessageBoxButton dugmeler,
        MessageBoxImage simge, MessageBoxResult varsayilan)
        => Goster(null, metin, baslik, dugmeler, simge, varsayilan);

    public static MessageBoxResult Goster(Window? sahip, string metin)
        => Goster(sahip, metin, string.Empty, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(Window? sahip, string metin, string baslik)
        => Goster(sahip, metin, baslik, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(Window? sahip, string metin, string baslik, MessageBoxButton dugmeler)
        => Goster(sahip, metin, baslik, dugmeler, MessageBoxImage.None, MessageBoxResult.None);

    public static MessageBoxResult Goster(Window? sahip, string metin, string baslik, MessageBoxButton dugmeler,
        MessageBoxImage simge)
        => Goster(sahip, metin, baslik, dugmeler, simge, MessageBoxResult.None);

    public static MessageBoxResult Goster(Window? sahip, string metin, string baslik, MessageBoxButton dugmeler,
        MessageBoxImage simge, MessageBoxResult varsayilan)
    {
        metin ??= string.Empty;
        baslik ??= string.Empty;
        if (simge is MessageBoxImage.Error or MessageBoxImage.Warning)
        {
            // Kullanıcının gördüğü her uyarı günlükte de bulunsun; pencereler ayrıca yazmak zorunda kalmasın.
            string satir = $"{baslik}: {metin.ReplaceLineEndings(" ")}";
            if (simge == MessageBoxImage.Error)
            {
                Gunluk.Hata("İleti", satir);
            }
            else
            {
                Gunluk.Uyari("İleti", satir);
            }
        }

        var uygulama = Application.Current;
        // Arayüz iş parçacığı dışından gelen çağrılar eskisi gibi yerel kutuyu kullanır;
        // arayüz iş parçacığına geçmek, onu bekleyen bir işle kilitlenmeye yol açabilir.
        if (!TemaliGosterilebilir(uygulama) || !uygulama!.Dispatcher.CheckAccess())
        {
            return Yerel(sahip, metin, baslik, dugmeler, simge, varsayilan);
        }

        // Görünür bir uygulama penceresi yoksa (açılış, kapanış) yerel kutu kullanılır:
        // tek pencere olarak açılan bir WPF iletisi kapanınca uygulamayı da kapatabilir.
        Window? gercekSahip = SahibiBul(sahip, uygulama!);
        if (gercekSahip is null)
        {
            return Yerel(sahip, metin, baslik, dugmeler, simge, varsayilan);
        }

        IletiPenceresi pencere;
        try
        {
            pencere = new IletiPenceresi(metin, baslik, dugmeler, simge, varsayilan)
            {
                Owner = gercekSahip
            };
        }
        catch
        {
            // Pencere oluşturulamazsa ileti kaybolmasın.
            return Yerel(sahip, metin, baslik, dugmeler, simge, varsayilan);
        }

        IletiPenceresi.SesCal(simge);
        pencere.ShowDialog();
        return pencere.Sonuc;
    }

    private static bool TemaliGosterilebilir(Application? uygulama)
    {
        return !YerelKutuKullan
               && uygulama is not null
               && uygulama.TryFindResource("PortalDiyalog") is Style;
    }

    private static Window? SahibiBul(Window? sahip, Application uygulama)
    {
        if (sahip is { IsLoaded: true, IsVisible: true })
        {
            return sahip;
        }

        // Yerel ileti kutusu gibi: sahip verilmemişse etkin pencereye bağlan.
        return uygulama.Windows
            .OfType<Window>()
            .FirstOrDefault(w => w.IsActive && w.IsVisible && w is not IletiPenceresi)
            ?? (uygulama.MainWindow is { IsLoaded: true, IsVisible: true } ana and not IletiPenceresi ? ana : null);
    }

    private static MessageBoxResult Yerel(Window? sahip, string metin, string baslik, MessageBoxButton dugmeler,
        MessageBoxImage simge, MessageBoxResult varsayilan)
    {
        return sahip is not null
            ? MessageBox.Show(sahip, metin, baslik, dugmeler, simge, varsayilan)
            : MessageBox.Show(metin, baslik, dugmeler, simge, varsayilan);
    }
}
