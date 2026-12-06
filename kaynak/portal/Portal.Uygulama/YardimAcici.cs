namespace Portal.Uygulama;

using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;

/// <summary>Sarnıç çevrimdışı HTML yardım sayfasını varsayılan tarayıcıda açar.</summary>
public static class YardimAcici
{
    public static Func<string, bool> Acici = hedef =>
    {
        Process.Start(new ProcessStartInfo(hedef) { UseShellExecute = true });
        return true;
    };

    internal static string? DosyaYolu;

    public static void Ac(Window? sahip, string bolum = "")
    {
        string yol = DosyaYolu ?? Path.Combine(AppContext.BaseDirectory, "yardim.html");
        if (!File.Exists(yol))
        {
            IletiGoster(
                sahip,
                "Yardım dosyası bulunamadı. Sarnıç'ı yeniden kurun ya da programı veren kişiye haber verin.",
                "Yardım",
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            var uriOlusturucu = new UriBuilder(new Uri(Path.GetFullPath(yol)));
            if (!string.IsNullOrWhiteSpace(bolum))
            {
                uriOlusturucu.Fragment = bolum.TrimStart('#');
            }

            string hedef = uriOlusturucu.Uri.AbsoluteUri;
            if (!Acici(hedef))
            {
                IletiGoster(
                    sahip,
                    "Yardım sayfası açılamadı. Bilgisayarınızda bir web tarayıcısı kurulu olduğunu denetleyin.",
                    "Yardım",
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            IletiGoster(
                sahip,
                "Yardım sayfası açılamadı. Bilgisayarınızda bir web tarayıcısı kurulu olduğunu denetleyin.\n\n" + ex.Message,
                "Yardım",
                MessageBoxImage.Error);
        }
    }

    private static void IletiGoster(Window? sahip, string metin, string baslik, MessageBoxImage simge)
    {
        if (sahip != null && new WindowInteropHelper(sahip).Handle != IntPtr.Zero)
        {
            MessageBox.Show(sahip, metin, baslik, MessageBoxButton.OK, simge);
        }
        else
        {
            MessageBox.Show(metin, baslik, MessageBoxButton.OK, simge);
        }
    }
}
