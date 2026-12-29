# Sarnıç kurulum rehberi

Bu rehber Sarnıç'ı paketleyen, yayınlayan ve kuran kişi içindir. Kullanım için [kullanıcı rehberine](kullanici-rehberi.md), kod ve test için [README](../README.md) dosyasına bakın.

Kurulacak iki parça var:

| Parça | Nereye kurulur | Ne yapar |
|---|---|---|
| **Sarnıç Atölye** | İşlemeyi yapacak tek bilgisayar | Videoları yazıya döker, belgeleri okur, arama dizinini üretir |
| **Sarnıç** (portal) | Her kullanıcının bilgisayarı | Dizinde arar, video ve belgeleri açar |

İkisi ortak bir **depo klasörü** üzerinden konuşur. Hedef bilgisayarlarda Python, .NET, internet ya da yönetici yetkisi gerekmez.

## 1. Atölye

İnternetli geliştirme bilgisayarında, depo kökünde:

```powershell
.\hazirla.ps1     # dist\SarnicAtolye-GPU ve -CPU: Python, modeller, araçlar
.\paketle.ps1     # dist\SarnicAtolye-Paketi.7z
```

`paketle.ps1`, Kdenlive'ın tek dosyalık kurulumunu (`kdenlive-*_standalone.exe`) `_indir\` altında bekler. Çeviri modeli `_indir\modeller-ceviri\` altında yoksa paket çevirisiz üretilir.

Hedef bilgisayarda:

1. Arşivi kısa bir yola açın (örnek: `D:\SarnicAtolye-Paketi`).
2. `BASLAT.bat` > **5** ile kendi kendine testi koşun. "SONUÇ: GEÇTİ" yazmalı.
3. `BASLAT.bat` > **S** ile servisi kurun. Depo klasörünü bir kez sorar, yönetim parolasını kurar ve çalıştığını doğrular.

Servis, kuran kullanıcı oturum açınca başlar. Ayrıntılar paketteki `KULLANIM.txt` ve `OKU-BENI.txt` dosyalarındadır.

## 2. Portal

İki yol var. Güncellemeyi elle dağıtmak istemiyorsanız ClickOnce kullanın.

| Yol | Güncelleme | Üretildiği yer |
|---|---|---|
| **Klasör paketi** | Yeni klasörü elle dağıtırsınız | İnternetli bilgisayar |
| **ClickOnce** | Sarnıç yeni sürümü kendisi bulur, kullanıcı onaylar | Kapalı ağdaki Visual Studio |

### Klasör paketi

```powershell
.\paketle-portal.ps1 -Kok D:\Dersler -Depo \\sunucu\Sarnic-Veri -Kurum "Kurum adı"
```

Çıktı `dist\Sarnic.7z`. Yerel diske açın ve `Sarnic.exe` dosyasını çalıştırın. Ağ paylaşımından çalıştırmayın; Windows her açılışta güvenlik uyarısı gösterir.

### ClickOnce (kapalı ağ)

