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
dotnet build Sona.csproj -c Release
if ($LASTEXITCODE) { throw 'Build failed' }
New-Item -ItemType Directory portable,../dist | Out-Null
foreach ($file in 'Sona.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll') {
  Copy-Item "$dir/$file" portable
}
if (Test-Path "$dir/Sona.exe.config") { Copy-Item "$dir/Sona.exe.config" portable }
Copy-Item README.md portable
Copy-Item "$env:USERPROFILE/.nuget/packages/microsoft.web.webview2/1.0.3405.78/LICENSE.txt" portable/WebView2-LICENSE.txt
& $compiler /Qp Sona.iss
if ($LASTEXITCODE) { throw 'Installer build failed' }
Compress-Archive -Path portable/* -DestinationPath ../dist/Sona-Portable-x64.zip -CompressionLevel Optimal
Get-ChildItem ../dist | Format-Table Name,Length
Get-ChildItem portable | Measure-Object -Property Length -Sum
Write-Output "::notice::Setup $((Get-Item ../dist/SonaSetup.exe).Length) bytes, portable files $((Get-ChildItem portable | Measure-Object -Property Length -Sum).Sum) bytes"
(Get-FileHash ../dist/SonaSetup.exe,../dist/Sona-Portable-x64.zip -Algorithm SHA256 | ForEach-Object {
  $_.Hash.ToLower()+'  '+(Split-Path $_.Path -Leaf)
}) | Tee-Object -FilePath ../dist/SHA256SUMS.txt -Encoding ascii
