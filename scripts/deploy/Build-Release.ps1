[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[0-9A-Za-z._-]+$')]
    [string]$Version,

    [string]$Runtime = 'win-x64'
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$releaseRoot = Join-Path $repositoryRoot "artifacts\release-$Version"
if (Test-Path -LiteralPath $releaseRoot) {
    throw "Release output already exists: $releaseRoot. Choose a new version or archive the existing artifact."
}

function Invoke-CheckedCommand {
    param([scriptblock]$Command, [string]$Description)
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Description failed with exit code $LASTEXITCODE." }
}

New-Item -ItemType Directory -Path (Join-Path $releaseRoot 'app') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $releaseRoot 'migration') -Force | Out-Null

Push-Location $repositoryRoot
try {
    Invoke-CheckedCommand { dotnet tool restore } 'Tool restore'
    Invoke-CheckedCommand { dotnet restore Billiards.slnx } '.NET restore'
    Invoke-CheckedCommand { npm ci --prefix src/Billiards.Web } 'npm ci'
    Invoke-CheckedCommand { npm run build --prefix src/Billiards.Web } 'Frontend build'
    Invoke-CheckedCommand { dotnet build Billiards.slnx -c Release --no-restore } 'Release build'
    Invoke-CheckedCommand { dotnet test Billiards.slnx -c Release --no-build --no-restore } 'Release tests'
    Invoke-CheckedCommand {
        dotnet tool run dotnet-ef migrations has-pending-model-changes `
            --project src/Billiards.Web/Billiards.Web.csproj `
            --startup-project src/Billiards.Web/Billiards.Web.csproj `
            --configuration Release --no-build
    } 'Migration model verification'
    Invoke-CheckedCommand {
        dotnet publish src/Billiards.Web/Billiards.Web.csproj -c Release -r $Runtime `
            --self-contained false -o (Join-Path $releaseRoot 'app')
    } 'Application publish'
    Invoke-CheckedCommand {
        dotnet tool run dotnet-ef migrations bundle `
            --project src/Billiards.Web/Billiards.Web.csproj `
            --startup-project src/Billiards.Web/Billiards.Web.csproj `
            --configuration Release --runtime $Runtime --self-contained `
            --output (Join-Path $releaseRoot 'migration\efbundle.exe') --force
    } 'Migration bundle build'

    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'scripts\operations\Restore-Backup.ps1') -Destination $releaseRoot
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'scripts\deploy\Invoke-DatabaseMigration.ps1') -Destination $releaseRoot
    Write-Host "Release artifact created: $releaseRoot"
}
finally {
    Pop-Location
}
