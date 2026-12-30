
$ErrorActionPreference='Stop'
& "$PSScriptRoot\prepare-engine.ps1"
Set-Location "$PSScriptRoot\.work"
if (!(Test-Path receiver)) { Expand-Archive engine.zip -DestinationPath receiver }
foreach($line in Get-Content packages.txt){
    $hash,$file=$line.Split(' ')
    if (!(Test-Path $file)){curl.exe -fsSLO "https://repo.msys2.org/mingw/ucrt64/$file"}
    if((Get-FileHash $file).Hash -ne $hash){throw "Checksum mismatch: $file"}
    tar -xf $file
}
gendef receiver/libintl-8.dll
dlltool -d libintl-8.def -l ucrt64/lib/libintl.dll.a -D libintl-8.dll
g++ -std=c++17 -O2 -s -shared ../discovery.cpp -o receiver/dnssd.dll -ldnsapi -lws2_32
if ($LASTEXITCODE){throw 'Discovery build failed'}
$root=(Get-Location).Path.Replace('\','/')
$env:BONJOUR_SDK_HOME="$root/sdk"
$env:PKG_CONFIG_PATH="$root/ucrt64/lib/pkgconfig"
$env:Path="$root/ucrt64/bin;$env:Path"
$env:LIBRARY_PATH="$root/receiver;$root/ucrt64/lib"
cmake -G Ninja -S UxPlay-1.73.7 -B ascii "-DCMAKE_POLICY_VERSION_MINIMUM=3.5" "-DCMAKE_PREFIX_PATH=$root/ucrt64" "-DCMAKE_C_FLAGS=-I$root/ucrt64/include -ffile-prefix-map=$root/=./" "-DCMAKE_CXX_FLAGS=-I$root/ucrt64/include -ffile-prefix-map=$root/=./" "-DCMAKE_BUILD_TYPE=Release"
if($LASTEXITCODE){throw 'CMake failed'}
cmake --build ascii -j 5
if($LASTEXITCODE){throw 'Native build failed'}
Copy-Item ascii/uxplay.exe receiver/uxplay.exe -Force
& .\package.ps1
& "$PSScriptRoot\build.ps1"
