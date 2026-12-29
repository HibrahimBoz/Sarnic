namespace Portal.Uygulama;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Portal.Cekirdek;

// Ders klasörlerinin taranması, konuşmaların indekslenmesi ve bunu gösteren bilgi şeridi.
public sealed partial class AramaGorunumModeli
{
    private CancellationTokenSource? _indekslemeCts;
    private CancellationTokenSource? _durdurCts;
    private Task? _indekslemeGorevi;
    private bool _indekslemeDurduruldu;
    private IndekslemeSeridiDurumu? _indekslemeSeridi;

    public ObservableCollection<DersKaydi> Dersler { get; } = [];

    public string DerslerBasligi => $"Dersler ({Dersler.Count})";
    public string DersSayisiMetni => $"Ders: {Dersler.Count}";

    public bool IndekslemeSuruyor => _indekslemeCts != null;

    /// <summary>Ara kutusunun altındaki indeksleme şeridi; gösterilecek bir şey yoksa null.</summary>
    public IndekslemeSeridiDurumu? IndekslemeSeridi
    {
        get => _indekslemeSeridi;
        private set
        {
            if (Ata(ref _indekslemeSeridi, value))
            {
                Bildir(nameof(IndekslemeSeridiGorunurluk));
            }
        }
    }

    public System.Windows.Visibility IndekslemeSeridiGorunurluk => Goster(IndekslemeSeridi != null);

    /// <summary>
    /// Kök klasördeki dersleri bulur ve konuşmalarını aramaya hazırlar. Süren indeksleme varsa onu bırakıp baştan başlar.
    /// </summary>
    public async Task IndeksleAsync()
    {
        await SurenIndekslemeyiIptalEtAsync();

        var cts = new CancellationTokenSource();
        var durdurCts = new CancellationTokenSource();
        _indekslemeCts = cts;
        _durdurCts = durdurCts;
        var iptal = cts.Token;
        var durdur = durdurCts.Token;
        bool durduruldu = false;
        bool tamamlandi = false;

        _indekslemeDurduruldu = false;
        IndekslemeSeridi = IndekslemeSeridiDurumu.Suruyor("Dersler taranıyor…", yuzde: null);
        DurumMetni = "Dersler taranıyor...";

        try
        {
            IReadOnlyList<DersKaydi> bulunanlar;
            string kok = KokKlasor;
            using (var tarama = CancellationTokenSource.CreateLinkedTokenSource(iptal, durdur))
            {
                var taramaIptali = tarama.Token;
                bulunanlar = await Task.Run(() => Tarayici.Tara(kok, taramaIptali), taramaIptali);
            }
            iptal.ThrowIfCancellationRequested();

            Doldur(Dersler, bulunanlar);
            Bildir(nameof(DerslerBasligi));
            Bildir(nameof(DersSayisiMetni));

            if (Dersler.Count == 0)
            {
                DurumMetni = "Kök klasörde ders kaydı bulunamadı.";
                return;
            }

            var dersler = Dersler.ToList();
            if (!durdur.IsCancellationRequested)
            {
                IlerlemeGoster(0, dersler.Count);
            }

            var ilerleme = new Progress<int>(yuzde =>
            {
                if (!iptal.IsCancellationRequested && !durdur.IsCancellationRequested)
                {
                    IlerlemeGoster(yuzde, dersler.Count);
                }
            });

            var motor = Motor;
            _indekslemeGorevi = Task.Run(() => motor.IndeksleAsync(dersler, ilerleme, iptal, durdur), iptal);
            await _indekslemeGorevi;

            iptal.ThrowIfCancellationRequested();

            durduruldu = motor.YarimKaldi;
            tamamlandi = !durduruldu;
            if (tamamlandi)
            {
                DurumMetni = BostaDurumMetni();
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
                Gunluk.Hata("İndeks", "İndeksleme başarısız", ex);
                DurumMetni = "İndeksleme hatası: " + ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_indekslemeCts, cts))
            {
                _indekslemeCts = null;
                _durdurCts = null;
                _indekslemeGorevi = null;
                cts.Dispose();
                durdurCts.Dispose();

                _indekslemeDurduruldu = durduruldu;
                IndekslemeSeridi = durduruldu
                    ? IndekslemeSeridiDurumu.Durduruldu(Motor.AranabilirDersSayisi, Dersler.Count)
                    : null;
                if (durduruldu)
                {
                    DurumMetni = BostaDurumMetni();
                }
            }
        }

