using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace Portal.ArayuzTestleri.Altyapi;

/// <summary>
/// Arka plan iş parçacığından Win32 EnumWindows ile #32770 MessageBox pencerelerini yakalayıp
/// WM_COMMAND göndererek yanıtlayan ve açılan diyalogları sayan yardımcı.
/// Beklenmeyen diyaloglar testi asmasın diye Cancel/OK/No ile kapatılır ve başarısızlık olarak kaydedilir.
/// </summary>
public sealed class MessageBoxYanitlayici : IDisposable
{
    public const int IdOk = 1;
    public const int IdCancel = 2;
    public const int IdYes = 6;
    public const int IdNo = 7;

    private const uint WmCommand = 0x0111;

    public sealed record GorulenDiyalog(string Baslik, string Metin, int GonderilenKomut, bool BeklenenMi);
    private sealed record BeklenenKural(string BaslikIcerir, int YanitId);

    private readonly ConcurrentQueue<BeklenenKural> _kurallar = new();
    private readonly List<GorulenDiyalog> _gorulenler = [];
    private readonly List<GorulenDiyalog> _beklenmeyenler = [];
    private readonly HashSet<IntPtr> _aktifPencereler = [];
    private readonly object _kilit = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _izleyici;
    private readonly uint _kendiPid = (uint)Environment.ProcessId;
    private bool _disposed;

    public MessageBoxYanitlayici()
    {
        _izleyici = new Thread(Izle)
        {
            IsBackground = true,
            Name = "MessageBoxYanitlayici"
        };
        _izleyici.Start();
    }

    public int AcilanDiyalogSayisi
    {
        get
        {
            lock (_kilit)
            {
                return _gorulenler.Count;
            }
        }
    }

    public IReadOnlyList<GorulenDiyalog> GorulenDiyaloglar
    {
        get
        {
            lock (_kilit)
            {
                return _gorulenler.ToArray();
            }
        }
    }

    public IReadOnlyList<GorulenDiyalog> BeklenmeyenDiyaloglar
    {
        get
        {
            lock (_kilit)
            {
                return _beklenmeyenler.ToArray();
            }
        }
    }

    public void KuralEkle(string baslikIcerir, int yanitId)
    {
        ArgumentNullException.ThrowIfNull(baslikIcerir);
        _kurallar.Enqueue(new BeklenenKural(baslikIcerir, yanitId));
    }

    public void BeklenmeyenYokDogrula()
    {
        var beklenmeyenler = BeklenmeyenDiyaloglar;
        if (beklenmeyenler.Count > 0)
        {
            string detay = string.Join("; ", beklenmeyenler.Select(d => $"[{d.Baslik}] '{d.Metin}' (komut={d.GonderilenKomut})"));
            Assert.Fail($"Beklenmeyen MessageBox açıldı ({beklenmeyenler.Count}): {detay}");
        }
    }

    public void TumKurallarIslendiDogrula()
    {
        BeklenmeyenYokDogrula();
        Assert.True(_kurallar.IsEmpty, $"Beklenen {_kurallar.Count} MessageBox kuralı tetiklenmedi.");
    }

    private void Izle()
    {
        var token = _cts.Token;
        while (!token.IsCancellationRequested)
        {
            try
            {
                TaramaYap();
            }
            catch
            {
                // Arka plan taramasında geçici Win32 hatalarını yut
            }

            if (token.WaitHandle.WaitOne(15))
            {
                break;
            }
        }
    }

    private void TaramaYap()
    {
        var gorunenDiyaloglar = new List<IntPtr>();

        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
            {
                return true;
            }

            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != _kendiPid)
            {
                return true;
            }

            if (!string.Equals(SinifAdiAl(hwnd), "#32770", StringComparison.Ordinal))
            {
                return true;
            }

