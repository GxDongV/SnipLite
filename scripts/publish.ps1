param([switch]$SelfContained, [switch]$SingleFile, [string]$OutputRoot, [switch]$SharedSingle)

$ErrorActionPreference = 'Stop'
$projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$project = Join-Path $projectRoot 'src\SnipLite\SnipLite.csproj'
if ($SharedSingle -and ($SelfContained -or $SingleFile)) { throw 'Choose one publish mode.' }
$flavor = if ($SharedSingle) { 'shared-single' } elseif ($SingleFile) { 'single-file' } elseif ($SelfContained) { 'self-contained' } else { 'framework-dependent' }
$buildRoot = if ($OutputRoot) { [IO.Path]::GetFullPath($OutputRoot) } else { Join-Path $projectRoot 'artifacts' }
$output = Join-Path $buildRoot "publish\win-x64\$flavor"
$contained = if ($SelfContained -or $SingleFile) { 'true' } else { 'false' }
$single = if ($SingleFile -or $SharedSingle) { 'true' } else { 'false' }
$compress = if ($SingleFile) { 'true' } else { 'false' }

# dotnet publish does not remove obsolete dependencies from an existing directory.
# Only clear this script's fixed publish leaf, never the supplied output root.
$expectedParent = [IO.Path]::GetFullPath((Join-Path $buildRoot 'publish\win-x64'))
if ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($output)) -ne $expectedParent) { throw 'Unexpected publish output directory.' }
if (Test-Path -LiteralPath $output) {
    $existing = Get-Item -LiteralPath $output
    if ($existing.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Publish output must not be a symbolic link or junction.' }
    Remove-Item -LiteralPath $existing.FullName -Recurse -Force
}

dotnet publish $project -c Release -r win-x64 --self-contained $contained -p:PublishSingleFile=$single -p:IncludeNativeLibrariesForSelfExtract=$single -p:EnableCompressionInSingleFile=$compress -p:PublishTrimmed=false -p:DebugType=None -o $output --nologo
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE." }
foreach ($name in @('LICENSE', 'LICENSE-MIT', 'NOTICE', 'TRADEMARK.md', 'THIRD_PARTY_NOTICES.md')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination $output
}
Copy-Item -LiteralPath (Join-Path $projectRoot 'licenses') -Destination $output -Recurse -Force
$logoOutput = Join-Path $output 'logo'
New-Item -ItemType Directory -Force -Path $logoOutput | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'logo/SnipLite.png') -Destination $logoOutput
Write-Host "Published to $output"
