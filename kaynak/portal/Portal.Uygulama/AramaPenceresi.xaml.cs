namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Sarnıç Arama penceresi: Video, dosya ve belge aramalarını birleşik sunar.
/// Arama ve indeksleme akışı <see cref="AramaGorunumModeli"/> içindedir; burada klavye, odak ve pencereler kalır.
/// </summary>
public partial class AramaPenceresi : Window
{
    internal static Action<ProcessStartInfo> SurecBaslat = psi => Process.Start(psi);

    private readonly ArtCraftKatalogu _artCraftKatalogu = new();
    private bool _kapatmaOnayiSuruyor;

    internal AramaGorunumModeli Model { get; }

    /// <summary>
    /// Geçerli kök klasör yolu.
    /// </summary>
    public string KokKlasor => Model.KokKlasor;

    public AramaPenceresi()
        : this(Directory.GetCurrentDirectory())
    {
    }

    public AramaPenceresi(string kokKlasor)
    {
        // XAML yüklenirken tetiklenen sekme olayları modeli okur; bu yüzden önce model kurulur.
        Model = new AramaGorunumModeli(string.IsNullOrWhiteSpace(kokKlasor) ? Directory.GetCurrentDirectory() : kokKlasor);
        InitializeComponent();
        Title = $"{UrunAdi.Etkin} — Arama";
        Model.SonuclarDegisti += (_, _) =>
        {
            Onizleme.Temizle();
            OnizlemeGorunurlugunuGuncelle();
        };
        DataContext = Model;

        DersListesi.ItemsSource = Model.Dersler;
        SonucListesi.ItemsSource = Model.Videolar;
        DosyaListesi.ItemsSource = Model.Dosyalar;

        var belgelerGorunumu = (ListCollectionView)CollectionViewSource.GetDefaultView(Model.Belgeler);
        belgelerGorunumu.GroupDescriptions.Add(new PropertyGroupDescription(nameof(BelgeSonucGorunumu.DosyaId)));
        BelgeListesi.ItemsSource = belgelerGorunumu;

        TumuDosyalarListesi.ItemsSource = Model.TumuDosyalar;
        TumuBelgelerListesi.ItemsSource = Model.TumuBelgeler;
        TumuVideolarListesi.ItemsSource = Model.TumuVideolar;

        DurumKullanici.Text = $"Kullanıcı: {Kimlik.Varsayilan.KullaniciAdi()}";
        SurumNotuHazirla();
        TemaDugmesiniGuncelle();
        Temalar.TemaYoneticisi.Degisti += TemaYoneticisi_Degisti;
        OnizlemeGorunurlugunuGuncelle();
        ArtCraftKatalogunuIsit();
    }

    /// <summary>Düzenleme programlarını arka planda bulur; ilk sağ tık menüsü beklemez.</summary>
    private void ArtCraftKatalogunuIsit() => _ = Task.Run(() => _ = _artCraftKatalogu.Uygulamalar);

    private async void Pencere_Loaded(object sender, RoutedEventArgs e)
    {
        // Pencere açılır açılmaz yazmaya başlanabilsin.
        AramaKutusu.Focus();
        OnizlemeGorunurlugunuGuncelle();
        GuncellemeDongusunuBaslat();
        await Model.IndeksleAsync();
    }

