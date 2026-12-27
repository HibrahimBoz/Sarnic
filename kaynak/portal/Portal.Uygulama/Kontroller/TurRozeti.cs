using System.Windows;
using System.Windows.Controls;
using Portal.Cekirdek.Dizin;

namespace Portal.Uygulama.Kontroller;

/// <summary>
/// Dosya türü grubuna göre renkli zemin ve simge gösteren rozet denetimi.
/// </summary>
public sealed class TurRozeti : Control
{
    static TurRozeti()
    {
        FocusableProperty.OverrideMetadata(typeof(TurRozeti), new FrameworkPropertyMetadata(false));
        IsTabStopProperty.OverrideMetadata(typeof(TurRozeti), new FrameworkPropertyMetadata(false));
    }

    public static readonly DependencyProperty GrupProperty = DependencyProperty.Register(
        nameof(Grup),
        typeof(DosyaTuruGrubu),
        typeof(TurRozeti),
        new PropertyMetadata(DosyaTuruGrubu.Diger, GrupDegisti));

    private static readonly DependencyPropertyKey SimgePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Simge),
        typeof(string),
        typeof(TurRozeti),
        new PropertyMetadata(DosyaTuru.Simge(DosyaTuruGrubu.Diger)));

    public static readonly DependencyProperty SimgeProperty = SimgePropertyKey.DependencyProperty;

    public DosyaTuruGrubu Grup
    {
        get => (DosyaTuruGrubu)GetValue(GrupProperty);
        set => SetValue(GrupProperty, value);
    }

    public string Simge => (string)GetValue(SimgeProperty);

    private static void GrupDegisti(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((TurRozeti)d).SetValue(SimgePropertyKey, DosyaTuru.Simge((DosyaTuruGrubu)e.NewValue));
    }
}
