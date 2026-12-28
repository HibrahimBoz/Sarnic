<p align="center">
  <img src="demo_gorseller/logo.png" alt="Sarnıç Logosu" width="96" />
</p>

# Sarnıç — Demo Dokümanı (v1.0.0.0 Öncesi)

> Bu belge, Sarnıç'ın ilk tanıtımı ve canlı demosu için hazırlanmıştır. Tüm ekran görüntüleri mevcut `Sarnic.exe` derlemesinden alınmıştır; görüntülerdeki dersler, belgeler ve videolar örnek veridir. Tüm performans değerleri depo belgelerinden (`README.md`, `KULLANIM.txt`, `OKU-BENI.txt`) aktarılmıştır.

---

## 1. Özet

Sarnıç, tamamen **kapalı ağda (çevrimdışı)** çalışan birleşik arama ve arşiv platformudur. İnternet bağlantısı, bulut servisi veya yönetici yetkisi gerektirmez.

Platform üç temel arama yeteneğini tek pencerede birleştirir:

1. **Dosya adı araması:** Tanımlı klasörlerdeki dosya ve klasör adlarında anında alt dize araması yapar.
2. **Belge içeriği ve OCR (optik karakter tanıma):** PDF, Office, 2000 öncesi eski biçimler ve taranmış görüntülerde tam metin arar.
3. **Video transkript araması:** Ders videolarının konuşma dökümlerinde ve teknik terimlerinde arama yapar; tek tıkla ilgili saniyeyi açar.

![Sarnıç Karşılama Ekranı (Koyu Tema)](demo_gorseller/01_arama_karsilama_koyu.png)
*Şekil 1 — Sarnıç açılış ve karşılama ekranı (Koyu Tema). Klavye kısayolları (`↓`, `Enter`, `Ctrl+1…4`, `Esc`) ve alt durum çubuğu ders/dizin özetini gösterir.*

---

## 2. Sistem Mimarisi

Paket iki ana bileşenden oluşur:

1. **Sarnıç Atölye** (Python, taşınabilir): Videolardan konuşma dökümü çıkarır, ses ve görüntü iyileştirir, belgelerden metin/OCR çıkarır, eski biçimleri dönüştürür ve arama dizini üretir.
2. **Sarnıç Portal** (.NET 8 + WPF + LibVLCSharp): Kullanıcıların arama yaptığı, video izlediği, belge incelediği, düzenleme yaptığı ve Atölye kuyruğunu yönettiği masaüstü uygulamasıdır.

```mermaid
flowchart LR
    A["Arşiv Klasörleri\n(Video, PDF, Office, Eski Biçimler)"] --> B["Sarnıç Atölye\n(Transkript, OCR, Dönüştürme, Dizin)"]
    B --> C["Ortak Depo\n(_sarnic dizini + _islenmis çıktıları)"]
    C --> D["Sarnıç Portal\n(Birleşik Arama, Oynatıcı, Belge Görüntüleyici)"]
    D --> E["ArtCraft Araçları\n(Özgün dosyayı bozmadan düzenleme)"]
    D -. "İş ekleme / Kuyruk takibi" .-> B
```

---

## 3. Birleşik Arama ve Tema Desteği

Tek sorgu; dosya adlarında, belge sayfalarında (OCR dâhil) ve video konuşma dökümlerinde birlikte aranır. Eşleşen terimler turkuaz vurguyla işaretlenir.

### Koyu Tema — Birleşik Arama Sonuçları
![Sarnıç Birleşik Arama Sonuçları (Koyu Tema)](demo_gorseller/02_arama_sonuc_koyu.png)
*Şekil 2 — `"radar"` sorgusu için Tümü (13), Dosyalar (3), Belgeler (4) ve Videolar (6) sonuçlarının tek ekranda görünümü.*

### Açık Tema — Projektör ve Aydınlık Ortam Görünümü
![Sarnıç Birleşik Arama Sonuçları (Açık Tema)](demo_gorseller/03_arama_acik_tema.png)
*Şekil 3 — Sol alttaki tema düğmesiyle tek tıkla geçilen Açık Tema görünümü (krem zemin `#F7F4EC`, koyu turkuaz vurgu `#00796B`).*

---

## 4. Belge Görüntüleyici ve OCR

Taranmış PDF ve görüntüler sol bölmede sayfa görüntüsü, sağ bölmede OCR metni ve güven yüzdesiyle birlikte açılır.

