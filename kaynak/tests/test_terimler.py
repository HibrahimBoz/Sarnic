"""terimler.py birim testi (unittest discover ya da: python test_terimler.py)"""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "app"))
from sarnicatolye import terimler as T  # noqa: E402

kok = Path(__file__).resolve().parent.parent
tm = T.yukle(kok / "terimler.txt")


class TerimlerTest(unittest.TestCase):
    def kontrol(self, ad, kosul, ayrinti=""):
        with self.subTest(ad):
            self.assertTrue(kosul, ayrinti)

    def test_terimler(self):
        self.kontrol("istem <= 480 karakter", 0 < len(tm.istem) <= T.ISTEM_KARAKTER_SINIRI, f"{len(tm.istem)} kr")
        self.kontrol("istem darbe/pulse/deinterleaving/ECM var", all(k in tm.istem for k in ("darbe", "pulse", "deinterleaving", "ECM")))
        self.kontrol("sozluk ve kural yüklü", len(tm.sozluk) > 40 and len(tm.kurallar) > 30, f"sozluk={len(tm.sozluk)} kural={len(tm.kurallar)}")

        pozitif = {
            "bu ee si em teknikleri radarı yanıltır": "ECM",
            "dinterliving işlemi darbeleri ayırır": "deinterleaving",
            "deinterliving": "deinterleaving",
            "bir cemmer ve çaf kullanılır": "jammer",
            "pals genişliği ve e s m alıcısı": "pulse",
            "dopler kayması": "Doppler",
            "sigint ve elint": "SIGINT",
            "jammıng yapılır": "jamming",            # bulanık: jammıng ~ jamming
            "emittır tanıma": "emitter",             # bulanık
            "beamformıng yöntemi": "beamforming",    # bulanık
        }
        for girdi, beklenen in pozitif.items():
            cikti, n = T.duzelt_metin(girdi, tm)
            self.kontrol(f"düzelt: {girdi!r}", beklenen in cikti and n > 0, f"-> {cikti!r}")

        # Yanlış pozitif: Türkçe düz metinde HİÇ değişiklik olmamalı
        negatif_dosyalar = [kok / "tests" / "metin_tr.txt", kok / "baslat" / "OKU-BENI.txt",
                            Path.home() / ".claude" / "CLAUDE.md"]
        for d in negatif_dosyalar:
            if not d.exists():
                continue
            metin = d.read_text(encoding="utf-8-sig")
            onb = {}
            degisen = []
            for satir in metin.splitlines():
                yeni, n = T.duzelt_metin(satir, tm, onb)
                if n:
                    degisen.append((satir[:70], yeni[:70]))
            self.kontrol(f"yanlış pozitif yok: {d.name}", not degisen, str(degisen[:3]))

        # Çekimli biçim bozulmamalı
        for girdi in ("jammerlar karıştırır", "deinterleaving'i yapıyoruz", "darbeleri ayırır", "yanılma payı", "yanıltma tekniği"):
            cikti, n = T.duzelt_metin(girdi, tm)
            self.kontrol(f"korunur: {girdi!r}", cikti == girdi, f"-> {cikti!r}")


if __name__ == "__main__":
    unittest.main()
