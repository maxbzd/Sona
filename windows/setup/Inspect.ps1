# Disposable CI profile only. Drive the visible installer in both languages
# using its native buttons and capture only the wizard's client area.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class SonaWizard {
  delegate bool Visitor(IntPtr hwnd, IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback,IntPtr data);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr wp,IntPtr lp);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,StringBuilder lp);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,int[] rect);
  public static string Caption(IntPtr hwnd) {
    var b=new StringBuilder(220);
    SendMessage(hwnd,13,(IntPtr)b.Capacity,b);return b.ToString();
  }
  public static int[] Bounds(IntPtr hwnd) {
    var rect=new int[4];GetWindowRect(hwnd,rect);return rect;
  }
  public static IntPtr Find() {
    IntPtr found=IntPtr.Zero;
    EnumWindows((window,_)=>{
      var panel=FindWindowEx(window,IntPtr.Zero,"Sona.Setup.Surface",null);
      if(panel==IntPtr.Zero||!IsWindowVisible(panel))return true;
      found=panel;return false;
    },IntPtr.Zero);
    return found;
  }
}
'@
$place="$env:LOCALAPPDATA/Programs/Sona"
$link=[Environment]::GetFolderPath('DesktopDirectory')+'\Sona.lnk'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Only run on a disposable GitHub-hosted VM' }
if ((Test-Path $place) -or (Test-Path $link) -or (Get-Process Sona -ErrorAction SilentlyContinue)) { throw 'Unexpected pre-existing install on the CI runner' }
$photos=New-Item -ItemType Directory 'wizard-check'
function Save-View($panel,$name) {
  $r=[SonaWizard]::Bounds($panel)
  $w=$r[2]-$r[0]
  $h=$r[3]-$r[1]
  if ($w -le 0 -or $h -le 0) { throw 'Wizard has no area' }
  $bitmap=[Drawing.Bitmap]::new($w,$h)
  $graphics=[Drawing.Graphics]::FromImage($bitmap)
  try {
    $graphics.CopyFromScreen($r[0],$r[1],0,0,$bitmap.Size)
    $bitmap.Save("$photos/$name.png",[Drawing.Imaging.ImageFormat]::Png)
  } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
function Press-Button($panel,$id) {
  $button=[SonaWizard]::GetDlgItem($panel,$id)
  if (![SonaWizard]::IsWindowVisible($button) -or ![SonaWizard]::PostMessage($button,245,0,0)) {
    throw "Button $id not available"
  }
}
function Wait-Panel($label) {
  for($i=0;$i -lt 100;$i++) {
    $p=[SonaWizard]::Find()
    if ($p -ne 0 -and [SonaWizard]::Caption($p) -eq $label) { return $p }
    Start-Sleep -Milliseconds 140
  }
  if ($p -ne 0) { Save-View $p 'unexpected'; throw "Expected $label, got $([SonaWizard]::Caption($p))" }
  throw "Missing custom wizard for $label"
}
foreach ($step in 'cancel','setup','upgrade') {
  $upgrade=$step -eq 'upgrade'
  $lang=if($upgrade){'en'}else{'ru'}
  $app=Start-Process -PassThru -FilePath "$pwd/dist/SonaSetup.exe" -ArgumentList "/LANG=$lang","/NORESTART","/LOG=$photos/$step.log"
  $start=if($upgrade){'Update Sona'}else{'Sona для Windows'}
  $done=if($upgrade){'Sona is ready'}else{'Sona готова'}
  $p=Wait-Panel $start
  Start-Sleep -Milliseconds 240
  if ($step -eq 'cancel') {
    Press-Button $p 303
    if (!$app.WaitForExit(10000) -or (Test-Path $place)) { throw 'Cancellation did not leave the computer unchanged' }
    continue
  }
  Save-View $p "$step-start"
  if ($upgrade -and [SonaWizard]::IsWindowVisible([SonaWizard]::GetDlgItem($p,302))) {
    throw 'Offered to recreate an existing shortcut'
  }
  if (!$upgrade) {
    Press-Button $p 302
    Start-Sleep -Milliseconds 530
    Save-View $p "$step-selected"
  }
  Press-Button $p 301
  $p=Wait-Panel $done
  Start-Sleep -Milliseconds 240
  Save-View $p "$step-done"
  $timer=[Diagnostics.Stopwatch]::StartNew()
  if ($upgrade) { Press-Button $p 301 } else { Press-Button $p 303 }
  if (!$app.WaitForExit(15000) -or $app.ExitCode -ne 0) { throw "$step did not finish" }
  if (!(Test-Path "$place/Sona.exe")) { throw "$step missed program" }
  if (!(Test-Path $link)) { throw "$step missed desktop shortcut" }
  if (!$upgrade -and (Get-Process Sona -ErrorAction SilentlyContinue)) { throw 'Close unexpectedly launched the player' }
}
# Exercise Open on the real release exe, without playing a recording.
$exe=(Get-Item "$place/Sona.exe").FullName
$player=$null
$firstWindow=$null
$firstInk=$null
$frames=0
while ($timer.Elapsed.TotalSeconds -lt 36) {
  if (!$player) { $player=Get-Process Sona -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Select-Object -First 1 }
  if ($player) {
    $player.Refresh()
    $window=$player.MainWindowHandle
    if ($window -and [SonaWizard]::IsWindowVisible($window)) {
      if ($null -eq $firstWindow) { $firstWindow=$timer.ElapsedMilliseconds }
      # Only sample the centre of this job's installed app. Check the first
      # visible stroke as well as creation of the native window.
      if (($null -eq $firstInk) -or ($timer.ElapsedMilliseconds -lt ($firstInk+930))) {
        $r=[SonaWizard]::Bounds($window)
        if ($r[2]-$r[0] -ge 300 -and $r[3]-$r[1] -ge 180) {
          $stamp=$timer.ElapsedMilliseconds
          $bitmap=[Drawing.Bitmap]::new(286,176)
          $graphics=[Drawing.Graphics]::FromImage($bitmap)
          try {
            $graphics.CopyFromScreen([int](($r[0]+$r[2])/2)-143,[int](($r[1]+$r[3])/2)-88,0,0,$bitmap.Size)
            if ($null -eq $firstInk) {
              for ($y=52; $y -lt 140 -and $null -eq $firstInk; $y+=2) {
                for ($x=65; $x -lt 220; $x+=2) {
                  if ($bitmap.GetPixel($x,$y).R -gt 50) { $firstInk=$stamp; break }
                }
              }
            }
            if ($null -ne $firstInk) {
              $bitmap.Save("$photos/open-$('{0:d5}' -f $stamp).png",[Drawing.Imaging.ImageFormat]::Png)
              $frames++
            }
          } finally { $graphics.Dispose(); $bitmap.Dispose() }
        }
      }
      if ($player.MainWindowTitle -like 'Sona · *') { break }
    }
  }
  Start-Sleep -Milliseconds 36
}
if (!$player -or $player.MainWindowTitle -notlike 'Sona · *') { throw 'Open did not reach the installed player' }
Write-Output "::notice::Cold open on fresh system. Window by $firstWindow ms, first ink by $firstInk ms, title by $($timer.ElapsedMilliseconds) ms. Captured $frames poses."
$again=Start-Process -PassThru -FilePath "$pwd/dist/SonaSetup.exe" -ArgumentList '/LANG=ru','/NORESTART'
$p=Wait-Panel 'Sona уже открыта'
Start-Sleep -Milliseconds 230
Save-View $p 'in-use'
Press-Button $p 301
Start-Sleep -Milliseconds 450
if ([SonaWizard]::Caption($p) -ne 'Sona уже открыта') { throw 'Update tried to replace a running app' }
# Stop only the process just installed by this job on its disposable VM.
if ($player.HasExited -or $player.Path -ne $exe) { throw 'Player changed under the setup test' }
$player.Kill($true)
if (!$player.WaitForExit(12000)) { throw 'Installed test player did not stop' }
Press-Button $p 301
$p=Wait-Panel 'Обновить Sona'
Press-Button $p 303
if (!$again.WaitForExit(12000)) { throw 'Could not leave update' }
$app=Start-Process -PassThru -FilePath "$place/unins000.exe" -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART'
if (!$app.WaitForExit(35000) -or $app.ExitCode -ne 0) { throw 'Uninstall failed' }
Start-Sleep -Seconds 2
if ((Test-Path "$place/Sona.exe") -or (Test-Path $link)) { throw 'Setup left app or shortcut behind' }
Write-Output '::notice::Custom setup passed cancel, Russian installation, desktop shortcut, English upgrade, close and open on finish, running app protection and uninstall.'
