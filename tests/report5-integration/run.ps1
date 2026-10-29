[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Python,
    [ValidateSet("Debug", "Release")][string]$Configuration = "Release",
    [string]$ResultsDirectory,
    [string]$Docker = "docker"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
if (-not $ResultsDirectory) { $ResultsDirectory = Join-Path $root ("outputs/report5-integration-" + (Get-Date -Format "yyyyMMdd-HHmmss")) }
$results = [IO.Path]::GetFullPath($ResultsDirectory)
New-Item -ItemType Directory -Force -Path $results | Out-Null
if (-not (Test-Path -LiteralPath $Python -PathType Leaf)) { throw "Provide a Python 3.12 interpreter with the AI service dependencies and pytest installed." }
& $Docker info --format '{{.ServerVersion}}' | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Docker Desktop must be running." }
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
    $env:AI_ENVIRONMENT = "Test"
    $projects = @(
        "services/iam-service/tests/BizConnect.IAM.IntegrationTests",
        "services/platform-tenant-service/tests/BizConnect.PlatformTenant.IntegrationTests",
        "services/company-membership-service/tests/BizConnect.CompanyMembership.IntegrationTests",
        "services/billing-payment-service/tests/BizConnect.BillingPayment.IntegrationTests",
        "services/community-event-service/tests/BizConnect.CommunityEvent.IntegrationTests",
        "services/b2b-networking-service/tests/BizConnect.B2BNetworking.IntegrationTests",
        "services/notification-service/tests/BizConnect.Notification.IntegrationTests",
        "services/insights-audit-service/tests/BizConnect.InsightsAudit.IntegrationTests",
        "gateway/tests/BizConnect.Gateway.IntegrationTests"
    )
    foreach ($project in $projects) {
        $label = Split-Path $project -Leaf
        $log = Join-Path $results "$label.log"
        # Stream redirection avoids printing tokens, generated DB connection strings or unrelated application logs.
        $ErrorActionPreference = "Continue"
        try {
            & dotnet test $project --configuration $Configuration --verbosity minimal --logger "trx;LogFileName=$label.trx" --results-directory $results *> $log
            $exitCode = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = "Stop" }
        $passed = 0; $errors = 0; $skipped = 0
        if (Test-Path -LiteralPath (Join-Path $results "$label.trx")) {
            [xml]$trx = Get-Content -LiteralPath (Join-Path $results "$label.trx")
            $counts = $trx.TestRun.ResultSummary.Counters
            $passed = [int]$counts.passed; $errors = [int]$counts.failed; $skipped = [int]$counts.notExecuted
        }
        if ($exitCode -ne 0) { $failed = $true }
        $outcomes.Add([ordered]@{ suite=$label; exitCode=$exitCode; passed=$passed; failed=$errors; skipped=$skipped })
        Write-Output "$label : passed=$passed failed=$errors skipped=$skipped exit=$exitCode"
    }
    Push-Location (Join-Path $root "services/ai-service")
    try {
        $ErrorActionPreference = "Continue"
        try {
            & $Python -m pytest tests/integration -q "--junitxml=$results/ai-integration.xml" *> (Join-Path $results "ai-integration.log")
            $exitCode = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = "Stop" }
        [xml]$junit = Get-Content -LiteralPath (Join-Path $results "ai-integration.xml")
        $suite = $junit.testsuites.testsuite
        $errors = [int]$suite.failures + [int]$suite.errors
        $skipped = [int]$suite.skipped
        $passed = [int]$suite.tests - $errors - $skipped
        if ($exitCode -ne 0) { $failed = $true }
        $outcomes.Add([ordered]@{ suite="AI.IntegrationTests"; exitCode=$exitCode; passed=$passed; failed=$errors; skipped=$skipped })
        Write-Output "AI.IntegrationTests : passed=$passed failed=$errors skipped=$skipped exit=$exitCode"
    }
    finally { Pop-Location }
}
finally {
    $env:BIZCONNECT_IT_ADMIN = $previousAdmin
    $env:AI_ENVIRONMENT = $previousAiEnvironment
    Pop-Location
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
    $outcomes | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $results "summary.json") -Encoding UTF8
}
if ($failed) { throw "Some integration checks failed. Inspect logs and summary.json in $results" }
Write-Output "Results: $results"
