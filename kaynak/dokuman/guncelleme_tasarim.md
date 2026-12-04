# Güncelleme tasarımı (v1 öncesi)

Durum: taslak, onay bekliyor (2026-12-04). Kod henüz değişmedi.

## 1. Amaç

Sarnıç v1 dağıtılmadan önce SAKA'nın güncelleme mantığını Sarnıç'a taşıyın. Dağıtım kimliği v1'den sonra değişemez.

## 2. Hedefler ve hedef olmayanlar

Hedefler:
- Açılış, paylaşıma ulaşmayı beklemez.
- Uygulama yeni sürümü sessizce bulur ve kullanıcı onayıyla kurar.
- ArtCraft uygulamaları ClickOnce paketinin içindedir ve her yayında en son sürümdür.
- Güncelleme kaydedilmemiş düzeltmeyi sessizce silmez.

Hedef olmayanlar:
- Zorunlu güncelleme.
- İmzalama.
- Atölye (Python) paketinin güncellenmesi.
- 7z paketine güncelleme eklenmesi.

## 3. Yaklaşımlar

| Yaklaşım | Artısı | Eksisi |
|---|---|---|
| ArtCraft ClickOnce paketinin içinde (**seçildi**, kullanıcı 2026-12-04) | Tek kurulum; güncellemeyle gelir | Paket büyük |
| ArtCraft ayrı klasörde | Paket küçük | Ayrı kurulum ve güncelleme |
| ArtCraft yok | Basit yayın | Paketli düzenleme araçları olmaz |

Güncelleme için SAKA mantığı taşınır. 7z için ayrı bir kopyalama güncelleyicisi yazılmaz; SAKA'da yoktur.

## 4. Uygulama davranışı

1. `Portal.Cekirdek` içine `GuncellemeDenetimi` sınıfını taşıyın (kaynak: SAKA `Infrastructure/IO/GuncellemeDenetimi.cs`).
2. Sınıf `ClickOnce_IsNetworkDeployed`, `ClickOnce_CurrentVersion`, `ClickOnce_UpdateLocation` / `ClickOnce_ActivationUri` değişkenlerini okur. Değişken yoksa denetim çalışmaz.
3. Arama penceresi açıldıktan 60 saniye sonra, sonra 30 dakikada bir `.application` sürümünü okuyun. Her hata sessiz kalır.
4. Alt çubuğa «Yenilikler» düğmesi koyun. Yeni sürümde düğme yeşil olur ve «Güncelleme var · vX» yazar.
5. Tıklamada onay sorun. Onaydan sonra bütün pencereleri kapatın. Kaydedilmemiş düzeltme soruları çalışır.
6. Bir pencere kapanmayı reddederse güncelleme başlamaz. Hepsi kapanınca `.application` başlatın.
7. Sürüm notları: `surum_notlari.txt`, SAKA biçimi (`[v1.0.0.0] - tarih`, «• » maddeleri). Görülmemiş sürümde düğmede rozet görünür. Son görülen sürüm `kullanici.json` içinde durur; diğer alanlar korunur.

## 5. Yayın

1. ClickOnce profili: `UpdateEnabled=false`, `InstallFrom=Unc`, `MapFileExtensions=false`, klasör yayını (tek dosya değil), imzasız.
2. **v1'den sonra değiştirmeyin:** derleme adı `Sarnic`, `InstallUrl` paylaşım yolu, imza durumu, mimari `win-x64`.
3. Yeni betik `yayinla-clickonce.ps1`. Parametreler: `-Surum` (zorunlu), `-PaylasimYolu` (zorunlu), `-Kok`, `-Depo`, `-Kurum`.
4. Betik paylaşımdaki sürümden büyük olmayan `-Surum` değerini reddeder.
5. Betik ArtCraft'ın en son sürümlerini indirir ve SHA-256 özetini doğrular. En son sürüm alınamazsa yayın **durur**. `-OnbellektenArtCraft` anahtarı eski önbelleğe bilerek izin verir. İndirme kodu `paketle-portal.ps1` ile ortaktır.
6. ArtCraft dosyaları ve LibVLC `plugins.dat`, bildirim (manifest) üretilmeden önce pakete girer. Sonradan eklenen dosya bildirime girmez.
7. `ayar.json` değerlerini depodaki dosyayı değiştirmeden pakete yazın.
8. Betik sonda `Application Files` içinde beş ArtCraft exe'sini ve `plugins.dat` dosyasını sayar.
9. Yayın Visual Studio MSBuild ister. `dotnet publish` ClickOnce üretemez.
10. `paketle-portal.ps1` (7z) davranışı değişmez.

## 6. Boyut

| Öğe | Değer | Kaynak |
|---|---|---|
| Paketteki ArtCraft (0.13–0.18), açık | 967 MB | ölçüldü |
| Aynı sürümlerin zip toplamı | 479 MB | ölçüldü |
| En son ArtCraft (0.20–0.23) zip toplamı | yaklaşık 650 MB | ölçüldü (GitHub, 2026-12-04) |
| En son ArtCraft, açık | yaklaşık 1,3 GB | tahmin |
| Paylaşımda her sürüm | yaklaşık 1,7 GB | tahmin |

## 7. Doğrulanmamış riskler

- `UpdateEnabled=false` iken `.application` başlatmanın güncellemeyi kurduğu (SAKA'da da doğrulanmadı).
- ClickOnce ortam değişkenlerinin gerçek kurulumda dolu geldiği.
- ClickOnce'ın uzun kurulum yolunda ArtCraft dosyalarının Windows yol sınırını aşmaması.
- Yeni ArtCraft sürümlerinin Sarnıç'ın açtığı dosyalarla uyumu.

## 8. Kabul ölçütleri

1. Derleme hatasız; mevcut testler ve yeni birim testleri geçer.
2. Arayüz testi: güncelleme düğmesi görünür; kaydedilmemiş düzeltmede «İptal» güncellemeyi durdurur.
3. Bu bilgisayarda yerel sınama: v1.0.0.0 kurulur, v1.0.0.1 yayınlanır, uygulama düğmeyi gösterir, güncelleme kurulur, ArtCraft uygulaması paketten açılır. Sınamadan sonra kurulum kaldırılır.
4. `.application` bildiriminde `UpdateEnabled` kapalıdır.

## 9. Uygulayıcıya bırakılanlar

Sınıf ve dosya adları, düğmenin alt çubuktaki yeri, betiğin iç yapısı.
