param(
    [ValidateSet("0", "1", "2", "3")]
    [string]$TestNumber = "0",
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,100}$')]
    [string]$TestId,
    [switch]$Verify
)
$ErrorActionPreference = "Stop"
Write-Host "BizConnect - k6 verified workloads"
Write-Host "1. Gateway health | 2. Public articles"
Write-Host "3. Public read load, up to 1000 VUs (optional INCLUDE_B2B=1)"
if ($TestNumber -eq "0") { $TestNumber = Read-Host "Select 1, 2 or 3" }
$files = @{ "1"="01-smoke-test.js"; "2"="02-community-feed-cache.js"; "3"="03-extreme-stress-1000-vus.js" }
if (-not $files.ContainsKey($TestNumber)) { throw "Invalid selection. No test started." }
$k6 = Get-Command k6 -ErrorAction SilentlyContinue
$k6Cmd = if ($k6) { $k6.Source } elseif (Test-Path "C:\Program Files\k6\k6.exe") { "C:\Program Files\k6\k6.exe" } else { throw "Install k6 first." }
$assignedTestId = if ($TestId) { $TestId } else { "test-$TestNumber-$(Get-Date -Format 'yyyyMMdd-HHmmss')-$([guid]::NewGuid().ToString('N').Substring(0,6))" }
$results = Join-Path $PSScriptRoot "results"
New-Item -ItemType Directory -Path $results -Force | Out-Null
$summaryPath = Join-Path $results "$assignedTestId.summary.json"
if (Test-Path -LiteralPath $summaryPath) { throw "TestId already has a result. Choose a new TestId to preserve evidence." }
$endpoint = if ($env:PROMETHEUS_RW) { $env:PROMETHEUS_RW } else { "http://localhost:9090/api/v1/write" }
try { Invoke-RestMethod -Uri (($endpoint -replace '/api/v1/write$', '') + '/-/ready') -TimeoutSec 5 | Out-Null } catch { throw "Prometheus is not ready at $endpoint. No load started." }
$names = @("TESTID","TEST_PROFILE","SUMMARY_PATH","LOADTEST_SCOPE","K6_PROMETHEUS_RW_TREND_STATS","K6_PROMETHEUS_RW_SERVER_URL","K6_PROMETHEUS_RW_STALE_MARKERS")
$saved = @{}
foreach ($name in $names) { $saved[$name] = [Environment]::GetEnvironmentVariable($name, "Process") }
$exitCode = 1
try {
    $env:TESTID = $assignedTestId
    $env:TEST_PROFILE = if ($Verify) { "verify" } else { "load" }
    $env:SUMMARY_PATH = $summaryPath
    $env:LOADTEST_SCOPE = $files[$TestNumber]
    $env:K6_PROMETHEUS_RW_TREND_STATS = "p(90),p(95),p(99),avg,min,med,max"
    $env:K6_PROMETHEUS_RW_SERVER_URL = $endpoint
    $env:K6_PROMETHEUS_RW_STALE_MARKERS = "true"
    Write-Host "Test ID: $assignedTestId | Profile: $env:TEST_PROFILE"
    & $k6Cmd run --insecure-skip-tls-verify --tag "testid=$assignedTestId" -o experimental-prometheus-rw (Join-Path $PSScriptRoot $files[$TestNumber])
    $exitCode = $LASTEXITCODE
    if ($exitCode -eq 0) {
        if (-not (Test-Path -LiteralPath $summaryPath)) { throw "k6 did not save a summary." }
        $report = Get-Content -LiteralPath $summaryPath -Raw | ConvertFrom-Json
        if ($report.assessment.status -ne "PASSED_CONFIGURED_CHECKS") { throw "Summary has no passing workload. Review $summaryPath" }
        Write-Host "Passed configured checks. Summary: $summaryPath" -ForegroundColor Green
    } else { Write-Host "Test failed or aborted (k6 exit $exitCode). Review summary; do not report success." -ForegroundColor Red }
    Write-Host "Grafana: http://localhost:3000/d/bizconnect-k6-performance?var-testid=$assignedTestId"
} finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $saved[$name], "Process") }
}
exit $exitCode
