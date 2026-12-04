# Sarnıç Atölye ve Sarnıç

Kapalı ağda çalışan birleşik arama paketi üç temel yetenek sunar:

1. **Dosya adı araması**: Tanımlı klasörlerdeki dosya ve klasör adlarında anında alt dize araması yapar.
2. **Belge içeriği ve OCR**: PDF, Office ve görüntü dosyalarının metinlerini ve taranmış sayfalarını arar.
3. **Video transkript araması**: Ders videolarının konuşma dökümlerinde ve teknik terimlerinde arama yapar.

Paket iki parçadan oluşur:

1. **Sarnıç Atölye** (`kaynak/app/sarnicatolye`, Python): Videolardan transkript çıkarır, belgelerden metin çıkarıp OCR uygular, eski belge biçimlerini dönüştürür ve arama dizini üretir. Elektronik harp terim sözlüğü (`kaynak/terimler.txt`) ve düzeltme katmanı içerir. Çok kameralı ve parçalı kayıtlar için `isle-grup` komutu ve ses tabanlı senkron (`senkron.py`, `parca_zinciri.py`, `ders_json.py`) vardır.
2. **Sarnıç** (`kaynak/portal`, .NET 8 + WPF + LibVLCSharp): Dosya adlarını, belge sayfalarını ve video transkriptlerini tek noktadan arar. Transkriptteki cümleye tıklayınca videoyu o dakikada açar, belge sonucuna tıklayınca ilgili sayfayı açar, çok açılı dersleri senkron oynatır. Sonuçları doğrudan ArtCraft taşınabilir uygulamalarıyla açıp düzenleme olanağı sunar. Düzenleme modu parola ister; her düzeltme ayrı dosyadır ve kimin yazdığı kaydedilir.

Yeni çıktı klasörleri `<ad>_islenmis` ekiyle oluşturulur. Sarnıç eski `<ad>_videoperisi` klasörlerini de tarar.
Atölye servisi `BASLAT.bat` menüsündeki **S** ile tek adımda kurulur (depo yolu, parola, doğrulama). Portal paketini `paketle-portal.ps1 -Depo \\sunucu\Sarnic-Veri` ile üretirseniz `ayar.json` içindeki `dizin` hazır gelir.
Portal paketindeki `ayar.json` dosyasının `kurum` alanı pencere başlığına ön ek olur: `<kurum> Sarnıç`.

