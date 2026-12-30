param([string]$MakeNsis='')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if(!$MakeNsis){
    $MakeNsis=Join-Path $PSScriptRoot '.work\nsis-3.13\makensis.exe'
    if(!(Test-Path -LiteralPath $MakeNsis)){ $MakeNsis=(Get-Command makensis.exe).Source }
}
$dir=Join-Path $PSScriptRoot '.work\setup'
New-Item -ItemType Directory -Force $dir | Out-Null
& .\build.ps1 -Installed -Output '.work\setup\LumaCast.exe'
if(!(Test-Path .work\receiver)){Expand-Archive .work\engine.zip -DestinationPath .work\receiver}
$files=Get-Content -LiteralPath .work\files.lst
$payload=foreach($line in $files){
    $rel=$line.Substring(65)
    $from=Join-Path '.work\receiver' $rel
    if((Get-FileHash -LiteralPath $from).Hash -ne $line.Substring(0,64)){throw "Hash mismatch: $rel"}
    $folder=Split-Path -Parent $rel
    if($folder){$folder='\'+$folder}
    'SetOutPath "$INSTDIR\Engine'+$folder+'"'
    'File "'+$from+'"'
}
$remove=foreach($line in $files){'Delete "$INSTDIR\Engine\'+$line.Substring(65)+'"'}
[IO.File]::WriteAllLines((Join-Path $dir 'payload.nsh'),[string[]]$payload)
[IO.File]::WriteAllLines((Join-Path $dir 'remove.nsh'),[string[]]$remove)
Add-Type -AssemblyName System.Drawing
$icon=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'LumaCast-icon.png'))
foreach($hero in $true,$false){
    if($hero){$w=164; $h=314; $name='welcome.bmp'}else{$w=150; $h=57; $name='header.bmp'}
    $bmp=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode='AntiAlias';$g.InterpolationMode='HighQualityBicubic';$g.PixelOffsetMode='HighQuality'
    if($hero){
        $g.Clear([Drawing.Color]::FromArgb(24,25,29))
        $pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(70,255,130,68),1)
        foreach($r in 55,72,94,122,155,192){
            $g.DrawEllipse($pen,82-$r,136-$r,2*$r,2*$r)
        }
        $pen.Dispose()
        $g.DrawImage($icon,46,100,72,72)
        $font=[Drawing.Font]::new('Segoe UI',18,[Drawing.FontStyle]::Bold,[Drawing.GraphicsUnit]::Pixel)
        $fmt=[Drawing.StringFormat]::new()
        $fmt.Alignment='Center'
        $g.DrawString('LumaCast',$font,[Drawing.Brushes]::White,[Drawing.PointF]::new(82,229),$fmt)
        $font.Dispose();$fmt.Dispose()
    }else{
        $g.Clear([Drawing.Color]::White)
        $g.DrawImage($icon,96,7,43,43)
    }
    $g.Dispose()
    $bmp.Save((Join-Path $dir $name),[Drawing.Imaging.ImageFormat]::Bmp)
    $bmp.Dispose()
}
$icon.Dispose()
& $MakeNsis /V2 setup.nsi
if($LASTEXITCODE){throw 'NSIS failed'}
Get-FileHash .\LumaCast-Setup.exe | Select-Object -ExpandProperty Hash