![Sarnıç Belge Görüntüleyici ve OCR](demo_gorseller/06_belge_goruntuleyici.png)
*Şekil 4 — Belge Görüntüleyici: sol bölmede taranmış teknik sayfa, sağ bölmede `OCR · güven %96` bilgisi ve belge içi arama vurgusu.*

---

## 5. Video Oynatıcı

Konuşma metni videonun yanında açılır. Bir cümleye tıklayınca video o saniyeye gider. Çok kameralı derslerde bütün açılar tek zaman çizelgesinde birlikte oynar.

![Sarnıç Video Oynatıcı](demo_gorseller/07_oynatici.png)
*Şekil 5 — Video oynatıcı: solda video ve oynatma denetimleri, sağda konuşma metni ve metin içi arama. Oynayan cümle vurgulanır.*

![Sarnıç Çok Açılı Oynatıcı](demo_gorseller/08_cok_acili_oynatici.png)
*Şekil 6 — Çok açılı oynatıcı: dört kamera açısı, görünüm seçici, kamera sesi seçimi ve «senkron güvenilmez» uyarısı.*

---

## 6. Atölye Yönetimi ve Ayarlar

Kullanıcılar komut satırına gerek duymadan Portal içinden Atölye kuyruğuna video veya belge işi ekleyebilir ve kuyruğu izleyebilir.

![Sarnıç Atölye Yönetimi](demo_gorseller/05_atolye_yonetimi.png)
*Şekil 7 — Atölye Yönetimi penceresi: iş türü seçimi, dosya/klasör ekleme ve canlı kuyruk tablosu.*

![Sarnıç Ayarlar Penceresi](demo_gorseller/04_ayarlar.png)
*Şekil 8 — Ayarlar penceresi (`Ctrl+,`): Koyu/Açık tema seçimi, Türkçe çeviriyle açılış tercihi, kök/dizin klasör yolları ve sürüm bilgisi.*

---

## 7. Temel Yetenekler Özeti

| Alan | Yetenek | Kullanıcıya Sağladığı Değer |
|---|---|---|
| **Birleşik Arama** | Türkçe normalizasyonlu anlık arama (`"ifade"`, `a\|b`, `!hariç`, `uz:`, `tur:`, `boyut:`, `tarih:`, `yol:`, `icerik:`, `ders:`) | Tek sorguda dosya, belge sayfası ve video saniyesine ulaşım. |
| **Video ve Transkript** | Konuşma dökümü (`.srt`, `.vtt`, `.txt`, `.json`), cümleye tıklayınca saniyeye atlama, otomatik kaydırma | Saatlerce süren ders kaydında ilgili konuyu saniyeler içinde bulma. |
| **Çok Kameralı Senkron** | Ses tabanlı hizalama (GCC-PHAT), 2×2 / 1×3 / 1×2 / Odak / Tek görünüm, kamera sesi seçimi | Çok açılı dersleri tek zaman çizelgesinde eşzamanlı izleme. |
| **Terim Sözlüğü** | `terimler.txt` ile alan terimleri (elektronik harp, radar, sinyal işleme) için ipucu ve kesin düzeltme | Teknik kısaltmalarda ve İngilizce-Türkçe karışık konuşmalarda yüksek doğruluk. |
| **Belge ve OCR** | Modern Office, PDF, görüntü ve 2000 öncesi eski biçimler (LibreOffice, DjVuLibre, 7-Zip yerleşik); aranabilir PDF üretimi | Taranmış ve eski arşiv belgelerini yeniden kullanılabilir hale getirme. |
| **Güvenli Düzenleme** | Parola korumalı transkript düzeltme (kişi kaydıyla ayrı dosya); ArtCraft ile kopya üzerinde belge düzenleme | Arşivdeki özgün dosya asla değişmez; her düzeltme izlenebilir kalır. |
| **Çevrimdışı Çeviri** | NLLB-200 modeliyle yabancı dildeki belge ve videolarda «Özgün / Türkçe» geçişi | Yabancı kaynakları çevrimdışı ortamda hızlıca tarama. |
| **Atölye Yönetimi** | Portal içinden iş ekleme, kuyruk izleme, iptal ve yeniden deneme (HTTPS 8765 veya paylaşım klasörü) | Komut satırı bilmeden yeni video ve belgeleri dizine alma. |

