# Sarnıç

[![Derleme ve testler](https://github.com/HibrahimBoz/Sarnic/actions/workflows/derleme.yml/badge.svg?branch=master)](https://github.com/HibrahimBoz/Sarnic/actions/workflows/derleme.yml)

Kapalı ağda çalışan birleşik arama: dosya adları, belge içeriği (OCR dahil) ve video konuşmaları tek kutudan aranır.

| Kim için | Belge |
|---|---|
| Sarnıç'ı kullanan | [Kullanıcı rehberi](belgeler/kullanici-rehberi.md) ve programdaki F1 yardımı |
| Paketleyen, kuran, yayınlayan | [Kurulum rehberi](belgeler/kurulum-rehberi.md) |
| Geliştiren | Bu dosya |

## Yapı

| Klasör | İçerik |
|---|---|
| `kaynak/app/sarnicatolye` | **Atölye** (Python 3.12): transkript, belge metni ve OCR, eski biçim dönüşümü, dizin üretimi |
| `kaynak/portal/Portal.Uygulama` | **Portal** (.NET 8, WPF, LibVLCSharp): arama, oynatıcı, belge görüntüleyici, Atölye Yönetimi |
| `kaynak/portal/Portal.Cekirdek` | Portalın arayüzsüz mantığı; birim testlerinin çoğu bunu sınar |
| `kaynak/portal/Portal.Servis` | Atölye'nin iş kuyruğu servisi |
| `kaynak/portal/Portal.Baslatici` | Atölye paketinin tek dosyalık başlatıcısı |
| `kaynak/ortak` | İki tarafın paylaştığı veritabanı şeması ve normalizasyon vakaları |
| `kaynak/tests` | Python testleri |
| `kaynak/dokuman` | Tasarım belgeleri; dizin sözleşmesi `sarnic_spec.md`, biten planlar `arsiv/` klasöründe |
| `*.ps1` | Paketleme betikleri (aşağıda) |

Atölye çıktıları kaynağın yanına `<ad>_islenmis` klasörüne yazar. Portal eski `<ad>_videoperisi` klasörlerini de tarar.

## Derleme ve test

```powershell
dotnet build kaynak/portal/Portal.sln
dotnet test  kaynak/portal/Portal.sln
$env:PYTHONPATH = 'kaynak/app'; python -m unittest discover -s kaynak/tests -p "test_*.py"
```

- Portal yalnız Windows'ta derlenip koşar.
- `Portal.ArayuzTestleri` gerçek pencere açar, bir senaryo fare imlecini kısa süre oynatır. Kendi bilgisayarınızda koşarken fareye dokunmayın.
- Python testleri `hazirla.ps1` içindeki paket listesini ister. OCR modeli, LibreOffice, DjVuLibre ya da çeviri ölçüm kütüphanesi yoksa o testler atlanır.

Atölye'yi kaynaktan çalıştırmak:

```powershell
python -m sarnicatolye dizinle --kok "\\sunucu\Dersler"
python -m sarnicatolye belge "D:\belgeler\rapor.pdf" --profil uyarlamali
```

### Otomatik derleme

| Akış | Ne zaman | Ne yapar |
|---|---|---|
| `derleme.yml` | Her dalda her push, çataldan gelen her PR | Windows'ta portal derlemesi, birim ve arayüz testleri, Python testleri |
| `yayin-denemesi.yml` | Proje, yayın profili ya da kapalı ağ paketi betiği değişince; elle de başlatılır | Kapalı ağ paketini üretir, yalnız o paketle ClickOnce yayını yapar ve çıktıyı denetler |

Akışlar hiçbir şey yayımlamaz ve depo anahtarı kullanmaz.

## Paketleme

| Betik | Çıktı |
|---|---|
| `hazirla.ps1`, sonra `paketle.ps1` | Atölye paketi |
| `paketle-portal.ps1` | Portal klasör paketi |
| `ice-aktarma-paketi.ps1` | Kapalı ağda derleme ve ClickOnce yayını için kaynak + çevrimdışı NuGet paketleri |

Adımlar, ayarlar ve imza [kurulum rehberinde](belgeler/kurulum-rehberi.md).

ClickOnce tarafında bilinmesi gerekenler:

- Profil: `Portal.Uygulama/Properties/PublishProfiles/ClickOnce.pubxml`. `dotnet publish` ClickOnce'ı tamamlayamaz (MSB4803); Visual Studio MSBuild'i gerekir.
- `Portal.Uygulama.csproj` içindeki hedefler yayından önce `InstallUrl`, imza parmak izi ve `harici\artcraft\` içeriğini denetler; `Sarnic.exe --vlc-onbellek` ile `plugins.dat` üretir ve bunu ArtCraft dosyalarıyla birlikte bildirime ekler.
- **İlk yayından sonra değiştirmeyin:** derleme adı `Sarnic`, `InstallUrl`, imza durumu, `win-x64`.

## Bilinen sınırlar (ölçüldü)

- libvlc `\\sunucu\paylaşım\...` yazımını açamaz; portal bunu `//sunucu/paylaşım/...` biçimine çevirir (`VlcYolu`).
- Ağ paylaşımındaki `.exe` Windows güvenlik uyarısı gösterir; portalı yerel diskten çalıştırın.
- Çok açılı oynatıcı ve düzenleme arayüzü gerçek derste ve Windows 10'da denenmedi.

## Sıradaki büyük işler

- **Atölye arayüzü:** Atölye bugün `BASLAT.bat` menüsüyle kullanılır. Hedef, iş eklemeyi, izlemeyi ve testi tek pencerede toplamaktır. Python tarafı motor olarak kalır; Portal'daki Atölye Yönetimi penceresi bunun başlangıcıdır.
- **İmzalı yayın:** hazır, kod imzalama sertifikasını bekler ([kurulum rehberi](belgeler/kurulum-rehberi.md), 5. bölüm).

ffmpeg, libvlc, faster-whisper, modeller ve ArtCraft uygulamaları bu depoda yoktur; kendi lisanslarına tabidir.
