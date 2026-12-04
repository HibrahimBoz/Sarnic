using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;

namespace Portal.ArayuzTestleri.Altyapi;

/// <summary>
/// Klavye (InputManager.Current.ProcessInput), fare (RaiseEvent) ve gerçek tıklama (SetCursorPos+SendInput) yardımcıları.
/// </summary>
public static class GirdiYardimcisi
{
    public static void Odakla(Window pencere, UIElement hedef)
    {
        ArgumentNullException.ThrowIfNull(pencere);
        ArgumentNullException.ThrowIfNull(hedef);

        pencere.Activate();
        IntPtr hwnd = new WindowInteropHelper(pencere).Handle;
        if (hwnd != IntPtr.Zero)
        {
            SetActiveWindow(hwnd);
        }

        hedef.Focus();
        Keyboard.Focus(hedef);
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    public static void TusaBas(Window pencere, UIElement hedef, Key tus)
    {
        Odakla(pencere, hedef);

        var kaynak = PresentationSource.FromVisual(hedef)
            ?? PresentationSource.FromVisual(pencere)
            ?? throw new InvalidOperationException("Klavye olayı için PresentationSource alınamadı.");

        var olayHedefi = Keyboard.FocusedElement ?? hedef;
        var previewDown = new KeyEventArgs(Keyboard.PrimaryDevice, kaynak, Environment.TickCount, tus)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
            Source = olayHedefi
        };
        InputManager.Current.ProcessInput(previewDown);

        var previewUp = new KeyEventArgs(Keyboard.PrimaryDevice, kaynak, Environment.TickCount, tus)
        {
            RoutedEvent = Keyboard.PreviewKeyUpEvent,
            Source = olayHedefi
        };
        InputManager.Current.ProcessInput(previewUp);

        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    public static void DugmeyeTikla(ButtonBase dugme)
    {
        ArgumentNullException.ThrowIfNull(dugme);
        dugme.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, dugme));
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    // UIElement.MouseLeftButton* olayları Direct'tir; üst öğelerin dinleyicileri ancak tünel/kabarcık
    // Mouse.*MouseDown/Up olayları yükseltilince çalışır.
    public static void SolTiklaRaiseEvent(UIElement hedef)
    {
        ArgumentNullException.ThrowIfNull(hedef);

        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.PreviewMouseDownEvent,
            Source = hedef
        });
        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.MouseDownEvent,
            Source = hedef
        });
        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.PreviewMouseUpEvent,
            Source = hedef
        });
        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.MouseUpEvent,
            Source = hedef
        });
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    public static void FareBirakRaiseEvent(UIElement hedef)
    {
        ArgumentNullException.ThrowIfNull(hedef);

        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.PreviewMouseUpEvent,
            Source = hedef
        });
        hedef.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Mouse.MouseUpEvent,
            Source = hedef
        });
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    public static void CiftTiklaRaiseEvent(Control kontrol, DependencyObject kaynakHedef)
    {
        ArgumentNullException.ThrowIfNull(kontrol);
        ArgumentNullException.ThrowIfNull(kaynakHedef);

        kontrol.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
        {
            RoutedEvent = Control.MouseDoubleClickEvent,
            Source = kaynakHedef
        });
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);
    }

    /// <summary>
    /// Yalnızca ön plandaki pencerenin bu sürece ait olduğunu doğruladıktan sonra SetCursorPos + SendInput ile
    /// gerçek fare tıklaması gönderir ve imleci mutlaka eski konumuna geri koyar.
    /// </summary>
    public static void GercekSolTikla(Window pencere, FrameworkElement hedef)
    {
        ArgumentNullException.ThrowIfNull(pencere);
        ArgumentNullException.ThrowIfNull(hedef);

        pencere.Activate();
        DispatcherPompa.OlaylariIsle(DispatcherPriority.Input);

        IntPtr onPencere = GetForegroundWindow();
        uint onPid = 0;
        if (onPencere != IntPtr.Zero)
        {
            GetWindowThreadProcessId(onPencere, out onPid);
        }

        if (onPencere == IntPtr.Zero || onPid != (uint)Environment.ProcessId)
        {
            Assert.Fail(
                $"Gerçek fare tıklaması için ön plandaki pencere bu sürece (PID={Environment.ProcessId}) ait olmalıdır; " +
                $"mevcut ön pencere=0x{onPencere.ToInt64():X}, PID={onPid}.");
        }

        hedef.BringIntoView();
        pencere.UpdateLayout();

        Point ekranNoktasi = hedef.PointToScreen(new Point(
            Math.Max(1.0, hedef.ActualWidth / 2.0),
            Math.Max(1.0, hedef.ActualHeight / 2.0)));

        int hedefX = (int)Math.Round(ekranNoktasi.X);
        int hedefY = (int)Math.Round(ekranNoktasi.Y);

        bool eskiKonumAlindi = GetCursorPos(out POINT eskiKonum);
        try
        {
            if (!SetCursorPos(hedefX, hedefY))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "SetCursorPos başarısız oldu.");
            }
            Thread.Sleep(20);

            var down = new INPUT
            {
                type = InputMouse,
                u = new INPUTUNION { mi = new MOUSEINPUT { dwFlags = MouseEventLeftDown } }
            };
            var up = new INPUT
            {
                type = InputMouse,
                u = new INPUTUNION { mi = new MOUSEINPUT { dwFlags = MouseEventLeftUp } }
            };

            if (SendInput(1, [down], Marshal.SizeOf<INPUT>()) != 1)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "SendInput (LEFTDOWN) başarısız oldu.");
            }
            Thread.Sleep(20);

            if (SendInput(1, [up], Marshal.SizeOf<INPUT>()) != 1)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "SendInput (LEFTUP) başarısız oldu.");
            }
        }
        finally
        {
            if (eskiKonumAlindi)
            {
                SetCursorPos(eskiKonum.X, eskiKonum.Y);
            }
        }
    }

    public static T? AltOgeBul<T>(DependencyObject kok, Func<T, bool>? kosul = null) where T : DependencyObject
    {
        if (kok == null)
        {
            return null;
        }

        int sayi = VisualTreeHelper.GetChildrenCount(kok);
        for (int i = 0; i < sayi; i++)
        {
            var cocuk = VisualTreeHelper.GetChild(kok, i);
            if (cocuk is T uygun && (kosul == null || kosul(uygun)))
            {
                return uygun;
            }

            var alt = AltOgeBul(cocuk, kosul);
            if (alt != null)
            {
                return alt;
            }
        }

        return null;
    }

    private const uint InputMouse = 0;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SetActiveWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
