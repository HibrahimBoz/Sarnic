namespace Portal.Uygulama;

using System;
using System.Threading.Tasks;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

// Kök klasör, video arama motoru ve Atölye'nin yayımladığı dosya/belge dizini.
public sealed partial class AramaGorunumModeli
{
    private string _dizinMetni = "Dizin: Bekleniyor...";
    private bool _dizinHatali;

    public string KokKlasor { get; private set; }

    public string KokMetni => $"Kök: {KokKlasor}";

    public IAramaMotoru Motor { get; private set; }

    public DizinKaynagi? Dizin { get; private set; }

    /// <summary>Dizinin bulunduğu klasör; dizin açılamadıysa ayarlardan çözülen yer.</summary>
    public string DizinKlasoru => Dizin?.DizinKlasoru ?? DizinAyari.Coz(KokKlasor);

    public string DizinMetni
    {
        get => _dizinMetni;
        private set => Ata(ref _dizinMetni, value);
    }

    /// <summary>Dizin hazır değilse durum çubuğundaki dizin metni hata renginde gösterilir.</summary>
    public bool DizinHatali
    {
        get => _dizinHatali;
        private set => Ata(ref _dizinHatali, value);
    }

    /// <summary>
    /// Yeni kök klasöre geçer: süren işleri bırakır, sonuçları boşaltır ve dersleri yeniden indeksler.
    /// Klasörün erişilebilir olduğunu ve ayara yazıldığını çağıran sağlar.
    /// </summary>
    public async Task KokDegistirAsync(string yeniKok)
    {
        SurenAramayiIptalEt();
        await SurenIndekslemeyiIptalEtAsync();

        KokKlasor = yeniKok;
        Bildir(nameof(KokMetni));

        SurenAramayiIptalEt();
        MotoruDegistir(MotorOlustur(yeniKok));
        DizinKaynagiKur();

        Metin = string.Empty;
        _aramaZamanlayici.Stop();
        SonuclariBosalt();

        await IndeksleAsync();
    }

    /// <summary>Ayarlar'da dizin klasörü değişince yeni dizini açar; dizin gelince ekrandaki sorgu yeniden aranır.</summary>
    public void DizinKlasorunuYenile()
    {
        SurenAramayiIptalEt();
        DizinKaynagiKur();
    }

    internal void MotoruDegistir(IAramaMotoru motor)
    {
        (Motor as IDisposable)?.Dispose();
        Motor = motor;
    }

    internal void DiziniDegistir(DizinKaynagi kaynak)
    {
        if (!ReferenceEquals(Dizin, kaynak))
        {
            Dizin?.Dispose();
        }
        Dizin = kaynak;
        DizinDurumunuGuncelle();
    }

    private static MetinAramaMotoru MotorOlustur(string kok) =>
        new(new IndeksOnbellek(), new DuzeltmeDeposu(kok));

    private void DizinKaynagiKur()
    {
        try
        {
            Dizin?.Dispose();
            var kaynak = new DizinKaynagi(DizinAyari.Coz(KokKlasor));
            Dizin = kaynak;
            _ = Task.Run(async () =>
            {
                try
                {
                    bool degisti = await kaynak.YenileAsync();
                    _dispatcher.Invoke(() => { _ = DizinYenilendiAsync(degisti); });
                }
                catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException)
                {
                    // Bu sırada dizin değişti ya da pencere kapandı.
                }
                catch (Exception ex)
                {
                    Gunluk.Uyari("Dizin", "Dizin açılırken yenilenemedi", ex);
                }
            });
        }
        catch (Exception ex)
        {
            Gunluk.Hata("Dizin", "Dizin kaynağı oluşturulamadı", ex);
        }
        DizinDurumunuGuncelle();
    }

    private async void DizinZamanlayici_Tick(object? sender, EventArgs e)
    {
        if (Dizin == null)
        {
            return;
        }

        try
        {
            await DizinYenilendiAsync(await Dizin.YenileAsync());
        }
        catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException)
        {
            // Bu sırada dizin değişti ya da pencere kapandı.
        }
        catch (Exception ex)
        {
            Gunluk.Uyari("Dizin", "Dizin yenilenemedi", ex);
        }
    }

    private async Task DizinYenilendiAsync(bool degisti)
    {
        DizinDurumunuGuncelle();
        if (degisti && SonSorgu.Length > 0)
        {
            await AraAsync();
        }
    }

    private void DizinDurumunuGuncelle()
    {
        if (Dizin == null)
        {
            DizinMetni = "Dizin: Yok";
            DizinHatali = false;
        }
        else if (Dizin.Durum == DizinDurumu.Hazir)
        {
            string yayin = Dizin.YayinZamani?.ToString("dd.MM.yyyy HH:mm") ?? "-";
            DizinMetni = $"Dizin: {Dizin.Ileti} — {yayin}";
            DizinHatali = false;
        }
        else
        {
            DizinMetni = string.IsNullOrWhiteSpace(Dizin.Ileti) ? "Dizin hazır değil" : Dizin.Ileti;
            DizinHatali = true;
        }
    }
}
