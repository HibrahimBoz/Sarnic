namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using Portal.Cekirdek.Dizin;

/// <summary>
/// Önizleme bölmesi için PDF veya görsel belgelerden sayfa görüntüsü üretir.
/// Dosya erişimi ve görüntü çözme işlemleri UI iş parçacığı dışında yürütülür.
/// </summary>
internal static class SayfaGorseli
{
    private static readonly HashSet<string> GoruntuUzantilari = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp", ".gif", ".webp"
    };

    private const long EnBuyukKaynakBayt = 100L * 1024 * 1024;

    private static readonly SemaphoreSlim PdfKilidi = new(1, 1);
    private static string? _sonPdfYolu;
    private static PdfDocument? _sonPdfBelgesi;

    /// <summary>
    /// Uzantının sayfa görüntüsü üretimini destekleyip desteklemediğini döner.
    /// </summary>
    public static bool DestekleniyorMu(string? uzanti, string? yol = null)
    {
        string temiz = UzantiTemizle(uzanti, yol);
        return temiz == "pdf" || (!string.IsNullOrEmpty(temiz) && GoruntuUzantilari.Contains("." + temiz));
    }

    /// <summary>
    /// Belirtilen belge ve sayfa için dondurulmuş (Freeze) bir <see cref="BitmapSource"/> üretir.
    /// Desteklenmeyen tür, bulunmayan veya 100 MB üzerindeki kaynaklarda null döner.
    /// </summary>
    public static Task<BitmapSource?> UretAsync(
        DizinKaynagi kaynak,
        DosyaSonucu dosya,
        int sayfaNo,
        int genislik,
        CancellationToken iptal)
    {
        if (kaynak == null || dosya == null)
        {
            return Task.FromResult<BitmapSource?>(null);
        }

        iptal.ThrowIfCancellationRequested();

        int hedefGenislik = genislik > 0 ? genislik : 360;
        return Task.Run(() => UretArkaPlandaAsync(kaynak, dosya, sayfaNo, hedefGenislik, iptal), iptal);
    }

    private static async Task<BitmapSource?> UretArkaPlandaAsync(
        DizinKaynagi kaynak,
        DosyaSonucu dosya,
        int sayfaNo,
        int genislik,
        CancellationToken iptal)
    {
        iptal.ThrowIfCancellationRequested();

        string uzanti = UzantiTemizle(dosya.Uzanti, dosya.Yol);
        bool pdfMi = uzanti == "pdf";
        bool gorselMi = !string.IsNullOrEmpty(uzanti) && GoruntuUzantilari.Contains("." + uzanti);
        if (!pdfMi && !gorselMi)
        {
            return null;
        }

        string? pdfYolu = null;
        if (pdfMi)
        {
            pdfYolu = BelgeYollari.AranabilirPdf(kaynak.DizinKlasoru, dosya.Sha) ?? dosya.Yol;
        }
        else if (gorselMi)
        {
            pdfYolu = BelgeYollari.AranabilirPdf(kaynak.DizinKlasoru, dosya.Sha);
        }

        iptal.ThrowIfCancellationRequested();

        if (!string.IsNullOrWhiteSpace(pdfYolu) && File.Exists(pdfYolu))
        {
            if (BoyutAsildiMi(pdfYolu))
            {
                return null;
            }

            iptal.ThrowIfCancellationRequested();

            string yerelYol = BelgePenceresi.KopyaHazirla(pdfYolu, dosya.Id, dosya.Sha);
            iptal.ThrowIfCancellationRequested();

            return await PdfSayfasiUretAsync(yerelYol, sayfaNo, genislik, iptal).ConfigureAwait(false);
        }

        if (gorselMi && !string.IsNullOrWhiteSpace(dosya.Yol) && File.Exists(dosya.Yol))
        {
            if (BoyutAsildiMi(dosya.Yol))
            {
                return null;
            }

            iptal.ThrowIfCancellationRequested();
            return GorselYukle(dosya.Yol, genislik, iptal);
        }

        return null;
    }

    private static async Task<BitmapSource?> PdfSayfasiUretAsync(
        string yerelYol,
        int sayfaNo,
        int genislik,
        CancellationToken iptal)
    {
        await PdfKilidi.WaitAsync(iptal).ConfigureAwait(false);
        try
        {
            iptal.ThrowIfCancellationRequested();

            PdfDocument belge;
            if (_sonPdfBelgesi != null &&
                string.Equals(_sonPdfYolu, yerelYol, StringComparison.OrdinalIgnoreCase))
            {
                belge = _sonPdfBelgesi;
            }
            else
            {
                var storageFile = await StorageFile.GetFileFromPathAsync(yerelYol).AsTask(iptal).ConfigureAwait(false);
                iptal.ThrowIfCancellationRequested();

                belge = await PdfDocument.LoadFromFileAsync(storageFile).AsTask(iptal).ConfigureAwait(false);
                iptal.ThrowIfCancellationRequested();

                _sonPdfYolu = yerelYol;
                _sonPdfBelgesi = belge;
            }

            if (sayfaNo < 1 || sayfaNo > (int)belge.PageCount)
            {
                return null;
            }

            using var sayfa = belge.GetPage((uint)(sayfaNo - 1));
            var secenekler = new PdfPageRenderOptions
            {
                DestinationWidth = (uint)Math.Max(50, genislik)
            };

            using var memStream = new InMemoryRandomAccessStream();
            await sayfa.RenderToStreamAsync(memStream, secenekler).AsTask(iptal).ConfigureAwait(false);
            iptal.ThrowIfCancellationRequested();

            memStream.Seek(0);
            using var netStream = memStream.AsStreamForRead();
            using var ms = new MemoryStream();
            await netStream.CopyToAsync(ms, iptal).ConfigureAwait(false);
            iptal.ThrowIfCancellationRequested();

            ms.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();

            iptal.ThrowIfCancellationRequested();
            return bmp;
        }
        finally
        {
            PdfKilidi.Release();
        }
    }

    private static BitmapSource GorselYukle(string yol, int genislik, CancellationToken iptal)
    {
        using var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.Read);
        iptal.ThrowIfCancellationRequested();

        int ozgunGenislik = 0;
        try
        {
            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if (decoder.Frames.Count > 0)
            {
                ozgunGenislik = decoder.Frames[0].PixelWidth;
            }
        }
        catch
        {
            // Üst veri okunamazsa doğrudan tam çözme denenir.
        }

        iptal.ThrowIfCancellationRequested();
        fs.Position = 0;

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        if (ozgunGenislik > genislik)
        {
            bmp.DecodePixelWidth = genislik;
        }

        bmp.StreamSource = fs;
        bmp.EndInit();
        bmp.Freeze();

        iptal.ThrowIfCancellationRequested();
        return bmp;
    }

    private static bool BoyutAsildiMi(string yol)
    {
        var fi = new FileInfo(yol);
        return fi.Length > EnBuyukKaynakBayt;
    }

    private static string UzantiTemizle(string? uzanti, string? yol)
    {
        string ham = !string.IsNullOrWhiteSpace(uzanti)
            ? uzanti
            : (string.IsNullOrWhiteSpace(yol) ? string.Empty : Path.GetExtension(yol));
        return ham.Trim().TrimStart('.').ToLowerInvariant();
    }
}
