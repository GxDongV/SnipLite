# Run in GitHub Actions with a read-only GH_TOKEN and no Baidu credentials.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/release-assets.ps1"

$repo = 'GxDongV/SnipLite'
$release = gh api "repos/$repo/releases/latest" | ConvertFrom-Json
$tag = $release.tag_name
if ($release.draft -or $release.prerelease -or $tag -cnotmatch '^v[0-9]+\.[0-9]+\.[0-9]+$') {
    throw 'Expected a stable SnipLite release.'
}
if ($env:EVENT_TAG -and $env:EVENT_TAG -cne $tag) {
    Write-Host 'Skipping a release that is no longer latest.'
    return
}

$names = @(Get-SnipLiteAssets $tag.Substring(1))
$dir = Join-Path $env:RUNNER_TEMP $tag
New-Item -ItemType Directory -Path $dir | Out-Null
foreach ($name in @('SHA256SUMS.txt') + $names) {
    $asset = @($release.assets | Where-Object name -CEQ $name)
    if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded') { throw "Missing asset: $name" }
    gh release download $tag --repo $repo --pattern $name --dir $dir
    $file = Join-Path $dir $name
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    if ($asset[0].digest -ne "sha256:$hash") { throw "GitHub checksum mismatch: $name" }
}
"tag=$tag" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
