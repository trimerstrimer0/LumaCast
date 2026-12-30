# Windows build dependency. The app itself never downloads this file.
$ErrorActionPreference='Stop'
$enginePath=Join-Path $PSScriptRoot '.work\engine.zip'
if(Test-Path -LiteralPath $enginePath -PathType Leaf){return}
$expected='D44B95BA8A94316E9901EA95C95B602476F6DE5813D0BA233481545E5DD6156D'
$uri='https://github.com/trimerstrimer0/LumaCast/releases/download/v1.3.0/engine.zip'
$temp=$enginePath+'.'+[guid]::NewGuid().ToString('N')+'.part'
try{
    Invoke-WebRequest -UseBasicParsing -Uri $uri -OutFile $temp
    if((Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $expected){throw 'engine.zip checksum mismatch'}
    Move-Item -LiteralPath $temp -Destination $enginePath
}finally{
    if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}
}
