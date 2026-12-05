param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')
$dist = Join-Path $root 'dist'
$presets = Join-Path $root 'ReleasePresets'
if (-not $SkipBuild) { & (Join-Path $root 'build-release.ps1') | Out-Null }

$exe = Join-Path $dist 'LiteUnlocker1.2.1.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'LiteUnlocker1.2.1.exe is missing.' }
if ((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne '1.2.1.0') {
    throw 'The launcher does not have the 1.2.1 file version.'
}

$stagingRoot = [IO.Path]::GetFullPath((Join-Path $dist ('package-staging-' + [Guid]::NewGuid().ToString('N'))))
if (-not $stagingRoot.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase) -or
    (Test-Path -LiteralPath $stagingRoot)) { throw 'Invalid package staging path.' }
$bundle = Join-Path $stagingRoot 'LiteUnlocker1.2.1'
New-Item -ItemType Directory -Path (Join-Path $bundle 'Plugins') -Force | Out-Null
Copy-Item -LiteralPath $exe -Destination (Join-Path $bundle 'LiteUnlocker1.2.1.exe')
Copy-Item -LiteralPath (Join-Path $presets 'INSTALL.md') -Destination (Join-Path $bundle 'README.md')
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination (Join-Path $bundle 'LICENSE')
Copy-Item -LiteralPath (Join-Path $root 'THIRD_PARTY_NOTICES.md') -Destination (Join-Path $bundle 'THIRD_PARTY_NOTICES.md')
$dll = 'SimpleUnlocker.dll'
$mainPackage = Join-Path $root 'PluginPackages\LiteUnlockerMain\output\LiteUnlockerMain'
$sourceConfig = Join-Path $mainPackage 'config.ini'
$configText = Get-Content -LiteralPath $sourceConfig -Raw -Encoding UTF8
$declared = [regex]::Match($configText, '(?im)^File\s*=\s*([^\r\n]+)\s*$').Groups[1].Value.Trim()
if ($declared -ne $dll) { throw 'Invalid File entry in the main config.ini' }

$sourceDll = Join-Path $mainPackage $dll
if (-not (Test-Path -LiteralPath $sourceDll)) { throw "Main plugin DLL is missing: $sourceDll" }
$target = Join-Path (Join-Path $bundle 'Plugins') 'LiteUnlockerMain'
New-Item -ItemType Directory -Path $target -Force | Out-Null
foreach ($file in Get-ChildItem -LiteralPath $mainPackage -File) {
    Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $target $file.Name)
}
$zip = Join-Path $dist 'LiteUnlocker1.2.1.zip'
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -LiteralPath $bundle -DestinationPath $zip -CompressionLevel Optimal
$checksum = Join-Path $dist 'SHA256SUMS-1.2.1.txt'
$lines = foreach ($file in @($zip, $exe)) {
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path -Leaf $file)"
}
[IO.File]::WriteAllLines($checksum, [string[]]$lines, [Text.UTF8Encoding]::new($false))
Remove-Item -LiteralPath $stagingRoot -Recurse -Force
Write-Output $zip
Write-Output $checksum
