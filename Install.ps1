[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'bin\Comfort.Plumbing.dll'
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
    throw 'bin\Comfort.Plumbing.dll is missing. Keep this file in its original folder.'
}

$addins = Join-Path $env:APPDATA 'Autodesk\Revit\Addins\2026'
$manifest = Join-Path $addins 'zzz.Comfort.Plumbing.addin'
$addInId = 'b3b1c0de-52f7-4a0e-8d35-0c9a7e61f2d4'
if (Test-Path -LiteralPath $manifest) {
    [xml]$existing = Get-Content -LiteralPath $manifest -Raw
    if ($existing.RevitAddIns.AddIn.AddInId -ne $addInId) {
        throw "The manifest already exists with a different add-in ID: $manifest"
    }
}

$assemblyHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
$releaseFolder = $assemblyHash.Substring(0,16).ToLowerInvariant()
$installDirectory = Join-Path $addins "Comfort.Plumbing\$releaseFolder"
$assembly = Join-Path $installDirectory 'Comfort.Plumbing.dll'
New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
if (Test-Path -LiteralPath $assembly) {
    if ((Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash -ne $assemblyHash) {
        throw "An existing assembly has different contents: $assembly"
    }
} else {
    $tempAssembly = "$assembly.$([Guid]::NewGuid().ToString('N')).tmp"
    try {
        Copy-Item -LiteralPath $source -Destination $tempAssembly
        [System.IO.File]::Move($tempAssembly, $assembly)
    } finally {
        if (Test-Path -LiteralPath $tempAssembly) {
            Remove-Item -LiteralPath $tempAssembly
        }
    }
}

$escapedAssembly = [System.Security.SecurityElement]::Escape($assembly)
$manifestText = @"
<?xml version="1.0" encoding="utf-8"?>
<RevitAddIns>
  <AddIn Type="Application">
    <Name>Comfort Plumbing</Name>
    <Assembly>$escapedAssembly</Assembly>
    <AddInId>$addInId</AddInId>
    <FullClassName>Comfort.Plumbing.Application</FullClassName>
    <VendorId>CMFT</VendorId>
    <VendorDescription>Comfort Plumbing</VendorDescription>
  </AddIn>
</RevitAddIns>
"@
$tempManifest = "$manifest.$([Guid]::NewGuid().ToString('N')).tmp"
try {
    [System.IO.File]::WriteAllText($tempManifest, $manifestText)
    if (Test-Path -LiteralPath $manifest) {
        [System.IO.File]::Replace($tempManifest, $manifest, [NullString]::Value)
    } else {
        [System.IO.File]::Move($tempManifest, $manifest)
    }
} finally {
    if (Test-Path -LiteralPath $tempManifest) {
        Remove-Item -LiteralPath $tempManifest
    }
}

Write-Output "Installed Comfort Plumbing for the next Revit 2026 launch. Open COMFORT > Plumbing for GAS LENGTHS."
