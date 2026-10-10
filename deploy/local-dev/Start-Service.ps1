[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('IAM','PlatformTenant','CompanyMembership','CommunityEvent','B2BNetworking','BillingPayment','Notification','InsightsAudit','Gateway')]
    [string] $Service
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
& dotnet run --project $project --launch-profile https
if ($LASTEXITCODE -ne 0) { throw "$Service exited with an error. Check its sanitized startup output." }
