[CmdletBinding()]
param(
    [ValidateSet('All','iam','platform-tenant','company-membership','b2b-networking','notification','insights-audit')]
    [string]$Service = 'All',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$seedRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$seedServices = [ordered]@{
    'iam'='IAM'; 'platform-tenant'='PlatformTenant'; 'company-membership'='CompanyMembership';
    'b2b-networking'='B2BNetworking'; 'notification'='Notification'; 'insights-audit'='InsightsAudit'
}
foreach ($seedName in $seedServices.Keys) {
    if ($Service -ne 'All' -and $Service -ne $seedName) { continue }
    $seedProject = Join-Path $seedRoot ('services/'+$seedName+'-service/src/BizConnect.'+$seedServices[$seedName]+'.API/BizConnect.'+$seedServices[$seedName]+'.API.csproj')
    $seedArguments = @('run','--project',$seedProject,'--configuration',$Configuration,'--launch-profile','https')
    if ($NoBuild) { $seedArguments += '--no-build' }
    Write-Output ('Seeding owned reference data: '+$seedName)
    Push-Location (Split-Path -Parent $seedProject)
    try {
        & dotnet @seedArguments -- system-seed
        if ($LASTEXITCODE -ne 0) { throw ('System seed failed for '+$seedName+'. Completed services are safe to replay.') }
    } finally { Pop-Location }
}