- **Eski belge biçimleri (2000 ve öncesi)**: LibreOffice, DjVuLibre ve 7-Zip entegrasyonuyla eski metin, hesap tablosu, sunum ve arşiv biçimleri modern biçimlere dönüştürülür ve düzenlenebilir kopyaları (`duzenlenebilir.docx` vb.) depoda saklanır.
- **ArtCraft entegrasyonu**: WordCraft, GridCraft, DeckCraft, PdfCraft ve PhotoCraft taşınabilir uygulamaları pakette yerleşik gelir (`artcraft\` klasörü). Sonuçlara sağ tıklayarak veya belge görüntüleyiciden doğrudan düzenleme yapılır; düzenlenebilir kopyalar `%USERPROFILE%\Documents\Sarnic\` altına kopyalanır ve arşivdeki özgün dosya asla değişmez. Sistemde birden çok sürüm varsa en güncel sürüm kendiliğinden seçilir.

## Belge ve dizin

Komutlar `sarnicatolye` paketi üzerinden çalıştırılır:
```
python -m sarnicatolye dizinle --kok "\\sunucu\Dersler"
python -m sarnicatolye belge "D:\belgeler\rapor.pdf" --profil uyarlamali
```

Tasarım sözleşmesi ve ortak şema dosyaları:
- Tasarım sözleşmesi: `kaynak/dokuman/sarnic_spec.md`
- Ortak veritabanı şeması: `kaynak/ortak/dizin_sema.sql`
- Normalizasyon test vakaları: `kaynak/ortak/normalizasyon_vakalari.json` ve `kaynak/ortak/dosya_normalizasyon_vakalari.json`

## Derleme ve test
```
dotnet build kaynak/portal/Portal.sln
dotnet test  kaynak/portal/Portal.sln
python -m unittest discover -s kaynak/tests -p "test_*.py"   # PYTHONPATH=kaynak/app
```
Portalı yayınlamak: `dotnet publish kaynak/portal/Portal.Uygulama/Portal.Uygulama.csproj -c Release -r win-x64 --self-contained`.

`Portal.ArayuzTestleri` gerçek pencere açar; bir senaryo fare imlecini kısa süre oynatır. Etkileşimli bir masaüstü oturumunda koşun ve koşum sırasında fareye dokunmayın.

## Bilinen sınırlar (ölçüldü)
- libvlc, `\\sunucu\paylaşım\...` yazımını açamaz; portal bunu `//sunucu/paylaşım/...` biçimine çevirir (`VlcYolu`).
- Ağ paylaşımındaki `.exe` Windows "Dosya Aç - Güvenlik Uyarısı" gösterir; portalı yerel diskten çalıştırın veya sunucuyu "Yerel intranet" bölgesine alın.
- Çok açılı oynatıcı ve düzenleme arayüzü gerçek derste ve Windows 10'da denenmedi.

Üçüncü taraf bileşenler (ffmpeg, libvlc, faster-whisper, modeller) bu depoda yoktur; kendi lisanslarına tabidir.

## ClickOnce yayını
`dotnet publish` ClickOnce'ı tamamlayamaz (MSB4803: UpdateManifest görevi .NET Core MSBuild'de yok; ölçüldü). Visual Studio 2022/2026 «Publish» düğmesini veya Visual Studio MSBuild'i kullanın:
```
"C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" kaynak\portal\Portal.Uygulama\Portal.Uygulama.csproj -restore -t:Publish -p:PublishProfile=ClickOnce -p:InstallUrl=\\paylasim\Sarnic\ -p:ApplicationVersion=1.0.0.0
```
Profil: `kaynak/portal/Portal.Uygulama/Properties/PublishProfiles/ClickOnce.pubxml` (`SelfContained=true`, `win-x64`, `InstallFrom=Unc`, `UpdateEnabled=false`, `MapFileExtensions=false`, imzasız, klasör yayını). Çıktı: `bin\ClickOnce\`.

Yayından önce iki hazırlığı tamamlayın:
1. Depo kökündeki `sarnic-ayar.props` dosyasında `InstallUrl` (örnek: `\\paylasim\Sarnic\`), `SarnicKok`, `SarnicDizin` ve `SarnicKurum` değerlerini doldurun; başka dosya değiştirmeyin. `InstallUrl` komut satırından `-p:InstallUrl=...` ile de verilebilir; `SUNUCU` yer tutucusuyla yayın durur. `SarnicKok`/`SarnicDizin`/`SarnicKurum` alanlarından en az biri doluysa ClickOnce yayını `obj` altında `ayar.json` üretip pakete onu koyar (kaynak `ayar.json` içinde `vlcSecenekleri` varsa yayın durur); hepsi boşsa mevcut `kaynak/portal/Portal.Uygulama/ayar.json` kullanılır.
2. `harici\artcraft\` altında beş uygulamayı (`wordcraft`, `gridcraft`, `deckcraft`, `pdfcraft`, `photocraft`) açık halde bulundurun. Kapalı ağ için `ice-aktarma-paketi.ps1` bu klasörü ve çevrimdışı NuGet paketlerini (`LocalPackages\`) hazırlar.

Yayın sırasında MSBuild hedefleri `Sarnic.exe --vlc-onbellek` çalıştırır. Hedefler `libvlc\win-x64\plugins\plugins.dat` ve `artcraft\` dosyalarını bildirime (`Sarnic.dll.manifest`) ekler. Yalnız `libvlc\win-x64` yayımlanır. Eksik ArtCraft exe'si veya eksik/boş `plugins.dat` yayını durdurur.

**v1'den sonra değiştirmeyin:** derleme adı `Sarnic`, `InstallUrl` paylaşım yolu, imza durumu (`SignManifests=false`) ve mimari `win-x64`.
