[CmdletBinding()]
param(
    [string]$Python,
    [ValidateSet("All", "iam", "platform-tenant", "company-membership", "billing-payment", "community-event", "b2b-networking", "notification", "insights-audit", "gateway", "ai")][string]$Service = "All",
    [ValidateSet("Debug", "Release")][string]$Configuration = "Release",
    [string]$ResultsDirectory,
    [string]$Docker = "docker",
    [switch]$NoBuild
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
if (-not $ResultsDirectory) { $ResultsDirectory = Join-Path $root (".artifacts/tests/integration/" + (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + [Guid]::NewGuid().ToString("N")) }
$results = [IO.Path]::GetFullPath($ResultsDirectory)
New-Item -ItemType Directory -Force -Path $results | Out-Null
$runAi = $Service -in @("All", "ai")
$needsDatabase = $Service -ne "gateway"
if ($runAi) {
    if (-not $Python -or -not (Test-Path -LiteralPath $Python -PathType Leaf)) { throw "Provide a Python 3.12 interpreter with the AI service dependencies and pytest installed." }
    $Python = (Resolve-Path -LiteralPath $Python).Path
}
if ($needsDatabase) {
    & $Docker info --format '{{.ServerVersion}}' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Docker must be running." }
}
$run = [Guid]::NewGuid().ToString("N")
$name = "bizconnect-report5-it-" + $run
$password = [Guid]::NewGuid().ToString("N") # Disposable fixture password; never an application credential.
$container = $null
$previousAdmin = $env:BIZCONNECT_IT_ADMIN
$previousAiEnvironment = $env:AI_ENVIRONMENT
$outcomes = [Collections.Generic.List[object]]::new()
$failed = $false
Push-Location $root
try {
    if ($needsDatabase) {
        $created = & $Docker run -d --label bizconnect.purpose=report5-integration --label "bizconnect.run=$run" --name $name -e "POSTGRES_PASSWORD=$password" -p '127.0.0.1::5432' pgvector/pgvector:pg18
        if ($LASTEXITCODE -ne 0) { throw "Unable to start isolated PostgreSQL." }
        $container = ($created | Select-Object -Last 1).Trim()
        if ($container -notmatch '^[0-9a-f]{64}$') { throw "Unexpected container ID; refusing to continue." }
        $ready = $false
        for ($attempt = 0; $attempt -lt 60; $attempt++) {
            & $Docker exec $container pg_isready -U postgres *> $null
            if ($LASTEXITCODE -eq 0) { $ready = $true; break }
            Start-Sleep -Milliseconds 500
        }
        if (-not $ready) { throw "Isolated PostgreSQL did not become ready." }
        $binding = (& $Docker port $container 5432/tcp).Trim()
        if ($LASTEXITCODE -ne 0 -or $binding -notmatch '^127\.0\.0\.1:(\d+)$') { throw "Only a loopback-bound isolated database is allowed." }
        $port = [int]$Matches[1]
        $env:BIZCONNECT_IT_ADMIN = "Host=127.0.0.1;Port=$port;Database=postgres;Username=postgres;Password=$password;Application Name=report5-isolated"
    }
    $env:AI_ENVIRONMENT = "Test"
    $projectMap = [ordered]@{
        "iam" = "services/iam-service/tests/BizConnect.IAM.IntegrationTests"
        "platform-tenant" = "services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests"
        "company-membership" = "services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests"
        "billing-payment" = "services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests"
        "community-event" = "services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests"
        "b2b-networking" = "services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests"
        "notification" = "services/notification-service/tests/BizConnect.Notification.IntegrationTests"
        "insights-audit" = "services/insights-audit-service/tests/BizConnect.InsightsAudit.IntegrationTests"
        "gateway" = "gateway/tests/BizConnect.Gateway.IntegrationTests"
    }
    $projects = @()
    if ($Service -eq "All") { $projects = @($projectMap.Values) }
    elseif (-not $runAi) { $projects = @($projectMap[$Service]) }
    foreach ($project in $projects) {
        $label = Split-Path $project -Leaf
        $log = Join-Path $results "$label.log"
        $trxPath = Join-Path $results "$label.trx"
        if (Test-Path -LiteralPath $trxPath) { Remove-Item -LiteralPath $trxPath }
        $testArguments = @("test", $project, "--configuration", $Configuration, "--verbosity", "minimal", "--logger", "trx;LogFileName=$label.trx", "--results-directory", $results)
        if ($NoBuild) { $testArguments += @("--no-build", "--no-restore") }
        # Stream redirection avoids printing tokens, generated DB connection strings or unrelated application logs.
        $ErrorActionPreference = "Continue"
        try {
            & dotnet @testArguments *> $log
            $exitCode = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = "Stop" }
        $passed = 0; $errors = 0; $skipped = 0
        if (Test-Path -LiteralPath $trxPath) {
            [xml]$trx = Get-Content -LiteralPath $trxPath
            $counts = $trx.TestRun.ResultSummary.Counters
            $passed = [int]$counts.passed; $errors = [int]$counts.failed; $skipped = [int]$counts.notExecuted
        }
        if ($exitCode -ne 0 -or $errors -gt 0 -or ($passed + $errors + $skipped) -eq 0) { $failed = $true }
        $outcomes.Add([ordered]@{ suite=$label; exitCode=$exitCode; passed=$passed; failed=$errors; skipped=$skipped })
        Write-Output "$label : passed=$passed failed=$errors skipped=$skipped exit=$exitCode"
    }
    if ($runAi) {
        $junitPath = Join-Path $results "ai-integration.xml"
        if (Test-Path -LiteralPath $junitPath) { Remove-Item -LiteralPath $junitPath }
        Push-Location (Join-Path $root "services/ai-service")
        try {
            $ErrorActionPreference = "Continue"
            try {
                & $Python -m pytest tests/integration -q "--junitxml=$results/ai-integration.xml" *> (Join-Path $results "ai-integration.log")
                $exitCode = $LASTEXITCODE
            }
            finally { $ErrorActionPreference = "Stop" }
            $passed = 0; $errors = 0; $skipped = 0
            if (Test-Path -LiteralPath $junitPath) {
                [xml]$junit = Get-Content -LiteralPath $junitPath
                foreach ($suite in $junit.testsuites.testsuite) {
                    $suiteErrors = [int]$suite.failures + [int]$suite.errors
                    $errors += $suiteErrors
                    $skipped += [int]$suite.skipped
                    $passed += [int]$suite.tests - $suiteErrors - [int]$suite.skipped
                }
            }
            if ($exitCode -ne 0 -or $errors -gt 0 -or ($passed + $errors + $skipped) -eq 0) { $failed = $true }
            $outcomes.Add([ordered]@{ suite="AI.IntegrationTests"; exitCode=$exitCode; passed=$passed; failed=$errors; skipped=$skipped })
            Write-Output "AI.IntegrationTests : passed=$passed failed=$errors skipped=$skipped exit=$exitCode"
        }
        finally { Pop-Location }
    }
}
finally {
    $env:BIZCONNECT_IT_ADMIN = $previousAdmin
    $env:AI_ENVIRONMENT = $previousAiEnvironment
    Pop-Location
    try {
        if ($container) {
            $ownershipJson = & $Docker inspect --format '{{json .Config.Labels}}' $container
            if ($LASTEXITCODE -ne 0) { throw "Cannot verify container ownership; no removal was attempted." }
            $ownership = $ownershipJson | ConvertFrom-Json
            if ($ownership.'bizconnect.purpose' -ne 'report5-integration' -or $ownership.'bizconnect.run' -ne $run) {
                throw "Container labels mismatch; refusing to remove it."
            }
            & $Docker rm -f $container | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "Unable to clean isolated test container." }
        }
    }
    finally {
        ConvertTo-Json -InputObject @($outcomes.ToArray()) -Depth 6 | Set-Content -LiteralPath (Join-Path $results "summary.json") -Encoding UTF8
    }
}
if ($failed) { throw "Some integration checks failed. Inspect logs and summary.json in $results" }
Write-Output "Results: $results"
