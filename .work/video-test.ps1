$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:Path="$PSScriptRoot\receiver;$env:Path"
$env:GST_PLUGIN_PATH_1_0=$env:GST_PLUGIN_SYSTEM_PATH_1_0="$PSScriptRoot\receiver\lib\gstreamer-1.0"
$env:GST_REGISTRY_1_0="$PSScriptRoot\probe-reg.bin"
$env:GST_REGISTRY_FORK='no'
foreach($name in 'video-test','window-test'){
  & gcc.exe -O2 -o "$name.exe" "$name.c" '-Iucrt64/include/gstreamer-1.0' '-Iucrt64/include/glib-2.0' '-Iucrt64/lib/glib-2.0/include' '-Iucrt64/include' -Lucrt64/lib '-lgstapp-1.0' '-lgstreamer-1.0' '-lgobject-2.0' '-lglib-2.0' '-luser32' '-lgdi32'
  if($LASTEXITCODE){throw "Compilation failed for $name"}
  & ".\$name.exe"
  if($LASTEXITCODE){throw "Failed rotation check in $name"}
}