    private void Pencere_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        OnizlemeGorunurlugunuGuncelle();
    }

    private async void IndekslemeDugmesi_Click(object sender, RoutedEventArgs e)
    {
        // Düğme birazdan pasifleşecek ya da gizlenecek; odak kaybolmasın, yazmaya devam edilebilsin.
        AramaKutusu.Focus();

        await Model.IndekslemeyiDurdurVeyaSurdurAsync();
    }

    private void YonetimButonu_Click(object sender, RoutedEventArgs e)
    {
        new YonetimPenceresi(Model.DizinKlasoru) { Owner = this }.Show();
    }

    private void YardimButonu_Click(object sender, RoutedEventArgs e)
    {
        YardimAcici.Ac(this);
    }

    private void Pencere_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!e.IsRepeat && e.Key == Key.F1)
        {
            YardimAcici.Ac(this);
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.F:
                case Key.L:
                    AramaKutusunaOdaklan();
                    e.Handled = true;
                    return;
                case Key.OemComma:
                    AyarlariAc();
                    e.Handled = true;
                    return;
            }

            TabItem? sekme = e.Key switch
            {
                Key.D1 or Key.NumPad1 => TabTumu,
                Key.D2 or Key.NumPad2 => TabDosyalar,
                Key.D3 or Key.NumPad3 => TabBelgeler,
                Key.D4 or Key.NumPad4 => TabVideolar,
                _ => null
            };
            if (sekme != null)
            {
                AnaSekmeler.SelectedItem = sekme;
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (AramaKutusu.IsKeyboardFocusWithin)
            {
                if (!string.IsNullOrEmpty(AramaKutusu.Text))
                {
                    AramaKutusu.Clear();
                    e.Handled = true;
                }
            }
            else if (AnaSekmeler.IsKeyboardFocusWithin)
            {
                // Sonuç listesinden tek tuşla aramaya dönülür.
                AramaKutusunaOdaklan();
                e.Handled = true;
            }
        }
    }

    private void AraGezinmeDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AramaKutusunaOdaklan();
    }

    private void AramaKutusunaOdaklan()
    {
        AramaKutusu.Focus();
        AramaKutusu.SelectAll();
    }

    private void AramaTemizleDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AramaKutusu.Clear();
        AramaKutusu.Focus();
    }

    private void TemaDugmesi_Click(object sender, RoutedEventArgs e)
    {
        Temalar.TemaYoneticisi.DegistirVeKaydet();
    }

    private void TemaYoneticisi_Degisti(object? sender, EventArgs e)
    {
        TemaDugmesiniGuncelle();
    }

    /// <summary>
    /// Tema düğmesi, tıklanınca geçilecek temayı gösterir: koyu temada güneş, açık temada ay.
    /// </summary>
    private void TemaDugmesiniGuncelle()
    {
        bool acik = Temalar.TemaYoneticisi.AcikMi;
        TemaDugmesi.Content = acik ? "\uE708" : "\uE706";
        TemaDugmesi.ToolTip = acik ? "Koyu temaya geç" : "Açık temaya geç";
    }

    private async void KokDegistirButonu_Click(object sender, RoutedEventArgs e)
    {
        await KokSecVeDegistirAsync(this);
    }

    /// <summary>
    /// Klasör seçtirir ve kökü değiştirir. Kök değiştiyse yeni yolu, vazgeçildiyse ya da
    /// kök değiştirilemediyse null döner.
    /// </summary>
    private async Task<string?> KokSecVeDegistirAsync(Window sahip)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Ders videoları kök klasörünü seçin",
            Multiselect = false,
            InitialDirectory = Directory.Exists(KokKlasor) ? KokKlasor : string.Empty
        };

        if (dialog.ShowDialog(sahip) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            return null;
        }

        await KokDegistirAsync(dialog.FolderName);
        // KokDegistirAsync yalnız başarılı olunca kökü günceller.
        return string.Equals(KokKlasor, dialog.FolderName, StringComparison.Ordinal) ? KokKlasor : null;
    }

    private void AyarlarDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AyarlariAc();
    }

    private void AyarlariAc()
    {
        var pencere = new AyarlarPenceresi(
            KokKlasor,
            () => Model.DizinKlasoru,
            () => KokSecVeDegistirAsync(OwnedWindows.OfType<AyarlarPenceresi>().FirstOrDefault() ?? (Window)this),
            dizinDegisti: Model.DizinKlasorunuYenile)
        {
            Owner = this
        };
        pencere.ShowDialog();
    }

    /// <summary>
    /// Kök klasörü günceller, ayarı kaydeder ve arama indeksini yeniden oluşturur.
    /// </summary>
    public async Task KokDegistirAsync(string yeniKok)
    {
        if (string.IsNullOrWhiteSpace(yeniKok) || !KokYapilandirma.KokErisilebilirMi(yeniKok))
        {
            Ileti.Goster(
                this,
                $"Kök klasöre erişilemiyor: {yeniKok}",
                "Kök Klasör Hatası",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
            return;
        }

        try
        {
            KokYapilandirma.Kaydet(yeniKok);
        }
        catch (Exception ex)
        {
            Ileti.Goster(
                this,
                $"Ayar kaydedilemedi:\n{ex.Message}",
                "Hata",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
            return;
        }

        ArtCraftKatalogunuIsit();
        await Model.KokDegistirAsync(yeniKok);
    }

    private async void DosyaSutunBaslik_Click(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader header || header.Column == null)
            return;

        string? baslik = header.Column.Header?.ToString();
        if (string.IsNullOrWhiteSpace(baslik)) return;

        SiralamaAlani yeniAlan = baslik switch
        {
            "Ad" => SiralamaAlani.Ad,
            "Klasör" => SiralamaAlani.Yol,
            "Boyut" => SiralamaAlani.Boyut,
            "Değişme" => SiralamaAlani.Tarih,
            _ => SiralamaAlani.Ilgi
        };

        await Model.DosyalariSiralaAsync(yeniAlan);
    }

    private void DosyaListesi_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg)
        {
            DosyaAc(dg.Yol);
        }
    }

    private void DosyaListesi_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DosyaListesi.SelectedItem is DosyaGorunumu dg)
        {
            DosyaAc(dg.Yol);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && DosyaListesi.SelectedIndex <= 0)
        {
            AramaKutusu.Focus();
            e.Handled = true;
        }
    }

    private void BelgeListesi_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.OriginalSource is DependencyObject dep &&
            ItemsControl.ContainerFromElement(BelgeListesi, dep) is ListViewItem item &&
            item.DataContext is BelgeSonucGorunumu bg)
        {
            BelgeyiAc(bg);
        }
    }

    private void BelgeListesi_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
        {
            BelgeyiAc(bg);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && BelgeListesi.SelectedIndex <= 0)
        {
            AramaKutusu.Focus();
            e.Handled = true;
        }
    }

    private async void AramaKutusu_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            e.Handled = IlkSonucaOdaklan();
        }
        else if (e.Key == Key.Enter)
        {
            if (e.IsRepeat)
            {
                e.Handled = true;
            }
            else if (Model.SonuclarGuncel)
            {
                Model.BeklemeyiKes();
                e.Handled = SeciliYaDaIlkSonucuAc();
            }
            else
            {
                e.Handled = true;
                await Model.EnterIleAraAsync(IlkSonucuAc);
            }
        }
    }

    /// <summary>
    /// Etkin sekmedeki listeye geçer; seçim yoksa ilk satırı seçer. Liste boşsa false döner.
    /// </summary>
    private bool IlkSonucaOdaklan()
    {
        if (AnaSekmeler.SelectedItem == TabTumu)
        {
            var ilkGrup = TumuOnizlemeGruplari().FirstOrDefault(g => g.Items.Count > 0);
            if (ilkGrup == null)
            {
                return false;
            }

            TumuSatirSecVeOdakla(ilkGrup, 0);
            return true;
        }

        ListView? liste = EtkinSonucListesi();
        if (liste == null || liste.Items.Count == 0)
        {
            return false;
        }

        if (liste.SelectedIndex < 0)
        {
            liste.SelectedIndex = 0;
        }
        liste.Focus();
        if (liste == SonucListesi)
        {
            (liste.ItemContainerGenerator.ContainerFromIndex(liste.SelectedIndex) as ListViewItem)?.Focus();
        }
        return true;
    }

    /// <summary>
    /// Etkin sekmede seçili sonucu, seçim yoksa ilk sonucu açar. Arama yarım kaldıysa ilk sonucu
    /// kendiliğinden açmaz, durumu bildirir. Yapacak bir şey yoksa false döner.
    /// </summary>
    private bool SeciliYaDaIlkSonucuAc()
    {
        bool tumuSekmesi = AnaSekmeler.SelectedItem == TabTumu;
        if (tumuSekmesi ? TumuSeciliOgeAc() : SonucOgesiniAc(EtkinSonucListesi()?.SelectedItem))
        {
            return true;
        }

        if (Model.HataVar)
        {
            Model.KismiHatayiGoster();
            return true;
        }

        if (tumuSekmesi ? !TumuIlkDoluGrupVarMi() : EtkinSonucListesi() is not { Items.Count: > 0 })
        {
            return false;
        }

        IlkSonucuAc();
        return true;
    }

    /// <summary>Etkin sekmenin tam sonuç listesi; Tümü sekmesinde null.</summary>
    private ListView? EtkinSonucListesi() => AnaSekmeler.SelectedItem switch
    {
        var sekme when sekme == TabDosyalar => DosyaListesi,
        var sekme when sekme == TabBelgeler => BelgeListesi,
        var sekme when sekme == TabVideolar => SonucListesi,
        _ => null
    };

    private void SonucListesi_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SeciliSonucuAc();
            e.Handled = true;
        }
        else if (e.Key == Key.Up && SonucListesi.SelectedIndex <= 0)
        {
            AramaKutusu.Focus();
            e.Handled = true;
        }
    }

    private void SonucListesi_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        SeciliSonucuAc();
    }

    private void DersListesi_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SeciliDersiAc();
            e.Handled = true;
        }
    }

    private void DersListesi_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        SeciliDersiAc();
    }

    private static bool OynaticiTaslakVarMi(Window pencere) => pencere switch
    {
        OynaticiPenceresi tekli => tekli.TaslakVarMi,
        CokAciliOynaticiPenceresi cokAcili => cokAcili.TaslakVarMi,
        _ => false
    };

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_kapatmaOnayiSuruyor)
        {
            e.Cancel = true;
            return;
        }

        _kapatmaOnayiSuruyor = true;
        try
        {
            var acikOynaticilar = OwnedWindows.OfType<Window>()
                .Concat(Application.Current?.Windows.OfType<Window>() ?? [])
                .Where(w => w is OynaticiPenceresi or CokAciliOynaticiPenceresi)
                .Distinct()
                .OrderByDescending(OynaticiTaslakVarMi)
                .ToList();

            if (!PencereleriKapat(acikOynaticilar))
            {
                e.Cancel = true;
                GuncellemeNiyetiniTemizle();
                return;
            }

            if (GuncellemeBekliyorMu)
            {
                var digerPencereler = OwnedWindows.OfType<Window>()
                    .Concat(Application.Current?.Windows.OfType<Window>() ?? [])
                    .Where(w => !ReferenceEquals(w, this))
                    .Distinct()
                    .ToList();

                if (!PencereleriKapat(digerPencereler))
                {
                    e.Cancel = true;
                    GuncellemeNiyetiniTemizle();
                    return;
                }
            }
        }
        finally
        {
            _kapatmaOnayiSuruyor = false;
        }

        base.OnClosing(e);
        if (e.Cancel)
        {
            GuncellemeNiyetiniTemizle();
        }
    }

    private static bool PencereleriKapat(IEnumerable<Window> pencereler)
    {
        foreach (var pencere in pencereler)
        {
            if (!PencereAcikMi(pencere))
            {
                continue;
            }

            bool kapandi = false;
            void OnClosedHandler(object? s, EventArgs ev) => kapandi = true;
            pencere.Closed += OnClosedHandler;
            try
            {
                pencere.Close();
            }
            finally
            {
                pencere.Closed -= OnClosedHandler;
            }

            if (!kapandi && PencereAcikMi(pencere))
            {
                return false;
            }
        }

        return true;
    }

    private static bool PencereAcikMi(Window pencere)
    {
        var appPencereleri = Application.Current?.Windows;
        if (appPencereleri != null)
        {
            for (int i = 0; i < appPencereleri.Count; i++)
            {
                if (ReferenceEquals(appPencereleri[i], pencere))
                {
                    return true;
                }
            }
            return false;
        }

        return pencere.IsLoaded || pencere.IsVisible;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Temalar.TemaYoneticisi.Degisti -= TemaYoneticisi_Degisti;
        GuncellemeDongusunuDurdur();
        Model.Dispose();
        GuncellemeSureciniBaslatVeKapat();
    }
}
