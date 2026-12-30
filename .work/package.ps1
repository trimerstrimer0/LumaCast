
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir=Join-Path $PSScriptRoot receiver
$manifest=Get-ChildItem $dir -Recurse -File | Sort-Object FullName | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName).Hash+' '+$_.FullName.Substring($dir.Length+1) }
[IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'files.lst'),[string[]]$manifest)
$path=Join-Path $PSScriptRoot 'engine.zip'
if(Test-Path $path){ Remove-Item -LiteralPath $path }
[IO.Compression.ZipFile]::CreateFromDirectory($dir,$path,[IO.Compression.CompressionLevel]::Optimal,$false)
(Get-Item $path).Length
