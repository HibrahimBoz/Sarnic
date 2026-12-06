# Güncelleme tasarımı (v1 öncesi)

Durum: onaylandı ve uygulandı (2026-12-04). Dal: `wip/guncelleme`.

## 1. Amaç

Sarnıç v1 dağıtılmadan önce SAKA'nın güncelleme mantığını Sarnıç'a taşıyın. Dağıtım kimliği v1'den sonra değişemez.

## 2. Hedefler ve hedef olmayanlar

Hedefler:
- Açılış, paylaşıma ulaşmayı beklemez.
- Uygulama yeni sürümü sessizce bulur ve kullanıcı onayıyla kurar.
- ArtCraft uygulamaları ClickOnce paketinin içindedir. İçe aktarma paketi üretilirken en son sürüm alınır.
- İç ağda derleme ve yayın internetsiz tamamlanır.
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

## 5. Kapalı ağ: içe aktarma ve yayın

Akış (kullanıcı 2026-12-04): internetli bilgisayarda her şey indirilir ve tek pakete konur. Kullanıcı paketi iç ağa taşır, Visual Studio 2022 ile açar, derler ve yayınlar. İç ağda indirme yoktur.

### 5.1 İçe aktarma paketi (internetli bilgisayarda üretilir)

1. Yeni betik `ice-aktarma-paketi.ps1` paketi üretir.
2. Paket içeriği:
   - Kaynak kod ve `Portal.sln`.
   - `LocalPackages\`: bütün NuGet paketleri. Self-contained `win-x64` çalışma zamanı, apphost ve ReadyToRun paketleri dahil.
   - `nuget.config`: `<clear/>` ve yalnız `LocalPackages`.
   - `harici\artcraft\`: beş uygulamanın indirme anındaki en son sürümü, açılmış halde. SHA-256 özeti doğrulanır. En son sürüm alınamazsa betik durur.
   - `Directory.Build.props`: çalışma zamanı ve Windows SDK paket sürümü sabit. Böylece iç ağdaki herhangi bir .NET 8 SDK aynı paketleri ister.
   - .NET SDK pakete konmaz; iç ağda vardır (kullanıcı 2026-12-04, SAKA yayını).
   - `SURUMLER.txt`, dosya özet listesi (SHA-256) ve `OKU-BENI-IC-AG.txt` (kurulum ve yayın adımları).
3. ArtCraft ve paketler git'e girmez.

### 5.2 İç ağda yayın (Visual Studio 2022)

1. Yayın, Visual Studio «Publish» düğmesi ve `ClickOnce` profiliyle tamamlanır. Ek betik gerekmez.
2. ArtCraft dosyaları ve LibVLC `plugins.dat`, bildirim (manifest) üretilmeden önce MSBuild hedefiyle pakete girer.
3. Profil: `UpdateEnabled=false`, `InstallFrom=Unc`, `MapFileExtensions=false`, klasör yayını (tek dosya değil), imzasız.
4. Kullanıcı dört ayarı tek dosyada, depo kökündeki `sarnic-ayar.props` içinde yazar (`InstallUrl`, `SarnicKok`, `SarnicDizin`, `SarnicKurum`); profil bu dosyayı içe aktarır. `SarnicKok`/`SarnicDizin`/`SarnicKurum` alanlarından en az biri doluysa ClickOnce yayını `obj` altında `ayar.json` üretip bildirime koyar (kaynak `ayar.json` içinde `vlcSecenekleri` varsa yayın durur); hepsi boşsa mevcut `ayar.json` kullanılır.
5. **v1'den sonra değiştirmeyin:** derleme adı `Sarnic`, `InstallUrl` paylaşım yolu, imza durumu, mimari `win-x64`.
6. Eksik ArtCraft exe'si veya `plugins.dat` varsa yayın hata verir.

### 5.3 İç ağdaki bilgisayarda gerekenler

- Visual Studio 2022, .NET 8 SDK ve ClickOnce yayın bileşeni. İç ağda SAKA bu araçlarla yayınlanıyor (kullanıcı 2026-12-04). Pakete konmaz.
- SAKA belgesinde görülen SDK sürümü 8.0.426'dır (`Docs/System4/EKRAN_SEKME_PLANI.md`).

### 5.4 Kapsam

Paket Sarnıç (Visual Studio çözümü) içindir. Sarnıç Atölye (Python) paketi `hazirla.ps1` ile ayrı üretilir ve bu tasarımda değişmez.

`paketle-portal.ps1` (7z) davranışı değişmez.

## 6. Boyut (ölçüldü, 2026-12-04)

| Öğe | Değer |
|---|---|
| ArtCraft zip toplamı (WordCraft 0.20.0, GridCraft 0.20.0, DeckCraft 0.20.0, PdfCraft 0.23.2, PhotoCraft 0.23.1) | yaklaşık 620 MB |
| NuGet paketi sayısı | 43 |
| İçe aktarma paketi, açık klasör | 1,7 GB |
| Paylaşımda her yayın sürümü | 1,7 GB |
| Kurulu kopyadaki en uzun dosya yolu (kullanıcı adı 5 karakter) | 208 karakter |

## 7. Sınama sonuçları ve açık riskler

Ölçüldü (bu bilgisayar, Windows 11, VS 2026, SDK 10.0.401):
- Boş NuGet önbelleği ve yalnız `LocalPackages` ile derleme 0 hata; ClickOnce yayını başarılı; çalışma zamanı 8.0.32 (bu ölçüm sürüm 8.0.32 iken yapıldı). 2026-12-06: paket 8.0.31'e sabitlendi (SAKA'nın iç ağda çalışan sürümü); 8.0.32 paketleri yedek olarak `LocalPackages` içinde durur.
- Yerel klasörden kurulum, 1.0.0.2 → 1.0.0.3 güncellemesi: düğme göründü, onaydan sonra uygulama kapandı, yeni sürüm kuruldu ve açıldı.
- `UpdateEnabled=false` iken ClickOnce ortam değişkenleri dolu geldi; `.application` başlatmak güncellemeyi kurdu.
- Beş ArtCraft uygulaması kurulu kopyadan açıldı. Sınama kurulumu kaldırıldı.
- Bulunan ve düzeltilen hata: `app.manifest` içindeki `trustInfo` ClickOnce bildiriminde ikinci kez yer aldı; kurulan uygulama açılmadı. Yayın artık `app.clickonce.manifest` kullanır.

Doğrulanmadı:
- Visual Studio 2022 «Publish» düğmesi ve .NET 8 SDK (8.0.426) ile derleme.
- UNC paylaşımından (`\\sunucu\...`) kurulum ve güncelleme.
- Windows 10.
- Uzun kullanıcı adında yol sınırı (260 karakter; 5 karakterlik adda pay 52).

## 8. Kabul ölçütleri

1. Derleme hatasız; mevcut testler ve yeni birim testleri geçer.
2. Arayüz testi: güncelleme düğmesi görünür; kaydedilmemiş düzeltmede «İptal» güncellemeyi durdurur.
3. Çevrimdışı kanıtı: paket boş bir klasöre açılır, boş NuGet önbelleği ve yalnız `LocalPackages` kaynağıyla derlenir ve yayınlanır.
4. Bu bilgisayarda yerel sınama: v1.0.0.0 kurulur, v1.0.0.1 yayınlanır, uygulama düğmeyi gösterir, güncelleme kurulur, ArtCraft uygulaması paketten açılır. Sınamadan sonra kurulum kaldırılır.
5. `.application` bildiriminde `UpdateEnabled` kapalıdır.
6. Visual Studio 2022 ve .NET 8 SDK ile sınama: bu bilgisayarda yalnız Visual Studio 2026 ve SDK 10.0.401 var (ölçüldü). SDK 8 sonucu iç ağda görülür.

## 9. Uygulayıcıya bırakılanlar

Sınıf ve dosya adları, düğmenin alt çubuktaki yeri, betiğin iç yapısı.
