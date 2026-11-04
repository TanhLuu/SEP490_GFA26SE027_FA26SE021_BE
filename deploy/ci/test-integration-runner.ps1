# Exercises orchestration only, with fake commands. No Docker daemon or application DB is used.
[CmdletBinding()]
param()
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
$runner = Join-Path $root "tests/report5-integration/run.ps1"
$temporary = Join-Path $root (".artifacts/ci-runner-tests/" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $temporary | Out-Null
$fakePython = Join-Path $temporary "python.ps1"
@'
$global:CiRunnerTest.PythonCalls++
$result = ($args | Where-Object { $_ -like '--junitxml=*' }) -replace '^--junitxml=', ''
if (-not $global:CiRunnerTest.MissingResults) {
    '<testsuites><testsuite tests="1" failures="0" errors="0" skipped="0" /></testsuites>' | Set-Content -LiteralPath $result
}
$global:LASTEXITCODE = 0
'@ | Set-Content -LiteralPath $fakePython

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function global:Invoke-CiFakeDocker {
    $global:LASTEXITCODE = 0
    $global:CiRunnerTest.DockerCalls.Add($args[0])
    switch ($args[0]) {
        "info" { "18.0" }
        "run" {
            $global:CiRunnerTest.RunLabel = (($args | Where-Object { $_ -like 'bizconnect.run=*' }) -replace '^bizconnect.run=', '')
            "a" * 64
        }
        "exec" { }
        "port" { "127.0.0.1:65432" }
        "inspect" {
            $label = $global:CiRunnerTest.RunLabel
            if ($global:CiRunnerTest.WrongOwnership) { $label = "another-run" }
            @{ 'bizconnect.purpose' = 'report5-integration'; 'bizconnect.run' = $label } | ConvertTo-Json -Compress
        }
        "rm" { $global:CiRunnerTest.Removed++ }
        default { throw "Unexpected fake Docker command: $($args[0])" }
    }
}

function global:dotnet {
    $global:CiRunnerTest.DotnetCalls.Add(@($args))
    $directoryIndex = [Array]::IndexOf($args, '--results-directory')
    $directory = $args[$directoryIndex + 1]
    $label = Split-Path $args[1] -Leaf
    if (-not $global:CiRunnerTest.MissingResults) {
        $passed = 1; $errors = 0
        if ($global:CiRunnerTest.FailedTest) { $passed = 0; $errors = 1 }
        if ($global:CiRunnerTest.ZeroTests) { $passed = 0 }
        "<TestRun><ResultSummary><Counters passed='$passed' failed='$errors' notExecuted='0' /></ResultSummary></TestRun>" | Set-Content -LiteralPath (Join-Path $directory "$label.trx")
    }
    $global:LASTEXITCODE = 0
    if ($global:CiRunnerTest.FailedTest) { $global:LASTEXITCODE = 1 }
}

function Invoke-Case([string]$Service, [string]$Mode = "success", [switch]$NoBuild) {
    $global:CiRunnerTest = @{
        DotnetCalls = [Collections.Generic.List[object]]::new()
        DockerCalls = [Collections.Generic.List[string]]::new()
        PythonCalls = 0
        Removed = 0
        WrongOwnership = $Mode -eq "ownership"
        MissingResults = $Mode -eq "missing-results"
        FailedTest = $Mode -eq "failed-test"
        ZeroTests = $Mode -eq "zero-tests"
        RunLabel = ""
    }
    $directory = Join-Path $temporary "$Service-$Mode-$NoBuild"
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
    # Seed stale success evidence: missing results must never inherit a previous pass.
    if ($Mode -eq "missing-results") {
        '<TestRun><ResultSummary><Counters passed="9" failed="0" notExecuted="0" /></ResultSummary></TestRun>' | Set-Content -LiteralPath (Join-Path $directory "BizConnect.BillingPayment.IntegrationTests.trx")
        '<testsuites><testsuite tests="9" failures="0" errors="0" skipped="0" /></testsuites>' | Set-Content -LiteralPath (Join-Path $directory "ai-integration.xml")
    }
    $options = @{ Service = $Service; Docker = "Invoke-CiFakeDocker"; ResultsDirectory = $directory; NoBuild = $NoBuild }
    if ($Service -in @("All", "ai")) { $options.Python = $fakePython }
    $beforeAdmin = $env:BIZCONNECT_IT_ADMIN
    $beforeEnvironment = $env:AI_ENVIRONMENT
    $caught = $null
    try { & $runner @options | Out-Null }
    catch { $caught = $_ }
    Assert-That ($env:BIZCONNECT_IT_ADMIN -eq $beforeAdmin) "Admin environment leaked."
    Assert-That ($env:AI_ENVIRONMENT -eq $beforeEnvironment) "AI environment leaked."
    Assert-That (Test-Path -LiteralPath (Join-Path $directory "summary.json")) "Summary missing after $Service/$Mode."
    if ($Mode -eq "success") { Assert-That ($null -eq $caught) "Unexpected failure: $caught" }
    else { Assert-That ($null -ne $caught) "Expected $Mode to fail." }
    $expectedDotnet = 1
    if ($Service -eq "ai") { $expectedDotnet = 0 }
    if ($Service -eq "All") { $expectedDotnet = 9 }
    Assert-That ($global:CiRunnerTest.DotnetCalls.Count -eq $expectedDotnet) "Wrong .NET suite selection for $Service."
    $expectedPython = [int]($Service -in @("All", "ai"))
    Assert-That ($global:CiRunnerTest.PythonCalls -eq $expectedPython) "Wrong AI selection for $Service."
    if ($Service -eq "gateway") {
        Assert-That ($global:CiRunnerTest.DockerCalls.Count -eq 0) "Gateway must not provision PostgreSQL."
    }
    else {
        $expectedRemovals = [int]($Mode -ne "ownership")
        Assert-That ($global:CiRunnerTest.Removed -eq $expectedRemovals) "Unsafe or missing cleanup for $Service/$Mode."
    }
    foreach ($call in $global:CiRunnerTest.DotnetCalls) {
        Assert-That (($call -contains '--no-build') -eq [bool]$NoBuild) "NoBuild flag not forwarded."
        Assert-That (($call -contains '--no-restore') -eq [bool]$NoBuild) "NoRestore flag not forwarded."
        if ($Service -notin @("All", "gateway")) {
            Assert-That ($call[1].StartsWith("services/$Service-service/tests/")) "Another service was tested."
        }
    }
    Write-Output "PASS: $Service / $Mode / NoBuild=$NoBuild"
}

try {
    foreach ($service in @("iam", "platform-tenant", "company-membership", "billing-payment", "community-event", "b2b-networking", "notification", "insights-audit", "gateway", "ai", "All")) {
        Invoke-Case $service
    }
    Invoke-Case "billing-payment" -NoBuild
    Invoke-Case "billing-payment" "failed-test"
    Invoke-Case "billing-payment" "zero-tests"
    Invoke-Case "billing-payment" "missing-results"
    Invoke-Case "ai" "missing-results"
    Invoke-Case "billing-payment" "ownership"
    Write-Output "17 runner orchestration cases passed. No real Docker or DB commands were executed."
}
finally {
    Remove-Item Function:\dotnet,Function:\Invoke-CiFakeDocker
    Remove-Variable CiRunnerTest -Scope Global -ErrorAction SilentlyContinue
}
