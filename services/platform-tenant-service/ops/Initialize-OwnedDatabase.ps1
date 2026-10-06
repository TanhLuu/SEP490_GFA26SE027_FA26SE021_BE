param(
    [Parameter(Mandatory=$true)][ValidateNotNullOrEmpty()][string]$EnvironmentName,
    [ValidatePattern('^[A-Za-z_][A-Za-z0-9_]*$')][string]$ConnectionEnvironmentVariable = 'PLATFORM_TENANT_DATABASE_CONNECTION',
    [string]$PsqlPath = 'psql',
    [string]$EfToolPath = 'dotnet-ef'
)
$ErrorActionPreference = 'Stop'
$connection = [Environment]::GetEnvironmentVariable($ConnectionEnvironmentVariable)
if ([string]::IsNullOrWhiteSpace($connection)) { throw 'Selected owned database connection is required from the environment.' }
$parts = New-Object System.Data.Common.DbConnectionStringBuilder
$parts.set_ConnectionString($connection)
foreach ($name in @('Host','Database','Username','Password')) {
    if (!$parts.ContainsKey($name) -or [string]::IsNullOrWhiteSpace([string]$parts[$name])) { throw 'Host, Database, Username and Password must be explicit.' }
}
$role = [string]$parts['Username']
if ($role -eq 'postgres') { throw 'A normal service-owner role is required.' }
$old = @{}
foreach ($name in @('PGHOST','PGPORT','PGDATABASE','PGUSER','PGPASSWORD','ConnectionStrings__DefaultConnection')) { $old[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    $env:PGHOST=[string]$parts['Host']; $env:PGDATABASE=[string]$parts['Database']; $env:PGUSER=$role; $env:PGPASSWORD=[string]$parts['Password']
    $env:PGPORT=if($parts.ContainsKey('Port')){[string]$parts['Port']}else{'5432'}
    $normal = & $PsqlPath -X -At -v ON_ERROR_STOP=1 -c "SELECT NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole AND NOT rolbypassrls FROM pg_roles WHERE rolname=current_user;"
    if ($LASTEXITCODE -ne 0 -or $normal -ne 't') { throw 'Database preflight requires a normal role with no cluster administration privileges.' }
    Write-Output ('Initialize selected owned Platform database. Environment: '+$EnvironmentName+'; database: '+$env:PGDATABASE+'; role: '+$role)
    $env:ConnectionStrings__DefaultConnection=$connection
    $service = Split-Path $PSScriptRoot -Parent
    $project = Join-Path $service 'src/BizConnect.PlatformTenant.Infrastructure/BizConnect.PlatformTenant.Infrastructure.csproj'
    & $EfToolPath database update --no-build --project $project --startup-project $project
    if ($LASTEXITCODE -ne 0) { throw 'Migration failed; do not start domain traffic.' }
    & $EfToolPath migrations has-pending-model-changes --no-build --project $project --startup-project $project
    if ($LASTEXITCODE -ne 0) { throw 'EF model drift detected.' }
} finally {
    foreach ($name in $old.Keys) { [Environment]::SetEnvironmentVariable($name,$old[$name]) }
    $connection=$null; $parts.Clear()
}