        // Ekrandaki sorgunun video sonuçları eksik kalmasın: yeni okunan derslerde de aranır.
        if ((tamamlandi || durduruldu) && SonSorgu.Length > 0)
        {
            await AraAsync();
        }
    }

    /// <summary>
    /// Şeritteki düğme: indeksleme sürüyorsa durdurur, durdurulmuşsa kaldığı yerden sürdürür.
    /// </summary>
    public async Task IndekslemeyiDurdurVeyaSurdurAsync()
    {
        if (_durdurCts != null)
        {
            _durdurCts.Cancel();
            IndekslemeSeridi = IndekslemeSeridi?.Durduruluyor();
            DurumMetni = "İndeksleme durduruluyor...";
        }
        else if (!IndekslemeSuruyor)
        {
            await IndeksleAsync();
        }
    }

    private void IlerlemeGoster(int yuzde, int dersSayisi)
    {
        IndekslemeSeridi = IndekslemeSeridiDurumu.Suruyor($"Videolar indeksleniyor: %{yuzde} ({dersSayisi} ders)", yuzde);
        DurumMetni = $"İndeksleniyor... %{yuzde}";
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

        IndekslemeyiBirak();
    }

    private void IndekslemeyiBirak()
    {
        _indekslemeCts?.Cancel();
        _indekslemeCts?.Dispose();
        _indekslemeCts = null;
        _durdurCts?.Dispose();
        _durdurCts = null;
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

        return Motor.AtlananDersSayisi > 0 ? $"{Motor.AtlananDersSayisi} ders atlandı" : "Hazır";
    }
}

/// <summary>
/// İndeksleme şeridinde o an gösterilenler.
/// </summary>
/// <param name="Yuzde">İlerleme yüzdesi; klasör taraması gibi ölçülemeyen işte null.</param>
/// <param name="CubukVar">İlerleme çubuğu görünsün mü.</param>
public sealed record IndekslemeSeridiDurumu(
    string Baslik,
    string Aciklama,
    int? Yuzde,
    bool CubukVar,
    string DugmeMetni,
    string DugmeSimgesi,
    string DugmeAdi,
    bool DugmeEtkin)
{
    public double CubukDegeri => Yuzde ?? 0;
    public bool Belirsiz => CubukVar && Yuzde == null;
    public System.Windows.Visibility CubukGorunurluk =>
        CubukVar ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

    public static IndekslemeSeridiDurumu Suruyor(string baslik, int? yuzde) => new(
        baslik,
        "Aramaya devam edebilirsiniz. Video sonuçları bu iş bitene kadar eksik olabilir.",
        yuzde,
        CubukVar: true,
        "Durdur",
        "\uE71A",
        "İndekslemeyi durdur",
        DugmeEtkin: true);

    public IndekslemeSeridiDurumu Durduruluyor() => this with
    {
        Baslik = "Durduruluyor…",
        Aciklama = "Eldeki iş bitince duracak.",
        DugmeEtkin = false
    };

    public static IndekslemeSeridiDurumu Durduruldu(int aranabilir, int toplam) => new(
        toplam > 0 ? $"İndeksleme durduruldu: {aranabilir} / {toplam} ders aranabilir" : "Ders taraması durduruldu",
        "Kalan derslerin konuşmaları video sonuçlarında çıkmaz. Dosya ve belge araması bundan etkilenmez.",
        Yuzde: null,
        CubukVar: false,
        "Devam et",
        "\uE768",
        "İndekslemeye devam et",
        DugmeEtkin: true);
}
