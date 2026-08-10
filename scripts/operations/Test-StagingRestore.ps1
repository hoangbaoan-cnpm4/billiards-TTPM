[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BackupBundle
)

$ErrorActionPreference = 'Stop'
$rehearsalRoot = Join-Path ([System.IO.Path]::GetTempPath()) "billiards-restore-rehearsal-$([Guid]::NewGuid().ToString('N'))"
$databasePath = Join-Path $rehearsalRoot 'data\billiards.db'
$keysPath = Join-Path $rehearsalRoot 'keys'

New-Item -ItemType Directory -Path $rehearsalRoot | Out-Null
try {
    & (Join-Path $PSScriptRoot 'Restore-Backup.ps1') `
        -BackupBundle $BackupBundle `
        -DatabasePath $databasePath `
        -DataProtectionKeysPath $keysPath `
        -ConfirmApplicationStopped -Force

    & (Join-Path $PSScriptRoot 'Restore-Backup.ps1') -BackupBundle $BackupBundle `
        -DatabasePath $databasePath -DataProtectionKeysPath $keysPath -VerifyOnly

    if (-not (Test-Path -LiteralPath $databasePath -PathType Leaf)) { throw 'Restored database is missing.' }
    if (@(Get-ChildItem -LiteralPath $keysPath -File).Count -eq 0) { throw 'Restored key ring is empty.' }
    Write-Host "Staging restore rehearsal passed in disposable directory: $rehearsalRoot"
}
finally {
    if (Test-Path -LiteralPath $rehearsalRoot) { Remove-Item -LiteralPath $rehearsalRoot -Recurse -Force }
}
