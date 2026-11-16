[CmdletBinding()]
param(
    [ValidateSet("All", "Unit", "Integration")][string]$Suite = "All",
    [ValidateSet("Debug", "Release")][string]$Configuration = "Release",
    [string]$Python,
    [string]$Docker = "docker",
    [string]$ResultsDirectory
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if (-not $Python) {
    $Python = Join-Path $root "services/ai-service/.venv/Scripts/python.exe"
    if (-not (Test-Path -LiteralPath $Python -PathType Leaf)) { $Python = Join-Path $root "services/ai-service/.venv/bin/python" }
}
if (-not (Test-Path -LiteralPath $Python -PathType Leaf)) { throw "Provide -Python with a Python 3.12 interpreter containing AI dependencies, pytest and pytest-asyncio." }
$Python = (Resolve-Path -LiteralPath $Python).Path
if (-not $ResultsDirectory) { $ResultsDirectory = Join-Path $root (".artifacts/tests/" + (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + [Guid]::NewGuid().ToString("N")) }
$results = [IO.Path]::GetFullPath($ResultsDirectory)
New-Item -ItemType Directory -Force -Path $results | Out-Null

function Invoke-UnitTests {
    $directory = Join-Path $results "unit"
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
    $outcomes = [Collections.Generic.List[object]]::new()
    $failed = $false
    $projects = @(
        "services/iam-service/tests/BizConnect.IAM.UnitTests",
        "services/platform-tenant-service/tests/BizConnect.PlatformTenant.UnitTests",
        "services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests",
        "services/billing-payment-service/tests/BizConnect.BillingPayment.UnitTests",
        "services/community-event-service/tests/BizConnect.CommunityEvent.UnitTests",
        "services/b2b-networking-service/tests/BizConnect.B2BNetworking.UnitTests",
        "services/notification-service/tests/BizConnect.Notification.UnitTests",
        "services/insights-audit-service/tests/BizConnect.InsightsAudit.UnitTests"
    )
    foreach ($project in $projects) {
        $label = Split-Path $project -Leaf
        $ErrorActionPreference = "Continue"
        try {
            & dotnet test $project --configuration $Configuration --verbosity minimal --logger "trx;LogFileName=$label.trx" --results-directory $directory *> (Join-Path $directory "$label.log")
            $code = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = "Stop" }
        $passed = 0; $errors = 0; $skipped = 0
        $trxPath = Join-Path $directory "$label.trx"
        if (Test-Path -LiteralPath $trxPath) {
            [xml]$trx = Get-Content -LiteralPath $trxPath
            $counts = $trx.TestRun.ResultSummary.Counters
            $passed = [int]$counts.passed; $errors = [int]$counts.failed; $skipped = [int]$counts.notExecuted
        }
        if ($code -ne 0 -or ($passed + $errors + $skipped) -eq 0) { $failed = $true }
        $outcomes.Add([ordered]@{ suite=$label; exitCode=$code; passed=$passed; failed=$errors; skipped=$skipped })
        Write-Output "$label : passed=$passed failed=$errors skipped=$skipped exit=$code"
    }
    Push-Location (Join-Path $root "services/ai-service")
    try {
        $ErrorActionPreference = "Continue"
        try {
            & $Python -m pytest tests/test_report5_units.py tests/test_engagement_classification.py tests/test_matching_product_categories.py -q "--junitxml=$directory/ai-unit.xml" *> (Join-Path $directory "ai-unit.log")
            $code = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = "Stop" }
        $passed = 0; $errors = 0; $skipped = 0
        if (Test-Path -LiteralPath (Join-Path $directory "ai-unit.xml")) {
            [xml]$junit = Get-Content -LiteralPath (Join-Path $directory "ai-unit.xml")
            $counts = $junit.testsuites.testsuite
            $errors = [int]$counts.failures + [int]$counts.errors; $skipped = [int]$counts.skipped
            $passed = [int]$counts.tests - $errors - $skipped
        }
        if ($code -ne 0 -or ($passed + $errors + $skipped) -eq 0) { $failed = $true }
        $outcomes.Add([ordered]@{ suite="AI.UnitTests"; exitCode=$code; passed=$passed; failed=$errors; skipped=$skipped })
        Write-Output "AI.UnitTests : passed=$passed failed=$errors skipped=$skipped exit=$code"
    }
    finally { Pop-Location }
    $outcomes | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $directory "summary.json") -Encoding UTF8
    if ($failed) { throw "Unit checks failed. Inspect $directory. Integration was not started." }
}

Push-Location $root
try {
    if ($Suite -in @("All", "Unit")) { Invoke-UnitTests }
    if ($Suite -in @("All", "Integration")) {
        & (Join-Path $PSScriptRoot "integration/run-integration.ps1") -Python $Python -Docker $Docker -Configuration $Configuration -ResultsDirectory (Join-Path $results "integration")
    }
    Write-Output "Completed $Suite tests. Results: $results"
}
finally { Pop-Location }
