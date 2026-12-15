using System.Runtime.CompilerServices;

namespace Portal.ArayuzTestleri.Altyapi;

/// <summary>
/// Arayüz testleri ileti kutularını Win32 düzeyinde (#32770) yakalayıp yanıtlar
/// (<see cref="MessageBoxYanitlayici"/>). Bu yüzden test derlemesi yüklenince uygulamanın
/// temalı ileti penceresi kapatılır ve yerel Windows ileti kutusu kullanılır.
/// </summary>
internal static class YerelIletiKutusu
{
    [ModuleInitializer]
    internal static void Ayarla()
    {
        Portal.Uygulama.Ileti.YerelKutuKullan = true;
    }
}
