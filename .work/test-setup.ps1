$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$name='LumaCast-SetupCheck-'+[Guid]::NewGuid().ToString("N").Substring(0,8)
$testFolder=Join-Path $env:LOCALAPPDATA ("Programs\Проверка выбора "+$name)
$reg="HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\"+$name
$link=Join-Path ([Environment]::GetFolderPath('Programs')) ($name+'.lnk')
if((Test-Path -LiteralPath $testFolder) -or (Test-Path -LiteralPath $reg) -or (Test-Path -LiteralPath $link)){throw 'Test name collision'}
$src=Get-Content .\setup.nsi -Raw
$src=$src.Replace('Programs\LumaCast"','Programs\'+$name+'"').Replace('Uninstall\LumaCast"','Uninstall\'+$name+'"').Replace('\LumaCast.lnk','\'+$name+'.lnk').Replace('Local\LumaCastAirPlayOne','Local\'+$name).Replace('LumaCast-Setup.exe','.work\installer-integration.exe')
$src=$src.Replace('SetCompressor /SOLID lzma','SetCompressor zlib').Replace('SetCompressorDictSize 16','')
$testScript=Join-Path (Get-Location) '.work\installer-integration.nsi'
[IO.File]::WriteAllText($testScript,$src,[Text.UTF8Encoding]::new($true))
& .\.work\nsis-3.13\makensis.exe /NOCD /V2 $testScript
if($LASTEXITCODE){throw "Compilation failed"}
$installer=Join-Path (Get-Location) '.work\installer-integration.exe'
function Invoke-LocalInstallerTest([string]$binary){
 $switches=if($binary -eq $installer){'/S /D='+$testFolder}else{'/S'}
 $p=Start-Process -FilePath $binary -ArgumentList $switches -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(60000)){throw 'Local test timeout'}
 if($p.ExitCode){throw "Unexpected installer status $($p.ExitCode)"}
}
Invoke-LocalInstallerTest $installer
try{
  $props=Get-ItemProperty -LiteralPath $reg
  if($props.InstallLocation -ne $testFolder){throw 'Registration missing'}
  $exe=Join-Path $testFolder 'LumaCast.exe'
  if((Get-FileHash $exe).Hash -ne (Get-FileHash .work\setup\LumaCast.exe).Hash){throw 'Bad launcher'}
  if((New-Object -ComObject WScript.Shell).CreateShortcut($link).TargetPath -ne $exe){throw 'Bad shortcut'}
  $list=Get-Content .work\files.lst
  foreach($file in $list){
    if((Get-FileHash (Join-Path $testFolder ('Engine\'+$file.Substring(65)))).Hash -ne $file.Substring(0,64)){throw 'Wrong payload'}
  }
  "Installed OK, Start link, ARP, version $($props.DisplayVersion), $($list.Count) receiver files checked"
  $a=Start-Process -FilePath $exe -WorkingDirectory (Resolve-Path .work\AppTest) -ArgumentList '--check-android' -PassThru -WindowStyle Hidden
  if(!$a.WaitForExit(30000)){throw 'Android test timeout'}
  $checks=Get-Content .work\AppTest\check.txt
  if($checks -notcontains 'mDNS: True'){throw 'Android failed'}
  'Android initialization OK'
  $a=Start-Process -FilePath $exe -WorkingDirectory (Resolve-Path .work\AppTest) -ArgumentList '--check' -PassThru -WindowStyle Hidden
  if(!$a.WaitForExit(30000)){throw 'AirPlay test timeout'}
  $checks=Get-Content .work\AppTest\check.txt
  if(!($checks -match '^ready ') -or !($checks -contains 'CAST_ROTATION 3')){throw 'AirPlay failed'}
  'AirPlay initialization and rotation OK'
  Invoke-LocalInstallerTest $installer
  'Reinstall OK'
}finally{
  $uninstaller=Join-Path $testFolder 'Uninstall.exe'
  if(Test-Path -LiteralPath $uninstaller){
    Invoke-LocalInstallerTest $uninstaller
    for($i=0;$i -lt 100 -and (Test-Path -LiteralPath $testFolder);$i++){Start-Sleep -Milliseconds 150}
  }
}
foreach($entry in $testFolder,$reg,$link){if(Test-Path -LiteralPath $entry){throw "Left behind: $entry"}}
'Removed test installation, Start link, ARP OK'
