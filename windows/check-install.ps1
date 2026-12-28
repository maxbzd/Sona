# Disposable CI machine only. Verify clean install, in-place update and uninstall.
$ErrorActionPreference='Stop'
$path="$env:LOCALAPPDATA/Programs/Sona"
$shortcut=[Environment]::GetFolderPath('Programs')+'\Sona.lnk'
if ((Test-Path $path) -or (Test-Path $shortcut)) { throw 'Sona already present' }
function Invoke-SetupCheck($exe) {
  $app=Start-Process -FilePath $exe -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -PassThru
  if (!$app.WaitForExit(45000) -or $app.ExitCode -ne 0) { throw "Failed running $exe" }
}
foreach ($step in 'install','update') {
  Invoke-SetupCheck "$pwd/dist/SonaSetup.exe"
  if (!(Test-Path $shortcut)) { throw "Missing shortcut after $step" }
  foreach ($file in Get-ChildItem windows/portable) {
    if ((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$path/$($file.Name)").Hash) {
      throw "Installed file mismatch $($file.Name)"
    }
  }
}
Invoke-SetupCheck "$path/unins000.exe"
Start-Sleep -Seconds 2
if ((Test-Path "$path/Sona.exe") -or (Test-Path $shortcut)) { throw 'Uninstall failed' }
