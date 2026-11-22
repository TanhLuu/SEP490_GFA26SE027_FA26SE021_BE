[CmdletBinding()]
param(
    [string]$PostgresBin,
    [switch]$PostgresOnly
)
$ErrorActionPreference = 'Stop'
$verificationRoot = Split-Path -Parent $PSScriptRoot
$verificationSolution = Join-Path $verificationRoot 'BizConnect.B2BNetworking.sln'
$previousBin = $env:B2B_POSTGRES_BIN
try {
    if ($PostgresBin) {
        $resolvedBin = (Resolve-Path -LiteralPath $PostgresBin).Path
        $env:B2B_POSTGRES_BIN = $resolvedBin
    }
    if ($env:B2B_POSTGRES_TEST_ADMIN) {
        Write-Host 'Using an explicitly configured disposable localhost test server; credentials will not be printed.'
    } else {
        Write-Host 'Tests will discover local PostgreSQL binaries and create a temporary localhost cluster with random SCRAM credentials.'
    }
    Write-Host 'Only newly generated b2b_verification_<UUID> databases are eligible for fixture cleanup. No silent skip.'
    & dotnet restore $verificationSolution
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed.' }
    & dotnet build $verificationSolution --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    if ($PostgresOnly) {
        & dotnet test $verificationSolution --no-build --no-restore --filter 'Category=PostgresVerification'
    } else {
        & dotnet test $verificationSolution --no-build --no-restore
    }
    if ($LASTEXITCODE -ne 0) { throw 'Verification failed; PostgreSQL is NOT VERIFIED.' }
    & dotnet format $verificationSolution --verify-no-changes --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Format verification failed.' }
    $verificationInfrastructure = Join-Path $verificationRoot 'src/BizConnect.B2BNetworking.Infrastructure'
    & dotnet ef migrations has-pending-model-changes --no-build --project $verificationInfrastructure --startup-project $verificationInfrastructure
    if ($LASTEXITCODE -ne 0) { throw 'EF drift verification failed.' }
    Write-Host 'Verification passed. Sanitized environment and physical catalog artifacts are under .artifacts/postgres/.'
} finally {
    $env:B2B_POSTGRES_BIN = $previousBin
}

