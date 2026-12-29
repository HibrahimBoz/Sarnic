param([string]$Exe, [string]$Cikis)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
$A = [System.Windows.Automation.AutomationElement]
$T = [System.Windows.Automation.TreeScope]
New-Item -ItemType Directory -Force $Cikis | Out-Null
$ayarKlasor = Join-Path $env:LOCALAPPDATA 'Sarnic'
$kullanici = Join-Path $ayarKlasor 'kullanici.json'
function Cek($ad) {
  Start-Sleep -Milliseconds 900
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
  $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen(0, 0, 0, 0, $bmp.Size)
  $bmp.Save((Join-Path $Cikis "$ad.png")); $g.Dispose(); $bmp.Dispose()
}
function Pencereler($p) {
  $k = New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id)
  @($A::RootElement.FindAll($T::Children, $k) | ForEach-Object { $_.Current.Name })
}
function Bul($p, $id, $sn = 40) {
  $k = New-Object System.Windows.Automation.AndCondition(
    (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $p.Id)),
    (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)))
  $son = (Get-Date).AddSeconds($sn)
  while ((Get-Date) -lt $son) {
    if ($p.HasExited) { throw "surec kapandi: $($p.ExitCode)" }
    $e = $A::RootElement.FindFirst($T::Descendants, $k)
    if ($e) { return $e }
    Start-Sleep -Milliseconds 250
  }
  Cek "HATA-$id"
  throw "bulunamadi: $id; pencereler: $((Pencereler $p) -join ' | ')"
}
function Tikla($e) {
  $son = (Get-Date).AddSeconds(15)
  while (-not $e.Current.IsEnabled -and (Get-Date) -lt $son) { Start-Sleep -Milliseconds 100 }
  $ps = New-Object System.Diagnostics.ProcessStartInfo
  $d = $null
  if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$d)) { $d.Invoke() }
  elseif ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$d)) { $d.Select() }
  else { $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
}
function Yaz($e, $m) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($m) }
function Kapat($p) { $p.CloseMainWindow() | Out-Null; if (-not $p.WaitForExit(15000)) { $p.Kill(); 'kapanmadi, olduruldu' } else { "cikis kodu $($p.ExitCode)" } }

[void][System.Windows.Forms.Screen]::PrimaryScreen.Bounds
"Ekran: $([System.Windows.Forms.Screen]::PrimaryScreen.Bounds)"
if (Test-Path $ayarKlasor) { Remove-Item -Recurse -Force $ayarKlasor }
$kok = 'C:\Ornek\Dersler'
New-Item -ItemType Directory -Force "$kok\Radar_Giris_islenmis" | Out-Null
Set-Content "$kok\notlar.txt" 'ornek'

'== 1. Ayar yok: sihirbaz'
$p = Start-Process $Exe -PassThru
$k = Bul $p 'KokKutusu'
Cek '1-sihirbaz-bos'
Yaz $k 'C:\Ornek\Yok'; Start-Sleep 1; Cek '2-sihirbaz-hatali-yol'
Yaz $k $kok; Start-Sleep 1; Cek '3-sihirbaz-kok'
Tikla (Bul $p 'IleriDugmesi'); Start-Sleep 1; Cek '4-sihirbaz-dizin'
Tikla (Bul $p 'BaskaKlasorDugmesi'); Start-Sleep 1; Cek '5-sihirbaz-baska'
Tikla (Bul $p 'KokIciDugmesi'); Start-Sleep 1
Tikla (Bul $p 'IleriDugmesi')
[void](Bul $p 'AramaKutusu'); Start-Sleep 2; Cek '6-ana-pencere'
'--- kullanici.json'; Get-Content $kullanici -Encoding UTF8
Kapat $p

'== 2. Eski kurulumun ayar dosyasi: sihirbaz cikmamali, dosya degismemeli'
$eski = '{"kok":"C:\\Ornek\\Dersler","ceviri_goster":true,"son_gorulen_surum":"0.9.0.0","tema":"acik","eski_alan":"kalsin"}'
[System.IO.File]::WriteAllText($kullanici, $eski)
$p = Start-Process $Exe -PassThru
[void](Bul $p 'AramaKutusu'); Start-Sleep 2; Cek '7-eski-ayarla-acilis'
"pencereler: $((Pencereler $p) -join ' | ')"
if ([System.IO.File]::ReadAllText($kullanici) -ne $eski) { throw 'ayar dosyasi degisti' }
'ayar dosyasi birebir ayni'
Tikla (Bul $p 'AyarlarDugmesi')
[void](Bul $p 'TaniPaketiDugmesi'); Cek '8-ayarlar-acik'
$koyu = Bul $p 'KoyuTemaDugmesi'; Tikla $koyu; Cek '9-ayarlar-koyu'
Tikla (Bul $p 'TaniPaketiDugmesi')
$l = Bul $p 'OgeListesi'; Start-Sleep 2; Cek '10-tani-paketi'
$oge = $l.FindAll($T::Children, [System.Windows.Automation.Condition]::TrueCondition)
"ogeler: $($oge.Count)"
$oge[$oge.Count - 1].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Cek '11-tani-gunluk'
'--- ayar (tema degistirildikten sonra)'; Get-Content $kullanici -Encoding UTF8
$p.Kill(); $p.WaitForExit()

'== 3. Bozuk paket ayari: Ayarlar uyarisi'
$paket = Join-Path (Split-Path $Exe) 'ayar.json'
[System.IO.File]::WriteAllText($kullanici, '{"kok":"C:\\Ornek\\Dersler","dizin":"C:\\Ornek\\Dersler\\_ozel","tema":"koyu"}')
$oz = [System.IO.File]::ReadAllText($paket)
[System.IO.File]::WriteAllText($paket, '{"kok":"","dizn":"C:\\x","kurum":5}')
$p = Start-Process $Exe -PassThru
Tikla (Bul $p 'AyarlarDugmesi'); [void](Bul $p 'TaniPaketiDugmesi'); Cek '12-ayar-sorunu'
$p.Kill(); $p.WaitForExit(); [System.IO.File]::WriteAllText($paket, $oz)

'--- gunluk'; Get-ChildItem "$ayarKlasor\gunluk" | ForEach-Object { "$($_.Name) $($_.Length)"; Get-Content $_.FullName -Encoding UTF8 }
Copy-Item -Recurse "$ayarKlasor\gunluk" $Cikis
