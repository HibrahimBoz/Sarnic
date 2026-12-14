using System.Media;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Portal.Cekirdek;

namespace Portal.Uygulama;

/// <summary>
/// Uygulama temasını kullanan ileti kutusu. Doğrudan değil, <see cref="Ileti"/> üzerinden açılır.
/// </summary>
public partial class IletiPenceresi : Window
{
    private readonly MessageBoxButton _dugmeler;
    private readonly string _baslik;
    private readonly string _metin;

    /// <summary>Kullanıcının seçtiği yanıt; pencere başka yoldan kapanırsa güvenli varsayılan.</summary>
    public MessageBoxResult Sonuc { get; private set; }

    internal IletiPenceresi(string metin, string baslik, MessageBoxButton dugmeler,
        MessageBoxImage simge, MessageBoxResult varsayilan)
    {
        InitializeComponent();
        _dugmeler = dugmeler;
        _baslik = baslik;
        _metin = metin;

        Title = string.IsNullOrWhiteSpace(baslik) ? UrunAdi.Etkin : baslik;
        IletiMetni.Text = metin;
        AutomationProperties.SetName(IletiMetni, metin);
        Sonuc = KapatmaSonucu(dugmeler);

        SimgeyiAyarla(simge);
        DugmeleriOlustur(dugmeler, varsayilan);
    }

    /// <summary>
    /// Başlık çubuğundan veya Esc ile kapatılınca dönen yanıt.
    /// Evet/Hayır sorusunda kapatmak "Hayır" sayılır; böylece kapatmak hiçbir işi başlatmaz.
    /// </summary>
    private static MessageBoxResult KapatmaSonucu(MessageBoxButton dugmeler) => dugmeler switch
    {
        MessageBoxButton.YesNo => MessageBoxResult.No,
        MessageBoxButton.YesNoCancel => MessageBoxResult.Cancel,
        MessageBoxButton.OKCancel => MessageBoxResult.Cancel,
        _ => MessageBoxResult.OK
    };

    private void SimgeyiAyarla(MessageBoxImage simge)
    {
        (string? glif, string? firca) = simge switch
        {
            MessageBoxImage.Error => ("\uE783", "HataFircasi"),
            MessageBoxImage.Warning => ("\uE7BA", "UyariFircasi"),
            MessageBoxImage.Question => ("\uE9CE", "VurguFircasi"),
            MessageBoxImage.Information => ("\uE946", "VurguFircasi"),
            _ => (null, null)
        };

        if (glif is null || firca is null)
        {
            return;
        }

        SimgeMetni.Text = glif;
        SimgeMetni.SetResourceReference(TextBlock.ForegroundProperty, firca);
        SimgeMetni.Visibility = Visibility.Visible;
    }

    private void DugmeleriOlustur(MessageBoxButton dugmeler, MessageBoxResult varsayilan)
    {
        var liste = dugmeler switch
        {
            MessageBoxButton.YesNo => new[] { (MessageBoxResult.Yes, "Evet"), (MessageBoxResult.No, "Hayır") },
            MessageBoxButton.YesNoCancel => new[] { (MessageBoxResult.Yes, "Evet"), (MessageBoxResult.No, "Hayır"), (MessageBoxResult.Cancel, "Vazgeç") },
            MessageBoxButton.OKCancel => new[] { (MessageBoxResult.OK, "Tamam"), (MessageBoxResult.Cancel, "İptal") },
            _ => new[] { (MessageBoxResult.OK, "Tamam") }
        };

        // Varsayılan verilmemişse ilk düğme (Evet/Tamam) varsayılandır; yerel ileti kutusuyla aynı davranış.
        if (varsayilan == MessageBoxResult.None || liste.All(d => d.Item1 != varsayilan))
        {
            varsayilan = liste[0].Item1;
        }

        Button? odak = null;
        foreach (var (sonuc, etiket) in liste)
        {
            var dugme = new Button
            {
                Content = etiket,
                MinWidth = 88,
                Padding = new Thickness(16, 6, 16, 6),
                Margin = new Thickness(8, 0, 0, 0),
                IsDefault = sonuc == varsayilan,
                IsCancel = sonuc == KapatmaSonucu(dugmeler) && liste.Length > 1
            };

            // Olumlu yanıt birincil renkte gösterilir.
            if (sonuc is MessageBoxResult.Yes or MessageBoxResult.OK)
            {
                dugme.SetResourceReference(StyleProperty, "BirincilDugme");
            }

            var secilen = sonuc;
            dugme.Click += (_, _) =>
            {
                Sonuc = secilen;
                Close();
            };

            DugmePaneli.Children.Add(dugme);
            if (sonuc == varsayilan)
            {
                odak = dugme;
            }
        }

        Loaded += (_, _) => odak?.Focus();
    }

    private void Pencere_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            // Yalnızca Tamam düğmesi varken Esc de kapatsın; diğerlerinde IsCancel düğmesi çalışır.
            if (_dugmeler == MessageBoxButton.OK)
            {
                Close();
                e.Handled = true;
            }

            return;
        }

        if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control)
        {
            try
            {
                Clipboard.SetText($"{_baslik}\r\n\r\n{_metin}");
            }
            catch
            {
                // Pano başka bir uygulamada kilitliyse kopyalamayı atla.
            }

            e.Handled = true;
        }
    }

    /// <summary>İleti türüne uygun Windows sesini çalar.</summary>
    internal static void SesCal(MessageBoxImage simge)
    {
        try
        {
            switch (simge)
            {
                case MessageBoxImage.Error:
                    SystemSounds.Hand.Play();
                    break;
                case MessageBoxImage.Warning:
                    SystemSounds.Exclamation.Play();
                    break;
                case MessageBoxImage.Question:
                    SystemSounds.Question.Play();
                    break;
                case MessageBoxImage.Information:
                    SystemSounds.Asterisk.Play();
                    break;
            }
        }
        catch
        {
            // Ses çalınamazsa sessiz devam et.
        }
    }
}
