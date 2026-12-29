namespace Portal.Uygulama;

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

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
