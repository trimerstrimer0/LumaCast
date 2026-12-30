
param([string]$Output="LumaCast.exe", [switch]$Installed, [switch]$Integration)
& "$PSScriptRoot\prepare-engine.ps1"
Set-Location $PSScriptRoot
$fw=Join-Path $env:windir Microsoft.NET\Framework64\v4.0.30319
$wpf=Join-Path $fw WPF
$flags = if($Integration){'/define:INTEGRATION'}else{'/define:RELEASE'}
$engine = if ($Installed) { '/define:INSTALLED' } else { '/resource:.work\engine.zip,engine.zip' }
& "$fw\csc.exe" /nologo $flags /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$Output" /win32icon:LumaCast.ico /resource:LumaCast.ico,app.ico /r:"$wpf\PresentationFramework.dll" /r:"$wpf\PresentationCore.dll" /r:"$wpf\WindowsBase.dll" /r:System.Xaml.dll /r:System.IO.Compression.dll /resource:Window.xaml,Window.xaml $engine /resource:.work\files.lst,files.lst /resource:art.jpg,art.jpg /r:.work\qr\lib\net40\QRCoder.dll /resource:.work\qr\lib\net40\QRCoder.dll,QRCoder.dll LumaCast.cs Android.cs
if($LASTEXITCODE){throw 'Build failed'}