1. İnternetli bilgisayarda `.\ice-aktarma-paketi.ps1` çalıştırın. Çıktı `dist\ic-ag\Sarnic-ic-ag.7z`; kaynak, NuGet paketleri ve ArtCraft uygulamaları içindedir. Betik yalnız commit edilmiş kaynağı paketler.
2. Arşivi kapalı ağda kısa bir yola açın. Orada Visual Studio, .NET 8 SDK ve ClickOnce yayın bileşeni kurulu olmalı.
3. Paket kökündeki `sarnic-ayar.props` dosyasını doldurun (aşağıdaki tablo). Başka dosya değiştirmeyin.
4. `kaynak\portal\Portal.sln` dosyasını açın. `Portal.Uygulama` > **Publish** > **ClickOnce** profilini seçin, `ApplicationVersion` değerini yazın ve yayınlayın.
5. `Portal.Uygulama\bin\ClickOnce\` içeriğini `InstallUrl` paylaşımına kopyalayın.
6. Kullanıcı paylaşımdaki `Sarnic.application` dosyasını çalıştırır.

Komut satırından yayın için Visual Studio'nun MSBuild'i gerekir (`dotnet publish` ClickOnce'ı tamamlayamaz):

```powershell
& "<Visual Studio>\MSBuild\Current\Bin\MSBuild.exe" kaynak\portal\Portal.Uygulama\Portal.Uygulama.csproj -restore -t:Publish -p:PublishProfile=ClickOnce -p:ApplicationVersion=1.0.0.0
```

### Yeni sürüm

1. `kaynak\portal\Portal.Uygulama\surum_notlari.txt` dosyasının başına yeni sürüm bölümü ekleyin.
2. `ApplicationVersion` değerini artırıp yeniden yayınlayın ve çıktıyı aynı paylaşıma kopyalayın.

Hangi derlemenin kurulu olduğunu Ayarlar penceresinin altındaki satır gösterir: yayın sürümü, derleme tarihi ve kaynak commit'i.

## 3. Ayarlar

`sarnic-ayar.props` (ClickOnce yayınından önce doldurulur):

| Alan | Anlamı | Boşsa |
|---|---|---|
| `InstallUrl` | Yayın paylaşımı, örnek `\\paylasim\Sarnic\` | Yayın durur |
| `SarnicKok` | İşlenmiş derslerin klasörü | İlk açılışta kısa bir sihirbaz kök ve dizin klasörünü sorar |
| `SarnicDizin` | Atölye servisinin depo klasörü | `<kok>\_sarnic` kullanılır |
| `SarnicKurum` | Pencere başlığındaki kurum adı | Yalnız "Sarnıç" yazar |
| `SarnicImzaParmakIzi` | Kod imzalama sertifikasının parmak izi | Yayın imzasızdır |
| `SarnicZamanDamgasi` | Zaman damgası sunucusu | Zaman damgası eklenmez |

Klasör paketinde aynı üç değer `ayar.json` içindedir: `kok`, `dizin`, `kurum`. Kullanıcının kendi seçimleri `%LOCALAPPDATA%\Sarnic\kullanici.json` dosyasında durur ve `ayar.json` değerlerinin önüne geçer.

Yayın kuralları:

- `SarnicKok`, `SarnicDizin` ya da `SarnicKurum` doluysa pakete giren `ayar.json` bu değerlerden üretilir. Kaynak `ayar.json` içinde `vlcSecenekleri` varsa yayın durur, çünkü o alan kaybolurdu.
- `InstallUrl` içinde `SUNUCU` yer tutucusu kalırsa yayın durur.
- `harici\artcraft\` altındaki beş uygulamadan biri eksikse yayın durur. Kapalı ağ paketi bu klasörü hazır getirir.

## 4. İlk yayından sonra değiştirmeyin

Aşağıdakilerden biri değişirse kurulu kullanıcılar güncelleme alamaz:

- derleme adı `Sarnic`
- `InstallUrl` paylaşım yolu
- mimari `win-x64`
- imza durumu ve imzalayan sertifika

## 5. İmza

Yayın bugün imzasızdır ve kurulumda "bilinmeyen yayımcı" uyarısı çıkar. İmzalı yayın hazır, ama kapalı durur; açmak için kurumun kod imzalama sertifikası gerekir.

**İlk yayın henüz yapılmadıysa sertifikayı bekleyip doğrudan imzalı başlamak en temizidir.** Aşağıdaki geçiş sorunu o zaman hiç yaşanmaz.

### Açmak

1. Sertifikayı özel anahtarıyla, yayını yapan kullanıcının **Kişisel** sertifika deposuna kurun. Sertifika dosyasını ya da parolasını depoya ve paketin içine koymayın.
2. Parmak izini okuyun:
   ```powershell
   Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Format-List Subject, Thumbprint, NotAfter
   ```
3. Parmak izini `sarnic-ayar.props` içindeki `SarnicImzaParmakIzi` alanına yazın. Ağda zaman damgası sunucusu varsa adresini `SarnicZamanDamgasi` alanına yazın.
4. Her zamanki gibi yayınlayın. Sertifika bulunamazsa yayın durur.

Uyarının kalkması için kullanıcı bilgisayarlarının sertifikayı tanıması gerekir: kök sertifika **Güvenilen Kök Sertifika Yetkilileri**, imzalama sertifikası **Güvenilen Yayımcılar** deposunda olmalı. Bunu genellikle bilgi işlem grup ilkesiyle dağıtır.

### Kurulu kullanıcılar varken geçmek

Bir ClickOnce uygulamasının kimliği ad, dil, mimari ve imzanın açık anahtarından oluşur. İmzasızdan imzalıya geçmek ya da başka anahtarlı bir sertifika kullanmak bu kimliği değiştirir. Windows yeni yayını kurulu Sarnıç'ın güncellemesi saymaz.

Geçiş bir kez, planlı yapılmalı:

1. Önce tek bir deneme bilgisayarında eski kurulumun üstüne deneyin. Bu geçiş bu projede henüz denenmedi.
2. Kullanıcılara eski Sarnıç'ı **Ayarlar > Uygulamalar** üzerinden kaldırtın.
3. Paylaşımdaki imzalı `Sarnic.application` dosyasını yeniden kurdurun.

Tema, kök klasör gibi kullanıcı ayarları `%LOCALAPPDATA%\Sarnic` altında, ClickOnce klasörünün dışında durduğu için kaldırma sırasında silinmez.

### Sertifikanın süresi

Zaman damgası yoksa sertifikanın süresi dolunca imza geçerliliğini yitirir ve uyarı geri gelir. Damga sunucusu yoksa bitiş tarihini takvime yazın ve sertifikayı aynı anahtarla yeniletin; anahtar değişirse yukarıdaki geçiş yeniden gerekir.

Kaynaklar: [ClickOnce ve Authenticode](https://learn.microsoft.com/visualstudio/deployment/clickonce-and-authenticode), [ClickOnce kimliği](https://learn.microsoft.com/archive/blogs/winformsue/clickonce-identities-what-they-are-why-you-should-care).

## 6. Sorun giderme

| Belirti | Bakılacak yer |
|---|---|
| Video açılmıyor | Kurulumda `libvlc\win-x64\libvlc.dll` ve `libvlc\win-x64\plugins\` duruyor mu |
| "Dizin hazır değil" | `SarnicDizin` ile Atölye servisinin depo klasörü aynı mı; paylaşıma erişim var mı |
| "Atölye servisi bulunamadı" | Atölye bilgisayarında servisi kuran kullanıcının oturumu açık mı; `BASLAT.bat` > **S** ile yeniden başlatın |
| `.exe` ya da `.dll` engelleniyor | Uygulama denetimi (Defender/AppLocker) klasöre izin vermeli |
| Yayın "MSB4803" ile duruyor | `dotnet publish` yerine Visual Studio ya da Visual Studio MSBuild kullanın |
| Yayın "MSB4044 … SignFile … CertificateThumbprint" ile duruyor | `SarnicImzaParmakIzi` değerindeki sertifika, yayını yapan kullanıcının Kişisel deposunda yok |
| Beklenmeyen kapanma ya da hata | Ayarlar > **Tanı paketi…**; günlükler `%LOCALAPPDATA%\Sarnic\gunluk` klasöründe (en çok 5 dosya, her biri 1 MB) |
| Ayar dosyasındaki değer işe yaramıyor | Ayarlar penceresinin altındaki sarı uyarı hangi alanın yok sayıldığını yazar |
