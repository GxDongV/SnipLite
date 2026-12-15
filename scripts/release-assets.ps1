# Keep the updater's setup.exe name stable. The same list drives packaging and upload.
function Get-SnipLiteInstallers([string]$Version) {
    foreach ($enhanced in $false, $true) {
        foreach ($offline in $false, $true) {
            $base = "SnipLite-$Version-win-x64-setup"
            if ($enhanced) { $base += '-enhanced' }
            if ($offline) { $base += '-offline' }
            [pscustomobject]@{ Base = $base; Enhanced = $enhanced; Offline = $offline }
        }
    }
}

function Get-SnipLiteAssets([string]$Version) {
    foreach ($item in Get-SnipLiteInstallers $Version) { $item.Base + '.exe' }
    "SnipLite-$Version-win-x64-single.exe"
    "SnipLite-$Version-win-x64-portable.zip"
}
