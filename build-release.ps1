param()
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio 2022 Build Tools are required.' }
$vsInstall = & $vswhere -latest -products '*' -property installationPath
$msbuild = Join-Path $vsInstall 'MSBuild\Current\Bin\MSBuild.exe'
if (-not (Test-Path -LiteralPath $msbuild)) { throw 'MSBuild.exe was not found.' }
foreach ($project in @('Launcher\Launcher.vcxproj', 'PluginPackages\LiteUnlockerMain\source\SimpleUnlocker.vcxproj')) {
    & $msbuild (Join-Path $root $project) /p:Configuration=Release /p:Platform=x64 /v:minimal
    if ($LASTEXITCODE -ne 0) { throw "Native build failed: $project" }
}
$buildDir = Join-Path $root 'build'
Copy-Item -LiteralPath (Join-Path $root 'Launcher\build\Launcher.dll') -Destination (Join-Path $buildDir 'Launcher.dll') -Force
$dotnet = (Get-Command dotnet.exe -ErrorAction Stop).Source
$sdkDir = Split-Path -Parent $dotnet
$env:DOTNET_ROOT = $sdkDir
$env:DOTNET_CLI_HOME = Join-Path $buildDir 'dotnet-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:APPDATA = Join-Path $buildDir 'appdata'
New-Item -ItemType Directory -Force -Path $env:APPDATA | Out-Null
$cachedPackages = $env:NUGET_PACKAGES
$env:NUGET_PACKAGES = if ($cachedPackages -and (Test-Path -LiteralPath $cachedPackages)) {
    $cachedPackages
} else {
    Join-Path $buildDir 'nuget-packages'
}
$gui = Join-Path $root 'UnlockerGUI\UnlockerGUI.csproj'
$restoreSource = if ($cachedPackages -and (Test-Path -LiteralPath $cachedPackages)) {
    $emptySource = Join-Path $buildDir 'empty-nuget'
    New-Item -ItemType Directory -Force -Path $emptySource | Out-Null
    $emptySource
} else {
    'https://api.nuget.org/v3/index.json'
}
& $dotnet restore $gui -p:Platform=x64 -p:SelfContained=true -p:PublishSingleFile=true --source $restoreSource
if ($LASTEXITCODE -ne 0) { throw 'GUI restore failed.' }
$dist = Join-Path $root 'dist'
& $dotnet publish $gui -c Release -r win-x64 --self-contained true -p:Platform=x64 -p:PublishSingleFile=true --no-restore -o $dist
if ($LASTEXITCODE -ne 0) { throw 'GUI publish failed.' }
$publishedExe = Join-Path $dist 'UnlockerGUI.exe'
$releaseExe = Join-Path $dist 'LiteUnlocker1.2.1.exe'
Move-Item -LiteralPath $publishedExe -Destination $releaseExe -Force
$package = Join-Path $root 'PluginPackages\LiteUnlockerMain\output\LiteUnlockerMain'
New-Item -ItemType Directory -Force -Path $package | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'PluginPackages\LiteUnlockerMain\config.ini') -Destination (Join-Path $package 'config.ini') -Force
Copy-Item -LiteralPath (Join-Path $buildDir 'SimpleUnlocker.dll') -Destination (Join-Path $package 'SimpleUnlocker.dll') -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $package 'LICENSE') -Force
Copy-Item -LiteralPath (Join-Path $root 'Plugin/MinHook/LICENSE.txt') -Destination (Join-Path $package 'MINHOOK-LICENSE.txt') -Force
Write-Output $releaseExe
