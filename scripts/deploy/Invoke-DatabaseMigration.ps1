[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$MigrationBundle,

    [Parameter(Mandatory = $true)]
    [string]$ConnectionString
)

$ErrorActionPreference = 'Stop'
$bundlePath = [System.IO.Path]::GetFullPath($MigrationBundle)
if (-not (Test-Path -LiteralPath $bundlePath -PathType Leaf)) {
    throw "Migration bundle not found: $bundlePath"
}
if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    throw 'ConnectionString cannot be empty.'
}

Write-Host "Applying the versioned EF migration bundle: $bundlePath"
& $bundlePath --connection $ConnectionString
if ($LASTEXITCODE -ne 0) {
    throw "Migration bundle failed with exit code $LASTEXITCODE. The application must remain stopped."
}

Write-Host 'Database migration completed successfully.'
