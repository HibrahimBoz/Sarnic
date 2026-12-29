namespace Portal.Uygulama;

using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Sarnıç Arama penceresi: Video, dosya ve belge aramalarını birleşik sunar.
/// </summary>
public partial class AramaPenceresi : Window
{
    internal static Action<ProcessStartInfo> SurecBaslat = psi => Process.Start(psi);

    private string _kokKlasor;
    private IAramaMotoru _aramaMotoru;
    private DizinKaynagi? _dizinKaynagi;
    private readonly ArtCraftKatalogu _artCraftKatalogu = new();
    private readonly DispatcherTimer _dizinZamanlayici;
    private readonly DispatcherTimer _aramaZamanlayici;

    private CancellationTokenSource? _aramaCts;
    private CancellationTokenSource? _indekslemeCts;
    private CancellationTokenSource? _indekslemeDurdurCts;
    private Task? _indekslemeGorevi;
    private bool _indekslemeDurduruldu;

    private const string KismiHataIletisi = "Aramanın bir bölümü başarısız oldu. Açmak istediğiniz sonucu seçin.";

    private string _sonAramaSorgusu = string.Empty;
    private bool _sonAramaHataVar;
    private string? _sonAramaHataDetayi;
    private bool _durumKismiHataGosteriyor;
    private long _metinDegisimNesli;
    private Task<bool>? _devamEdenAramaGorevi;
    private string? _devamEdenAramaSorgusu;
    private bool _enterAcmaBekliyor;
    private long _enterBeklenenNesil;
    private bool _tumuSecimTemizleniyor;
    private bool _kapatmaOnayiSuruyor;
    private double _onizlemeGenisligi = 340;
    private Siralama _dosyaSiralama = new(SiralamaAlani.Ilgi, false);

    private readonly ObservableCollection<DersKaydi> _dersler = [];
    private readonly ObservableCollection<SonucGorunumu> _videolar = [];
    private readonly ObservableCollection<DosyaGorunumu> _dosyalar = [];
    private readonly ObservableCollection<BelgeSonucGorunumu> _belgeler = [];
    private readonly ListCollectionView _belgelerGorunumu;

    private readonly ObservableCollection<DosyaGorunumu> _tumuDosyalar = [];
    private readonly ObservableCollection<BelgeSonucGorunumu> _tumuBelgeler = [];
    private readonly ObservableCollection<SonucGorunumu> _tumuVideolar = [];

    /// <summary>
    /// Geçerli kök klasör yolu.
    /// </summary>
    public string KokKlasor => _kokKlasor;

    public AramaPenceresi()
        : this(Directory.GetCurrentDirectory())
    {
    }

