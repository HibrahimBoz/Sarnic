namespace Portal.Uygulama;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Portal.Cekirdek.Dizin;

// Dosya ve belge listelerinin sağ tık menüleri; ArtCraft ile düzenleme.
public partial class AramaPenceresi
{
    private void DosyaListesi_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep)
        {
            var item = ItemsControl.ContainerFromElement(DosyaListesi, dep) as ListViewItem;
            if (item != null)
            {
                item.IsSelected = true;
                item.Focus();
            }
        }
    }

    private void BelgeListesi_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep)
        {
            var item = ItemsControl.ContainerFromElement(BelgeListesi, dep) as ListViewItem;
            if (item != null)
            {
                item.IsSelected = true;
                item.Focus();
            }
        }
    }

    private void DosyaContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
        {
            return;
        }

        MenuItem? duzenleMenu = null;
        MenuItem? kopyaMenu = null;
        MenuItem? belgeMenu = null;

        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi)
            {
                if (string.Equals(mi.Name, "DosyaMenuDuzenle", StringComparison.Ordinal) ||
                    string.Equals(mi.Header?.ToString(), "Düzenle", StringComparison.OrdinalIgnoreCase))
                {
                    duzenleMenu = mi;
                }
                else if (string.Equals(mi.Name, "DosyaMenuDuzenlenebilirKopya", StringComparison.Ordinal) ||
                         mi.Header?.ToString()?.StartsWith("Düzenlenebilir", StringComparison.OrdinalIgnoreCase) == true)
                {
                    kopyaMenu = mi;
                }
                else if (string.Equals(mi.Header?.ToString(), "Belgede göster", StringComparison.OrdinalIgnoreCase))
                {
                    belgeMenu = mi;
                }
            }
        }

        if (DosyaListesi.SelectedItem is not DosyaGorunumu dg)
        {
            foreach (var item in menu.Items)
            {
                if (item is MenuItem mi)
                {
                    mi.IsEnabled = false;
                }
            }
            if (duzenleMenu != null)
            {
                duzenleMenu.Items.Clear();
                duzenleMenu.Header = "Düzenle";
                duzenleMenu.Tag = null;
            }
            if (kopyaMenu != null)
            {
                kopyaMenu.Header = "Düzenlenebilir kopyayı aç";
                kopyaMenu.Tag = null;
                kopyaMenu.Visibility = Visibility.Collapsed;
            }
            if (belgeMenu != null)
            {
                belgeMenu.Visibility = Visibility.Collapsed;
            }
            return;
        }

        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi)
            {
                mi.IsEnabled = true;
            }
        }

        if (belgeMenu != null)
        {
            belgeMenu.Visibility = string.Equals(dg.Durum, "tamam", StringComparison.OrdinalIgnoreCase)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        if (duzenleMenu != null)
        {
            duzenleMenu.Items.Clear();
            duzenleMenu.Header = "Düzenle";
            duzenleMenu.Tag = null;
            var apps = _artCraftKatalogu.UzantiIcin(dg.Uzanti);
            if (apps.Count > 0)
            {
                foreach (var app in apps)
                {
                    var item = new MenuItem { Header = $"{app.Ad} {app.Surum}" };
                    item.Click += (_, _) => ArtCraftIleAc(app, dg.Yol, dg.Ad);
                    duzenleMenu.Items.Add(item);
                }
            }
            else
            {
                duzenleMenu.Items.Add(new MenuItem { Header = "ArtCraft uygulaması bulunamadı", IsEnabled = false });
            }
        }

        if (kopyaMenu != null)
        {
            kopyaMenu.Tag = null;
            string? depo = Model.DizinKlasoru;
            string? duzenlenebilirYol = !string.IsNullOrWhiteSpace(dg.Sha) && !string.IsNullOrWhiteSpace(depo)
                ? BelgeYollari.Duzenlenebilir(depo, dg.Sha)
                : null;

            if (!string.IsNullOrWhiteSpace(duzenlenebilirYol))
            {
                string kopyaUzanti = Path.GetExtension(duzenlenebilirYol);
                var kopyaApps = _artCraftKatalogu.UzantiIcin(kopyaUzanti);
                var ilkApp = kopyaApps.FirstOrDefault();
                if (ilkApp != null)
                {
                    kopyaMenu.Header = $"Düzenlenebilir kopyayı aç ({ilkApp.Ad})";
                    kopyaMenu.Tag = (ilkApp, duzenlenebilirYol, dg.Ad);
                    kopyaMenu.Visibility = Visibility.Visible;
                }
                else
                {
                    kopyaMenu.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                kopyaMenu.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void BelgeContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        if (sender is not ContextMenu menu)
        {
            return;
        }

        MenuItem? duzenleMenu = null;
        MenuItem? kopyaMenu = null;

        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi)
            {
                if (string.Equals(mi.Name, "BelgeMenuDuzenle", StringComparison.Ordinal) ||
                    string.Equals(mi.Header?.ToString(), "Düzenle", StringComparison.OrdinalIgnoreCase))
                {
                    duzenleMenu = mi;
                }
                else if (string.Equals(mi.Name, "BelgeMenuDuzenlenebilirKopya", StringComparison.Ordinal) ||
                         mi.Header?.ToString()?.StartsWith("Düzenlenebilir", StringComparison.OrdinalIgnoreCase) == true)
                {
                    kopyaMenu = mi;
                }
            }
        }

        if (BelgeListesi.SelectedItem is not BelgeSonucGorunumu bg)
        {
            foreach (var item in menu.Items)
            {
                if (item is MenuItem mi)
                {
                    mi.IsEnabled = false;
                }
            }
            if (duzenleMenu != null)
            {
                duzenleMenu.Items.Clear();
                duzenleMenu.Header = "Düzenle";
                duzenleMenu.Tag = null;
            }
            if (kopyaMenu != null)
            {
                kopyaMenu.Header = "Düzenlenebilir kopyayı aç";
                kopyaMenu.Tag = null;
                kopyaMenu.Visibility = Visibility.Collapsed;
            }
            return;
        }

        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi)
            {
                mi.IsEnabled = true;
            }
        }

        if (duzenleMenu != null)
        {
            duzenleMenu.Items.Clear();
            duzenleMenu.Header = "Düzenle";
            duzenleMenu.Tag = null;
            string uzanti = Path.GetExtension(bg.Yol);
            var apps = _artCraftKatalogu.UzantiIcin(uzanti);
            if (apps.Count > 0)
            {
                foreach (var app in apps)
                {
                    var item = new MenuItem { Header = $"{app.Ad} {app.Surum}" };
                    item.Click += (_, _) => ArtCraftIleAc(app, bg.Yol, bg.Ad);
                    duzenleMenu.Items.Add(item);
                }
            }
            else
            {
                duzenleMenu.Items.Add(new MenuItem { Header = "ArtCraft uygulaması bulunamadı", IsEnabled = false });
            }
        }

        if (kopyaMenu != null)
        {
            kopyaMenu.Tag = null;
            string? depo = Model.DizinKlasoru;
            string? duzenlenebilirYol = !string.IsNullOrWhiteSpace(bg.Sha) && !string.IsNullOrWhiteSpace(depo)
                ? BelgeYollari.Duzenlenebilir(depo, bg.Sha)
                : null;

            if (!string.IsNullOrWhiteSpace(duzenlenebilirYol))
            {
                string kopyaUzanti = Path.GetExtension(duzenlenebilirYol);
                var kopyaApps = _artCraftKatalogu.UzantiIcin(kopyaUzanti);
                var ilkApp = kopyaApps.FirstOrDefault();
                if (ilkApp != null)
                {
                    kopyaMenu.Header = $"Düzenlenebilir kopyayı aç ({ilkApp.Ad})";
                    kopyaMenu.Tag = (ilkApp, duzenlenebilirYol, bg.Ad);
                    kopyaMenu.Visibility = Visibility.Visible;
                }
                else
                {
                    kopyaMenu.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                kopyaMenu.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void DosyaMenuAc_Click(object sender, RoutedEventArgs e)
    {
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg)
        {
            DosyaAc(dg.Yol);
        }
    }

    private void DosyaMenuKlasor_Click(object sender, RoutedEventArgs e)
    {
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg)
        {
            KlasordeGoster(dg.Yol);
        }
    }

    private void DosyaMenuKopyala_Click(object sender, RoutedEventArgs e)
    {
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg)
        {
            try
            {
                Clipboard.SetText(dg.Yol);
            }
            catch
            {
                // Pano hatasını yut
            }
        }
    }

    private void DosyaMenuBelge_Click(object sender, RoutedEventArgs e)
    {
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg && Model.Dizin is { } dizin)
        {
            try
            {
                var ayrismis = DosyaSorgusu.Ayristir(Model.SonSorgu);
                string belgeSorgusu = ayrismis.Icerik ?? ayrismis.DuzMetin;
                var pencere = new BelgePenceresi(dizin, dg.Id, 1, belgeSorgusu, _artCraftKatalogu)
                {
                    Owner = this
                };
                pencere.Show();
            }
            catch (Exception ex)
            {
                Ileti.Goster(this, "Belge açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void DosyaMenuDuzenlenebilirKopya_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is ValueTuple<ArtCraftUygulamasi, string, string> bilgi)
        {
            DuzenlenebilirKopyayiAc(bilgi.Item1, bilgi.Item2, bilgi.Item3);
        }
    }

    private void BelgeMenuAc_Click(object sender, RoutedEventArgs e)
    {
        if (BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
        {
            BelgeyiAc(bg);
        }
    }

    private void BelgeMenuAsliniAc_Click(object sender, RoutedEventArgs e)
    {
        if (BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
        {
            DosyaAc(bg.Yol);
        }
    }

    private void BelgeMenuKlasor_Click(object sender, RoutedEventArgs e)
    {
        if (BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
        {
            KlasordeGoster(bg.Yol);
        }
    }

    private void BelgeMenuKopyala_Click(object sender, RoutedEventArgs e)
    {
        if (BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
        {
            try
            {
                Clipboard.SetText(bg.Yol);
            }
            catch
            {
                // Pano hatasını yut
            }
        }
    }

    private void BelgeMenuDuzenlenebilirKopya_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is ValueTuple<ArtCraftUygulamasi, string, string> bilgi)
        {
            DuzenlenebilirKopyayiAc(bilgi.Item1, bilgi.Item2, bilgi.Item3);
        }
    }

    private void ArtCraftIleAc(ArtCraftUygulamasi app, string dosyaYolu, string ozgunAd)
    {
        if (!File.Exists(dosyaYolu))
        {
            Ileti.Goster(this, "Dosya bulunamadı:\n" + dosyaYolu, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var sonuc = Ileti.Goster(
            this,
            "Arşivdeki özgün dosyayı açıyorsunuz. Kaydederseniz arşivdeki dosya değişir.\n\nEvet: kopyada düzenle (önerilen)\nHayır: özgün dosyayı düzenle\nVazgeç: işlemi iptal et",
            "Özgün dosya düzenlenecek",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Yes);

        if (sonuc == MessageBoxResult.Cancel)
        {
            return;
        }

        string acilacakYol = dosyaYolu;
        if (sonuc == MessageBoxResult.Yes)
        {
            try
            {
                acilacakYol = ArtCraftKatalogu.DuzenlenebilirKopyaHazirla(dosyaYolu, ozgunAd);
            }
            catch (Exception ex)
            {
                Ileti.Goster(this, "Kopya hazırlanamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }

        try
        {
            Process.Start(ArtCraftKatalogu.AcmaBilgisi(app, acilacakYol));
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Uygulama başlatılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DuzenlenebilirKopyayiAc(ArtCraftUygulamasi app, string duzenlenebilirYol, string ozgunAd)
    {
        if (!File.Exists(duzenlenebilirYol))
        {
            Ileti.Goster(this, "Düzenlenebilir kopya dosyası bulunamadı:\n" + duzenlenebilirYol, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string kopya;
        try
        {
            kopya = ArtCraftKatalogu.DuzenlenebilirKopyaHazirla(duzenlenebilirYol, ozgunAd);
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Kopya hazırlanamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        try
        {
            Process.Start(ArtCraftKatalogu.AcmaBilgisi(app, kopya));
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Uygulama başlatılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
