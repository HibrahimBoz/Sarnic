namespace Portal.Cekirdek;

/// <summary>
/// Ders transkriptleri üzerinde metin ve anlam tabanlı arama motoru arayüzü.
/// </summary>
public interface IAramaMotoru
{
    /// <summary>
    /// Son indekslemede atlanan ders sayısı.
    /// </summary>
    int AtlananDersSayisi { get; }

    /// <summary>
    /// Konuşmaları şu an aranabilen ders sayısı.
    /// </summary>
    int AranabilirDersSayisi { get; }

    /// <summary>
    /// Son indeksleme, bütün dersler okunmadan durdurulduysa true.
    /// </summary>
    bool YarimKaldi { get; }

    /// <summary>
    /// Verilen ders kayıtlarını indeksler. <paramref name="iptal"/> o ana kadarki işi atar ve istisna
    /// fırlatır; <paramref name="durdur"/> okunan dersleri aranabilir bırakıp olağan biçimde döner.
    /// </summary>
    Task IndeksleAsync(
        IEnumerable<DersKaydi> dersler,
        IProgress<int>? ilerleme = null,
        CancellationToken iptal = default,
        CancellationToken durdur = default);

    /// <summary>
    /// Sorgu ifadesine göre indekslenmiş segmentlerde arama yapar.
    /// </summary>
    IReadOnlyList<AramaSonucu> Ara(string sorgu, int en_fazla = 50);

    /// <summary>
    /// Düzeltme sonrası tek bir dersin indeksini günceller.
    /// </summary>
    void DersiYenile(DersKaydi ders);
}
