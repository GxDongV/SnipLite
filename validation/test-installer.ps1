#requires -Version 7.4
param([string]$IsccPath = $env:ISCC_PATH)

$ErrorActionPreference = 'Stop'
if (-not $IsccPath) { $IsccPath = (Get-Command ISCC.exe).Source }
$root = Split-Path $PSScriptRoot
$work = Join-Path $root ".local\installer-checks\$([guid]::NewGuid())"
Write-Output "Test files and logs in $work"

# The wizard probes for these files without executing them.
foreach ($file in 'payload\fixture.txt', 'runtime\dotnet.exe',
    'runtime\shared\Microsoft.NETCore.App\10.0.16\coreclr.dll',
    'runtime\shared\Microsoft.WindowsDesktop.App\10.0.16\System.Windows.Forms.dll') {
    New-Item -ItemType File -Path "$work\$file" -Force | Out-Null
}
& $IsccPath /Q /DInstallerTest /DAppVersion=0.0.0 "/DProjectRoot=$root" "/DPublishDir=$work\payload" `
    "/DReleaseDir=$work" /Fcheck "$root\packaging\windows\SnipLite.iss"
if ($LASTEXITCODE) { throw "ISCC failed with $LASTEXITCODE" }

function Test-SetupCase([string]$Name, [string]$Expected, [switch]$Selected, [switch]$MissingRuntime) {
    $temp = New-Item -ItemType Directory -Path "$work\$Name"
    $dir = "$temp\SnipLite Test"
    $runtime = if ($MissingRuntime) { "$work\missing" } else { "$work\runtime" }
    $options = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/NOCLOSEAPPLICATIONS',
        "/DIR=`"$dir`"", "/ROOT=`"$runtime`"")
    switch ($Name) {
        'upgrade' { $options += "/TESTRUN=`"$dir\SnipLite.exe`"" }
        'portable' { $options += "/TESTRUN=`"$work\Other\SnipLite.exe`"" }
        'admin' { $options += '/TESTADMIN=1' }
        'explicit' { $options += "/LOG=`"$temp\custom.log`"" }
    }
    $process = Start-Process -FilePath "$work\check.exe" -ArgumentList $options -WindowStyle Hidden `
        -Environment @{ TEMP = $temp.FullName; TMP = $temp.FullName } -PassThru
    if (-not $process.WaitForExit(30000)) { throw "$Name timed out" }
    $logs = @(Get-ChildItem -LiteralPath $temp.FullName -File)
    $pattern = if ($Name -eq 'explicit') { 'custom.log' } else { 'Setup Log *.txt' }
    if ($logs.Count -ne 1 -or $logs[0].Name -notlike $pattern) { throw "$Name expected one $pattern" }
    $log = Get-Content -LiteralPath $logs[0].FullName -Raw
    $selection = if ($Selected) { 'Startup selected by default' } else { 'Startup unselected by default' }
    if (-not $log.Contains($Expected) -or -not $log.Contains($selection) -or $log.Contains('Runtime error (at')) {
        throw "$Name unexpected wizard state. See $($logs[0].FullName)"
    }
    $installed = Test-Path -LiteralPath "$dir\fixture.txt"
    $shouldInstall = -not $MissingRuntime
    if (($process.ExitCode -eq 0) -ne $shouldInstall -or $installed -ne $shouldInstall) {
        throw "$Name unexpected installation result (exit $($process.ExitCode))"
    }
    Write-Output "$Name passed"
}

Test-SetupCase fresh 'Startup Run entry: absent'
Test-SetupCase upgrade 'Startup Run entry: matches install folder' -Selected
Test-SetupCase portable 'Startup Run entry: different command'
Test-SetupCase admin 'Administrator startup task enabled' -Selected
Test-SetupCase explicit 'SnipLite 0.0.0: initializing wizard'
Test-SetupCase missing 'Missing .NET 10 Desktop Runtime x64' -MissingRuntime
