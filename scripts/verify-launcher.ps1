#requires -Version 7.4
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'

# IMAGE_DEBUG_TYPE_EX_DLLCHARACTERISTICS (20), bit 0 = CET compatible.
function Get-CetOffset([byte[]]$Image) {
    $stream = [IO.MemoryStream]::new($Image, $false)
    $pe = [Reflection.PortableExecutable.PEReader]::new($stream)
    try {
        $headers = $pe.PEHeaders
        if ($headers.CoffHeader.Machine -ne 'Amd64' -or $headers.PEHeader.Subsystem -ne 'WindowsGui') {
            throw 'Expected a Windows x64 GUI executable.'
        }
        $flags = @($pe.ReadDebugDirectory() | Where-Object { [int]$_.Type -eq 20 })
        if ($flags.Count -ne 1 -or $flags[0].DataSize -lt 1) { throw 'Missing CET metadata.' }
        return $flags[0].DataPointer
    } finally {
        $pe.Dispose()
        $stream.Dispose()
    }
}

$launcher = [IO.File]::ReadAllBytes((Join-Path $Directory 'SnipLite.exe'))
$standard = [IO.File]::ReadAllBytes((Join-Path $Directory 'app/SnipLite.exe'))
$compat = [IO.File]::ReadAllBytes((Join-Path $Directory 'app/SnipLite.Compat.exe'))
$offset = Get-CetOffset $standard
if (!($launcher[(Get-CetOffset $launcher)] -band 1) -or !($standard[$offset] -band 1) -or
    ($compat[$offset] -band 1) -or $offset -ne (Get-CetOffset $compat)) {
    throw 'Incorrect CET flags in launcher or application hosts.'
}
# Compare copies in memory only. Both files must load the exact same application.
$standard[$offset] = $standard[$offset] -bxor 1
if (![Collections.StructuralComparisons]::StructuralEqualityComparer.Equals($standard, $compat)) {
    throw 'The two apphosts differ in more than their CET flag.'
}
Write-Host 'Verified x64 launcher and paired CET hosts.'
