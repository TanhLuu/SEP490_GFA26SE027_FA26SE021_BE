[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('IAM','PlatformTenant','CompanyMembership','CommunityEvent','B2BNetworking','BillingPayment','Notification','InsightsAudit','Gateway')]
    [string] $Service,
    [ValidateRange(1024, 65535)] [int] $GatewayHttpPort = 5001,
    [ValidateRange(1024, 65535)] [int] $GatewayHttpsPort = 5000
)
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$folders = @{
    IAM = 'iam'; PlatformTenant = 'platform-tenant'; CompanyMembership = 'company-membership'
    CommunityEvent = 'community-event'; B2BNetworking = 'b2b-networking'; BillingPayment = 'billing-payment'
    Notification = 'notification'; InsightsAudit = 'insights-audit'
}
if ($Service -eq 'Gateway') { $project = Join-Path $repoRoot 'gateway/src/BizConnect.Gateway/BizConnect.Gateway.csproj' }
else { $project = Join-Path $repoRoot "services/$($folders[$Service])-service/src/BizConnect.$Service.API/BizConnect.$Service.API.csproj" }
# The existing launch profile sets Development and the standard HTTPS + HTTP ports.
$redisConfigPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure/redis.environment.json'
$saved = @{}
try {
    $observabilityPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure/observability.environment.json'
    if (Test-Path -LiteralPath $observabilityPath) {
        $metricsSettings = Get-Content -LiteralPath $observabilityPath -Raw | ConvertFrom-Json
        foreach ($entry in $metricsSettings.PSObject.Properties) {
            if ($entry.Name.StartsWith('Observability__')) {
                $saved[$entry.Name] = [Environment]::GetEnvironmentVariable($entry.Name, 'Process')
                [Environment]::SetEnvironmentVariable($entry.Name, [string]$entry.Value, 'Process')
            }
        }
    }
    if (Test-Path -LiteralPath $redisConfigPath) {
        $redisSettings = Get-Content -LiteralPath $redisConfigPath -Raw | ConvertFrom-Json
        foreach ($entry in $redisSettings.PSObject.Properties) {
            if ($entry.Name.StartsWith('Redis__')) {
                $saved[$entry.Name] = [Environment]::GetEnvironmentVariable($entry.Name, 'Process')
                $value = [string]$entry.Value
                if ($entry.Name -eq 'Redis__Cache__Enabled' -and $Service -in @('IAM', 'Gateway', 'Notification')) { $value = 'false' }
                [Environment]::SetEnvironmentVariable($entry.Name, $value, 'Process')
            }
        }
    }
    if ($Service -eq 'Gateway') {
        & dotnet run --project $project --launch-profile https -- --urls "https://localhost:$GatewayHttpsPort;http://0.0.0.0:$GatewayHttpPort"
    } else {
        & dotnet run --project $project --launch-profile https
    }
    if ($LASTEXITCODE -ne 0) { throw "$Service exited with an error. Check its sanitized startup output." }
} finally {
    foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process') }
}
