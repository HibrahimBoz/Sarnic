namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Arama penceresinin durumu ve iş akışı: sorgu, sonuçlar, kök klasör, dizin kaynağı ve indeksleme.
/// Pencereyi tanımaz; ekrana özellik bildirimleri, listeler ve <see cref="SonuclarDegisti"/> ile yansır.
/// Bütün üyeleri, modeli kuran arayüz iş parçacığında kullanılır.
/// </summary>
public sealed partial class AramaGorunumModeli : INotifyPropertyChanged, IDisposable
{
    private const string KismiHataIletisi = "Aramanın bir bölümü başarısız oldu. Açmak istediğiniz sonucu seçin.";
    private const string BosSonucBasligi = "Arama Sonuçları";
    private const int TumuGrupSiniri = 10;

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private readonly DispatcherTimer _aramaZamanlayici;
    private readonly DispatcherTimer _dizinZamanlayici;

    private string _metin = string.Empty;
    private string _durumMetni = "Hazır";
    private string _sonucBasligi = BosSonucBasligi;
    private Visibility _aramaCizgisi = Visibility.Hidden;
    private AramaBosDurumu? _bosDurum;

    private CancellationTokenSource? _aramaCts;
    private Task<bool>? _surenArama;
    private string? _surenAramaSorgusu;
    private string? _hataDetayi;
    private bool _kismiHataGosteriliyor;
    private long _metinNesli;
    private bool _enterBekliyor;
    private long _enterNesli;
    private Siralama _dosyaSiralama = new(SiralamaAlani.Ilgi, false);

