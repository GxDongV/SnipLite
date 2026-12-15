#requires -Version 7.4
param([string]$Package = "$HOME/.nuget/packages/sdcb.simdpaddleocr.models.chinesev6small/1.0.0/sdcb.simdpaddleocr.models.chinesev6small.1.0.0.nupkg")

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$outDir = New-Item -ItemType Directory -Path "$root/artifacts/release/ocr-models-v1" -Force
$name = 'SnipLite-OCR-Small-1.0.0.zip'
$path = Join-Path $outDir.FullName $name
$expected = 'E77523D9DCC682DD802D9271400DBBB2A6B3ED22BB7A9724E05BF5A75E585539'
if ((Get-FileHash -LiteralPath $Package).Hash -ne $expected) { throw 'Unexpected upstream package.' }

# Extract resources as data without loading or shipping the upstream assembly.
$prefix = 'Sdcb.SimdPaddleOCR.Models.ChineseV6Small.'
$source = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).Path)
$dll = [IO.MemoryStream]::new()
try {
    $inputStream = $source.GetEntry("lib/netstandard2.0/${prefix}dll").Open()
    try { $inputStream.CopyTo($dll) } finally { $inputStream.Dispose() }
} finally { $source.Dispose() }
$dll.Position = 0
$pe = [Reflection.PortableExecutable.PEReader]::new($dll)
$target = [IO.File]::Create($path)
$zip = [IO.Compression.ZipArchive]::new($target, 'Create')
function Add-ModelEntry([string]$EntryName, [byte[]]$Bytes) {
    $entry = $zip.CreateEntry($EntryName, [IO.Compression.CompressionLevel]::SmallestSize)
    $entry.LastWriteTime = [DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
    $entry.ExternalAttributes = 0
    $stream = $entry.Open()
    try { $stream.Write($Bytes, 0, $Bytes.Length) } finally { $stream.Dispose() }
}
try {
    $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    $rva = $pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress
    $resources = @{}
    foreach ($handle in $metadata.ManifestResources) {
        $resource = $metadata.GetManifestResource($handle)
        $resources[$metadata.GetString($resource.Name)] = $resource.Offset
    }
    foreach ($file in 'det.onnx','rec.onnx','dict.txt') {
        if (!$resources.ContainsKey($prefix + $file)) { throw "Missing resource $file" }
        $blob = $pe.GetSectionData([int]($rva + $resources[$prefix + $file])).GetReader()
        $length = $blob.ReadInt32()
        Add-ModelEntry $file ($blob.ReadBytes($length))
    }
    foreach ($file in 'Apache-2.0.txt','THIRD-PARTY-NOTICES.txt') {
        $text = [IO.File]::ReadAllText("$root/licenses/SimdPaddleOCR-$file").Replace("`r`n","`n")
        Add-ModelEntry $file ([Text.Encoding]::UTF8.GetBytes($text))
    }
} finally { $zip.Dispose(); $target.Dispose(); $pe.Dispose() }
$hash = (Get-FileHash -LiteralPath $path).Hash
[IO.File]::WriteAllText((Join-Path $outDir.FullName 'SHA256SUMS.txt'), "$hash  $name`n")
Write-Output "$path ($((Get-Item -LiteralPath $path).Length) bytes) $hash"
