namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;
using Portal.Uygulama.Temalar;

/// <summary>
/// Belge görüntüleyici penceresi: PDF veya görüntü belgelerini sayfa sayfa gösterir,
/// sayfa içi arama ve metin vurgulama sunar.
/// </summary>
public partial class BelgePenceresi : Window
{
    private static readonly HashSet<string> GoruntuUzantilari = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp", ".gif", ".webp"
    };

    private const int EnFazlaOnbellek = 8;
    private static int _kopyaTemizligiBasladi;

    private readonly DizinKaynagi _kaynak;
    private readonly long _dosyaId;
    private readonly SayfaDeposu _sayfaDeposu;
    private readonly DosyaSonucu? _dosya;
    private IReadOnlyList<SayfaKaydi> _tumSayfalar = [];
    private readonly List<int> _eslesenSayfalar = [];
    // Arka plan okuması sırasında değişmesin diye yerinde değiştirilmez; yeni sözlükle bütün olarak atanır.
    private Dictionary<int, string> _normMetinOnbellek = [];
    private bool _ceviriGoster;
    private int _eslesmeSurum;
    private int _toplamSayfa;

    private int _aktifSayfaNo;
    private int _zoomYuzde = 100;
    private bool _otomatikSigdir = true;
    private bool _kaydiracProgramatik;
    private PdfDocument? _pdfBelgesi;
    private BitmapSource? _tekGorselBitmap;
    private bool _goruntuDestekleniyor;
    private bool _tekGorselMi;
    private bool _kapandi;

    private int _renderSurum = 0;
    private readonly SemaphoreSlim _renderKilidi = new(1, 1);
    private readonly DispatcherTimer _zoomZamanlayici;
    private readonly DispatcherTimer _belgeAramaZamanlayici;

    private readonly Dictionary<(int Sayfa, int Zoom), BitmapSource> _lruOnbellek = [];
    private readonly LinkedList<(int Sayfa, int Zoom)> _lruSira = [];
    private readonly ArtCraftKatalogu _katalog;
    private (ArtCraftUygulamasi Uygulama, string Yol, bool KopyaMi)? _duzenleHedefi;

    public BelgePenceresi(DizinKaynagi kaynak, long dosyaId, int sayfaNo, string? sorgu, ArtCraftKatalogu? katalog = null,
        bool baslangictaCeviri = false)
    {
        InitializeComponent();
        KaydiriciKosesiniGuncelle();
        TemaYoneticisi.Degisti += TemaYoneticisi_Degisti;
        _ceviriGoster = baslangictaCeviri || KokYapilandirma.CeviriGosterOku();

        _kaynak = kaynak;
        _dosyaId = dosyaId;
        _sayfaDeposu = new SayfaDeposu(_kaynak);
        _dosya = _sayfaDeposu.Dosya(dosyaId);
        _katalog = katalog ?? new ArtCraftKatalogu();

        string baslikAd = _dosya?.Ad ?? dosyaId.ToString();
        Title = !string.IsNullOrWhiteSpace(baslikAd) ? $"{UrunAdi.Etkin} — Belge — {baslikAd}" : $"{UrunAdi.Etkin} — Belge";

        _toplamSayfa = Math.Max(1, _dosya?.SayfaSayisi ?? 1);
        _aktifSayfaNo = Math.Clamp(sayfaNo, 1, Math.Max(1, _toplamSayfa));

        SayfaNoKutusu.Text = _aktifSayfaNo.ToString();
        ToplamSayfaMetni.Text = $"/ {_toplamSayfa}";

        _zoomZamanlayici = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };
        _zoomZamanlayici.Tick += async (_, _) =>
        {
            _zoomZamanlayici.Stop();
            await SayfaGoruntusunuGosterAsync(_aktifSayfaNo);
        };

        _belgeAramaZamanlayici = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _belgeAramaZamanlayici.Tick += async (_, _) =>
        {
            _belgeAramaZamanlayici.Stop();
            await EslesenSayfalariBulAsync();
            MetniGoster(_aktifSayfaNo);
        };

        if (!string.IsNullOrWhiteSpace(sorgu))
        {
            BelgeAramaKutusu.Text = sorgu;
        }
    }

    private async void Pencere_Loaded(object sender, RoutedEventArgs e)
    {
        _tumSayfalar = await Task.Run(() => _sayfaDeposu.Getir(_dosyaId));
        int maxNo = _tumSayfalar.Count > 0 ? _tumSayfalar.Max(s => s.No) : 0;
        _toplamSayfa = Math.Max(_tumSayfalar.Count, Math.Max(maxNo, _dosya?.SayfaSayisi ?? 1));
        _aktifSayfaNo = Math.Clamp(_aktifSayfaNo, 1, Math.Max(1, _toplamSayfa));

        SayfaNoKutusu.Text = _aktifSayfaNo.ToString();
        ToplamSayfaMetni.Text = $"/ {_toplamSayfa}";

        await NormOnbellegiKurAsync();

        await GoruntuSisteminiHazirlaAsync();
        await EslesenSayfalariBulAsync();
        await SayfaGosterAsync(_aktifSayfaNo);

        await Task.Run(() => _ = _katalog.Uygulamalar);
        if (_kapandi || !IsLoaded) return;
        DuzenleDugmesiniGuncelle();
    }

    private async Task GoruntuSisteminiHazirlaAsync()
    {
        if (_dosya == null)
        {
            SolBolmeyiGizle();
            return;
        }

        string uzanti = (_dosya.Uzanti ?? Path.GetExtension(_dosya.Yol)).TrimStart('.').ToLowerInvariant();
        bool isPdf = uzanti == "pdf";
        bool isImage = GoruntuUzantilari.Contains("." + uzanti);

        string? pdfYolu = null;
        if (isPdf)
        {
            string? aranabilir = BelgeYollari.AranabilirPdf(_kaynak.DizinKlasoru, _dosya.Sha);
            pdfYolu = aranabilir ?? _dosya.Yol;
        }
        else if (isImage)
        {
            string? aranabilir = BelgeYollari.AranabilirPdf(_kaynak.DizinKlasoru, _dosya.Sha);
            if (!string.IsNullOrWhiteSpace(aranabilir))
            {
                pdfYolu = aranabilir;
            }
        }

        if (!string.IsNullOrWhiteSpace(pdfYolu) && File.Exists(pdfYolu))
        {
            try
            {
                string yerelYol = await Task.Run(() => KopyaHazirla(pdfYolu, _dosyaId, _dosya?.Sha));
                var storageFile = await StorageFile.GetFileFromPathAsync(yerelYol);
                _pdfBelgesi = await PdfDocument.LoadFromFileAsync(storageFile);
                _goruntuDestekleniyor = true;
                _tekGorselMi = false;
            }
            catch (Exception ex)
            {
                Gunluk.Hata("Belge", $"PDF açılamadı: {pdfYolu}", ex);
                SolHataMetni.Text = "PDF belgesi açılamadı:\n" + ex.Message;
                SolHataKutusu.Visibility = Visibility.Visible;
                _goruntuDestekleniyor = false;
            }
        }
        else if (isImage && File.Exists(_dosya.Yol))
        {
            try
            {
                string gorselYolu = _dosya.Yol;
                _tekGorselBitmap = await Task.Run(() =>
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(gorselYolu);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                });
                _goruntuDestekleniyor = true;
                _tekGorselMi = true;
            }
            catch (Exception ex)
            {
                Gunluk.Hata("Belge", $"Görüntü yüklenemedi: {_dosya.Yol}", ex);
                SolHataMetni.Text = "Görüntü dosyası yüklenemedi:\n" + ex.Message;
                SolHataKutusu.Visibility = Visibility.Visible;
                SayfaGoruntusu.Visibility = Visibility.Collapsed;
                _goruntuDestekleniyor = false;
            }
        }
        else
        {
            SolBolmeyiGizle();
        }
    }

    internal static string KopyaHazirla(string kaynakYol, long dosyaId, string? sha)
    {
        string yerelKlasor = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Sarnic",
            "gorunum");
        Directory.CreateDirectory(yerelKlasor);

        var srcFi = new FileInfo(kaynakYol);
        string anahtar = !string.IsNullOrWhiteSpace(sha)
            ? sha
            : $"{dosyaId}_{Math.Abs(kaynakYol.GetHashCode()):X8}";
        string dosyaAdi = $"{anahtar}_{srcFi.LastWriteTimeUtc.Ticks:X}_{Path.GetFileName(kaynakYol)}";
        string hedefYol = Path.Combine(yerelKlasor, dosyaAdi);

        bool kopyala = true;
        if (File.Exists(hedefYol))
        {
            var dstFi = new FileInfo(hedefYol);
            if (dstFi.Length == srcFi.Length && dstFi.LastWriteTimeUtc == srcFi.LastWriteTimeUtc)
            {
                kopyala = false;
            }
        }

        if (kopyala)
        {
            File.Copy(kaynakYol, hedefYol, true);
            File.SetLastWriteTimeUtc(hedefYol, srcFi.LastWriteTimeUtc);
            File.SetCreationTimeUtc(hedefYol, DateTime.UtcNow);
        }

        // 7 günden eski görüntü önbellek kopyalarını süreç başına bir kez temizle
        if (Interlocked.Exchange(ref _kopyaTemizligiBasladi, 1) == 0)
        {
            string korunanYol = Path.GetFullPath(hedefYol);
            _ = Task.Run(() =>
            {
                try
                {
                    var sinir = DateTime.UtcNow.AddDays(-7);
                    if (Directory.Exists(yerelKlasor))
                    {
                        foreach (var f in Directory.GetFiles(yerelKlasor))
                        {
                            if (string.Equals(Path.GetFullPath(f), korunanYol, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }
                            if (File.GetCreationTimeUtc(f) < sinir)
                            {
                                try { File.Delete(f); } catch { }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Gunluk.Uyari("Belge", "Eski yerel kopyalar temizlenemedi", ex);
                }
            });
        }

        return hedefYol;
    }

    private void SolBolmeyiGizle()
    {
        SolKolon.Width = new GridLength(0);
        SolKolon.MinWidth = 0;
        BolucuKolon.Width = new GridLength(0);
        Bolucu.Visibility = Visibility.Collapsed;
        _goruntuDestekleniyor = false;
    }

    private async Task SayfaGosterAsync(int sayfaNo)
    {
        sayfaNo = Math.Clamp(sayfaNo, 1, Math.Max(1, _toplamSayfa));
        _aktifSayfaNo = sayfaNo;

        SayfaNoKutusu.Text = sayfaNo.ToString();
        ToplamSayfaMetni.Text = $"/ {_toplamSayfa}";
        OncekiSayfaDugmesi.IsEnabled = sayfaNo > 1;
        SonrakiSayfaDugmesi.IsEnabled = sayfaNo < _toplamSayfa;

        MetniGoster(sayfaNo);
        if (_otomatikSigdir)
        {
            GenisligeSigdirHesapla(sayfaNo);
        }
        await SayfaGoruntusunuGosterAsync(sayfaNo);
        EslesmeDurumunuGuncelle();
    }

    private double OzgunSayfaGenisligi(int sayfaNo)
    {
        if (_tekGorselMi)
        {
            return _tekGorselBitmap?.Width ?? 0;
        }

        if (_pdfBelgesi != null && sayfaNo >= 1 && sayfaNo <= (int)_pdfBelgesi.PageCount)
        {
            using var page = _pdfBelgesi.GetPage((uint)(sayfaNo - 1));
            return page.Size.Width;
        }

        return 0;
    }

    private bool GenisligeSigdirHesapla(int sayfaNo)
    {
        if (!_goruntuDestekleniyor) return false;

        double gorunumGenisligi = GoruntuKaydirici.ViewportWidth > 0
            ? GoruntuKaydirici.ViewportWidth
            : GoruntuKaydirici.ActualWidth;
        if (gorunumGenisligi <= 24) return false;

        double ozgunGenislik = OzgunSayfaGenisligi(sayfaNo);
        if (ozgunGenislik <= 0) return false;

        double hamYuzde = (gorunumGenisligi - 24.0) / ozgunGenislik * 100.0;
        double kisitli = Math.Clamp(hamYuzde, YakinlastirmaKaydiraci.Minimum, YakinlastirmaKaydiraci.Maximum);
        int yeniYuzde = (int)Math.Round(kisitli);
        bool degisti = yeniYuzde != _zoomYuzde;

        _zoomYuzde = yeniYuzde;
        if (YakinlastirmaMetni != null)
        {
            YakinlastirmaMetni.Text = $"%{_zoomYuzde}";
        }

        _kaydiracProgramatik = true;
        try
        {
            YakinlastirmaKaydiraci.Value = _zoomYuzde;
        }
        finally
        {
            _kaydiracProgramatik = false;
        }

        return degisti;
    }

    private async Task GenisligeSigdirAsync()
    {
        if (!_goruntuDestekleniyor) return;

        _otomatikSigdir = true;
        GenisligeSigdirHesapla(_aktifSayfaNo);
        _zoomZamanlayici.Stop();
        await SayfaGoruntusunuGosterAsync(_aktifSayfaNo);
    }

    private void KaydiriciKosesiniGuncelle()
    {
        if (TryFindResource("ArkaPlanFircasi") is Brush firca)
        {
            GoruntuKaydirici.Resources[SystemColors.ControlBrushKey] = firca;
        }
    }

    private void TemaYoneticisi_Degisti(object? sender, EventArgs e)
    {
        if (_kapandi) return;
        KaydiriciKosesiniGuncelle();
    }

    private async Task SayfaGoruntusunuGosterAsync(int sayfaNo)
    {
        if (!_goruntuDestekleniyor) return;

        int buSurum = Interlocked.Increment(ref _renderSurum);
        await _renderKilidi.WaitAsync();

        try
        {
            if (buSurum != _renderSurum) return;

            SolHataKutusu.Visibility = Visibility.Collapsed;
            SayfaGoruntusu.Visibility = Visibility.Visible;

            if (_tekGorselMi && _tekGorselBitmap != null)
            {
                SayfaGoruntusu.Source = _tekGorselBitmap;
                double oran = _zoomYuzde / 100.0;
                SayfaGoruntusu.LayoutTransform = new ScaleTransform(oran, oran);
                return;
            }

            if (_pdfBelgesi != null)
            {
                if (sayfaNo < 1 || sayfaNo > (int)_pdfBelgesi.PageCount)
                {
                    if (buSurum == _renderSurum)
                    {
                        SayfaGoruntusu.Source = null;
                    }
                    return;
                }

                var onbellekli = OnbellektenAl(sayfaNo, _zoomYuzde);
                if (onbellekli != null)
                {
                    if (buSurum != _renderSurum) return;
                    SayfaGoruntusu.LayoutTransform = Transform.Identity;
                    SayfaGoruntusu.Source = onbellekli;
                    return;
                }

                try
                {
                    using var page = _pdfBelgesi.GetPage((uint)(sayfaNo - 1));
                    double zoom = _zoomYuzde / 100.0;
                    uint destWidth = (uint)Math.Max(50, Math.Round(page.Size.Width * zoom));
                    var renderOptions = new PdfPageRenderOptions
                    {
                        DestinationWidth = destWidth
                    };

                    using var memStream = new InMemoryRandomAccessStream();
                    await page.RenderToStreamAsync(memStream, renderOptions);
                    memStream.Seek(0);

                    using var netStream = memStream.AsStreamForRead();
                    var ms = new MemoryStream();
                    await netStream.CopyToAsync(ms);
                    ms.Position = 0;

                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();

                    OnbellegeEkle(sayfaNo, _zoomYuzde, bmp);

                    if (buSurum != _renderSurum) return;
                    SayfaGoruntusu.LayoutTransform = Transform.Identity;
                    SayfaGoruntusu.Source = bmp;
                }
                catch (Exception ex)
                {
                    if (buSurum != _renderSurum) return;
                    Gunluk.Hata("Belge", $"Sayfa {sayfaNo} görüntüsü işlenemedi", ex);
                    SolHataMetni.Text = "Sayfa görüntüsü işlenemedi:\n" + ex.Message;
                    SolHataKutusu.Visibility = Visibility.Visible;
                    SayfaGoruntusu.Visibility = Visibility.Collapsed;
                }
            }
        }
        finally
        {
            _renderKilidi.Release();
        }
    }

    private BitmapSource? OnbellektenAl(int sayfa, int zoom)
    {
        if (_lruOnbellek.TryGetValue((sayfa, zoom), out var bmp))
        {
            _lruSira.Remove((sayfa, zoom));
            _lruSira.AddFirst((sayfa, zoom));
            return bmp;
        }
        return null;
    }

    private void OnbellegeEkle(int sayfa, int zoom, BitmapSource bmp)
    {
        if (_lruOnbellek.ContainsKey((sayfa, zoom)))
        {
            _lruSira.Remove((sayfa, zoom));
        }
        else if (_lruSira.Count >= EnFazlaOnbellek)
        {
            var son = _lruSira.Last!.Value;
            _lruSira.RemoveLast();
            _lruOnbellek.Remove(son);
        }

        _lruSira.AddFirst((sayfa, zoom));
        _lruOnbellek[(sayfa, zoom)] = bmp;
    }

    private void MetniGoster(int sayfaNo)
    {
        var sayfa = _tumSayfalar.FirstOrDefault(s => s.No == sayfaNo)
                    ?? _sayfaDeposu.Getir(_dosyaId, sayfaNo);

        if (sayfa == null)
        {
            OcrBilgiKutusu.Visibility = Visibility.Collapsed;
            CeviriPaneli.Visibility = Visibility.Collapsed;
            SayfaMetniBlok.Inlines.Clear();
            SayfaMetniBlok.Text = "(Bu sayfa için metin bulunamadı)";
            return;
        }

        if (string.Equals(sayfa.Kaynak, "ocr", StringComparison.OrdinalIgnoreCase))
        {
            OcrBilgiKutusu.Visibility = Visibility.Visible;
            if (sayfa.Guven.HasValue)
            {
                int yuzde = sayfa.Guven.Value <= 1.0
                    ? (int)Math.Round(sayfa.Guven.Value * 100)
                    : (int)Math.Round(sayfa.Guven.Value);
                OcrBilgiMetni.Text = $"OCR · güven %{yuzde}";
            }
            else
            {
                OcrBilgiMetni.Text = "OCR";
            }
        }
        else
        {
            OcrBilgiKutusu.Visibility = Visibility.Collapsed;
        }

        bool ceviriVar = !string.IsNullOrWhiteSpace(sayfa.Ceviri);
        CeviriPaneli.Visibility = ceviriVar ? Visibility.Visible : Visibility.Collapsed;
        CeviriGecisDugmesi.IsChecked = _ceviriGoster;
        CeviriUyariMetni.Visibility = ceviriVar && _ceviriGoster ? Visibility.Visible : Visibility.Collapsed;

        SayfaMetniBlok.Inlines.Clear();
        string metin = GosterilenMetin(sayfa);
        string aranan = BelgeAramaKutusu.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(aranan))
        {
            SayfaMetniBlok.Inlines.Add(new Run(metin));
            return;
        }

        string[] kelimeler = TrNormalizasyon.Kelimeler(aranan);
        if (kelimeler.Length == 0)
        {
            SayfaMetniBlok.Inlines.Add(new Run(metin));
            return;
        }

        var vurgular = MetinEsleme.Vurgula(metin, kelimeler);
        if (vurgular.Length == 0)
        {
            SayfaMetniBlok.Inlines.Add(new Run(metin));
            return;
        }

        int mevcut = 0;
        foreach (var (bas, uz) in vurgular)
        {
            if (bas < 0 || uz <= 0 || bas >= metin.Length) continue;

            int duzgunBas = Math.Max(mevcut, bas);
            if (duzgunBas > mevcut)
            {
                SayfaMetniBlok.Inlines.Add(new Run(metin.Substring(mevcut, duzgunBas - mevcut)));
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
                SayfaMetniBlok.Inlines.Add(run);
                mevcut = son;
            }
            else
            {
                mevcut = Math.Max(mevcut, duzgunBas);
            }
        }

        if (mevcut < metin.Length)
        {
            SayfaMetniBlok.Inlines.Add(new Run(metin.Substring(mevcut)));
        }
    }

    /// <summary>
    /// Türkçe görünümde çevirisi olan sayfanın çevirisi, yoksa özgün metni.
    /// </summary>
    private string GosterilenMetin(SayfaKaydi sayfa) => GosterilenMetin(sayfa, _ceviriGoster);

    private static string GosterilenMetin(SayfaKaydi sayfa, bool ceviri)
    {
        return ceviri && !string.IsNullOrWhiteSpace(sayfa.Ceviri) ? sayfa.Ceviri! : sayfa.Metin ?? string.Empty;
    }

    private async Task NormOnbellegiKurAsync()
    {
        var sayfalar = _tumSayfalar;
        bool ceviri = _ceviriGoster;
        _normMetinOnbellek = await Task.Run(() =>
        {
            var sozluk = new Dictionary<int, string>();
            foreach (var s in sayfalar)
            {
                string metin = GosterilenMetin(s, ceviri);
                if (!string.IsNullOrEmpty(metin))
                {
                    sozluk[s.No] = TrNormalizasyon.Normalle(metin);
                }
            }

            return sozluk;
        });
    }

    private async void CeviriGecisDugmesi_Click(object sender, RoutedEventArgs e)
    {
        _ceviriGoster = CeviriGecisDugmesi.IsChecked == true;
        KokYapilandirma.CeviriGosterKaydet(_ceviriGoster);
        // Pencere içi arama geçerli görünümün metninde çalışır.
        await NormOnbellegiKurAsync();
        await EslesenSayfalariBulAsync();
        MetniGoster(_aktifSayfaNo);
    }

    private void BelgeAramaKutusu_TextChanged(object sender, TextChangedEventArgs e)
    {
        _belgeAramaZamanlayici.Stop();
        _belgeAramaZamanlayici.Start();
    }

    private async Task EslesenSayfalariBulAsync()
    {
        int surum = ++_eslesmeSurum;
        _eslesenSayfalar.Clear();
        string aranan = BelgeAramaKutusu.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(aranan))
        {
            EslesmeDurumMetni.Text = string.Empty;
            return;
        }

        string[] kelimeler = TrNormalizasyon.Kelimeler(aranan);
        if (kelimeler.Length == 0)
        {
            EslesmeDurumMetni.Text = string.Empty;
            return;
        }

        var sayfalar = _tumSayfalar;
        var normOnbellek = _normMetinOnbellek;
        bool ceviri = _ceviriGoster;
        var eslesenler = await Task.Run(() =>
        {
            var sonuc = new List<int>();
            foreach (var sayfa in sayfalar)
            {
                string norm = normOnbellek.TryGetValue(sayfa.No, out var cachedNorm)
                    ? cachedNorm
                    : TrNormalizasyon.Normalle(GosterilenMetin(sayfa, ceviri));

                bool onEslesme = false;
                foreach (var k in kelimeler)
                {
                    if (norm.Contains(k, StringComparison.Ordinal))
                    {
                        onEslesme = true;
                        break;
                    }
                }

                if (onEslesme)
                {
                    var vurgular = MetinEsleme.Vurgula(GosterilenMetin(sayfa, ceviri), kelimeler);
                    if (vurgular.Length > 0)
                    {
                        sonuc.Add(sayfa.No);
                    }
                }
            }
            return sonuc;
        });

        if (surum != _eslesmeSurum)
        {
            return;  // Bu arada yeni arama başladı; eski sonuç yazılmaz.
        }

        _eslesenSayfalar.Clear();
        _eslesenSayfalar.AddRange(eslesenler);
        EslesmeDurumunuGuncelle();
    }

    private void EslesmeDurumunuGuncelle()
    {
        if (_eslesenSayfalar.Count == 0)
        {
            string aranan = BelgeAramaKutusu.Text?.Trim() ?? string.Empty;
            EslesmeDurumMetni.Text = string.IsNullOrWhiteSpace(aranan) ? string.Empty : "Eşleşme yok";
            return;
        }

        int sira = _eslesenSayfalar.IndexOf(_aktifSayfaNo);
        if (sira >= 0)
        {
            EslesmeDurumMetni.Text = $"{sira + 1} / {_eslesenSayfalar.Count}";
        }
        else
        {
            EslesmeDurumMetni.Text = $"{_eslesenSayfalar.Count} sayfa";
        }
    }

    private async void SonrakiEslesme()
    {
        if (_eslesenSayfalar.Count == 0) return;

        int sonraki = _eslesenSayfalar.FirstOrDefault(n => n > _aktifSayfaNo);
        if (sonraki == 0)
        {
            sonraki = _eslesenSayfalar[0];
        }

        await SayfaGosterAsync(sonraki);
    }

    private async void OncekiEslesme()
    {
        if (_eslesenSayfalar.Count == 0) return;

        int onceki = _eslesenSayfalar.LastOrDefault(n => n < _aktifSayfaNo);
        if (onceki == 0)
        {
            onceki = _eslesenSayfalar[^1];
        }

        await SayfaGosterAsync(onceki);
    }

    private async void OncekiSayfaDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_aktifSayfaNo > 1)
        {
            await SayfaGosterAsync(_aktifSayfaNo - 1);
        }
    }

    private async void SonrakiSayfaDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_aktifSayfaNo < _toplamSayfa)
        {
            await SayfaGosterAsync(_aktifSayfaNo + 1);
        }
    }

    private async void SayfaNoKutusu_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (int.TryParse(SayfaNoKutusu.Text, out int no))
            {
                await SayfaGosterAsync(no);
            }
            else
            {
                SayfaNoKutusu.Text = _aktifSayfaNo.ToString();
            }
            e.Handled = true;
        }
    }

    private void YakinlastirmaKaydiraci_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _kaydiracProgramatik) return;

        _otomatikSigdir = false;
        _zoomYuzde = (int)Math.Round(YakinlastirmaKaydiraci.Value);
        if (YakinlastirmaMetni != null)
        {
            YakinlastirmaMetni.Text = $"%{_zoomYuzde}";
        }

        _zoomZamanlayici.Stop();
        _zoomZamanlayici.Start();
    }

    private async void GenisligeSigdirDugmesi_Click(object sender, RoutedEventArgs e)
    {
        await GenisligeSigdirAsync();
    }

    private void GoruntuKaydirici_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || _kapandi || !_otomatikSigdir || !_goruntuDestekleniyor || !e.WidthChanged) return;

        if (GenisligeSigdirHesapla(_aktifSayfaNo))
        {
            _zoomZamanlayici.Stop();
            _zoomZamanlayici.Start();
        }
    }

    private void BelgeAramaKutusu_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SonrakiEslesme();
            e.Handled = true;
        }
    }

    private void OncekiEslesmeDugmesi_Click(object sender, RoutedEventArgs e)
    {
        OncekiEslesme();
    }

    private void SonrakiEslesmeDugmesi_Click(object sender, RoutedEventArgs e)
    {
        SonrakiEslesme();
    }

    private void DuzenleDugmesiniGuncelle()
    {
        if (_dosya == null)
        {
            DuzenleDugmesi.Visibility = Visibility.Collapsed;
            _duzenleHedefi = null;
            return;
        }

        string ozgunUzanti = _dosya.Uzanti ?? Path.GetExtension(_dosya.Yol);
        var ozgunUygulamalar = _katalog.UzantiIcin(ozgunUzanti);
        if (ozgunUygulamalar.Count > 0)
        {
            var u = ozgunUygulamalar[0];
            DuzenleDugmesi.Content = $"Düzenle ({u.Ad})";
            DuzenleDugmesi.Visibility = Visibility.Visible;
            _duzenleHedefi = (u, _dosya.Yol, false);
            return;
        }

        string? duzenlenebilirYol = BelgeYollari.Duzenlenebilir(_kaynak.DizinKlasoru, _dosya.Sha);
        if (!string.IsNullOrWhiteSpace(duzenlenebilirYol))
        {
            string kopyaUzanti = Path.GetExtension(duzenlenebilirYol);
            var kopyaUygulamalar = _katalog.UzantiIcin(kopyaUzanti);
            if (kopyaUygulamalar.Count > 0)
            {
                var u = kopyaUygulamalar[0];
                DuzenleDugmesi.Content = $"Düzenle ({u.Ad})";
                DuzenleDugmesi.Visibility = Visibility.Visible;
                _duzenleHedefi = (u, duzenlenebilirYol, true);
                return;
            }
        }

        DuzenleDugmesi.Visibility = Visibility.Collapsed;
        _duzenleHedefi = null;
    }

    private void DuzenleDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_duzenleHedefi == null || _dosya == null) return;

        var (uygulama, yol, kopyaMi) = _duzenleHedefi.Value;
        string hedefDosya = yol;

        if (kopyaMi)
        {
            // Düzenlenebilir kopya maddesi soru sormaz
            try
            {
                hedefDosya = ArtCraftKatalogu.DuzenlenebilirKopyaHazirla(yol, _dosya.Ad);
            }
            catch (Exception ex)
            {
                Ileti.Goster(this, "Kopya hazırlanamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }
        else
        {
            // ÖZGÜN arşiv dosyası: Soru penceresi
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

            if (sonuc == MessageBoxResult.Yes)
            {
                try
                {
                    hedefDosya = ArtCraftKatalogu.DuzenlenebilirKopyaHazirla(yol, _dosya.Ad);
                }
                catch (Exception ex)
                {
                    Ileti.Goster(this, "Kopya hazırlanamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }
        }

        try
        {
            Process.Start(ArtCraftKatalogu.AcmaBilgisi(uygulama, hedefDosya));
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Uygulama başlatılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AsliniAcDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_dosya == null || string.IsNullOrWhiteSpace(_dosya.Yol) || !File.Exists(_dosya.Yol))
        {
            Ileti.Goster(this, "Özgün dosya bulunamadı.", "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_dosya.Yol) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Dosya açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void KlasorunuAcDugmesi_Click(object sender, RoutedEventArgs e)
    {
        if (_dosya == null || string.IsNullOrWhiteSpace(_dosya.Yol)) return;

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_dosya.Yol}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Klasör açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Pencere_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.PageUp)
        {
            if (_aktifSayfaNo > 1)
            {
                _ = SayfaGosterAsync(_aktifSayfaNo - 1);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.PageDown)
        {
            if (_aktifSayfaNo < _toplamSayfa)
            {
                _ = SayfaGosterAsync(_aktifSayfaNo + 1);
            }
            e.Handled = true;
        }
        else if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            BelgeAramaKutusu.Focus();
            BelgeAramaKutusu.SelectAll();
            e.Handled = true;
        }
        else if ((e.Key == Key.D0 || e.Key == Key.NumPad0) && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            _ = GenisligeSigdirAsync();
            e.Handled = true;
        }
        else if (e.Key == Key.F3)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                OncekiEslesme();
            }
            else
            {
                SonrakiEslesme();
            }
            e.Handled = true;
        }
    }

    private void Pencere_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _kapandi = true;
        TemaYoneticisi.Degisti -= TemaYoneticisi_Degisti;
        _zoomZamanlayici.Stop();
        _belgeAramaZamanlayici.Stop();
        _renderKilidi.Dispose();
        _pdfBelgesi = null;
        _tekGorselBitmap = null;
        _lruOnbellek.Clear();
        _lruSira.Clear();
    }
}