    public AramaGorunumModeli(string kokKlasor)
    {
        KokKlasor = kokKlasor;
        Motor = MotorOlustur(kokKlasor);
        BosDurumuGuncelle();

        _aramaZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _aramaZamanlayici.Tick += async (_, _) =>
        {
            _aramaZamanlayici.Stop();
            await AraAsync();
        };

        DizinKaynagiKur();
        _dizinZamanlayici = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        _dizinZamanlayici.Tick += DizinZamanlayici_Tick;
        _dizinZamanlayici.Start();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Sonuç listeleri yenilendi ya da boşaltıldı; seçim ve önizleme artık geçersiz.
    /// </summary>
    public event EventHandler? SonuclarDegisti;

    public ObservableCollection<SonucGorunumu> Videolar { get; } = [];
    public ObservableCollection<DosyaGorunumu> Dosyalar { get; } = [];
    public ObservableCollection<BelgeSonucGorunumu> Belgeler { get; } = [];

    /// <summary>Tümü sekmesindeki kısa listeler: her türün ilk on sonucu.</summary>
    public ObservableCollection<SonucGorunumu> TumuVideolar { get; } = [];
    public ObservableCollection<DosyaGorunumu> TumuDosyalar { get; } = [];
    public ObservableCollection<BelgeSonucGorunumu> TumuBelgeler { get; } = [];

    /// <summary>
    /// Ara kutusundaki metin. Değişince kısa bir beklemeden sonra arama kendiliğinden başlar.
    /// </summary>
    public string Metin
    {
        get => _metin;
        set
        {
            if (!Ata(ref _metin, value ?? string.Empty))
            {
                return;
            }

            Bildir(nameof(KisayolIpucuGorunurluk));
            Bildir(nameof(TemizleGorunurluk));
            _metinNesli++;
            _aramaZamanlayici.Stop();
            _aramaZamanlayici.Start();
        }
    }

    public Visibility KisayolIpucuGorunurluk => Goster(_metin.Length == 0);
    public Visibility TemizleGorunurluk => Goster(_metin.Length > 0);

    /// <summary>Durum çubuğundaki işlem metni.</summary>
    public string DurumMetni
    {
        get => _durumMetni;
        private set => Ata(ref _durumMetni, value);
    }

    /// <summary>Ara kutusunun altındaki ince çizgi yalnız arama sürerken görünür.</summary>
    public Visibility AramaCizgisi
    {
        get => _aramaCizgisi;
        private set => Ata(ref _aramaCizgisi, value);
    }

    /// <summary>Ekrandaki sonuçların sorgusu; sonuç yoksa boş.</summary>
    public string SonSorgu { get; private set; } = string.Empty;

    /// <summary>Son aramanın bir bölümü başarısız olduysa true; bu durumda sonuç kendiliğinden açılmaz.</summary>
    public bool HataVar { get; private set; }

    /// <summary>Ekrandaki sonuçlar kutudaki sorgunun sonucuysa true.</summary>
    public bool SonuclarGuncel => string.Equals(Metin.Trim(), SonSorgu, StringComparison.Ordinal) && _aramaCts == null;

    /// <summary>Yazma beklemesi, arama ya da Enter ile açma sürüyorsa true.</summary>
    internal bool AramaBekliyor =>
        _aramaZamanlayici.IsEnabled || _aramaCts != null || _surenArama != null || _enterBekliyor;

    public string TumuBasligi => $"Tümü ({Dosyalar.Count + Belgeler.Count + Videolar.Count})";
    public string DosyalarBasligi => $"Dosyalar ({Dosyalar.Count})";
    public string BelgelerBasligi => $"Belgeler ({Belgeler.Count})";
    public string VideolarBasligi => $"Videolar ({Videolar.Count})";

    public string TumDosyalarMetni => $"Tümünü göster ({Dosyalar.Count})";
    public string TumBelgelerMetni => $"Tümünü göster ({Belgeler.Count})";
    public string TumVideolarMetni => $"Tümünü göster ({Videolar.Count})";

    public Visibility DosyalarKartiGorunurluk => Goster(Dosyalar.Count > 0);
    public Visibility BelgelerKartiGorunurluk => Goster(Belgeler.Count > 0);
    public Visibility VideolarKartiGorunurluk => Goster(Videolar.Count > 0);

    public string SonucBasligi
    {
        get => _sonucBasligi;
        private set => Ata(ref _sonucBasligi, value);
    }

    /// <summary>Tümü sekmesinde sonuç yokken gösterilen karşılama ya da yönlendirme; sonuç varsa null.</summary>
    public AramaBosDurumu? BosDurum
    {
        get => _bosDurum;
        private set
        {
            if (Ata(ref _bosDurum, value))
            {
                Bildir(nameof(BosDurumGorunurluk));
            }
        }
    }

    public Visibility BosDurumGorunurluk => Goster(BosDurum != null);

    /// <summary>
    /// Kutudaki sorguyu hemen arar. Sonuçlar ekrana yansıdıysa true; yeni bir arama araya girdiyse
    /// ya da arama hata verdiyse false döner.
    /// </summary>
    public Task<bool> AraAsync()
    {
        Task<bool> gorev = AraIcAsync();
        if (!gorev.IsCompleted)
        {
            _surenArama = gorev;
        }
        return gorev;
    }

    private async Task<bool> AraIcAsync()
    {
        if (_aramaCts != null)
        {
            _aramaCts.Cancel();
            _aramaCts.Dispose();
            _aramaCts = null;
        }

        string sorgu = Metin.Trim();
        _surenAramaSorgusu = sorgu;

        if (string.IsNullOrWhiteSpace(sorgu))
        {
            _surenAramaSorgusu = null;
            _surenArama = null;
            AramaCizgisi = Visibility.Hidden;
            SonuclariBosalt();
            return true;
        }

        var cts = new CancellationTokenSource();
        _aramaCts = cts;
        var iptal = cts.Token;
        AramaCizgisi = Visibility.Visible;

        try
        {
            var birlesik = new BirlesikArama(Motor, Dizin);
            var sonuclar = await birlesik.AraAsync(sorgu, turBasinaEnFazla: 1000, iptal: iptal, dosyaSiralama: _dosyaSiralama);
            iptal.ThrowIfCancellationRequested();

            Doldur(Videolar, sonuclar.Videolar.Select(v => new SonucGorunumu(v)));
            Doldur(Dosyalar, sonuclar.Dosyalar.Select(d => new DosyaGorunumu(d)));
            Doldur(Belgeler, sonuclar.Belgeler.Select(b => new BelgeSonucGorunumu(b)));
            Doldur(TumuVideolar, Videolar.Take(TumuGrupSiniri));
            Doldur(TumuDosyalar, Dosyalar.Take(TumuGrupSiniri));
            Doldur(TumuBelgeler, Belgeler.Take(TumuGrupSiniri));

            SonSorgu = sorgu;
            HataVar = sonuclar.HataVar;
            _hataDetayi = sonuclar.HataVar ? sonuclar.DizinIletisi : null;
            SonucBasligi = $"{BosSonucBasligi} ({Videolar.Count})";
            SonuclariBildir();

            if (HataVar)
            {
                KismiHatayiGoster();
            }
            else
            {
                KismiHatayiTemizle();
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
                Gunluk.Hata("Arama", "Arama başarısız", ex);
                DurumMetni = "Arama hatası: " + ex.Message;
            }
            return false;
        }
        finally
        {
            if (ReferenceEquals(_aramaCts, cts))
            {
                _aramaCts.Dispose();
                _aramaCts = null;
                _surenAramaSorgusu = null;
                _surenArama = null;
                AramaCizgisi = Visibility.Hidden;
            }
        }
    }

    /// <summary>
    /// Enter'a basıldığında kutudaki sorgunun sonucunu bekler, sonuç hâlâ geçerliyse
    /// <paramref name="ilkSonucuAc"/> çağrılır. Bu arada metin değişirse hiçbir şey açılmaz.
    /// </summary>
    public async Task EnterIleAraAsync(Action ilkSonucuAc)
    {
        string sorgu = Metin.Trim();
        _aramaZamanlayici.Stop();

        long nesil = _metinNesli;
        if (_enterBekliyor && _enterNesli == nesil)
        {
            return;
        }

        _enterBekliyor = true;
        _enterNesli = nesil;

        try
        {
            Task<bool> arama = _surenArama != null && string.Equals(_surenAramaSorgusu, sorgu, StringComparison.Ordinal)
                ? _surenArama
                : AraAsync();

            if (!await arama || _enterNesli != nesil || _metinNesli != nesil)
            {
                return;
            }

            string simdiki = Metin.Trim();
            if (!string.Equals(simdiki, sorgu, StringComparison.Ordinal) ||
                !string.Equals(SonSorgu, simdiki, StringComparison.Ordinal))
            {
                return;
            }

            if (HataVar)
            {
                KismiHatayiGoster();
                return;
            }

            ilkSonucuAc();
        }
        finally
        {
            if (_enterNesli == nesil)
            {
                _enterBekliyor = false;
            }
        }
    }

    /// <summary>Yazma beklemesini keser; ekrandaki sonuç zaten güncelken gereksiz aramayı önler.</summary>
    public void BeklemeyiKes() => _aramaZamanlayici.Stop();

    /// <summary>
    /// Dosya sonuçlarını verilen alana göre sıralar; aynı alan yeniden seçilirse yönü çevirir.
    /// </summary>
    public async Task DosyalariSiralaAsync(SiralamaAlani alan)
    {
        _dosyaSiralama = new Siralama(alan, _dosyaSiralama.Alan == alan && !_dosyaSiralama.Azalan);
        if (Dizin?.Durum == DizinDurumu.Hazir)
        {
            await AraAsync();
        }
    }

    /// <summary>Son aramanın bir bölümünün başarısız olduğunu durum çubuğunda (yeniden) gösterir.</summary>
    public void KismiHatayiGoster()
    {
        DurumMetni = string.IsNullOrWhiteSpace(_hataDetayi)
            ? KismiHataIletisi
            : $"{KismiHataIletisi} ({_hataDetayi})";
        _kismiHataGosteriliyor = true;
    }

    private void KismiHatayiTemizle()
    {
        if (!_kismiHataGosteriliyor)
        {
            return;
        }

        _kismiHataGosteriliyor = false;
        if (!IndekslemeSuruyor)
        {
            DurumMetni = BostaDurumMetni();
        }
    }

    private void SurenAramayiIptalEt()
    {
        _aramaZamanlayici.Stop();
        AramaCizgisi = Visibility.Hidden;
        if (_aramaCts != null)
        {
            _aramaCts.Cancel();
            _aramaCts.Dispose();
            _aramaCts = null;
        }
        _surenArama = null;
        _surenAramaSorgusu = null;
        _metinNesli++;
    }

    private void SonuclariBosalt()
    {
        Videolar.Clear();
        Dosyalar.Clear();
        Belgeler.Clear();
        TumuVideolar.Clear();
        TumuDosyalar.Clear();
        TumuBelgeler.Clear();

        SonSorgu = string.Empty;
        HataVar = false;
        _hataDetayi = null;
        KismiHatayiTemizle();
        SonucBasligi = BosSonucBasligi;
        SonuclariBildir();
    }

    private void SonuclariBildir()
    {
        BosDurumuGuncelle();
        Bildir(nameof(TumuBasligi));
        Bildir(nameof(DosyalarBasligi));
        Bildir(nameof(BelgelerBasligi));
        Bildir(nameof(VideolarBasligi));
        Bildir(nameof(TumDosyalarMetni));
        Bildir(nameof(TumBelgelerMetni));
        Bildir(nameof(TumVideolarMetni));
        Bildir(nameof(DosyalarKartiGorunurluk));
        Bildir(nameof(BelgelerKartiGorunurluk));
        Bildir(nameof(VideolarKartiGorunurluk));
        SonuclarDegisti?.Invoke(this, EventArgs.Empty);
    }

    private void BosDurumuGuncelle()
    {
        if (Dosyalar.Count + Belgeler.Count + Videolar.Count > 0)
        {
            BosDurum = null;
        }
        else if (SonSorgu.Length == 0)
        {
            BosDurum = AramaBosDurumu.Karsilama;
        }
        else if (HataVar)
        {
            BosDurum = new AramaBosDurumu(
                "\uE783",
                "Arama tamamlanamadı",
                "Dizinin bir kısmına ulaşılamadı. Ayrıntı alttaki durum çubuğunda.");
        }
        else if (IndekslemeSuruyor)
        {
            BosDurum = new AramaBosDurumu(
                "\uE721",
                $"“{SonSorgu}” için henüz sonuç yok",
                "Videolar hâlâ indeksleniyor. Bitince sonuçlar kendiliğinden yenilenir.");
        }
        else if (_indekslemeDurduruldu)
        {
            BosDurum = new AramaBosDurumu(
                "\uE721",
                $"“{SonSorgu}” için sonuç bulunamadı",
                "İndeksleme yarıda durdurulduğu için bazı videolarda aranmadı. Yukarıdaki Devam et düğmesiyle tamamlayabilirsiniz.");
        }
        else
        {
            BosDurum = new AramaBosDurumu(
                "\uE721",
                $"“{SonSorgu}” için sonuç bulunamadı",
                "Daha kısa ya da farklı bir sözcük deneyin.");
        }
    }

    public void Dispose()
    {
        _dizinZamanlayici.Stop();
        SurenAramayiIptalEt();
        IndekslemeyiBirak();

        Dizin?.Dispose();
        Dizin = null;
        (Motor as IDisposable)?.Dispose();
    }

    private static void Doldur<T>(ObservableCollection<T> hedef, IEnumerable<T> kaynak)
    {
        hedef.Clear();
        foreach (var oge in kaynak)
        {
            hedef.Add(oge);
        }
    }

    private static Visibility Goster(bool gorunur) => gorunur ? Visibility.Visible : Visibility.Collapsed;

    private bool Ata<T>(ref T alan, T deger, [CallerMemberName] string? ad = null)
    {
        if (EqualityComparer<T>.Default.Equals(alan, deger))
        {
            return false;
        }

        alan = deger;
        Bildir(ad);
        return true;
    }

    private void Bildir(string? ad) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ad));
}

/// <summary>
/// Tümü sekmesinde sonuç yokken gösterilen simge, başlık ve yönlendirme.
/// </summary>
public sealed record AramaBosDurumu(string Simge, string Baslik, string Aciklama, bool KisayollarVar = false)
{
    public static AramaBosDurumu Karsilama { get; } = new(
        "\uE721",
        "Aramaya başlayın",
        "Tek sorgu dosya adlarında, belge sayfalarında ve video konuşmalarında birlikte aranır.",
        KisayollarVar: true);

    public Visibility KisayollarGorunurluk => KisayollarVar ? Visibility.Visible : Visibility.Collapsed;
}
