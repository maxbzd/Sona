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
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out int value,int size);
  [DllImport("dwmapi.dll")] static extern int DwmFlush();
  public static bool Presented(IntPtr hwnd) {
    int hidden;
    if(!IsWindowVisible(hwnd))return false;
    return DwmGetWindowAttribute(hwnd,14,out hidden,4)!=0 || hidden==0;
  }
  public static void Sync(){DwmFlush();}
  [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr wp,IntPtr lp);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,StringBuilder lp);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,int[] rect);
  [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,int[] rect);
  [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
  [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr hwnd,Point point,uint flags);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
  [StructLayout(LayoutKind.Sequential)] struct Point { public int x,y; }
  // Click the real caption button on the installed test window. Do not
  // send input to the desktop or depend on which window has the focus.
  public static bool CloseButton(IntPtr main,int processId) {
    int[] r = new int[4];
    if (!GetClientRect(main,r)) return false;
    double scale = GetDpiForWindow(main)/96d;
    var point = new Point {x=r[2]-(int)Math.Round(28*scale), y=(int)Math.Round(25*scale)};
    IntPtr button = ChildWindowFromPointEx(main,point,7);
    if (button==IntPtr.Zero || button==main || !GetClientRect(button,r)) return false;
    GetWindowThreadProcessId(button,out int owner);
    if (owner!=processId || Math.Abs(r[2]-36*scale)>1 || Math.Abs(r[3]-36*scale)>1) return false;
    var center = (IntPtr)(((r[3]/2)<<16) | (r[2]/2));
    return PostMessage(button,0x201,(IntPtr)1,center) && PostMessage(button,0x202,IntPtr.Zero,center);
  }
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
# The title can update before the native cover and page fade are finished.
# Sample the actual play disc inside the test app, with no playback or clicks.
function Wait-Transport($instance,$watch,$name) {
  $deadline=$watch.ElapsedMilliseconds+16000
  $bitmap=[Drawing.Bitmap]::new(144,156)
  $graphics=[Drawing.Graphics]::FromImage($bitmap)
  try {
    while ($watch.ElapsedMilliseconds -lt $deadline) {
      $instance.Refresh()
      if ($instance.HasExited) { throw "$name exited before showing the player" }
      $w=$instance.MainWindowHandle
      if ($w -and [SonaWizard]::IsWindowVisible($w) -and $instance.MainWindowTitle -like 'Sona · *') {
        $r=[SonaWizard]::Bounds($w)
        if ($r[2]-$r[0] -ge 300 -and $r[3]-$r[1] -ge 200) {
          $graphics.CopyFromScreen([int](($r[0]+$r[2])/2)-72,$r[3]-166,0,0,$bitmap.Size)
          $rows=0
          for ($y=12; $y -lt 142; $y+=5) {
            $hits=0
            for ($x=32; $x -lt 112; $x+=3) {
              $pixel=$bitmap.GetPixel($x,$y)
              if ($pixel.R -gt 190 -and $pixel.G -gt 190 -and $pixel.B -gt 190) { $hits++ }
            }
            if ($hits -ge 10) { $rows++ }
            if ($rows -ge 3) {
              $elapsed=$watch.ElapsedMilliseconds
              $bitmap.Save("$photos/$name.png",[Drawing.Imaging.ImageFormat]::Png)
              return $elapsed
            }
          }
        }
      }
      Start-Sleep -Milliseconds 45
    }
    throw "$name did not reveal the play control"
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
$blankWhite=0
$frames=0
while ($timer.Elapsed.TotalSeconds -lt 36) {
  if (!$player) { $player=Get-Process Sona -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Select-Object -First 1 }
  if ($player) {
    $player.Refresh()
    $window=$player.MainWindowHandle
    if ($window -and [SonaWizard]::Presented($window)) {
      if ($null -eq $firstWindow) {
        $firstWindow=$timer.ElapsedMilliseconds
        # CopyFromScreen must see the window submitted to DWM, not the
        # desktop underneath while the wizard hands off to the player.
        [SonaWizard]::Sync()
      }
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
            $corners=@($bitmap.GetPixel(5,5).R,$bitmap.GetPixel(280,5).R,
                       $bitmap.GetPixel(5,170).R,$bitmap.GetPixel(280,170).R)
            if (($corners | Measure-Object -Minimum).Minimum -ge 235 -and $bitmap.GetPixel(143,88).R -ge 235) {
              $blankWhite++
            }
            if ($null -eq $firstInk -and ($corners | Measure-Object -Maximum).Maximum -lt 35) {
              $ink=0
              for ($y=52; $y -lt 140 -and $null -eq $firstInk; $y+=2) {
                for ($x=65; $x -lt 220; $x+=2) {
                  if ($bitmap.GetPixel($x,$y).R -gt 50) { $ink++ }
                  if ($ink -ge 12) { $firstInk=$stamp; break }
                }
              }
            }
            if ($null -ne $firstInk -or $frames -lt 6) {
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
$titleTime=$timer.ElapsedMilliseconds
$visibleTime=Wait-Transport $player $timer 'cold-transport'
Write-Output "::notice::Cold open on fresh system. Window by $firstWindow ms, first ink by $firstInk ms, title by $titleTime ms, Play visible by $visibleTime ms. Captured $frames poses."
if ($null -eq $firstInk) { throw 'No light logo on a black launch surface' }
if ($blankWhite -gt 0) { throw "Saw $blankWhite white frame(s) at launch" }
# Closing the window and starting the app again must bring the hidden player
# back instead of creating a second profile or leaving an orphan process.
$handle=$player.MainWindowHandle
if (![SonaWizard]::CloseButton($handle,$player.Id)) { throw 'Could not reach the installed caption button' }
for ($i=0; $i -lt 60 -and [SonaWizard]::IsWindowVisible($handle); $i++) { Start-Sleep -Milliseconds 80 }
if ($player.HasExited -or [SonaWizard]::IsWindowVisible($handle)) {
  throw "Caption click did not hide to the tray (exited=$($player.HasExited), title=$($player.MainWindowTitle))"
}
$layout=[IO.File]::ReadAllLines("$env:LOCALAPPDATA/Sona/window.txt")
if ($layout.Count -ne 5 -or $layout[4] -ne '1') {
  throw "Missing tray onboarding preference (rows=$($layout.Count), seen=$($layout[-1]), exited=$($player.HasExited))"
}
$restoreWatch=[Diagnostics.Stopwatch]::StartNew()
$duplicate=Start-Process -PassThru -FilePath $exe
if (!$duplicate.WaitForExit(12000) -or $duplicate.ExitCode -ne 0) { throw 'Second instance stayed open' }
$restored=Wait-Transport $player $restoreWatch 'restored-transport'
Write-Output "::notice::Starting Sona again restored the same player by $restored ms."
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
# Reopen the installed executable with the existing profile after an
# interrupted process. This is a new launch, distinct from the tray restore.
$nextWatch=[Diagnostics.Stopwatch]::StartNew()
$nextPlayer=Start-Process -PassThru -FilePath $exe
$reopened=Wait-Transport $nextPlayer $nextWatch 'reopened-transport'
Write-Output "::notice::Existing profile after interrupted process. Play visible by $reopened ms."
if ($nextPlayer.HasExited -or $nextPlayer.Path -ne $exe) { throw 'Unexpected player during relaunch' }
$nextPlayer.Kill($true)
if (!$nextPlayer.WaitForExit(12000)) { throw 'Reopened player did not stop' }
$app=Start-Process -PassThru -FilePath "$place/unins000.exe" -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART'
if (!$app.WaitForExit(35000) -or $app.ExitCode -ne 0) { throw 'Uninstall failed' }
Start-Sleep -Seconds 2
if ((Test-Path "$place/Sona.exe") -or (Test-Path $link)) { throw 'Setup left app or shortcut behind' }
Write-Output '::notice::Custom setup passed cancel, Russian installation, desktop shortcut, English upgrade, close and open on finish, running app protection and uninstall.'