            gorunenDiyaloglar.Add(hwnd);
            return true;
        }, IntPtr.Zero);

        _aktifPencereler.IntersectWith(gorunenDiyaloglar);

        foreach (var hwnd in gorunenDiyaloglar)
        {
            if (_aktifPencereler.Contains(hwnd))
            {
                continue;
            }

            if (!DugmeHazirMi(hwnd))
            {
                continue;
            }

            _aktifPencereler.Add(hwnd);

            string baslik = PencereMetniAl(hwnd);
            string icerik = DiyalogMetniAl(hwnd);

            if (_kurallar.TryPeek(out var kural) &&
                (string.IsNullOrEmpty(kural.BaslikIcerir) ||
                 baslik.Contains(kural.BaslikIcerir, StringComparison.OrdinalIgnoreCase)) &&
                KuralDugmesiBul(hwnd, kural.YanitId, out int gonderilecekId, out IntPtr kuralDugmesi))
            {
                _kurallar.TryDequeue(out _);
                PostMessage(hwnd, WmCommand, (IntPtr)gonderilecekId, kuralDugmesi);

                lock (_kilit)
                {
                    _gorulenler.Add(new GorulenDiyalog(baslik, icerik, gonderilecekId, true));
                }
            }
            else
            {
                int kapatKomutu = KapatmaKomutuSec(hwnd);
                IntPtr dugme = GetDlgItem(hwnd, kapatKomutu);
                PostMessage(hwnd, WmCommand, (IntPtr)kapatKomutu, dugme);

                var kayit = new GorulenDiyalog(baslik, icerik, kapatKomutu, false);
                lock (_kilit)
                {
                    _gorulenler.Add(kayit);
                    _beklenmeyenler.Add(kayit);
                }
            }
        }
    }

    private static bool KuralDugmesiBul(IntPtr hwnd, int yanitId, out int gonderilecekId, out IntPtr dugme)
    {
        dugme = GetDlgItem(hwnd, yanitId);
        if (dugme != IntPtr.Zero)
        {
            gonderilecekId = yanitId;
            return true;
        }

        // Win32 MB_OK (tek düğmeli MessageBox) düğmesinin kontrol kimliği IDOK (1) yerine IDCANCEL (2) olur.
        if (yanitId == IdOk &&
            GetDlgItem(hwnd, IdYes) == IntPtr.Zero &&
            GetDlgItem(hwnd, IdNo) == IntPtr.Zero)
        {
            dugme = GetDlgItem(hwnd, IdCancel);
            if (dugme != IntPtr.Zero)
            {
                gonderilecekId = IdCancel;
                return true;
            }
        }

        gonderilecekId = 0;
        return false;
    }

    private static bool DugmeHazirMi(IntPtr hwnd)
    {
        return GetDlgItem(hwnd, IdOk) != IntPtr.Zero ||
               GetDlgItem(hwnd, IdCancel) != IntPtr.Zero ||
               GetDlgItem(hwnd, IdYes) != IntPtr.Zero ||
               GetDlgItem(hwnd, IdNo) != IntPtr.Zero;
    }

    private static int KapatmaKomutuSec(IntPtr hwnd)
    {
        if (GetDlgItem(hwnd, IdCancel) != IntPtr.Zero) return IdCancel;
        if (GetDlgItem(hwnd, IdOk) != IntPtr.Zero) return IdOk;
        if (GetDlgItem(hwnd, IdNo) != IntPtr.Zero) return IdNo;
        return IdCancel;
    }

    private static string SinifAdiAl(IntPtr hwnd)
    {
        var sb = new StringBuilder(64);
        int len = GetClassName(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : string.Empty;
    }

    private static string PencereMetniAl(IntPtr hwnd)
    {
        var sb = new StringBuilder(512);
        int len = GetWindowText(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : string.Empty;
    }

    private static string DiyalogMetniAl(IntPtr hwnd)
    {
        var parcalar = new List<string>();
        EnumChildWindows(hwnd, (child, _) =>
        {
            if (string.Equals(SinifAdiAl(child), "Static", StringComparison.OrdinalIgnoreCase))
            {
                string metin = PencereMetniAl(child);
                if (!string.IsNullOrWhiteSpace(metin))
                {
                    parcalar.Add(metin);
                }
            }
            return true;
        }, IntPtr.Zero);
        return string.Join(" | ", parcalar);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _cts.Cancel();
        _izleyici.Join(TimeSpan.FromSeconds(2));
        _cts.Dispose();
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr hDlg, int nIDDlgItem);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
