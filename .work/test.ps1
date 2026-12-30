
Set-Location $PSScriptRoot
$proc=Start-Process -FilePath ..\LumaCast.exe -ArgumentList '--check' -WorkingDirectory $PSScriptRoot -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 2
node test.cjs
$result=$LASTEXITCODE
if(!$proc.WaitForExit(26000)){throw 'test timeout'}
$log=Get-Content .\check.txt
$log | Select-Object -Last 9
$pnum=($log | Where-Object {$_ -like 'pid *'} | Select-Object -Last 1).Split(' ')[1]
if(Get-Process -Id $pnum -ErrorAction SilentlyContinue){throw 'orphan'}
"Exited cleanly"

if($result){throw "RTSP check failed"}