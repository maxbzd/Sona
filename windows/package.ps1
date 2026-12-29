# Run in a clean checkout on Windows with the .NET 8 SDK and Inno Setup 6.
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir='bin/Release/net48'
$compiler="${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) { throw 'Install Inno Setup 6 with the Russian translation' }
Add-Type -AssemblyName System.Drawing
$image=[Drawing.Image]::FromFile("$pwd/../web/design/app/sona-192.png")
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$pwd/Sona.ico"))
try {
  $sizes=16,20,24,32,40,48,64,128,192
  $writer.Write([uint16]0)
  $writer.Write([uint16]1)
  $writer.Write([uint16]$sizes.Length)
  $offset=6+16*$sizes.Length
  foreach ($n in $sizes) {
    $bitmap=[Drawing.Bitmap]::new($n,$n)
    $g=[Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode='HighQualityBicubic'
    $g.PixelOffsetMode='HighQuality'
    $g.DrawImage($image,0,0,$n,$n)
    $g.Dispose()
    $stream=[IO.MemoryStream]::new()
    $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    $writer.Write([byte[]]@($n,$n,0,0,1,0,32,0))
    $writer.Write([int]$stream.Length)
    $writer.Write([int]$offset)
    $header=$writer.BaseStream.Position
    $writer.BaseStream.Position=$offset
    $writer.Write($stream.ToArray())
    $offset+=$stream.Length
    $writer.BaseStream.Position=$header
    $stream.Dispose()
  }
} finally { $writer.Dispose(); $image.Dispose() }
python -X utf8 ../tools/build_pages.py --desktop-entry bin/player.html.gz
if ($LASTEXITCODE) { throw 'Could not package the first-run UI' }
dotnet build Sona.csproj -c Release
if ($LASTEXITCODE) { throw 'Build failed' }
New-Item -ItemType Directory portable,../dist | Out-Null
foreach ($file in 'Sona.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll') {
  Copy-Item "$dir/$file" portable
}
if (Test-Path "$dir/Sona.exe.config") { Copy-Item "$dir/Sona.exe.config" portable }
Copy-Item README.md portable
Copy-Item "$env:USERPROFILE/.nuget/packages/microsoft.web.webview2/1.0.3405.78/LICENSE.txt" portable/WebView2-LICENSE.txt
# The Inno Setup 6 host is 32-bit. The drawing helper is only in the
# installer. It is not copied to the installed or portable player.
$vswhere="${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'Install the Visual Studio C++ desktop build tools' }
$dev=Join-Path $vs 'Common7\Tools\VsDevCmd.bat'
$build='call "'+$dev+'" -no_logo -arch=x86 -host_arch=x64 && cl /nologo /O2 /EHsc /MT /LD /utf-8 /std:c++17 /DUNICODE /D_UNICODE /Fo:bin\Scene.obj setup\Scene.cpp /link /OUT:bin\SonaScene.dll /IMPLIB:bin\Scene.lib User32.lib Gdi32.lib Gdiplus.lib Comctl32.lib'
& cmd /d /c $build
if ($LASTEXITCODE) { throw 'Setup graphics build failed' }
if ($env:GITHUB_ACTIONS -eq 'true') {
  $check='call "'+$dev+'" -no_logo -arch=x86 -host_arch=x64 && cl /nologo /O2 /EHsc /MT /utf-8 /std:c++17 /DUNICODE /D_UNICODE /Fo:bin\Frames.obj /Fe:bin\Frames.exe setup\Frames.cpp /link /IMPLIB:bin\Frames.lib User32.lib Gdi32.lib Gdiplus.lib Comctl32.lib'
  & cmd /d /c $check
  if ($LASTEXITCODE) { throw 'Setup animation check build failed' }
  New-Item -ItemType Directory -Force bin/frames | Out-Null
  $shortVersion=([xml](Get-Content -Raw Sona.csproj)).Project.PropertyGroup.Version
  & ./bin/Frames.exe $shortVersion
  if ($LASTEXITCODE) { throw 'Setup animation check failed' }
}
& $compiler /Qp Sona.iss
if ($LASTEXITCODE) { throw 'Installer build failed' }
Compress-Archive -Path portable/* -DestinationPath ../dist/Sona-Portable-x64.zip -CompressionLevel Optimal
Get-ChildItem ../dist | Format-Table Name,Length
Get-ChildItem portable | Measure-Object -Property Length -Sum
Write-Output "::notice::Setup $((Get-Item ../dist/SonaSetup.exe).Length) bytes, portable files $((Get-ChildItem portable | Measure-Object -Property Length -Sum).Sum) bytes"
(Get-FileHash ../dist/SonaSetup.exe,../dist/Sona-Portable-x64.zip -Algorithm SHA256 | ForEach-Object {
  $_.Hash.ToLower()+'  '+(Split-Path $_.Path -Leaf)
}) | Tee-Object -FilePath ../dist/SHA256SUMS.txt -Encoding ascii
