# Disposable CI machine only. Verify clean install, in-place update and uninstall.
param([switch]$Published)
$ErrorActionPreference='Stop'
$path="$env:LOCALAPPDATA/Programs/Sona"
$shortcut=[Environment]::GetFolderPath('Programs')+'\Sona.lnk'
if ((Test-Path $path) -or (Test-Path $shortcut)) { throw 'Sona already present' }
function Invoke-SetupCheck($exe) {
  $app=Start-Process -FilePath $exe -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -PassThru
  if (!$app.WaitForExit(45000) -or $app.ExitCode -ne 0) { throw "Failed running $exe" }
}
function Confirm-Package($step) {
  if (!(Test-Path $shortcut)) { throw "Missing shortcut after $step" }
  foreach ($file in Get-ChildItem windows/portable) {
    if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$path/$($file.Name)").Hash) {
      throw "Installed file mismatch $($file.Name)"
    }
  }
}
function Remove-TestPackage {
  Invoke-SetupCheck "$path/unins000.exe"
  Start-Sleep -Seconds 2
  if ((Test-Path "$path/Sona.exe") -or (Test-Path $shortcut)) { throw 'Uninstall failed' }
}
if (!$Published) {
  foreach ($step in 'install','update') {
    Invoke-SetupCheck "$pwd/dist/SonaSetup.exe"
    Confirm-Package $step
  }
  Remove-TestPackage
  return
}
# Only a manual check on a disposable VM. Never execute a downloaded
# installer unless it exactly matches the immutable regression fixture.
if ($env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:GITHUB_ACTIONS -ne 'true') {
  throw 'Published upgrade checks require a GitHub-hosted runner'
}
$previous=[ordered]@{
  '1.1.0'='c2d04669491c86ef854a06e782d446557e56dae23dedf5e2e44c2931fb84957f'
  '1.2.0'='d736c00dcb3ddf2cd895f3a6483316a7630404abf3a9e294132b5ceb8bd3e4a7'
  '1.2.1'='49cf4975301412681efd17ff7e7e00dc653f4d36e3ab2c114344db71986793f4'
  '1.3.0'='53843fdf257ab9f0d8b842fe9925c1e5e95267123c3b181c639969efdc3fcd49'
}
# The interactive test left a real per-user layout in this VM's profile.
$layout="$env:LOCALAPPDATA/Sona/window.txt"
$expected=(Get-FileHash -LiteralPath $layout).Hash
foreach ($version in $previous.Keys) {
  $installer=Join-Path $env:RUNNER_TEMP "SonaSetup-$version.exe"
  $url="https://github.com/maxbzd/Sona/releases/download/windows-v$version/SonaSetup.exe"
  Invoke-WebRequest -Uri $url -OutFile $installer -TimeoutSec 40 -MaximumRetryCount 2 -RetryIntervalSec 3
  if ((Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash -ne $previous[$version]) {
    throw "Unexpected installer for $version"
  }
  Invoke-SetupCheck $installer
  if ((Get-Item "$path/Sona.exe").VersionInfo.FileVersion -ne "$version.0") {
    throw "Unexpected installed version for $version"
  }
  Invoke-SetupCheck "$pwd/dist/SonaSetup.exe"
  Confirm-Package "upgrade from $version"
  if ((Get-FileHash -LiteralPath $layout).Hash -ne $expected) { throw 'Upgrade changed the saved layout' }
  Remove-TestPackage
  if ((Get-FileHash -LiteralPath $layout).Hash -ne $expected) { throw 'Uninstall changed the saved layout' }
  Write-Output "::notice::Upgraded published Sona $version in place, verified application files, shortcut and preserved layout"
}