---

## 8. Ölçülen Performans Değerleri

Aşağıdaki değerler proje belgelerinde kayıtlı ölçümlerdir (`kaynak/KULLANIM.txt`, `kaynak/baslat/OKU-BENI.txt`):

| Ölçüm | Donanım / Profil | Sonuç (ölçüldü) |
|---|---|---|
| Kısa Türkçe ders (51 sn, sentetik ses) | RTX 3070 Laptop, `large-v3` (GPU) | 13 sn işlem süresi, WER (kelime hata oranı) %7,7 |
| Kısa Türkçe ders (51 sn, sentetik ses) | CPU `medium` (int8) | 36 sn işlem süresi, WER %8,7 |
| Uzun video (3 saatlik ses) | RTX 3070 Laptop, `large-v3` (GPU) | 30 dk (~6× gerçek zaman), sabit ~3 GB bellek |
| Uzun video (3 saatlik ses) | 8 çekirdekli i7 CPU, `medium` | ~4 saat (~0,75× gerçek zaman) |
| Terim sözlüğü etkisi (2 EH paragrafı, sentetik ses) | `terimler.txt` kapalı → açık | WER %10,3 → %2,3 (1. metin); %13,5 → %9,5 (2. metin) |
| OCR hızı (yarım A4, CPU) | `hizli` / `kalite` profili | 0,67 sn/sayfa (`hizli`) · 6,85 sn/sayfa (`kalite`) |
| Video büyütme (480p → 1080p) | RTX 3070 Laptop, `hizli` (`realesr-animevideov3`) | ~24 kare/sn, 132 MB bellek |

---

## 9. Canlı Demo Senaryosu (15 Dakika)

1. **Açılış ve Birleşik Arama (3 dk):** Portal'ı açın, `"radar"` veya `uz:pdf` sorgusuyla Tümü / Dosyalar / Belgeler / Videolar sonuçlarını gösterin.
2. **Video Transkript ve Düzeltme (4 dk):** Bir video sonucuna tıklayıp ilgili saniyeye atlayın; parola korumalı düzeltme panelinde örnek bir kelime düzeltin.
3. **Belge, OCR ve ArtCraft (3 dk):** Taranmış PDF'te sol görüntü + sağ OCR metnini gösterin; sağ tıkla ArtCraft kopya düzenlemeyi açın.
4. **Çeviri ve Çok Kameralı Ders (2 dk):** Yabancı kaynakta «Özgün / Türkçe» geçişini ve çok açılı ızgara (`G`/`O`/`1–4`) görünümünü gösterin.
5. **Atölye Yönetimi (2 dk):** Atölye Yönetimi penceresinden kuyruğa iş ekleme akışını ve `BASLAT.bat > S` kurulumunu özetleyin.
6. **Kapanış (1 dk):** Açık/Koyu tema geçişini, Ayarlar (`Ctrl+,`) ve çevrimdışı Yardım (`F1`) ekranlarını gösterin.

---

## 10. Donanım, Dağıtım ve Bilinen Sınırlar

| Bileşen | Asgari | Önerilen |
|---|---|---|
| **İşletim Sistemi** | Windows 10 (64 bit) | Windows 10 / 11 (64 bit), yönetici izni gerekmez |
| **RAM** | 8 GB | 16 GB (GPU modunda) |
| **Ekran Kartı (Atölye)** | Yok (CPU moduna düşer) | NVIDIA RTX 3060+ (6 GB+ VRAM, sürücü ≥ 528.33) |
| **Disk (Atölye)** | ~8–9 GB (açılmış paket) | 20 GB+ (işlenen videolar ve geçici dosyalar) |

**Bilinen sınırlar (`README.md`):**
1. `libvlc`, `\\sunucu\paylaşım\...` yazımını açamaz; Portal bunu `//sunucu/paylaşım/...` biçimine çevirir.
2. Ağ paylaşımından doğrudan `.exe` çalıştırılırsa Windows güvenlik uyarısı verir; yerel diskten veya ClickOnce üzerinden çalıştırın.
3. Çok açılı oynatıcı ve düzenleme arayüzü gerçek derste ve Windows 10'da henüz denenmedi (**doğrulanmadı**).
4. NLLB-200 çeviri modeli (Meta) `CC-BY-NC 4.0` lisanslıdır (yalnız ticari olmayan kullanım).
