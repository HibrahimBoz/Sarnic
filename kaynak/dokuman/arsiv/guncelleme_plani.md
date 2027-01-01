# Güncelleme ve Kapalı Ağ Paketi Uygulama Planı

> Yürütme: depo sahibinin kodlama hattı (yazar, farklı havuzdan inceleyici, Claude son denetim).

**Amaç:** Sarnıç'a SAKA güncelleme mantığını taşımak ve iç ağda Visual Studio 2022 ile yayınlanabilen tam bir içe aktarma paketi üretmek.

**Mimari:** Saf mantık `Portal.Cekirdek` içinde, arayüz `AramaPenceresi` alt çubuğunda. ArtCraft ve `plugins.dat` MSBuild hedefiyle ClickOnce bildirimine girer. Paket `ice-aktarma-paketi.ps1` ile üretilir.

**Teknoloji:** .NET 8, WPF, ClickOnce (Visual Studio MSBuild), PowerShell 7 ve 5.1, xUnit.

**Tasarım:** `kaynak/dokuman/guncelleme_tasarim.md`

## Genel kısıtlar

- Derleme adı `Sarnic`, mimari `win-x64`, imzasız, klasör yayını.
- Profil: `UpdateEnabled=false`, `InstallFrom=Unc`, `MapFileExtensions=false`.
- İlk denetim 60 saniye, sonraki denetim 30 dakika. Denetimdeki her hata sessiz kalır.
- Yeni NuGet bağımlılığı eklenmez.
- Depoya `harici/`, `LocalPackages/`, `nuget.config`, `global.json` girmez. Bunları yalnız paket betiği üretir.
- `paketle-portal.ps1` ve `hazirla.ps1` davranışı değişmez.
- Arayüz metinleri ve kod adları Türkçe; mevcut üslup korunur.

## Gözden geçirme odağı

1. Onay anında paylaşıma ulaşılamaz: pencere açık kalır, kullanıcıya ileti çıkar, süreç başlamaz.
2. Taslak sorusunda «İptal»: güncelleme süreci başlamaz, düğme yeşil kalır.
3. Paylaşımdaki sürüm aynı ya da eski: düğme değişmez.
4. `surum_notlari.txt` yok ya da `kullanici.json` bozuk: uygulama açılır, rozet çıkmaz ya da güvenle çıkar.
5. Onay kutusu açıkken ikinci tıklama ya da ikinci denetim: ikinci kutu açılmaz.

## Görev 1: Çekirdek mantık

**Dosyalar:**
- Oluştur: `kaynak/portal/Portal.Cekirdek/GuncellemeDenetimi.cs`, `kaynak/portal/Portal.Cekirdek/SurumNotuOzeti.cs`
- Değiştir: `kaynak/portal/Portal.Cekirdek/KokYapilandirma.cs`
- Test: `kaynak/portal/Portal.Testleri/GuncellemeDenetimiTestleri.cs`, `SurumNotuOzetiTestleri.cs`, `KokYapilandirmaTestleri.cs`

**Arayüzler (üretir):**
- `GuncellemeDenetimi.Hedef(Version Mevcut, string Konum)`; `HedefCoz(Func<string,string?>)`; `ManifestKonumu(string)`; `ManifestSurumu(string)`; `YeniMi(Version?, Version?)`; `Task<(Version Surum, string Manifest)?> DenetleAsync(Hedef, CancellationToken)`.
- `SurumNotuOzeti(string Surum, string Tarih, string Baslik, IReadOnlyList<string> Maddeler)`; `Ayristir(string)`; `Oku(string? yol = null)` (varsayılan `AppContext.BaseDirectory\surum_notlari.txt`); `YeniMi(string? sonGorulen, string guncelSurum)`.
- `KokYapilandirma.SonGorulenSurumOku(string? yol = null)`, `SonGorulenSurumKaydet(string surum, string? yol = null)`; JSON anahtarı `son_gorulen_surum`.

- [ ] Testleri yazın: ortam değişkeni yoksa `HedefCoz` null; `file:` URI, klasörde tek `.application`, klasörde iki `.application` (null); `1.0.0.1` > `1.0.0.0` yeni, eşit ve eski değil; erişilemeyen konumda `DenetleAsync` null; sürüm notunda yalnız ilk sürümün maddeleri; kayıt `kok`, `ceviri_goster` ve bilinmeyen alanları korur; bozuk JSON'da okuma null.
- [ ] Testlerin başarısız olduğunu görün: `dotnet test kaynak/portal/Portal.Testleri`.
- [ ] Kodu yazın. SAKA `GuncellemeDenetimi.cs` ve `SurumNotuOzeti.cs` davranışını koruyun.
- [ ] Testleri geçirin ve commit atın.

## Görev 2: Arayüz

**Dosyalar:**
- Oluştur: `kaynak/portal/Portal.Uygulama/AramaPenceresi.Guncelleme.cs`, `kaynak/portal/Portal.Uygulama/surum_notlari.txt`
- Değiştir: `AramaPenceresi.xaml` (durum çubuğu), `AramaPenceresi.xaml.cs` (`OnClosed`, `OnClosing`), `Portal.Uygulama.csproj` (`surum_notlari.txt` Content)
- Test: `kaynak/portal/Portal.ArayuzTestleri/GuncellemeTestleri.cs`

**Arayüzler:**
- Tüketir: Görev 1; mevcut `AramaPenceresi.SurecBaslat`.
- Üretir (test için `internal`): `static Func<string,string?> OrtamOku`; `static TimeSpan IlkDenetimGecikmesi` (60 sn), `DenetimAraligi` (30 dk); `static Action UygulamayiKapat` (varsayılan `Application.Current.Shutdown`); düğme adı `YeniliklerDugmesi`.

