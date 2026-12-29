$ErrorActionPreference = 'Stop'
git fetch -q --depth 1 origin ad574efbc9e1f4d12f53a13329e77bd623d5799f
git worktree add -q ../eski FETCH_HEAD
$yer = @{ yeni = (Get-Location).Path; eski = (Resolve-Path ../eski).Path }
foreach ($s in 'yeni','eski') {
  dotnet publish "$($yer[$s])/kaynak/portal/Portal.Servis" -c Release -o "u/$s/servis" -v q; if ($LASTEXITCODE) { throw 'derleme' }
  dotnet publish sinama/Uyum -c Release -o "u/istemci-$s" -v q "-p:Cekirdek=$($yer[$s])\kaynak\portal\Portal.Cekirdek\Portal.Cekirdek.csproj"; if ($LASTEXITCODE) { throw 'derleme' }
  Remove-Item sinama/Uyum/obj,sinama/Uyum/bin -Recurse -Force
}
$parola = 'uyum-parola-12345'; $toplam = 0
# Son çift: eski servisin kuyruğu yeni servisle, sonra yine eskiyle açılır.
foreach ($c in @(@('eski','yeni','a'), @('yeni','eski','b'), @('yeni','yeni','c'), @('eski','eski','d'), @('yeni','eski','d'), @('eski','yeni','d'))) {
  $servis, $istemci, $ortam = $c
  $kok = "$PWD/u/kok-$ortam"; $depo = "$PWD/u/depo-$ortam"
  New-Item -ItemType Directory -Force $kok,$depo | Out-Null
  Write-Host "##### servis=$servis istemci=$istemci ortam=$ortam"
  if (-not (Test-Path "$kok/is/yonetim_parola.json")) { "$parola`n$parola" | & "u/$servis/servis/SarnicServis.exe" --parola-ayarla --kok $kok }
  $s = Start-Process "u/$servis/servis/SarnicServis.exe" -ArgumentList '--depo',$depo,'--kok',$kok,'--port','8765' -PassThru -NoNewWindow
  Start-Sleep 8
  & "u/istemci-$istemci/Uyum.exe" $depo $parola; $toplam += $LASTEXITCODE
  Stop-Process $s -Force; Start-Sleep 2
}
"HATA SAYISI: $toplam"; exit $toplam
