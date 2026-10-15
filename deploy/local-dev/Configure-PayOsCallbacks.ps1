[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$WebBaseUrl,
    [Parameter(Mandatory = $true)][string]$GatewayBaseUrl
)

$ErrorActionPreference = 'Stop'
function Get-PublicHttpsBase([string]$value, [string]$label) {
    $address = $null
    if (-not [Uri]::TryCreate($value, [UriKind]::Absolute, [ref]$address) -or
        $address.Scheme -ne 'https' -or $address.IsLoopback -or
        $address.UserInfo -or $address.Query -or $address.Fragment -or
        $address.AbsolutePath -ne '/' -or $address.Host.EndsWith('.invalid')) {
        throw "$label must be a real public HTTPS base URL without a path, query or credentials."
    }
    return $address
}

# Operator-supplied domains only. Never invent a webhook or publish a local service automatically.
$webBase = Get-PublicHttpsBase $WebBaseUrl 'WebBaseUrl'
$gatewayBase = Get-PublicHttpsBase $GatewayBaseUrl 'GatewayBaseUrl'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$billingApiProject = Join-Path $repoRoot 'services/billing-payment-service/src/BizConnect.BillingPayment.API/BizConnect.BillingPayment.API.csproj'
$settings = @{
    'PayOS:ReturnUrl' = [Uri]::new($webBase, 'payment/return').AbsoluteUri
    'PayOS:CancelUrl' = [Uri]::new($webBase, 'payment/cancel').AbsoluteUri
    'PayOS:WebhookUrl' = [Uri]::new($gatewayBase, 'billing-payment/api/billing/payos/webhook').AbsoluteUri
}
$settings | ConvertTo-Json -Compress | dotnet user-secrets set --project $billingApiProject
if ($LASTEXITCODE -ne 0) { throw 'Could not save PayOS callback configuration.' }
Write-Host 'PayOS return/cancel/webhook URLs saved in Billing Development user-secrets. Restart Billing.'
Write-Host ('Webhook URL: ' + $settings['PayOS:WebhookUrl'])
Write-Host 'Billing registers it with PayOS automatically when a merchant is saved or its connection is tested.'
Write-Host 'Merchant keys were preserved. No payment was created.'
