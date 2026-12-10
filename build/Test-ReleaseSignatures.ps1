<#
.SYNOPSIS
  Verifies the Authenticode signatures of a release output folder.

.DESCRIPTION
  Checks what actually ships: the setup, every EXE below lib/app in the full Velopack package and every EXE
  in the portable zip, plus the own browser adapter IntranetMcp.Browser.dll. Each must have status 'Valid'; the own
  binaries (IntranetMcp*.exe, IntranetMcp.Browser.dll) must also be signed by the release certificate (thumbprint).
  All own binaries must be present in each archive.
  Throws and names the file on the first failure. Called by Build-Release.ps1 after packaging and by the
  signing test workflow against a deliberately tampered copy.

.PARAMETER OutputDir
  Release output folder (contains IntranetMcp-win-Setup.exe, *-full.nupkg, IntranetMcp-*-portable.zip).
.PARAMETER Thumbprint
  Thumbprint of the release certificate.
.PARAMETER WorkDir
  Scratch folder for extracting the archives. Default: a new folder under the temp directory.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OutputDir,
    [Parameter(Mandatory)] [ValidatePattern('^[0-9A-Fa-f]{40}$')] [string] $Thumbprint,
    [string] $WorkDir
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$OwnFiles = @('IntranetMcpManager.exe', 'IntranetMcp.exe', 'IntranetMcp.Browser.dll')
$SetupName = 'IntranetMcp-win-Setup.exe'
$Thumbprint = $Thumbprint.ToUpperInvariant()
if (-not $WorkDir) { $WorkDir = Join-Path ([IO.Path]::GetTempPath()) "intranetmcp-verify-$([guid]::NewGuid().ToString('N'))" }

function Assert-Signature([IO.FileInfo] $File, [bool] $Own, [string] $Origin) {
    $sig = Get-AuthenticodeSignature $File.FullName
    if ($sig.Status -ne 'Valid') {
        throw "Signature check failed for $($File.Name) in $Origin ($($sig.Status))."
    }
    if ($Own -and $sig.SignerCertificate.Thumbprint -ne $Thumbprint) {
        throw "$($File.Name) in $Origin is signed by $($sig.SignerCertificate.Subject), not by the release certificate."
    }
}

$setup = Join-Path $OutputDir $SetupName
if (-not (Test-Path $setup)) { throw "$SetupName missing in $OutputDir." }
$nupkg = Get-ChildItem $OutputDir -Filter '*-full.nupkg' | Select-Object -First 1
if (-not $nupkg) { throw "Full package (*-full.nupkg) missing in $OutputDir." }
$portable = Get-ChildItem $OutputDir -Filter 'IntranetMcp-*-portable.zip' | Select-Object -First 1
if (-not $portable) { throw "Portable zip (IntranetMcp-*-portable.zip) missing in $OutputDir." }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$checked = 0
try {
    Assert-Signature (Get-Item $setup) $true 'output folder'
    $checked++

    $sources = @(
        @{ Origin = $nupkg.Name; Archive = $nupkg.FullName; Folder = 'lib/app' },
        @{ Origin = $portable.Name; Archive = $portable.FullName; Folder = '.' }
    )
    $i = 0
    foreach ($source in $sources) {
        $extract = Join-Path $WorkDir "verify-$i"
        $i++
        Remove-Item $extract -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory -Force $extract | Out-Null
        [System.IO.Compression.ZipFile]::ExtractToDirectory($source.Archive, $extract)
        $folder = Join-Path $extract $source.Folder
        if (-not (Test-Path $folder)) { throw "$($source.Folder) missing in $($source.Origin)." }
        $exes = @(Get-ChildItem $folder -Recurse -Filter '*.exe') + @(Get-ChildItem $folder -Recurse -Filter 'IntranetMcp.Browser.dll')
        foreach ($required in $OwnFiles) {
            if (-not ($exes | Where-Object Name -eq $required)) { throw "$required missing in $($source.Origin)." }
        }
        foreach ($file in $exes) {
            $own = $file.Name -in $OwnFiles
            Assert-Signature $file $own $source.Origin
            $checked++
        }
    }
}
finally {
    Remove-Item $WorkDir -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "Signatures verified: $checked files (setup, $($nupkg.Name), $($portable.Name))."
