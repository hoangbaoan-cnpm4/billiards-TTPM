[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackupBundle,

    [Parameter(Mandatory = $true)]
    [string]$DatabasePath,

    [Parameter(Mandatory = $true)]
    [string]$DataProtectionKeysPath,

    [switch]$ConfirmApplicationStopped,
    [switch]$VerifyOnly,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $ConfirmApplicationStopped -and -not $VerifyOnly) {
    throw 'Stop the application/IIS pool first, then pass -ConfirmApplicationStopped.'
}

$bundleRoot = (Resolve-Path -LiteralPath $BackupBundle).Path
$manifestPath = Join-Path $bundleRoot 'manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    throw "Backup manifest not found: $manifestPath"
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.FormatVersion -ne 1) {
    throw "Unsupported backup format version: $($manifest.FormatVersion)"
}

function Resolve-VerifiedBundleFile {
    param([object]$FileManifest)
    $relativePath = [string]$FileManifest.RelativePath
    if ([System.IO.Path]::IsPathRooted($relativePath) -or $relativePath.Contains('..')) {
        throw "Unsafe path in backup manifest: $relativePath"
    }
    $filePath = [System.IO.Path]::GetFullPath((Join-Path $bundleRoot $relativePath))
    if (-not $filePath.StartsWith($bundleRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Backup file escapes bundle root: $relativePath"
    }
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "Backup file is missing: $filePath"
    }
    $fileInfo = Get-Item -LiteralPath $filePath
    if ($fileInfo.Length -ne [long]$FileManifest.Length) {
        throw "Backup file size mismatch: $relativePath"
    }
    $actualHash = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne ([string]$FileManifest.Sha256).ToLowerInvariant()) {
        throw "Backup checksum mismatch: $relativePath"
    }
    return $filePath
}

$sourceDatabase = Resolve-VerifiedBundleFile $manifest.Database
$sourceKeyFiles = @($manifest.DataProtectionKeys | ForEach-Object {
    [PSCustomObject]@{ Manifest = $_; Source = Resolve-VerifiedBundleFile $_ }
})
if ($sourceKeyFiles.Count -eq 0) {
    throw 'Backup has no Data Protection keys.'
}

Write-Host "Backup verified: $bundleRoot"
if ($VerifyOnly) { return }

$targetDatabase = [System.IO.Path]::GetFullPath($DatabasePath)
$targetKeys = [System.IO.Path]::GetFullPath($DataProtectionKeysPath)
$targetDatabaseParent = Split-Path -Parent $targetDatabase
$targetKeysParent = Split-Path -Parent $targetKeys
if ([string]::IsNullOrWhiteSpace($targetDatabaseParent) -or [string]::IsNullOrWhiteSpace($targetKeysParent)) {
    throw 'Restore targets must not be filesystem roots.'
}
if (-not $Force) {
    $confirmation = Read-Host "Type RESTORE to replace database and key ring at the target paths"
    if ($confirmation -cne 'RESTORE') { throw 'Restore cancelled.' }
}

New-Item -ItemType Directory -Path $targetDatabaseParent -Force | Out-Null
New-Item -ItemType Directory -Path $targetKeysParent -Force | Out-Null
$restoreId = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss-fff')
$stagedDatabase = Join-Path $targetDatabaseParent ".restore-database-$restoreId.tmp"
$stagedKeys = Join-Path $targetKeysParent ".restore-keys-$restoreId.tmp"
$databaseArchive = "$targetDatabase.pre-restore-$restoreId"
$keysArchive = "$targetKeys.pre-restore-$restoreId"
$databaseArchived = $false
$keysArchived = $false
$databaseInstalled = $false
$keysInstalled = $false
$sidecarArchives = @()

try {
    Copy-Item -LiteralPath $sourceDatabase -Destination $stagedDatabase
    New-Item -ItemType Directory -Path $stagedKeys | Out-Null
    foreach ($keyFile in $sourceKeyFiles) {
        $keyName = Split-Path -Leaf ([string]$keyFile.Manifest.RelativePath)
        Copy-Item -LiteralPath $keyFile.Source -Destination (Join-Path $stagedKeys $keyName)
    }

    foreach ($sidecar in @("$targetDatabase-wal", "$targetDatabase-shm", "$targetDatabase-journal")) {
        if (Test-Path -LiteralPath $sidecar) {
            $sidecarArchive = "$sidecar.pre-restore-$restoreId"
            Move-Item -LiteralPath $sidecar -Destination $sidecarArchive
            $sidecarArchives += [PSCustomObject]@{ Original = $sidecar; Archive = $sidecarArchive }
        }
    }
    if (Test-Path -LiteralPath $targetDatabase) {
        Move-Item -LiteralPath $targetDatabase -Destination $databaseArchive
        $databaseArchived = $true
    }
    if (Test-Path -LiteralPath $targetKeys) {
        Move-Item -LiteralPath $targetKeys -Destination $keysArchive
        $keysArchived = $true
    }
    Move-Item -LiteralPath $stagedKeys -Destination $targetKeys
    $keysInstalled = $true
    Move-Item -LiteralPath $stagedDatabase -Destination $targetDatabase
    $databaseInstalled = $true

    Write-Host 'Restore completed. Previous data was preserved beside the target with a pre-restore timestamp.'
}
catch {
    if ($databaseInstalled -and (Test-Path -LiteralPath $targetDatabase)) {
        Move-Item -LiteralPath $targetDatabase -Destination "$targetDatabase.failed-restore-$restoreId"
    }
    if ($keysInstalled -and (Test-Path -LiteralPath $targetKeys)) {
        Move-Item -LiteralPath $targetKeys -Destination "$targetKeys.failed-restore-$restoreId"
    }
    if ($databaseArchived -and (Test-Path -LiteralPath $databaseArchive)) {
        Move-Item -LiteralPath $databaseArchive -Destination $targetDatabase
    }
    if ($keysArchived -and (Test-Path -LiteralPath $keysArchive)) {
        Move-Item -LiteralPath $keysArchive -Destination $targetKeys
    }
    foreach ($sidecarArchive in $sidecarArchives) {
        if ((Test-Path -LiteralPath $sidecarArchive.Archive) -and
            -not (Test-Path -LiteralPath $sidecarArchive.Original)) {
            Move-Item -LiteralPath $sidecarArchive.Archive -Destination $sidecarArchive.Original
        }
    }
    throw
}
finally {
    if (Test-Path -LiteralPath $stagedDatabase) { Remove-Item -LiteralPath $stagedDatabase -Force }
    if (Test-Path -LiteralPath $stagedKeys) { Remove-Item -LiteralPath $stagedKeys -Recurse -Force }
}