    public AramaPenceresi(string kokKlasor)
    {
        InitializeComponent();
        Title = $"{UrunAdi.Etkin} — Arama";
        _kokKlasor = string.IsNullOrWhiteSpace(kokKlasor) ? Directory.GetCurrentDirectory() : kokKlasor;
        _aramaMotoru = new MetinAramaMotoru(new IndeksOnbellek(), new DuzeltmeDeposu(_kokKlasor));

        DersListesi.ItemsSource = _dersler;
        SonucListesi.ItemsSource = _videolar;
        DosyaListesi.ItemsSource = _dosyalar;

        _belgelerGorunumu = (ListCollectionView)CollectionViewSource.GetDefaultView(_belgeler);
        _belgelerGorunumu.GroupDescriptions.Add(new PropertyGroupDescription(nameof(BelgeSonucGorunumu.DosyaId)));
        BelgeListesi.ItemsSource = _belgelerGorunumu;

        TumuDosyalarListesi.ItemsSource = _tumuDosyalar;
        TumuBelgelerListesi.ItemsSource = _tumuBelgeler;
        TumuVideolarListesi.ItemsSource = _tumuVideolar;

        DurumKullanici.Text = $"Kullanıcı: {Kimlik.Varsayilan.KullaniciAdi()}";
        DurumKok.Text = $"Kök: {_kokKlasor}";
        DurumBilgisi.Text = "Hazır";
        SurumNotuHazirla();
        TemaDugmesiniGuncelle();
        Temalar.TemaYoneticisi.Degisti += TemaYoneticisi_Degisti;
        OnizlemeGorunurlugunuGuncelle();

        _aramaZamanlayici = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _aramaZamanlayici.Tick += AramaZamanlayici_Tick;

        DizinKaynagiKur();
        _ = Task.Run(() => _ = _artCraftKatalogu.Uygulamalar);

        _dizinZamanlayici = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(60)
        };
        _dizinZamanlayici.Tick += async (_, _) =>
        {
            if (_dizinKaynagi != null)
            {
                try
                {
                    bool degisti = await _dizinKaynagi.YenileAsync();
                    DizinDurumunuGuncelle();
                    if (degisti && !string.IsNullOrWhiteSpace(_sonAramaSorgusu))
                    {
                        await AramayiCalistirAsync();
                    }
                }
                catch
                {
                    // Hataları yut
                }
            }
        };
        _dizinZamanlayici.Start();
    }

    private void DizinKaynagiKur()
    {
        try
        {
            _dizinKaynagi?.Dispose();
            string dizinYolu = DizinAyari.Coz(_kokKlasor);
            _dizinKaynagi = new DizinKaynagi(dizinYolu);
            _ = Task.Run(async () =>
            {
                try
                {
                    bool degisti = await _dizinKaynagi.YenileAsync();
                    Dispatcher.Invoke(() =>
                    {
                        DizinDurumunuGuncelle();
                        if (degisti && !string.IsNullOrWhiteSpace(_sonAramaSorgusu))
                        {
                            _ = AramayiCalistirAsync();
                        }
                    });
                }
                catch
                {
                    // Yut
                }
            });
        }
        catch
        {
            // Kaynak oluşturma hatasını yut
        }
        DizinDurumunuGuncelle();
    }

    private void DizinDurumunuGuncelle()
    {
        if (_dizinKaynagi == null)
        {
            DurumDizin.Text = "Dizin: Yok";
            DurumDizin.SetResourceReference(ForegroundProperty, "SolukMetinFircasi");
            return;
        }

        if (_dizinKaynagi.Durum == DizinDurumu.Hazir)
        {
            string yayin = _dizinKaynagi.YayinZamani.HasValue
                ? _dizinKaynagi.YayinZamani.Value.ToString("dd.MM.yyyy HH:mm")
                : "-";
            DurumDizin.Text = $"Dizin: {_dizinKaynagi.Ileti} — {yayin}";
            DurumDizin.SetResourceReference(ForegroundProperty, "SolukMetinFircasi");
        }
        else
        {
            DurumDizin.Text = string.IsNullOrWhiteSpace(_dizinKaynagi.Ileti)
                ? "Dizin hazır değil"
                : _dizinKaynagi.Ileti;
            DurumDizin.SetResourceReference(ForegroundProperty, "HataFircasi");
        }
    }

    private async void Pencere_Loaded(object sender, RoutedEventArgs e)
    {
        // Pencere açılır açılmaz yazmaya başlanabilsin.
        AramaKutusu.Focus();
        OnizlemeGorunurlugunuGuncelle();
        GuncellemeDongusunuBaslat();
        await IndeksleAsync();
    }

    private void Pencere_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        OnizlemeGorunurlugunuGuncelle();
    }

    private async Task IndeksleAsync()
    {
        await SurenIndekslemeyiIptalEtAsync();

        var cts = new CancellationTokenSource();
        var durdurCts = new CancellationTokenSource();
        _indekslemeCts = cts;
        _indekslemeDurdurCts = durdurCts;
        var iptal = cts.Token;
        var durdur = durdurCts.Token;
        bool durduruldu = false;

        _indekslemeDurduruldu = false;
        IndekslemeSuruyorGoster("Dersler taranıyor…", yuzde: null);
        DurumBilgisi.Text = "Dersler taranıyor...";

        try
        {
            IReadOnlyList<DersKaydi> bulunanlar;
            using (var tarama = CancellationTokenSource.CreateLinkedTokenSource(iptal, durdur))
            {
                var taramaIptali = tarama.Token;
                bulunanlar = await Task.Run(() => Tarayici.Tara(_kokKlasor, taramaIptali), taramaIptali);
            }
            iptal.ThrowIfCancellationRequested();

            _dersler.Clear();
            foreach (var ders in bulunanlar)
            {
                _dersler.Add(ders);
            }

            DersListesiBaslik.Text = $"Dersler ({_dersler.Count})";
            DurumDersSayisi.Text = $"Ders: {_dersler.Count}";

            if (_dersler.Count == 0)
            {
                DurumBilgisi.Text = "Kök klasörde ders kaydı bulunamadı.";
                return;
            }

            var dersSnapshot = _dersler.ToList();
            if (!durdur.IsCancellationRequested)
            {
                IndekslemeSuruyorGoster($"Videolar indeksleniyor: %0 ({dersSnapshot.Count} ders)", yuzde: 0);
                DurumBilgisi.Text = "İndeksleniyor...";
            }

            var ilerleme = new Progress<int>(yuzde =>
            {
                if (iptal.IsCancellationRequested || durdur.IsCancellationRequested) return;

                Dispatcher.Invoke(() =>
                {
                    IndekslemeSuruyorGoster($"Videolar indeksleniyor: %{yuzde} ({dersSnapshot.Count} ders)", yuzde);
                    DurumBilgisi.Text = $"İndeksleniyor... %{yuzde}";
                });
            });

            var motor = _aramaMotoru;
            _indekslemeGorevi = Task.Run(async () => await motor.IndeksleAsync(dersSnapshot, ilerleme, iptal, durdur), iptal);
            await _indekslemeGorevi;

            iptal.ThrowIfCancellationRequested();

            durduruldu = motor.YarimKaldi;
            if (!durduruldu)
            {
                DurumBilgisi.Text = BostaDurumMetni();
            }
        }
        catch (OperationCanceledException)
        {
            // İptal edildiğinde durumu bozma; taramayı kullanıcı durdurduysa şerit bunu göstersin.
            durduruldu = !iptal.IsCancellationRequested && durdur.IsCancellationRequested;
        }
        catch (Exception ex)
        {
            if (!iptal.IsCancellationRequested)
            {
                DurumBilgisi.Text = "İndeksleme hatası: " + ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_indekslemeCts, cts))
            {
                _indekslemeCts = null;
                _indekslemeDurdurCts = null;
                _indekslemeGorevi = null;
                cts.Dispose();
                durdurCts.Dispose();

                if (durduruldu)
                {
                    IndekslemeDurduGoster();
                }
                else
                {
                    IndekslemeSeridiniGizle();
                }
            }
        }

        // Ekrandaki sorgu, durdurulana kadar okunan derslerde yeniden aranır.
        if (_indekslemeDurduruldu && !string.IsNullOrWhiteSpace(_sonAramaSorgusu))
        {
            await AramayiCalistirAsync();
        }
    }

    /// <summary>
    /// Süren indeksleme varsa sonucunu atarak bitirir (kök değişimi ve yeniden başlatma).
    /// </summary>
    private async Task SurenIndekslemeyiIptalEtAsync()
    {
        if (_indekslemeCts == null)
        {
            return;
        }

        _indekslemeCts.Cancel();
        if (_indekslemeGorevi != null)
        {
            try
            {
                await _indekslemeGorevi;
            }
            catch
            {
                // İptal hatasını yut
            }
        }

        _indekslemeCts?.Dispose();
        _indekslemeCts = null;
        _indekslemeDurdurCts?.Dispose();
        _indekslemeDurdurCts = null;
    }

    private async void IndekslemeDugmesi_Click(object sender, RoutedEventArgs e)
    {
        // Düğme birazdan pasifleşecek ya da gizlenecek; odak kaybolmasın, yazmaya devam edilebilsin.
        AramaKutusu.Focus();

        if (_indekslemeDurdurCts != null)
        {
            _indekslemeDurdurCts.Cancel();
            IndekslemeBasligi.Text = "Durduruluyor…";
            IndekslemeAciklamasi.Text = "Eldeki iş bitince duracak.";
            IndekslemeDugmesi.IsEnabled = false;
            DurumBilgisi.Text = "İndeksleme durduruluyor...";
            return;
        }

        if (_indekslemeCts == null)
        {
            await IndeksleAsync();
        }
    }

    /// <summary>
    /// Şeridi ilerleme görünümüne geçirir. Yüzde bilinmiyorsa (klasör taraması) belirsiz çubuk gösterir.
    /// </summary>
    private void IndekslemeSuruyorGoster(string baslik, int? yuzde)
    {
        IndekslemeBasligi.Text = baslik;
        IndekslemeAciklamasi.Text = "Aramaya devam edebilirsiniz. Video sonuçları bu iş bitene kadar eksik olabilir.";
        IndekslemeDugmesi.Content = "Durdur";
        IndekslemeDugmesi.Tag = "\uE71A";
        IndekslemeDugmesi.IsEnabled = true;
        System.Windows.Automation.AutomationProperties.SetName(IndekslemeDugmesi, "İndekslemeyi durdur");
        IlerlemeCubugu.IsIndeterminate = yuzde == null;
        IlerlemeCubugu.Value = yuzde ?? 0;
        IlerlemeCubugu.Visibility = Visibility.Visible;
        IndekslemeSeridi.Visibility = Visibility.Visible;
    }

    private void IndekslemeDurduGoster()
    {
        _indekslemeDurduruldu = true;
        IndekslemeBasligi.Text = _dersler.Count > 0
            ? $"İndeksleme durduruldu: {_aramaMotoru.AranabilirDersSayisi} / {_dersler.Count} ders aranabilir"
            : "Ders taraması durduruldu";
        IndekslemeAciklamasi.Text = "Kalan derslerin konuşmaları video sonuçlarında çıkmaz. Dosya ve belge araması bundan etkilenmez.";
        IndekslemeDugmesi.Content = "Devam et";
        IndekslemeDugmesi.Tag = "\uE768";
        IndekslemeDugmesi.IsEnabled = true;
        System.Windows.Automation.AutomationProperties.SetName(IndekslemeDugmesi, "İndekslemeye devam et");
        IlerlemeCubugu.Visibility = Visibility.Collapsed;
        IndekslemeSeridi.Visibility = Visibility.Visible;
        DurumBilgisi.Text = BostaDurumMetni();
    }

    private void IndekslemeSeridiniGizle()
    {
        IlerlemeCubugu.Visibility = Visibility.Collapsed;
        IlerlemeCubugu.IsIndeterminate = false;
        IndekslemeSeridi.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Süren bir iş yokken durum çubuğunda duracak metin.
    /// </summary>
    private string BostaDurumMetni()
    {
        if (_indekslemeDurduruldu)
        {
            return "İndeksleme durduruldu";
        }

        return _aramaMotoru.AtlananDersSayisi > 0
            ? $"{_aramaMotoru.AtlananDersSayisi} ders atlandı"
            : "Hazır";
    }

    private void YonetimButonu_Click(object sender, RoutedEventArgs e)
    {
        string depo = _dizinKaynagi?.DizinKlasoru ?? DizinAyari.Coz(_kokKlasor);
        new YonetimPenceresi(depo) { Owner = this }.Show();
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
            InitialDirectory = Directory.Exists(_kokKlasor) ? _kokKlasor : string.Empty
        };

        if (dialog.ShowDialog(sahip) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            return null;
        }

        await KokDegistirAsync(dialog.FolderName);
        // KokDegistirAsync yalnız başarılı olunca kökü günceller.
        return string.Equals(_kokKlasor, dialog.FolderName, StringComparison.Ordinal) ? _kokKlasor : null;
    }

    private void AyarlarDugmesi_Click(object sender, RoutedEventArgs e)
    {
        AyarlariAc();
    }

    private void AyarlariAc()
    {
        var pencere = new AyarlarPenceresi(
            _kokKlasor,
            () => _dizinKaynagi?.DizinKlasoru ?? DizinAyari.Coz(_kokKlasor),
            () => KokSecVeDegistirAsync(OwnedWindows.OfType<AyarlarPenceresi>().FirstOrDefault() ?? (Window)this))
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

        SurenAramayiIptalEt();

        await SurenIndekslemeyiIptalEtAsync();

        _kokKlasor = yeniKok;
        DurumKok.Text = $"Kök: {_kokKlasor}";

        SurenAramayiIptalEt();

        if (_aramaMotoru is IDisposable disp)
        {
            disp.Dispose();
        }
        _aramaMotoru = new MetinAramaMotoru(new IndeksOnbellek(), new DuzeltmeDeposu(_kokKlasor));

        DizinKaynagiKur();
        _ = Task.Run(() => _ = _artCraftKatalogu.Uygulamalar);

        AramaKutusu.Text = string.Empty;
        _aramaZamanlayici.Stop();
        _sonAramaSorgusu = string.Empty;
        _sonAramaHataVar = false;
        _sonAramaHataDetayi = null;
        KismiHataDurumunuTemizle();
        _videolar.Clear();
        _dosyalar.Clear();
        _belgeler.Clear();
        _tumuVideolar.Clear();
        _tumuDosyalar.Clear();
        _tumuBelgeler.Clear();
        Onizleme.Temizle();
        SekmeSayilariniGuncelle();
        SonucSayisiMetni.Text = "Arama Sonuçları";

        await IndeksleAsync();
    }

    private void SurenAramayiIptalEt()
    {
        _aramaZamanlayici.Stop();
        AramaCubugu.Visibility = Visibility.Hidden;
        if (_aramaCts != null)
        {
            _aramaCts.Cancel();
            _aramaCts.Dispose();
            _aramaCts = null;
        }
        _devamEdenAramaGorevi = null;
        _devamEdenAramaSorgusu = null;
        _metinDegisimNesli++;
    }

    private void AramaKutusu_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool bos = string.IsNullOrEmpty(AramaKutusu.Text);
        AramaKisayolIpucu.Visibility = bos ? Visibility.Visible : Visibility.Collapsed;
        AramaTemizleDugmesi.Visibility = bos ? Visibility.Collapsed : Visibility.Visible;

        _metinDegisimNesli++;
        _aramaZamanlayici.Stop();
        _aramaZamanlayici.Start();
    }

    private async void AramaZamanlayici_Tick(object? sender, EventArgs e)
    {
        _aramaZamanlayici.Stop();
        await AramayiCalistirAsync();
    }

    private Task<bool> AramayiCalistirAsync()
    {
        Task<bool> gorev = AramayiCalistirIcAsync();
        if (!gorev.IsCompleted)
        {
            _devamEdenAramaGorevi = gorev;
        }
        return gorev;
    }

    private async Task<bool> AramayiCalistirIcAsync()
    {
        if (_aramaCts != null)
        {
            _aramaCts.Cancel();
            _aramaCts.Dispose();
            _aramaCts = null;
        }

        string sorgu = AramaKutusu.Text?.Trim() ?? string.Empty;
        _devamEdenAramaSorgusu = sorgu;

        if (string.IsNullOrWhiteSpace(sorgu))
        {
            _videolar.Clear();
            _dosyalar.Clear();
            _belgeler.Clear();
            _tumuVideolar.Clear();
            _tumuDosyalar.Clear();
            _tumuBelgeler.Clear();
            _sonAramaSorgusu = string.Empty;
            _sonAramaHataVar = false;
            _sonAramaHataDetayi = null;
            if (_durumKismiHataGosteriyor)
            {
                KismiHataDurumunuTemizle();
            }
            _devamEdenAramaSorgusu = null;
            _devamEdenAramaGorevi = null;
            Onizleme.Temizle();
            SekmeSayilariniGuncelle();
            SonucSayisiMetni.Text = "Arama Sonuçları";
            AramaCubugu.Visibility = Visibility.Hidden;
            return true;
        }

        var cts = new CancellationTokenSource();
        _aramaCts = cts;
        var iptal = cts.Token;

        AramaCubugu.Visibility = Visibility.Visible;

        try
        {
            var birlesik = new BirlesikArama(_aramaMotoru, _dizinKaynagi);
            var sonuclar = await birlesik.AraAsync(sorgu, turBasinaEnFazla: 1000, iptal: iptal, dosyaSiralama: _dosyaSiralama);
            iptal.ThrowIfCancellationRequested();

            _videolar.Clear();
            foreach (var v in sonuclar.Videolar)
            {
                _videolar.Add(new SonucGorunumu(v));
            }

            _dosyalar.Clear();
            foreach (var d in sonuclar.Dosyalar)
            {
                _dosyalar.Add(new DosyaGorunumu(d));
            }

            _belgeler.Clear();
            foreach (var b in sonuclar.Belgeler)
            {
                _belgeler.Add(new BelgeSonucGorunumu(b));
            }

            _tumuVideolar.Clear();
            foreach (var v in _videolar.Take(10)) _tumuVideolar.Add(v);

            _tumuDosyalar.Clear();
            foreach (var d in _dosyalar.Take(10)) _tumuDosyalar.Add(d);

            _tumuBelgeler.Clear();
            foreach (var b in _belgeler.Take(10)) _tumuBelgeler.Add(b);

            _sonAramaSorgusu = sorgu;
            _sonAramaHataVar = sonuclar.HataVar;
            _sonAramaHataDetayi = sonuclar.HataVar ? sonuclar.DizinIletisi : null;
            Onizleme.Temizle();
            SekmeSayilariniGuncelle();
            SonucSayisiMetni.Text = $"Arama Sonuçları ({_videolar.Count})";

            if (_sonAramaHataVar)
            {
                KismiHataDurumunuGoster();
            }
            else if (_durumKismiHataGosteriyor)
            {
                KismiHataDurumunuTemizle();
            }

            return true;
        }
        catch (OperationCanceledException)
        {
            // İptal hatasını yut
            return false;
        }
        catch (Exception ex)
        {
            if (!iptal.IsCancellationRequested)
            {
                DurumBilgisi.Text = "Arama hatası: " + ex.Message;
            }
            return false;
        }
        finally
        {
            if (ReferenceEquals(_aramaCts, cts))
            {
                _aramaCts.Dispose();
                _aramaCts = null;
                _devamEdenAramaSorgusu = null;
                _devamEdenAramaGorevi = null;
                AramaCubugu.Visibility = Visibility.Hidden;
            }
        }
    }

    private void SekmeSayilariniGuncelle()
    {
        int vSayisi = _videolar.Count;
        int dSayisi = _dosyalar.Count;
        int bSayisi = _belgeler.Count;
        int tSayisi = vSayisi + dSayisi + bSayisi;

        SekmeTumuBaslik.Text = $"Tümü ({tSayisi})";
        SekmeDosyalarBaslik.Text = $"Dosyalar ({dSayisi})";
        SekmeBelgelerBaslik.Text = $"Belgeler ({bSayisi})";
        SekmeVideolarBaslik.Text = $"Videolar ({vSayisi})";

        TumuDosyalarDugmesi.Content = $"Tümünü göster ({dSayisi})";
        TumuBelgelerDugmesi.Content = $"Tümünü göster ({bSayisi})";
        TumuVideolarDugmesi.Content = $"Tümünü göster ({vSayisi})";

        TumuBosDurumunuGuncelle(dSayisi, bSayisi, vSayisi);
        OnizlemeGorunurlugunuGuncelle();
    }

    /// <summary>
    /// Tümü sekmesinde boş grupları gizler; hiç sonuç yoksa karşılama ya da
    /// "sonuç yok" yönlendirmesini gösterir.
    /// </summary>
    private void TumuBosDurumunuGuncelle(int dSayisi, int bSayisi, int vSayisi)
    {
        TumuDosyalarKarti.Visibility = dSayisi > 0 ? Visibility.Visible : Visibility.Collapsed;
        TumuBelgelerKarti.Visibility = bSayisi > 0 ? Visibility.Visible : Visibility.Collapsed;
        TumuVideolarKarti.Visibility = vSayisi > 0 ? Visibility.Visible : Visibility.Collapsed;

        if (dSayisi + bSayisi + vSayisi > 0)
        {
            TumuBosDurum.Visibility = Visibility.Collapsed;
            return;
        }

        TumuBosDurum.Visibility = Visibility.Visible;

        if (string.IsNullOrWhiteSpace(_sonAramaSorgusu))
        {
            TumuBosDurumSimge.Text = "\uE721";
            TumuBosDurumBaslik.Text = "Aramaya başlayın";
            TumuBosDurumAciklama.Text = "Tek sorgu dosya adlarında, belge sayfalarında ve video konuşmalarında birlikte aranır.";
            TumuBosDurumKisayollar.Visibility = Visibility.Visible;
            return;
        }

        TumuBosDurumSimge.Text = _sonAramaHataVar ? "\uE783" : "\uE721";
        TumuBosDurumKisayollar.Visibility = Visibility.Collapsed;

        if (_sonAramaHataVar)
        {
            TumuBosDurumBaslik.Text = "Arama tamamlanamadı";
            TumuBosDurumAciklama.Text = "Dizinin bir kısmına ulaşılamadı. Ayrıntı alttaki durum çubuğunda.";
        }
        else if (_indekslemeCts != null)
        {
            TumuBosDurumBaslik.Text = $"“{_sonAramaSorgusu}” için henüz sonuç yok";
            TumuBosDurumAciklama.Text = "Dizin hâlâ hazırlanıyor. Hazırlık bitince aramayı yeniden deneyin.";
        }
        else if (_indekslemeDurduruldu)
        {
            TumuBosDurumBaslik.Text = $"“{_sonAramaSorgusu}” için sonuç bulunamadı";
            TumuBosDurumAciklama.Text = "İndeksleme yarıda durdurulduğu için bazı videolarda aranmadı. Yukarıdaki Devam et düğmesiyle tamamlayabilirsiniz.";
        }
        else
        {
            TumuBosDurumBaslik.Text = $"“{_sonAramaSorgusu}” için sonuç bulunamadı";
            TumuBosDurumAciklama.Text = "Daha kısa ya da farklı bir sözcük deneyin.";
        }
    }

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

    private bool TumuOgeAc(object? oge)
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
            if (grup.SelectedItem != null && TumuOgeAc(grup.SelectedItem))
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

    private void OnizlemeGorunurlugunuGuncelle()
    {
        bool sonucVar = _dosyalar.Count + _belgeler.Count + _videolar.Count > 0;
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
                Onizleme.DosyaGoster(_dizinKaynagi, dg);
                break;
            case BelgeSonucGorunumu bg:
                if (_dizinKaynagi != null)
                {
                    Onizleme.BelgeGoster(_dizinKaynagi, bg);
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
        TumuOgeAc(Onizleme.Oge);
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

    private void KlasordeGoster(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{yol}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Klasör açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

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

            if (TumuOgeAc(liste.SelectedItem))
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

    private void KismiHataDurumunuGoster()
    {
        string metin = string.IsNullOrWhiteSpace(_sonAramaHataDetayi)
            ? KismiHataIletisi
            : $"{KismiHataIletisi} ({_sonAramaHataDetayi})";
        DurumBilgisi.Text = metin;
        DurumBilgisi.ToolTip = metin;
        _durumKismiHataGosteriyor = true;
    }

    private void KismiHataDurumunuTemizle()
    {
        _durumKismiHataGosteriyor = false;
        DurumBilgisi.ToolTip = null;
        if (_indekslemeCts == null)
        {
            DurumBilgisi.Text = BostaDurumMetni();
        }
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

        if (_dosyaSiralama.Alan == yeniAlan)
        {
            _dosyaSiralama = new Siralama(yeniAlan, !_dosyaSiralama.Azalan);
        }
        else
        {
            _dosyaSiralama = new Siralama(yeniAlan, false);
        }

        if (_dizinKaynagi == null || _dizinKaynagi.Durum != DizinDurumu.Hazir)
            return;

        await AramayiCalistirAsync();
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
            string? depo = _dizinKaynagi?.DizinKlasoru ?? DizinAyari.Coz(_kokKlasor);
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

    private void DosyaMenuDuzenlenebilirKopya_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.Tag is ValueTuple<ArtCraftUygulamasi, string, string> bilgi)
        {
            DuzenlenebilirKopyayiAc(bilgi.Item1, bilgi.Item2, bilgi.Item3);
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
            string? depo = _dizinKaynagi?.DizinKlasoru ?? DizinAyari.Coz(_kokKlasor);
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
        if (DosyaListesi.SelectedItem is DosyaGorunumu dg && _dizinKaynagi != null)
        {
            try
            {
                var ayrismis = DosyaSorgusu.Ayristir(_sonAramaSorgusu);
                string belgeSorgusu = ayrismis.Icerik ?? ayrismis.DuzMetin;
                var pencere = new BelgePenceresi(_dizinKaynagi, dg.Id, 1, belgeSorgusu, _artCraftKatalogu)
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

    private void DosyaAc(string yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            Ileti.Goster(this, "Dosya bulunamadı:\n" + yol, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (Directory.Exists(yol))
        {
            try
            {
                var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
                psi.ArgumentList.Add(yol);
                SurecBaslat(psi);
            }
            catch (Exception ex)
            {
                Ileti.Goster(this, "Klasör açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return;
        }

        if (!File.Exists(yol))
        {
            Ileti.Goster(this, "Dosya bulunamadı:\n" + yol, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            SurecBaslat(new ProcessStartInfo(yol) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Dosya açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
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

    private void BelgeyiAc(BelgeSonucGorunumu bg)
    {
        if (_dizinKaynagi == null) return;

        try
        {
            var ayrismis = DosyaSorgusu.Ayristir(_sonAramaSorgusu);
            string belgeSorgusu = ayrismis.Icerik ?? ayrismis.DuzMetin;
            var pencere = new BelgePenceresi(_dizinKaynagi, bg.DosyaId, bg.SayfaNo, belgeSorgusu, _artCraftKatalogu,
                bg.Sonuc.CevirideEslesti)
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

    private async void AramaKutusu_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            if (AnaSekmeler.SelectedItem == TabTumu)
            {
                var ilkGrup = TumuOnizlemeGruplari().FirstOrDefault(g => g.Items.Count > 0);
                if (ilkGrup != null)
                {
                    TumuSatirSecVeOdakla(ilkGrup, 0);
                    e.Handled = true;
                }
            }
            else if (AnaSekmeler.SelectedItem == TabDosyalar)
            {
                if (DosyaListesi.Items.Count > 0)
                {
                    if (DosyaListesi.SelectedIndex < 0) DosyaListesi.SelectedIndex = 0;
                    DosyaListesi.Focus();
                    e.Handled = true;
                }
            }
            else if (AnaSekmeler.SelectedItem == TabBelgeler)
            {
                if (BelgeListesi.Items.Count > 0)
                {
                    if (BelgeListesi.SelectedIndex < 0) BelgeListesi.SelectedIndex = 0;
                    BelgeListesi.Focus();
                    e.Handled = true;
                }
            }
            else if (AnaSekmeler.SelectedItem == TabVideolar)
            {
                if (SonucListesi.Items.Count > 0)
                {
                    if (SonucListesi.SelectedIndex < 0)
                    {
                        SonucListesi.SelectedIndex = 0;
                    }
                    SonucListesi.Focus();
                    var item = (ListViewItem?)SonucListesi.ItemContainerGenerator.ContainerFromIndex(SonucListesi.SelectedIndex);
                    item?.Focus();
                    e.Handled = true;
                }
            }
        }
        else if (e.Key == Key.Enter)
        {
            if (e.IsRepeat)
            {
                e.Handled = true;
                return;
            }

            string kutuSorgusu = AramaKutusu.Text?.Trim() ?? string.Empty;
            bool sorguGuncel = string.Equals(kutuSorgusu, _sonAramaSorgusu, StringComparison.Ordinal)
                && _aramaCts == null;

            if (sorguGuncel)
            {
                if (_aramaZamanlayici.IsEnabled)
                {
                    _aramaZamanlayici.Stop();
                }

                if (AnaSekmeler.SelectedItem == TabTumu)
                {
                    if (TumuSeciliOgeAc())
                    {
                        e.Handled = true;
                    }
                    else if (_sonAramaHataVar)
                    {
                        KismiHataDurumunuGoster();
                        e.Handled = true;
                    }
                    else if (TumuIlkDoluGrupVarMi())
                    {
                        IlkSonucuAc();
                        e.Handled = true;
                    }
                }
                else if (AnaSekmeler.SelectedItem == TabDosyalar)
                {
                    if (DosyaListesi.SelectedItem is DosyaGorunumu dg)
                    {
                        DosyaAc(dg.Yol);
                        e.Handled = true;
                    }
                    else if (_sonAramaHataVar)
                    {
                        KismiHataDurumunuGoster();
                        e.Handled = true;
                    }
                    else if (DosyaListesi.Items.Count > 0)
                    {
                        DosyaListesi.SelectedIndex = 0;
                        if (DosyaListesi.SelectedItem is DosyaGorunumu first) DosyaAc(first.Yol);
                        e.Handled = true;
                    }
                }
                else if (AnaSekmeler.SelectedItem == TabBelgeler)
                {
                    if (BelgeListesi.SelectedItem is BelgeSonucGorunumu bg)
                    {
                        BelgeyiAc(bg);
                        e.Handled = true;
                    }
                    else if (_sonAramaHataVar)
                    {
                        KismiHataDurumunuGoster();
                        e.Handled = true;
                    }
                    else if (BelgeListesi.Items.Count > 0)
                    {
                        BelgeListesi.SelectedIndex = 0;
                        if (BelgeListesi.SelectedItem is BelgeSonucGorunumu first) BelgeyiAc(first);
                        e.Handled = true;
                    }
                }
                else if (AnaSekmeler.SelectedItem == TabVideolar)
                {
                    if (SonucListesi.SelectedItem != null)
                    {
                        SeciliSonucuAc();
                        e.Handled = true;
                    }
                    else if (_sonAramaHataVar)
                    {
                        KismiHataDurumunuGoster();
                        e.Handled = true;
                    }
                    else if (SonucListesi.Items.Count > 0)
                    {
                        SonucListesi.SelectedIndex = 0;
                        SeciliSonucuAc();
                        e.Handled = true;
                    }
                }

                return;
            }

            e.Handled = true;
            _aramaZamanlayici.Stop();

            long hedefNesil = _metinDegisimNesli;
            if (_enterAcmaBekliyor && _enterBeklenenNesil == hedefNesil)
            {
                return;
            }

            _enterAcmaBekliyor = true;
            _enterBeklenenNesil = hedefNesil;

            try
            {
                Task<bool> aramaGorevi = (_devamEdenAramaGorevi != null &&
                    string.Equals(_devamEdenAramaSorgusu, kutuSorgusu, StringComparison.Ordinal))
                    ? _devamEdenAramaGorevi
                    : AramayiCalistirAsync();

                bool basarili = await aramaGorevi;
                if (!basarili)
                {
                    return;
                }

                if (_enterBeklenenNesil != hedefNesil || _metinDegisimNesli != hedefNesil)
                {
                    return;
                }

                string suAnkiKutu = AramaKutusu.Text?.Trim() ?? string.Empty;
                if (!string.Equals(suAnkiKutu, kutuSorgusu, StringComparison.Ordinal) ||
                    !string.Equals(_sonAramaSorgusu, suAnkiKutu, StringComparison.Ordinal))
                {
                    return;
                }

                if (_sonAramaHataVar)
                {
                    KismiHataDurumunuGoster();
                    return;
                }

                IlkSonucuAc();
            }
            finally
            {
                if (_enterBeklenenNesil == hedefNesil)
                {
                    _enterAcmaBekliyor = false;
                }
            }
        }
    }

    private void IlkSonucuAc()
    {
        if (_sonAramaHataVar)
        {
            return;
        }

        if (AnaSekmeler.SelectedItem == TabTumu)
        {
            var ilkGrup = TumuOnizlemeGruplari().FirstOrDefault(g => g.Items.Count > 0);
            if (ilkGrup != null)
            {
                ilkGrup.SelectedIndex = 0;
                TumuOgeAc(ilkGrup.SelectedItem);
            }
        }
        else if (AnaSekmeler.SelectedItem == TabDosyalar)
        {
            if (DosyaListesi.Items.Count > 0)
            {
                DosyaListesi.SelectedIndex = 0;
                if (DosyaListesi.Items[0] is DosyaGorunumu first) DosyaAc(first.Yol);
            }
        }
        else if (AnaSekmeler.SelectedItem == TabBelgeler)
        {
            if (BelgeListesi.Items.Count > 0)
            {
                BelgeListesi.SelectedIndex = 0;
                if (BelgeListesi.Items[0] is BelgeSonucGorunumu first) BelgeyiAc(first);
            }
        }
        else if (AnaSekmeler.SelectedItem == TabVideolar)
        {
            if (SonucListesi.Items.Count > 0)
            {
                SonucListesi.SelectedIndex = 0;
                if (SonucListesi.Items[0] is SonucGorunumu first) SonucuAc(first);
            }
        }
    }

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

    private void SeciliSonucuAc()
    {
        if (SonucListesi.SelectedItem is not SonucGorunumu oge) return;
        SonucuAc(oge);
    }

    private void SonucuAc(SonucGorunumu oge)
    {
        var ders = _dersler.FirstOrDefault(d => string.Equals(d.JsonYolu, oge.Sonuc.JsonYolu, StringComparison.OrdinalIgnoreCase))
                ?? _dersler.FirstOrDefault(d => string.Equals(d.Ad, oge.DersAd, StringComparison.OrdinalIgnoreCase));

        if (ders == null)
        {
            string klasor = Path.GetDirectoryName(oge.Sonuc.JsonYolu) ?? _kokKlasor;
            ders = new DersKaydi(oge.DersAd, klasor, oge.Sonuc.JsonYolu, null);
        }

        double baslangicSn = Math.Max(0, oge.BasSn - 2.0);
        DersPenceresiniAc(ders, baslangicSn, oge.Sonuc.CevirideEslesti);
    }

    private void SeciliDersiAc()
    {
        if (DersListesi.SelectedItem is not DersKaydi ders) return;
        DersPenceresiniAc(ders, 0.0);
    }

    private void DersPenceresiniAc(DersKaydi ders, double baslangicSn, bool ceviriGorunumu = false)
    {
        try
        {
            string dersJson = Path.Combine(ders.KlasorYolu, "ders.json");
            Window pencere;
            if (File.Exists(dersJson))
            {
                var dersTanimi = DersTanimiOkuyucu.Oku(dersJson);
                var cokAcili = new CokAciliOynaticiPenceresi(dersTanimi, baslangicSn, ders.JsonYolu, _aramaMotoru as MetinAramaMotoru);
                if (ceviriGorunumu)
                {
                    cokAcili.CeviriGorunumuneGec();
                }

                pencere = cokAcili;
            }
            else
            {
                pencere = new OynaticiPenceresi(ders, baslangicSn, _aramaMotoru as MetinAramaMotoru, ceviriGorunumu)
                {
                    Dizin = _dizinKaynagi
                };
            }

            pencere.Owner = this;
            pencere.Show();
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Ders açılırken hata oluştu:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
        _dizinZamanlayici.Stop();
        GuncellemeDongusunuDurdur();
        SurenAramayiIptalEt();

        if (_indekslemeCts != null)
        {
            _indekslemeCts.Cancel();
            _indekslemeCts.Dispose();
            _indekslemeCts = null;
            _indekslemeDurdurCts?.Dispose();
            _indekslemeDurdurCts = null;
        }

        _dizinKaynagi?.Dispose();
        _dizinKaynagi = null;

        if (_aramaMotoru is IDisposable disp)
        {
            disp.Dispose();
        }

        GuncellemeSureciniBaslatVeKapat();
    }
}

/// <summary>
/// Dosya kataloğu sonucu satırının görünüm modeli.
/// </summary>
public sealed class DosyaGorunumu(DosyaSonucu sonuc)
{
    public DosyaSonucu Sonuc { get; } = sonuc;
    public long Id => Sonuc.Id;
    public string Yol => Sonuc.Yol;
    public string Ad => Sonuc.Ad;
    public string Klasor => Sonuc.Klasor;
    public string Uzanti => Sonuc.Uzanti;
    public long Boyut => Sonuc.Boyut;
    public string BoyutMetni => BoyutBicimle(Sonuc.Boyut);
    public DateTime Degisme => Sonuc.Degisme;
    public string DegismeMetni => Sonuc.Degisme.ToString("dd.MM.yyyy HH:mm");
    public string Tur => Sonuc.Tur;
    public DosyaTuruGrubu TurGrubu => DosyaTuru.Belirle(Sonuc.Uzanti, Sonuc.Tur);
    public string TurSimgesi => DosyaTuru.Simge(TurGrubu);
    public string TurAciklamasi => DosyaTuru.Aciklama(TurGrubu, Sonuc.Uzanti);
    public string KisaTarih => Sonuc.Degisme.ToString("dd.MM.yyyy");
    public string Durum => Sonuc.Durum;
    public int? SayfaSayisi => Sonuc.SayfaSayisi;
    public string? Ders => Sonuc.Ders;
    public string? Sha => Sonuc.Sha;

    private static string BoyutBicimle(long bayt)
    {
        if (bayt < 1024) return $"{bayt} B";
        if (bayt < 1024 * 1024) return $"{(bayt / 1024.0):F1} KB";
        if (bayt < 1024 * 1024 * 1024) return $"{(bayt / (1024.0 * 1024.0)):F1} MB";
        return $"{(bayt / (1024.0 * 1024.0 * 1024.0)):F2} GB";
    }
}

/// <summary>
/// Belge içeriği sonucu satırının görünüm modeli.
/// </summary>
public sealed class BelgeSonucGorunumu(IcerikSonucu sonuc)
{
    public IcerikSonucu Sonuc { get; } = sonuc;
    public long DosyaId => Sonuc.DosyaId;
    public string Yol => Sonuc.Yol;
    public string Ad => Sonuc.Ad;
    public string Klasor { get; } = Path.GetDirectoryName(sonuc.Yol) ?? string.Empty;
    public int SayfaNo => Sonuc.SayfaNo;
    public string Etiket => Sonuc.Etiket;
    public string Kaynak => Sonuc.Kaynak;
    public double? Guven => Sonuc.Guven;
    public string Alinti => Sonuc.Alinti;
    public (int Bas, int Uzunluk)[] Vurgular => Sonuc.Vurgular;
    public string? Ders => Sonuc.Ders;
    public string? Sha => Sonuc.Sha;
    public DosyaTuruGrubu TurGrubu => DosyaTuru.Belirle(Path.GetExtension(Sonuc.Yol));
    public string TurSimgesi => DosyaTuru.Simge(TurGrubu);
    public string TurAciklamasi => DosyaTuru.Aciklama(TurGrubu, Path.GetExtension(Sonuc.Yol));

    public Visibility DersRozetiGorunurluk => !string.IsNullOrWhiteSpace(Ders) ? Visibility.Visible : Visibility.Collapsed;
    public Visibility CeviriRozetiGorunurluk => Sonuc.CevirideEslesti ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OcrGorunur => string.Equals(Kaynak, "ocr", StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
    public string OcrMetni
    {
        get
        {
            if (!Guven.HasValue) return "OCR";
            int yuzde = Guven.Value <= 1.0 ? (int)Math.Round(Guven.Value * 100) : (int)Math.Round(Guven.Value);
            return $"OCR %{yuzde}";
        }
    }
}

/// <summary>
/// Video arama sonucu satırının görünüm modeli.
/// </summary>
public sealed class SonucGorunumu(AramaSonucu sonuc)
{
    public AramaSonucu Sonuc { get; } = sonuc;
    public string DersAd => Sonuc.DersAd;
    public double BasSn => Sonuc.BasSn;
    public string ZamanMetni => ZamanBicim.Bicimle(Sonuc.BasSn);
    public string Metin => Sonuc.Metin;
    public (int Bas, int Uzunluk)[] Vurgular => Sonuc.Vurgular;
    public Visibility CeviriRozetiGorunurluk => Sonuc.CevirideEslesti ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>
/// Arama sonuçlarında eşleşen kelimeleri sarı kalın vurguyla gösteren bağlı özellik yardımcısı.
/// </summary>
public static class VurguYardimcisi
{
    public static readonly DependencyProperty VurguBilgisiProperty =
        DependencyProperty.RegisterAttached(
            "VurguBilgisi",
            typeof(object),
            typeof(VurguYardimcisi),
            new PropertyMetadata(null, OnVurguBilgisiChanged));

    public static object? GetVurguBilgisi(DependencyObject obj) =>
        obj.GetValue(VurguBilgisiProperty);

    public static void SetVurguBilgisi(DependencyObject obj, object? value) =>
        obj.SetValue(VurguBilgisiProperty, value);

    private static void OnVurguBilgisiChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock tb) return;

        tb.Inlines.Clear();
        if (e.NewValue == null) return;

        string? metin = null;
        (int Bas, int Uzunluk)[]? vurgular = null;

        if (e.NewValue is SonucGorunumu sg)
        {
            metin = sg.Metin;
            vurgular = sg.Vurgular;
        }
        else if (e.NewValue is BelgeSonucGorunumu bg)
        {
            metin = bg.Alinti;
            vurgular = bg.Vurgular;
        }

        if (string.IsNullOrEmpty(metin)) return;

        if (vurgular == null || vurgular.Length == 0)
        {
            tb.Inlines.Add(new Run(metin));
            return;
        }

        int mevcut = 0;
        foreach (var (bas, uz) in vurgular)
        {
            if (bas < 0 || uz <= 0 || bas >= metin.Length) continue;

            int duzgunBas = Math.Max(mevcut, bas);
            if (duzgunBas > mevcut)
            {
                tb.Inlines.Add(new Run(metin.Substring(mevcut, duzgunBas - mevcut)));
            }

            int son = Math.Min(bas + uz, metin.Length);
            if (son > duzgunBas)
            {
                var run = new Run(metin.Substring(duzgunBas, son - duzgunBas))
                {
                    FontWeight = FontWeights.Bold
                };
                // Eşleşme renkleri temadan gelir; tema değişince vurgu da güncellenir.
                run.SetResourceReference(TextElement.ForegroundProperty, "EslesmeMetinFircasi");
                run.SetResourceReference(TextElement.BackgroundProperty, "EslesmeArkaPlanFircasi");
                tb.Inlines.Add(run);
                mevcut = son;
            }
            else
            {
                mevcut = Math.Max(mevcut, duzgunBas);
            }
        }

        if (mevcut < metin.Length)
        {
            tb.Inlines.Add(new Run(metin.Substring(mevcut)));
        }
    }
}
