param([switch]$SupersededLocalTests)

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')

function Resolve-ProjectPath([string]$relative) {
    $target = [IO.Path]::GetFullPath((Join-Path $projectRoot $relative)).TrimEnd('\')
    if (-not $target.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Target escapes the project: $relative"
    }
    return $target
}

function Remove-GeneratedDirectory([string]$relative) {
    $target = Resolve-ProjectPath $relative
    if (Test-Path -LiteralPath $target -PathType Container) {
        Remove-Item -LiteralPath $target -Recurse -Force
        Write-Output "Removed $relative"
    }
}

function Remove-GeneratedFile([string]$relative) {
    $target = Resolve-ProjectPath $relative
    if (Test-Path -LiteralPath $target -PathType Leaf) {
        Remove-Item -LiteralPath $target -Force
        Write-Output "Removed $relative"
    }
}

# Only compiler output and local test caches. Source, release assets, research
# snapshots and an optional build/dotnet-sdk installation are preserved.
foreach ($relative in @(
    'Launcher\build', 'FeaturePlugin\build',
    'PluginPackages\LiteUnlockerMain\source\build',
    'PluginPackages\NoCooldown\source\build',
    'PluginPackages\DamageMultiplicity\source\build', 'PluginPackages\DamageMultiplicity\source\dist',
    'PluginPackages\WeaponProc\source\build', 'PluginPackages\WeaponProc\source\dist',
    'PluginPackages\ChascaC6FastReload\source\build', 'PluginPackages\ChascaC6FastReload\source\dist',
    'PluginPackages\SkillCdDisplayPlugin\source\bin', 'PluginPackages\SkillCdDisplayPlugin\source\obj',
    'UnlockerGUI\bin', 'UnlockerGUI\obj',
    'tests\PluginCatalogSmoke\bin', 'tests\PluginCatalogSmoke\obj',
    'tests\PluginUiSmoke\bin', 'tests\PluginUiSmoke\obj',
    'build\obj', 'build\appdata', 'build\dotnet-home', 'build\empty-nuget', 'build\nuget-packages'
)) { Remove-GeneratedDirectory $relative }

$staging = Resolve-ProjectPath 'build'
if (Test-Path -LiteralPath $staging -PathType Container) {
    Get-ChildItem -LiteralPath $staging -File -Force |
        Where-Object { $_.Extension -in '.dll', '.png', '.log', '.tmp' } |
        ForEach-Object { Remove-GeneratedFile (Join-Path 'build' $_.Name) }
    if (-not (Get-ChildItem -LiteralPath $staging -Force | Select-Object -First 1)) {
        Remove-Item -LiteralPath $staging -Force
        Write-Output 'Removed empty build directory'
    }
}

Remove-GeneratedFile 'dist\UnlockerGUI-error.log'
if ($SupersededLocalTests) {
    Remove-GeneratedFile 'dist\LiteUnlocker-Development-v1.1.2-local-chasca-test.exe'
    Remove-GeneratedFile 'dist\LiteUnlocker-Development-v1.1.2-local-mitya-test.exe'
}
