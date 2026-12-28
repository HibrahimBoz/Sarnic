namespace Portal.Cekirdek;

/// <summary>
/// Duraklatılmış konumlama sonrası oynatıcının hedef kareyi çizmesini bekler.
/// </summary>
public sealed class KareBekleyici
{
    public const double PencereAltPayiSn = 1.0;
    public const double PencereUstPayiSn = 5.0;
    public const double GoruntuluIlerlemeEsigiSn = 0.08;
    public const double GoruntusuzIlerlemeEsigiSn = 1.0;

    private double _hedefSn;
    private double? _ilkOkumaSn;

    public bool Bekliyor { get; private set; }

    public void Basla(double hedefSn)
    {
        _hedefSn = hedefSn;
        _ilkOkumaSn = null;
        Bekliyor = true;
    }

    public void Iptal()
    {
        Bekliyor = false;
        _ilkOkumaSn = null;
    }

    public bool KareGeldi(double simdikiSn, bool goruntuVar)
    {
        if (!Bekliyor) return false;

        if (!double.IsFinite(simdikiSn) ||
            simdikiSn < _hedefSn - PencereAltPayiSn ||
            simdikiSn > _hedefSn + PencereUstPayiSn)
        {
            // Konumlama henüz işlenmedi, eski zaman okunuyor.
            _ilkOkumaSn = null;
            return false;
        }

        if (_ilkOkumaSn is not double ilkSn)
        {
            _ilkOkumaSn = simdikiSn;
            return false;
        }

        double ilerleme = simdikiSn - ilkSn;
        if (ilerleme < 0)
        {
            _ilkOkumaSn = simdikiSn;
            return false;
        }

        double esik = goruntuVar ? GoruntuluIlerlemeEsigiSn : GoruntusuzIlerlemeEsigiSn;
        if (ilerleme >= esik)
        {
            Bekliyor = false;
            _ilkOkumaSn = null;
            return true;
        }

        return false;
    }
}
