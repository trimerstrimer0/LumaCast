$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& g++.exe -std=c++17 -static -o approval-test.exe approval-test.cpp
if($LASTEXITCODE){throw 'Test worker build failed'}
$fw=Join-Path $env:windir Microsoft.NET\Framework64\v4.0.30319
$wpf=Join-Path $fw WPF
& "$fw\csc.exe" /nologo /target:exe /main:ApprovalTest /platform:x64 /codepage:65001 /out:approval-ui.exe /r:"$wpf\PresentationFramework.dll" /r:"$wpf\PresentationCore.dll" /r:"$wpf\WindowsBase.dll" /r:System.Xaml.dll /r:System.IO.Compression.dll /resource:..\Window.xaml,Window.xaml /r:qr\lib\net40\QRCoder.dll ..\LumaCast.cs ..\Android.cs approval-test.cs
if($LASTEXITCODE){throw 'UI test build failed'}
& .\approval-ui.exe
if($LASTEXITCODE){throw 'Test failed'}
