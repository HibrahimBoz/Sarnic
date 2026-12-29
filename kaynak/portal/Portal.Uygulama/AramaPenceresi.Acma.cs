namespace Portal.Uygulama;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Portal.Cekirdek;
using Portal.Cekirdek.Dizin;

// Seçilen sonucu açmak: dosya, klasör, belge penceresi ve video oynatıcı.
public partial class AramaPenceresi
{
    private void KlasordeGoster(string? yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{yol}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Klasör açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DosyaAc(string yol)
    {
        if (string.IsNullOrWhiteSpace(yol))
        {
            Ileti.Goster(this, "Dosya bulunamadı:\n" + yol, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (Directory.Exists(yol))
        {
            try
            {
                var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
                psi.ArgumentList.Add(yol);
                SurecBaslat(psi);
            }
            catch (Exception ex)
            {
                Ileti.Goster(this, "Klasör açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return;
        }

        if (!File.Exists(yol))
        {
            Ileti.Goster(this, "Dosya bulunamadı:\n" + yol, "Hata", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            SurecBaslat(new ProcessStartInfo(yol) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Dosya açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BelgeyiAc(BelgeSonucGorunumu bg)
    {
        if (Model.Dizin is not { } dizin) return;

        try
        {
            var ayrismis = DosyaSorgusu.Ayristir(Model.SonSorgu);
            string belgeSorgusu = ayrismis.Icerik ?? ayrismis.DuzMetin;
            var pencere = new BelgePenceresi(dizin, bg.DosyaId, bg.SayfaNo, belgeSorgusu, _artCraftKatalogu,
                bg.Sonuc.CevirideEslesti)
            {
                Owner = this
            };
            pencere.Show();
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Belge açılamadı:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SeciliSonucuAc()
    {
        if (SonucListesi.SelectedItem is not SonucGorunumu oge) return;
        SonucuAc(oge);
    }

    private void SonucuAc(SonucGorunumu oge)
    {
        var ders = Model.Dersler.FirstOrDefault(d => string.Equals(d.JsonYolu, oge.Sonuc.JsonYolu, StringComparison.OrdinalIgnoreCase))
                ?? Model.Dersler.FirstOrDefault(d => string.Equals(d.Ad, oge.DersAd, StringComparison.OrdinalIgnoreCase));

        if (ders == null)
        {
            string klasor = Path.GetDirectoryName(oge.Sonuc.JsonYolu) ?? KokKlasor;
            ders = new DersKaydi(oge.DersAd, klasor, oge.Sonuc.JsonYolu, null);
        }

        double baslangicSn = Math.Max(0, oge.BasSn - 2.0);
        DersPenceresiniAc(ders, baslangicSn, oge.Sonuc.CevirideEslesti);
    }

    private void SeciliDersiAc()
    {
        if (DersListesi.SelectedItem is not DersKaydi ders) return;
        DersPenceresiniAc(ders, 0.0);
    }

    private void DersPenceresiniAc(DersKaydi ders, double baslangicSn, bool ceviriGorunumu = false)
    {
        try
        {
            string dersJson = Path.Combine(ders.KlasorYolu, "ders.json");
            Window pencere;
            if (File.Exists(dersJson))
            {
                var dersTanimi = DersTanimiOkuyucu.Oku(dersJson);
                var cokAcili = new CokAciliOynaticiPenceresi(dersTanimi, baslangicSn, ders.JsonYolu, Model.Motor as MetinAramaMotoru);
                if (ceviriGorunumu)
                {
                    cokAcili.CeviriGorunumuneGec();
                }

                pencere = cokAcili;
            }
            else
            {
                pencere = new OynaticiPenceresi(ders, baslangicSn, Model.Motor as MetinAramaMotoru, ceviriGorunumu)
                {
                    Dizin = Model.Dizin
                };
            }

            pencere.Owner = this;
            pencere.Show();
        }
        catch (Exception ex)
        {
            Ileti.Goster(this, "Ders açılırken hata oluştu:\n" + ex.Message, "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Etkin sekmenin ilk sonucunu seçip açar. Arama yarım kaldıysa yanlış sonuç açılmasın diye bir şey yapmaz.
    /// </summary>
    private void IlkSonucuAc()
    {
        if (Model.HataVar)
        {
            return;
        }

        ListBox? liste = AnaSekmeler.SelectedItem == TabTumu
            ? TumuOnizlemeGruplari().FirstOrDefault(g => g.Items.Count > 0)
            : EtkinSonucListesi();
        if (liste is { Items.Count: > 0 })
        {
            liste.SelectedIndex = 0;
            SonucOgesiniAc(liste.Items[0]);
        }
    }
}
