namespace Portal.Uygulama;

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

// Tümü sekmesindeki kısa listeler ile sağdaki önizleme bölmesi: seçim, klavye gezinmesi ve bölme genişliği.
public partial class AramaPenceresi
{
    private bool _tumuSecimTemizleniyor;
    private double _onizlemeGenisligi = 340;

    private void TumuDosyalarDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AnaSekmeler.SelectedItem = TabDosyalar;
    }

    private void TumuBelgelerDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AnaSekmeler.SelectedItem = TabBelgeler;
    }

    private void TumuVideolarDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AnaSekmeler.SelectedItem = TabVideolar;
    }

    private bool TumuOgeTiklaAcilmaliMi(MouseButtonEventArgs e)
    {
        bool onizlemeGorunur = Onizleme.Visibility == Visibility.Visible;
        return onizlemeGorunur ? e.ClickCount == 2 : e.ClickCount == 1;
    }

    private void TumuDosyaOgesi_Click(object sender, MouseButtonEventArgs e)
    {
        if (TumuOgeTiklaAcilmaliMi(e) && sender is FrameworkElement fe && fe.DataContext is DosyaGorunumu dg)
        {
            e.Handled = true;
            DosyaAc(dg.Yol);
        }
    }

    private void TumuBelgeOgesi_Click(object sender, MouseButtonEventArgs e)
    {
        if (TumuOgeTiklaAcilmaliMi(e) && sender is FrameworkElement fe && fe.DataContext is BelgeSonucGorunumu bg)
        {
            e.Handled = true;
            BelgeyiAc(bg);
        }
    }

    private void TumuVideoOgesi_Click(object sender, MouseButtonEventArgs e)
    {
        if (TumuOgeTiklaAcilmaliMi(e) && sender is FrameworkElement fe && fe.DataContext is SonucGorunumu sg)
        {
            e.Handled = true;
            SonucuAc(sg);
        }
    }

    private ListBox[] TumuOnizlemeGruplari() => [TumuDosyalarListesi, TumuBelgelerListesi, TumuVideolarListesi];

    private bool TumuIlkDoluGrupVarMi() => TumuOnizlemeGruplari().Any(g => g.Items.Count > 0);

    private bool SonucOgesiniAc(object? oge)
    {
        switch (oge)
        {
            case DosyaGorunumu dg:
                DosyaAc(dg.Yol);
                return true;
            case BelgeSonucGorunumu bg:
                BelgeyiAc(bg);
                return true;
            case SonucGorunumu sg:
                SonucuAc(sg);
                return true;
            default:
                return false;
        }
    }

    private bool TumuSeciliOgeAc()
    {
        foreach (var grup in TumuOnizlemeGruplari())
        {
            if (grup.SelectedItem != null && SonucOgesiniAc(grup.SelectedItem))
            {
                return true;
            }
        }
        return false;
    }

    private void TumuSatirSecVeOdakla(ListBox liste, int index)
    {
        if (index < 0 || index >= liste.Items.Count) return;

        liste.SelectedIndex = index;
        liste.UpdateLayout();
        if (liste.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem item)
        {
            item.BringIntoView();
            item.Focus();
        }
        else
        {
            liste.Focus();
        }
    }

    private void TumuOnizlemeListesi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_tumuSecimTemizleniyor || sender is not ListBox secilenListe)
        {
            return;
        }

        if (secilenListe.SelectedItem == null)
        {
            if (ReferenceEquals(AnaSekmeler.SelectedItem, TabTumu) && TumuSeciliOge() == null)
            {
                Onizleme.Temizle();
            }
            return;
        }

        _tumuSecimTemizleniyor = true;
        try
        {
            foreach (var liste in TumuOnizlemeGruplari())
            {
                if (!ReferenceEquals(liste, secilenListe))
                {
                    liste.SelectedIndex = -1;
                }
            }
        }
        finally
        {
            _tumuSecimTemizleniyor = false;
        }

        if (ReferenceEquals(AnaSekmeler.SelectedItem, TabTumu))
        {
            OnizlemeGuncelle(secilenListe.SelectedItem);
        }
    }

    private object? TumuSeciliOge() =>
        TumuOnizlemeGruplari().Select(g => g.SelectedItem).FirstOrDefault(o => o != null);

    private void TumuOnizlemeListesi_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not ListBox liste) return;

        var gruplar = TumuOnizlemeGruplari();
        int grupIdx = Array.IndexOf(gruplar, liste);
        if (grupIdx < 0) return;

        if (e.Key == Key.Enter)
        {
            if (e.IsRepeat)
            {
                e.Handled = true;
                return;
            }

            if (SonucOgesiniAc(liste.SelectedItem))
            {
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Down)
        {
            int seciliIdx = liste.SelectedIndex;
            if (seciliIdx < 0 && liste.Items.Count > 0)
            {
                TumuSatirSecVeOdakla(liste, 0);
            }
            else if (seciliIdx >= 0 && seciliIdx + 1 < liste.Items.Count)
            {
                TumuSatirSecVeOdakla(liste, seciliIdx + 1);
            }
            else
            {
                var sonraki = gruplar.Skip(grupIdx + 1).FirstOrDefault(g => g.Items.Count > 0);
                if (sonraki != null)
                {
                    TumuSatirSecVeOdakla(sonraki, 0);
                }
            }
            e.Handled = true;
        }
        else if (e.Key == Key.Up)
        {
            int seciliIdx = liste.SelectedIndex;
            if (seciliIdx > 0)
            {
                TumuSatirSecVeOdakla(liste, seciliIdx - 1);
            }
            else
            {
                var onceki = gruplar.Take(grupIdx).LastOrDefault(g => g.Items.Count > 0);
                if (onceki != null)
                {
                    TumuSatirSecVeOdakla(onceki, onceki.Items.Count - 1);
                }
                else
                {
                    AramaKutusu.Focus();
                }
            }
            e.Handled = true;
        }
    }

    private void OnizlemeGorunurlugunuGuncelle()
    {
        bool sonucVar = Model.Dosyalar.Count + Model.Belgeler.Count + Model.Videolar.Count > 0;
        bool videolarSecili = ReferenceEquals(AnaSekmeler.SelectedItem, TabVideolar);
        double pencereGenisligi = ActualWidth > 0 ? ActualWidth : Width;
        bool goster = sonucVar && !videolarSecili && pencereGenisligi >= 980;

        if (goster)
        {
            OnizlemeBolucuKolonu.Width = new GridLength(6);
            OnizlemeBolucu.Visibility = Visibility.Visible;
            Onizleme.Visibility = Visibility.Visible;
            OnizlemeKolonu.MinWidth = 260;
            if (OnizlemeKolonu.Width.Value <= 0)
            {
                OnizlemeKolonu.Width = new GridLength(_onizlemeGenisligi);
            }
        }
        else
        {
            if (Onizleme.Visibility == Visibility.Visible)
            {
                double mevcut = OnizlemeKolonu.Width.IsAbsolute
                    ? OnizlemeKolonu.Width.Value
                    : OnizlemeKolonu.ActualWidth;
                if (mevcut >= 260)
                {
                    _onizlemeGenisligi = mevcut;
                }
            }

            OnizlemeKolonu.MinWidth = 0;
            OnizlemeKolonu.Width = new GridLength(0);
            OnizlemeBolucuKolonu.Width = new GridLength(0);
            OnizlemeBolucu.Visibility = Visibility.Collapsed;
            Onizleme.Visibility = Visibility.Collapsed;
        }
    }

    private void OnizlemeBolucu_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (Onizleme.Visibility != Visibility.Visible)
        {
            return;
        }

        double yeni = OnizlemeKolonu.Width.IsAbsolute
            ? OnizlemeKolonu.Width.Value
            : OnizlemeKolonu.ActualWidth;
        if (yeni >= 260)
        {
            _onizlemeGenisligi = yeni;
        }
    }

    private void OnizlemeGuncelle(object? oge)
    {
        switch (oge)
        {
            case DosyaGorunumu dg:
                Onizleme.DosyaGoster(Model.Dizin, dg);
                break;
            case BelgeSonucGorunumu bg:
                if (Model.Dizin is { } dizin)
                {
                    Onizleme.BelgeGoster(dizin, bg);
                }
                else
                {
                    Onizleme.Temizle();
                }
                break;
            case SonucGorunumu sg:
                Onizleme.VideoGoster(sg);
                break;
            default:
                Onizleme.Temizle();
                break;
        }
    }

    private void AnaSekmeler_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, AnaSekmeler))
        {
            return;
        }

        OnizlemeGorunurlugunuGuncelle();

        if (ReferenceEquals(AnaSekmeler.SelectedItem, TabTumu))
        {
            OnizlemeGuncelle(TumuSeciliOge());
        }
        else if (ReferenceEquals(AnaSekmeler.SelectedItem, TabDosyalar))
        {
            OnizlemeGuncelle(DosyaListesi.SelectedItem);
        }
        else if (ReferenceEquals(AnaSekmeler.SelectedItem, TabBelgeler))
        {
            OnizlemeGuncelle(BelgeListesi.SelectedItem);
        }
        else
        {
            Onizleme.Temizle();
        }
    }

    private void DosyaListesi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReferenceEquals(AnaSekmeler.SelectedItem, TabDosyalar))
        {
            OnizlemeGuncelle(DosyaListesi.SelectedItem);
        }
    }

    private void BelgeListesi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReferenceEquals(AnaSekmeler.SelectedItem, TabBelgeler))
        {
            OnizlemeGuncelle(BelgeListesi.SelectedItem);
        }
    }

    private void Onizleme_AcIstendi(object? sender, EventArgs e)
    {
        SonucOgesiniAc(Onizleme.Oge);
    }

    private void Onizleme_KlasorIstendi(object? sender, EventArgs e)
    {
        string? yol = Onizleme.Oge switch
        {
            DosyaGorunumu dg => dg.Yol,
            BelgeSonucGorunumu bg => bg.Yol,
            _ => null
        };
        KlasordeGoster(yol);
    }
}
