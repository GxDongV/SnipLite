#requires -Version 7.4
param([string]$IsccPath = $env:ISCC_PATH, [string]$OutputRoot, [string]$RuntimeDir, [string]$ModelZip)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/release-assets.ps1"
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$project = Get-Content -LiteralPath (Join-Path $projectRoot 'src\SnipLite\SnipLite.csproj')
$version = [string]$project.Project.PropertyGroup.Version
$buildRoot = if ($OutputRoot) { [IO.Path]::GetFullPath($OutputRoot) } else { Join-Path $projectRoot 'artifacts' }
$releaseDir = Join-Path $buildRoot "release\$version"
if (-not $IsccPath) {
    $compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($compiler) { $IsccPath = $compiler.Source }
}
if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath)) { throw 'Install Inno Setup and provide -IsccPath or ISCC_PATH.' }
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

function Get-VerifiedInput($Path, $Url, $Expected) {
    if (-not (Test-Path -LiteralPath $Path)) {
        $tmp = "$Path.$([guid]::NewGuid()).tmp"
        try {
            Invoke-WebRequest -Uri $Url -OutFile $tmp
            if ((Get-FileHash -LiteralPath $tmp).Hash -ne $Expected) { throw "Download verification failed: $Url" }
            Move-Item -LiteralPath $tmp -Destination $Path
        } finally {
            if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
        }
    }
    if ((Get-FileHash -LiteralPath $Path).Hash -ne $Expected) { throw "Unexpected release input: $Path" }
}

$cache = (New-Item -ItemType Directory -Force -Path (Join-Path $buildRoot 'release-inputs')).FullName
if (!$RuntimeDir) { $RuntimeDir = $cache }
$RuntimeDir = (Resolve-Path -LiteralPath $RuntimeDir).Path
$runtimeName = 'windowsdesktop-runtime-10.0.16-win-x64.exe'
Get-VerifiedInput (Join-Path $RuntimeDir $runtimeName) "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/$runtimeName" 'CB64D47D25E65B95D9A33ACACABC8742BF432DB2CC687E0642765566FC3A3FD3'
$modelName = 'SnipLite-OCR-Small-1.0.0.zip'
if (!$ModelZip) { $ModelZip = Join-Path $cache $modelName }
$modelHash = 'E05E17B225EF30DE54BFE61D89B55B9C47DE7AE42F6EF3076199E660AEFDAFB4'
Get-VerifiedInput $ModelZip "https://github.com/GxDongV/SnipLite/releases/download/ocr-models-v1/$modelName" $modelHash
if (!(Get-Content "$projectRoot/src/SnipLite/EnhancedOcrModel.cs" -Raw).Contains($modelHash)) { throw 'Model version mismatch.' }
$modelDir = Join-Path $cache 'Small-1.0.0'
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $ModelZip).Path, $modelDir, $true)

& (Join-Path $PSScriptRoot 'publish.ps1') -SelfContained -OutputRoot $buildRoot
$portableDir = Join-Path $buildRoot 'publish\win-x64\self-contained'
$portableZip = Join-Path $releaseDir "SnipLite-$version-win-x64-portable.zip"
# .NET 6+ offers a denser standard ZIP without changing the extracted payload.
# Older PowerShell runtimes retain their supported Optimal level.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zipLevelName = if ([Enum]::GetNames([IO.Compression.CompressionLevel]) -contains 'SmallestSize') { 'SmallestSize' } else { 'Optimal' }
$zipLevel = [Enum]::Parse([IO.Compression.CompressionLevel], $zipLevelName)
$temporaryZip = Join-Path $releaseDir ('.portable-' + [Guid]::NewGuid().ToString('N') + '.zip.tmp')
try {
    [IO.Compression.ZipFile]::CreateFromDirectory($portableDir, $temporaryZip, $zipLevel, $false)
    Move-Item -LiteralPath $temporaryZip -Destination $portableZip -Force
} finally {
    if (Test-Path -LiteralPath $temporaryZip) { Remove-Item -LiteralPath $temporaryZip -Force }
}
Write-Host "Portable ZIP compression: $zipLevelName"

& (Join-Path $PSScriptRoot 'publish.ps1') -SingleFile -OutputRoot $buildRoot
$singleExe = Join-Path $releaseDir "SnipLite-$version-win-x64-single.exe"
Copy-Item -LiteralPath (Join-Path $buildRoot 'publish\win-x64\single-file\SnipLite.exe') -Destination $singleExe -Force

& (Join-Path $PSScriptRoot 'publish.ps1') -SharedSingle -OutputRoot $buildRoot
$installerDir = Join-Path $buildRoot 'publish\win-x64\shared-single'
$setupArgs = @('/Q', "/DAppVersion=$version", "/DProjectRoot=$projectRoot", "/DPublishDir=$installerDir", "/DReleaseDir=$releaseDir")
$script = Join-Path $projectRoot 'packaging\windows\SnipLite.iss'
foreach ($item in Get-SnipLiteInstallers $version) {
    $options = $setupArgs + @("/F$($item.Base)")
    if ($item.Offline) { $options += @('/DOffline', "/DRuntimeDir=$RuntimeDir") }
    if ($item.Enhanced) { $options += "/DModelDir=$modelDir" }
    & $IsccPath @options $script
    if ($LASTEXITCODE -ne 0) { throw "Installer build failed: $($item.Base)" }
}
$assets = Get-SnipLiteAssets $version | ForEach-Object { Join-Path $releaseDir $_ }
$hashes = $assets | ForEach-Object { $hash = Get-FileHash -LiteralPath $_ -Algorithm SHA256; '{0}  {1}' -f $hash.Hash.ToLowerInvariant(), [IO.Path]::GetFileName($_) }
[IO.File]::WriteAllLines((Join-Path $releaseDir 'SHA256SUMS.txt'), $hashes, [Text.UTF8Encoding]::new($false))
Get-Item -LiteralPath $assets | Select-Object Name, Length
Write-Host "Release assets: $releaseDir"
