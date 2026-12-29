# Sarnıç içe aktarma paketi: internetli bilgisayarda üretilir, kapalı ağda Visual Studio ile derlenir ve yayınlanır.
# .NET SDK ve Visual Studio pakete konmaz; kapalı ağda kurulu olmalıdır.
param(
    [string]$Cikti = '',                       # varsayılan: dist\ic-ag
    [string]$CalismaZamani = '8.0.31',         # SAKA'nın iç ağda çalışan LocalPackages sürümü; paket bu sürüme sabitlenir
    [string]$YedekCalismaZamani = '8.0.32',    # İç SDK sabitlemeyi yok sayarsa 8.0.426 SDK'nın gömülü sürümü (releases.json); yalnız LocalPackages'a konur
    [string]$WindowsSdkPaketi = '10.0.19041.57',
    [string]$ArtCraftOnbellek = '',            # varsayılan: _indir\artcraft
    [string]$SevenZip = 'C:\Program Files\7-Zip\7z.exe',
    [switch]$ArsivYok
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$proje = $PSScriptRoot
if (-not $Cikti) { $Cikti = Join-Path $proje 'dist\ic-ag' }
if (-not $ArtCraftOnbellek) { $ArtCraftOnbellek = Join-Path $proje '_indir\artcraft' }
$Cikti = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Cikti)
$kok = Join-Path $Cikti 'Sarnic-ic-ag'
$gecici = Join-Path ([IO.Path]::GetTempPath()) ('sarnic-ic-ag-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$portal = 'kaynak\portal'
$uygulama = "$portal\Portal.Uygulama\Portal.Uygulama.csproj"

function Invoke-Komut {
    param([string]$Program, [string[]]$Arguman)
    & $Program @Arguman
    if ($LASTEXITCODE -ne 0) { throw "$Program $($Arguman -join ' ') -> hata kodu $LASTEXITCODE" }
}

function Set-Metin {
    param([string]$Yol, [string]$Metin)
    [IO.File]::WriteAllText($Yol, $Metin, (New-Object Text.UTF8Encoding($true)))
}

function Invoke-ProjeRestore {
    param([string]$Config)
    Invoke-Komut dotnet @('restore', "$portal\Portal.sln", '--configfile', $Config, '-v', 'q', '--nologo')
    # Yayın bayrakları ayrı paket ister (çalışma zamanı, apphost, ReadyToRun, ILLink).
    Invoke-Komut dotnet @('restore', $uygulama, '-p:PublishProfile=ClickOnce', '--configfile', $Config, '-v', 'q', '--nologo')
    Invoke-Komut dotnet @('restore', $uygulama, '-p:PublishProfile=Klasor', '--configfile', $Config, '-v', 'q', '--nologo')
    Invoke-Komut dotnet @('restore', "$portal\Portal.Servis\Portal.Servis.csproj", '-r', 'win-x64', '-p:SelfContained=true', '--configfile', $Config, '-v', 'q', '--nologo')
    Invoke-Komut dotnet @('restore', "$portal\Portal.Baslatici\Portal.Baslatici.csproj", '-r', 'win-x64', '-p:SelfContained=true', '-p:PublishSingleFile=true', '-p:PublishTrimmed=true', '--configfile', $Config, '-v', 'q', '--nologo')
}

if (Test-Path $kok) { Remove-Item $kok -Recurse -Force }
New-Item -ItemType Directory -Path $kok, $gecici, $ArtCraftOnbellek -Force | Out-Null
$eskiPaketKlasoru = $env:NUGET_PACKAGES

try {
    Write-Host '[1/6] Kaynak kopyası (git HEAD)...'
    $kirli = & git -C $proje status --porcelain --untracked-files=no
    if ($kirli) { throw 'Commit edilmemiş değişiklik var. Paket yalnız commit edilmiş kaynağı taşır; önce commit atın.' }
    $commit = (& git -C $proje rev-parse HEAD).Trim()
    $kaynakZip = Join-Path $gecici 'kaynak.zip'
    Invoke-Komut git @('-C', $proje, 'archive', '--format=zip', '-o', $kaynakZip, 'HEAD')
    Expand-Archive -Path $kaynakZip -DestinationPath $kok -Force

    Write-Host '[2/6] ArtCraft uygulamalarının en son sürümleri...'
    $artcraftListesi = @()
    foreach ($ad in 'wordcraft', 'gridcraft', 'deckcraft', 'pdfcraft', 'photocraft') {
        $surumBilgisi = Invoke-RestMethod -Uri "https://api.github.com/repos/storytold/$ad/releases/latest" -Headers @{ 'User-Agent' = 'paketleyici' } -TimeoutSec 60
        $surum = $surumBilgisi.tag_name -replace '^v', ''
        $dosya = "$ad-$surum-windows-x64-portable.zip"
        $varlik = $surumBilgisi.assets | Where-Object { $_.name -eq $dosya } | Select-Object -First 1
        if (-not $varlik) { throw "${ad}: '$dosya' varlığı sürümde yok." }
        if (-not $varlik.digest -or $varlik.digest -notmatch '^sha256:') { throw "${ad}: GitHub sha256 özeti yok; doğrulanamayan dosya pakete konmaz." }
        $beklenen = $varlik.digest -replace '^sha256:', ''
        $zip = Join-Path $ArtCraftOnbellek $dosya
        if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne $beklenen) {
            Write-Host "  indiriliyor: $dosya ($([math]::Round($varlik.size / 1MB)) MB)"
            Invoke-WebRequest -Uri $varlik.browser_download_url -OutFile "$zip.tmp" -UseBasicParsing -TimeoutSec 3600
            $inen = (Get-FileHash "$zip.tmp" -Algorithm SHA256).Hash
            if ($inen -ne $beklenen) { Remove-Item "$zip.tmp" -Force; throw "${ad}: SHA256 uyuşmuyor. Beklenen $beklenen, gelen $inen" }
            Move-Item "$zip.tmp" $zip -Force
        }
        $acik = Join-Path $gecici "ac-$ad"
        Expand-Archive -Path $zip -DestinationPath $acik -Force
        # Tek kök klasör varsa atılır: ClickOnce kurulum yolu kısalır.
        $icerik = @(Get-ChildItem $acik -Force)
        $asil = if ($icerik.Count -eq 1 -and $icerik[0].PSIsContainer) { $icerik[0].FullName } else { $acik }
        $hedef = Join-Path $kok "harici\artcraft\$ad"
        New-Item -ItemType Directory -Path $hedef -Force | Out-Null
        Get-ChildItem $asil -Force | Copy-Item -Destination $hedef -Recurse -Force
        if (-not (Test-Path (Join-Path $hedef "$ad.exe"))) { throw "${ad}: arşivde $ad.exe bulunamadı." }
        $artcraftListesi += "$ad $surum (Apache-2.0, github.com/storytold/$ad) zip-sha256=$beklenen"
    }

    Write-Host "[3/6] NuGet paketleri (çalışma zamanı $CalismaZamani)..."
    # RuntimeFrameworkVersion özelliği Windows SDK paketini de ezdiği için kullanılmaz.
    # Bunun yerine SDK'nın net8.0 "bilinen paket" sürümleri tek değere çekilir: her SDK aynı paketleri ister.
    Set-Metin (Join-Path $kok 'Directory.Build.targets') @"
<Project>
  <!-- İçe aktarma paketi üretti. LocalPackages bu sürümleri taşır; değiştirirseniz paketi yeniden üretin. -->
  <!-- Self-contained yayın LatestRuntimeFrameworkVersion kullanır; geliştirme derlemesi 8.0.0 hedefler. -->
  <PropertyGroup>
    <WindowsSdkPackageVersion Condition="`$(TargetFramework.Contains('-windows10.0.19041'))">$WindowsSdkPaketi</WindowsSdkPackageVersion>
    <!-- Pakette .git yoktur; Ayarlar penceresindeki commit buradan gelir. -->
    <SourceRevisionId>$commit</SourceRevisionId>
  </PropertyGroup>
  <Target Name="IcAgPaketSurumleri" BeforeTargets="ProcessFrameworkReferences">
    <ItemGroup>
      <KnownFrameworkReference Condition="'%(TargetFramework)' == 'net8.0'">
        <LatestRuntimeFrameworkVersion>$CalismaZamani</LatestRuntimeFrameworkVersion>
      </KnownFrameworkReference>
      <KnownRuntimePack Condition="'%(TargetFramework)' == 'net8.0'">
        <LatestRuntimeFrameworkVersion>$CalismaZamani</LatestRuntimeFrameworkVersion>
      </KnownRuntimePack>
      <KnownAppHostPack Condition="'%(TargetFramework)' == 'net8.0'">
        <AppHostPackVersion>$CalismaZamani</AppHostPackVersion>
      </KnownAppHostPack>
      <KnownCrossgen2Pack Condition="'%(TargetFramework)' == 'net8.0'">
        <Crossgen2PackVersion>$CalismaZamani</Crossgen2PackVersion>
      </KnownCrossgen2Pack>
      <KnownILLinkPack Condition="'%(TargetFramework)' == 'net8.0'">
        <ILLinkPackVersion>$CalismaZamani</ILLinkPackVersion>
      </KnownILLinkPack>
    </ItemGroup>
  </Target>
</Project>
"@
    $agConfig = Join-Path $gecici 'nuget-internet.config'
    Set-Metin $agConfig '<?xml version="1.0" encoding="utf-8"?><configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>'
    $indirilen = Join-Path $gecici 'paketler'
    $env:NUGET_PACKAGES = $indirilen
    Push-Location $kok
    try { Invoke-ProjeRestore $agConfig } finally { Pop-Location }

    # İç SDK'nın gömülü sürümleri burada kullanılan SDK'dan farklı olabilir; bu paketler adıyla istenir.
    $ekler = @(
        'Microsoft.NETCore.App.Runtime.win-x64', 'Microsoft.WindowsDesktop.App.Runtime.win-x64',
        'Microsoft.AspNetCore.App.Runtime.win-x64', 'Microsoft.NETCore.App.Host.win-x64',
        'Microsoft.NETCore.App.Crossgen2.win-x64', 'Microsoft.NET.ILLink.Tasks'
    )
    $surumler = @($CalismaZamani, $YedekCalismaZamani) | Where-Object { $_ } | Select-Object -Unique
    $surumListesi = ($surumler | ForEach-Object { "[$_]" }) -join ';'   # aynı paketin birden çok sürümü ';' ile yazılır; yinelenen öğe yalnız ilkini indirir (NU1505)
    $ekler = foreach ($ad in $ekler) { "    <PackageDownload Include=`"$ad`" Version=`"$surumListesi`" />" }
    $ekler += "    <PackageDownload Include=`"Microsoft.Windows.SDK.NET.Ref`" Version=`"[$WindowsSdkPaketi]`" />"
    $ekProje = Join-Path $gecici 'ek\ek.csproj'
    New-Item -ItemType Directory -Path (Split-Path $ekProje) -Force | Out-Null
    Set-Metin $ekProje "<Project Sdk=`"Microsoft.NET.Sdk`">`r`n  <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>`r`n  <ItemGroup>`r`n$($ekler -join "`r`n")`r`n  </ItemGroup>`r`n</Project>`r`n"
    Invoke-Komut dotnet @('restore', $ekProje, '--configfile', $agConfig, '-v', 'q', '--nologo')

    $yerel = Join-Path $kok 'LocalPackages'
    New-Item -ItemType Directory -Path $yerel -Force | Out-Null
    Get-ChildItem $indirilen -Recurse -Filter '*.nupkg' | Copy-Item -Destination $yerel -Force
    $paketSayisi = @(Get-ChildItem $yerel -Filter '*.nupkg').Count

    Set-Metin (Join-Path $kok 'nuget.config') @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="ic-ag" value="LocalPackages" />
  </packageSources>
  <fallbackPackageFolders>
    <clear />
  </fallbackPackageFolders>
</configuration>
'@

    Write-Host '[4/6] Çevrimdışı geri yükleme denetimi (boş önbellek, yalnız LocalPackages)...'
    $env:NUGET_PACKAGES = Join-Path $gecici 'denetim'
    Push-Location $kok
    try { Invoke-ProjeRestore (Join-Path $kok 'nuget.config') } finally { Pop-Location }
    Get-ChildItem (Join-Path $kok $portal) -Directory | ForEach-Object {
        foreach ($artik in 'bin', 'obj') {
            $yol = Join-Path $_.FullName $artik
            if (Test-Path $yol) { Remove-Item $yol -Recurse -Force }
        }
    }

    Write-Host '[5/6] Belgeler ve özet listesi...'
    Set-Metin (Join-Path $kok 'SURUMLER.txt') (@(
            "Kaynak commit: $commit",
            "Üretim: $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
            "Çalışma zamanı: $CalismaZamani (yedek paketler: $YedekCalismaZamani)",
            "Windows SDK paketi: $WindowsSdkPaketi",
            "NuGet paketi: $paketSayisi",
            "Üretimde kullanılan SDK: $((& dotnet --version).Trim())",
            '', 'ArtCraft:') + $artcraftListesi -join "`r`n")
    Set-Metin (Join-Path $kok 'OKU-BENI-IC-AG.txt') @"
SARNIÇ - KAPALI AĞ DERLEME VE YAYIN

Gerekenler (pakette YOK): Visual Studio 2022, .NET 8 SDK, ClickOnce yayın bileşeni.

HAZIRLIK
1. Klasörü kısa bir yola açın (örnek: D:\Sarnic-ic-ag).
2. Paket kökündeki sarnic-ayar.props dosyasında InstallUrl, SarnicKok, SarnicDizin ve SarnicKurum değerlerini yazın; başka dosya değiştirmeyin.
   InstallUrl içine paylaşım yolunu yazın (örnek: \\sunucu\Yayin\Sarnic\); SUNUCU yazılı kalırsa yayın durur. Değerlerde tek ters bölü yazılır.

DERLEME VE YAYIN
3. kaynak\portal\Portal.sln dosyasını Visual Studio ile açın.
4. Portal.Uygulama projesine sağ tıklayın, Publish seçin, ClickOnce profilini seçin.
5. ApplicationVersion değerini yazın (ilk sürüm 1.0.0.0) ve Publish düğmesine basın.
6. Portal.Uygulama\bin\ClickOnce\ içeriğini InstallUrl paylaşımına kopyalayın.
7. Kullanıcı paylaşımdaki Sarnic.application dosyasını çalıştırır.

YENİ SÜRÜM
- Portal.Uygulama\surum_notlari.txt dosyasının BAŞINA yeni sürüm bölümü ekleyin.
- ApplicationVersion değerini artırın, 4-6. adımları yineleyin.

İLK YAYINDAN SONRA DEĞİŞTİRMEYİN (yoksa kurulu kullanıcılar güncelleme alamaz):
derleme adı Sarnic, InstallUrl yolu, imza durumu (varsayılan imzasız), win-x64.

AYRINTI: belgeler\kurulum-rehberi.md

PAKET
- NuGet paketleri yalnız LocalPackages klasöründen gelir (nuget.config).
- ArtCraft uygulamaları harici\artcraft klasöründedir. Yeni ArtCraft sürümü yalnız yeni içe aktarma paketiyle gelir.
- Dosya özetleri SHA256SUMS.txt içindedir.
"@
    $ozetler = Get-ChildItem $kok -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)  $($_.FullName.Substring($kok.Length + 1))"
    }
    Set-Metin (Join-Path $kok 'SHA256SUMS.txt') ($ozetler -join "`r`n")

    if (-not $ArsivYok) {
        Write-Host '[6/6] 7z...'
        $arsiv = Join-Path $Cikti 'Sarnic-ic-ag.7z'
        if (Test-Path $arsiv) { Remove-Item $arsiv -Force }
        Invoke-Komut $SevenZip @('a', '-t7z', '-mx=3', $arsiv, $kok, '-bso0', '-bsp0')
        $h = (Get-FileHash $arsiv -Algorithm SHA256).Hash
        Write-Host "Arşiv: $arsiv ($([math]::Round((Get-Item $arsiv).Length / 1MB)) MB) SHA256: $h"
    }
    Write-Host "Klasör: $kok ($paketSayisi NuGet paketi)"
}
finally {
    $env:NUGET_PACKAGES = $eskiPaketKlasoru
    if (Test-Path $gecici) { Remove-Item $gecici -Recurse -Force -ErrorAction SilentlyContinue }
}
