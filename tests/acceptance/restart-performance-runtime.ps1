[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$BaselineRun, [string]$UpdatedBuildRoot)
$ErrorActionPreference='Stop'
if ($BaselineRun -notmatch '^[a-zA-Z0-9_.-]+$') { throw 'Invalid baseline run' }
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$old=Get-Content (Join-Path $PSScriptRoot "results/$BaselineRun/runtime-manifest.json") -Raw | ConvertFrom-Json
$apis=Get-Content (Join-Path $repo '.local/build-current-20261120/manifest.json') -Raw | ConvertFrom-Json
$run='performance-fixed-'+(Get-Date -Format 'yyyyMMdd-HHmmss')
$out=Join-Path $PSScriptRoot "results/$run"
New-Item -ItemType Directory -Force -Path $out | Out-Null
$localSettings=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure'
$redis=Get-Content (Join-Path $localSettings 'redis.environment.json') -Raw | ConvertFrom-Json
$processes=@()
foreach($service in $old.processes | Where-Object {$_.executable}) {
    $expected=[IO.Path]::GetFullPath($service.executable)
    if (!$expected.StartsWith((Join-Path $repo '.local/'),[StringComparison]::OrdinalIgnoreCase)) {
        # Normalize path separators before comparing the ownership boundary.
        if (!$expected.Replace('\','/').StartsWith(($repo.Replace('\','/')+'/.local/'),[StringComparison]::OrdinalIgnoreCase)) { throw 'Executable outside owned workspace build' }
    }
    $running=Get-Process -Id $service.pid -ErrorAction SilentlyContinue
    if ($running) {
        if ($running.Path -ne $expected) { throw "PID ownership changed for $($service.name); refusing to stop" }
        Stop-Process -Id $running.Id
        $running.WaitForExit(15000) | Out-Null
    }
    if ($UpdatedBuildRoot) {
        $updated=[IO.Path]::GetFullPath((Join-Path $repo (Join-Path $UpdatedBuildRoot "$($service.name)/$([IO.Path]::GetFileName($expected))")))
        if (!$updated.Replace('\','/').StartsWith(($repo.Replace('\','/')+'/.local/'),[StringComparison]::OrdinalIgnoreCase)) { throw 'Updated executable outside owned build directory' }
        if (Test-Path -LiteralPath $updated) { $expected=$updated }
    }
    $api=($apis | Where-Object {$_.name -eq $service.name}).api
    if (!$api) { throw 'API working directory missing' }
    $profile=Get-Content (Join-Path $api 'Properties/launchSettings.json') -Raw | ConvertFrom-Json
    $saved=@{}
    try {
        $values=@{ASPNETCORE_ENVIRONMENT='Development';ASPNETCORE_URLS=$profile.profiles.https.applicationUrl}
        if ($service.name -eq 'Gateway') {$values.ASPNETCORE_URLS='https://localhost:5000;http://0.0.0.0:5001'}
        foreach($entry in $redis.PSObject.Properties) {
            if ($entry.Name.StartsWith('Redis__')) {
                $value=[string]$entry.Value
                if ($entry.Name -eq 'Redis__Cache__Enabled' -and $service.name -in @('IAM','Gateway','Notification')) {$value='false'}
                $values[$entry.Name]=$value
            }
        }
        foreach($key in $values.Keys) {$saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process');[Environment]::SetEnvironmentVariable($key,$values[$key],'Process')}
        $p=Start-Process -FilePath $expected -WorkingDirectory $api -WindowStyle Hidden -RedirectStandardOutput (Join-Path $out ($service.name+'.runtime.private.log')) -RedirectStandardError (Join-Path $out ($service.name+'.stderr.private.log')) -PassThru
        $processes+=@{name=$service.name;pid=$p.Id;executable=$expected;sha256=(Get-FileHash -LiteralPath $expected).Hash;assemblySha256=(Get-FileHash -LiteralPath ([IO.Path]::ChangeExtension($expected,'.dll'))).Hash;startedAtUtc=[DateTimeOffset]::UtcNow.ToString('o');cacheEnabled=($values.Redis__Cache__Enabled -eq 'true');controlEnabled=($values.Redis__Control__Enabled -eq 'true')}
    } finally {foreach($key in $saved.Keys){[Environment]::SetEnvironmentVariable($key,$saved[$key],'Process')}}
    Write-Output ('Restarted '+$service.name)
}
@{runId=$run;baselineRun=$BaselineRun;head=$old.head;configurationOnlyChange=(!$UpdatedBuildRoot);processes=$processes;generatedAtUtc=[DateTimeOffset]::UtcNow.ToString('o')} | ConvertTo-Json -Depth 8 | Set-Content -Encoding UTF8 (Join-Path $out 'runtime-manifest.json')
[IO.File]::WriteAllText((Join-Path $PSScriptRoot '.local/current-performance.txt'),$run)
$previousRun=[Environment]::GetEnvironmentVariable('ACCEPTANCE_RUN_ID','Process')
try {
    $env:ACCEPTANCE_RUN_ID=$run
    & node (Join-Path $PSScriptRoot 'wait-performance-ready.cjs')
    if ($LASTEXITCODE -ne 0) { throw 'Runtime not ready; do not start a load test' }
} finally { [Environment]::SetEnvironmentVariable('ACCEPTANCE_RUN_ID',$previousRun,'Process') }
Write-Output ('PERFORMANCE_RUN='+$run)
