# Runs the integration tests of sign-in (Auth) and the six main flows (MF01-MF06). Needs Docker and the .NET 8 SDK.
# Examples:  tests/flows/run.ps1            every flow
#            tests/flows/run.ps1 -Flow MF04 one flow
[CmdletBinding()]
param([ValidateSet("Auth", "MF01", "MF02", "MF03", "MF04", "MF05", "MF06")][string[]]$Flow = @("Auth", "MF01", "MF02", "MF03", "MF04", "MF05", "MF06"))
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path

# Which services hold tests of each flow. The label itself is on the tests: [Trait("Flow", "...")], or a pytest marker for AI.
$projects = @{
    iam = "IAM"; "platform-tenant" = "PlatformTenant"; "company-membership" = "CompanyMembership"; "billing-payment" = "BillingPayment"
    "community-event" = "CommunityEvent"; "b2b-networking" = "B2BNetworking"; notification = "Notification"; "insights-audit" = "InsightsAudit"
}
$flows = [ordered]@{
    Auth = @("iam")
    MF01 = @("iam", "platform-tenant", "billing-payment", "company-membership")
    MF02 = @("platform-tenant", "company-membership", "billing-payment", "notification")
    MF03 = @("company-membership", "b2b-networking")
    MF04 = @("community-event")
    MF05 = @("ai")
    MF06 = @("community-event", "company-membership", "insights-audit", "ai")
}
$selected = @($flows.Keys | Where-Object { $_ -in $Flow })

function Get-Project([string]$Service) {
    $name = "BizConnect.$($projects[$Service]).IntegrationTests"
    Join-Path $root "services/$Service-service/tests/$name/$name.csproj"
}

foreach ($service in @($selected | ForEach-Object { $flows[$_] } | Where-Object { $_ -ne "ai" } | Select-Object -Unique)) {
    Write-Host "Building $service..."
    $output = dotnet build (Get-Project $service) -c Release -v q --nologo
    if ($LASTEXITCODE -ne 0) { $output; throw "Build failed: $service" }
}

$rows = foreach ($name in $selected) {
    foreach ($service in $flows[$name]) {
        Write-Host "Running $name in $service..."
        if ($service -eq "ai") {
            $folder = Join-Path $root "services/ai-service"
            $python = @("$folder/.venv/Scripts/python.exe", "$folder/.venv/bin/python") | Where-Object { Test-Path $_ } | Select-Object -First 1
            Push-Location $folder
            try { $output = & $python -m pytest tests/integration -m $name.ToLowerInvariant() -q -p no:cacheprovider } finally { Pop-Location }
            $code = $LASTEXITCODE
            $line = @($output | Where-Object { $_ -match "\d+ (passed|failed|error)" })[-1]
            $passed = if ($line -match "(\d+) passed") { [int]$Matches[1] } else { 0 }
            $failed = 0; foreach ($match in [regex]::Matches("$line", "(\d+) (failed|error)")) { $failed += [int]$match.Groups[1].Value }
        }
        else {
            $output = dotnet test (Get-Project $service) -c Release --no-build --nologo --filter "Flow=$name"
            $code = $LASTEXITCODE
            $line = "$($output | Where-Object { $_ -match 'Failed:\s+\d+, Passed:\s+\d+' } | Select-Object -Last 1)"
            $passed = if ($line -match "Passed:\s+(\d+)") { [int]$Matches[1] } else { 0 }
            $failed = if ($line -match "Failed:\s+(\d+)") { [int]$Matches[1] } else { 0 }
        }
        # A run that found no test, or stopped before reporting, is a failure and never a silent pass.
        $ok = $code -eq 0 -and $passed -gt 0
        if (-not $ok) { $output | Write-Host }
        [pscustomobject]@{ Flow = $name; Service = $service; Passed = $passed; Failed = $failed; Result = if ($ok) { "OK" } else { "FAILED" } }
    }
}

$rows | Format-Table -AutoSize | Out-String | Write-Host
Write-Host ("Total: {0} passed, {1} failed" -f ($rows | Measure-Object Passed -Sum).Sum, ($rows | Measure-Object Failed -Sum).Sum)
if ($rows.Result -contains "FAILED") { exit 1 }