**Davranış:**
- Düğme metni «Yenilikler»; görülmemiş sürümde «Yenilikler •». Tıklama notları açılır kutuda gösterir ve son görülen sürümü kaydeder.
- Yeni sürümde düğme yeşil, metin «Güncelleme var · v{sürüm}». Tıklama onay kutusu açar (başlık «Güncelleme», Evet/Hayır).
- «Evet»: önce `DenetleAsync` yeniden çalışır. Sonuç yoksa ileti «Güncelleme konumuna erişilemiyor.» ve hiçbir pencere kapanmaz.
- Sonuç varsa `Close()` çağrılır. `OnClosing` reddederse güncelleme niyeti silinir. `OnClosed` içinde `.application` `UseShellExecute=true` ile başlatılır, sonra `UygulamayiKapat`.
- Süreç başlatılamazsa ileti `.application` yolunu gösterir.
- Pencere kapanınca denetim döngüsü iptal olur.

- [ ] Arayüz testlerini yazın (`SahteVeriOrtami`, `MessageBoxYanitlayici`): yeni sürümde düğme metni; aynı sürümde «Yenilikler»; «Hayır»da süreç yok; «Evet»te süreç manifest yoluyla bir kez başlar; taslakta «İptal» süreci engeller; onay anında manifest silinmişse pencere açık kalır.
- [ ] Kodu yazın, testleri geçirin, commit atın.

## Görev 3: ClickOnce yayın profili ve hedefler

**Dosyalar:**
- Değiştir: `Properties/PublishProfiles/ClickOnce.pubxml`, `Portal.Uygulama.csproj`, `.gitignore`, `README.md` (ClickOnce bölümü)

**Davranış:**
- Profil: `InstallUrl` varsayılanı `\\SUNUCU\Sarnic\`; `InstallFrom=Unc`; `UpdateEnabled=false`; `MapFileExtensions=false`.
- `PublishProtocol=ClickOnce` iken `$(MSBuildProjectDirectory)\..\..\..\harici\artcraft\**` dosyaları `artcraft\` altında yayına ve bildirime girer.
- Derlemeden sonra `Sarnic.exe --vlc-onbellek` çalışır; `libvlc\win-x64\plugins\plugins.dat` yayına ve bildirime girer.
- Yayın hata verir: beş ArtCraft klasöründen birinde exe yok; `plugins.dat` yok ya da boş; `InstallUrl` içinde `SUNUCU` var. Her hata iletisi çözümü söyler.
- Normal derleme ve `Klasor` profili bu adımları çalıştırmaz.

- [ ] Sahte `harici/artcraft` ağacıyla (her uygulamada küçük bir exe) VS MSBuild yayını koşun; `Sarnic.dll.manifest` içinde `artcraft\` dosyaları ve `plugins.dat` görünsün.
- [ ] Üç hata durumunu tek tek koşun; her biri yayını durdursun.
- [ ] Commit atın.

## Görev 4: İçe aktarma paketi betiği

**Dosyalar:**
- Oluştur: `ice-aktarma-paketi.ps1`

**Parametreler:** `-Cikti` (varsayılan `dist\ic-ag`), `-CalismaZamani` (varsayılan: nuget.org'daki en yeni 8.0.x), `-ArtCraftOnbellek` (varsayılan `_indir\artcraft`). .NET SDK indirilmez ve pakete konmaz; iç ağda .NET 8 SDK (örn. 8.0.426) vardır.

**Davranış:**
1. `git archive HEAD` ile temiz kaynak kopyası.
2. Beş ArtCraft için GitHub `releases/latest`; `sha256` özeti zorunlu. API, varlık, özet ya da doğrulama eksikse betik durur. Önbellekteki zip yalnız aynı sürüm ve aynı özetle kullanılır.
3. Çözümdeki her proje ve depodaki her `dotnet publish` çağrısının bayrakları için boş bir paket klasörüne restore; bütün `.nupkg` dosyaları `LocalPackages\` içine.
4. Paket köküne `nuget.config` (`<clear/>`, yalnız `LocalPackages`) ve `Directory.Build.props` (`RuntimeFrameworkVersion`, `TargetLatestRuntimePatch=false`, Windows SDK paket sürümü; restore ile aynı değerler). `global.json` yazılmaz. `LocalPackages` apphost, crossgen2, çalışma zamanı ve hedefleme paketlerini de içerir; iç SDK'nın gömülü sürümüne güvenilmez.
5. `SURUMLER.txt`, `OKU-BENI-IC-AG.txt` (kurulum, VS gerekleri, yayın adımları, v1 sonrası değişmeyecek kimlik), `SHA256SUMS.txt`, 7z.

- [ ] Betiği yazın, söz dizimini PowerShell 5.1 ve 7 ile denetleyin, commit atın.

## Görev 5: Gerçek paket ve kanıt

- [ ] ArtCraft ve NuGet paketlerini indirin; paketi üretin.
- [ ] Paketi boş klasöre açın. Boş `NUGET_PACKAGES`, yalnız `LocalPackages` ve kapalı vekil sunucu ayarıyla derleyin, testleri ve ClickOnce yayınını koşun.
- [ ] Bu bilgisayarda: yerel klasör paylaşımına v1.0.0.0 yayınlayın ve kurun; v1.0.0.1 yayınlayın; düğmeyi, onayı, güncellemeyi ve paketten ArtCraft açılışını doğrulayın; kurulumu kaldırın.
- [ ] Sonuçları tasarım notunun «Doğrulanmamış riskler» bölümüne işleyin.
