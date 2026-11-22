param([string]$RunId=('acceptance-'+(Get-Date -Format 'yyyyMMdd-HHmmss')),[switch]$IncludeOperations,[switch]$IncludePerformance)
$ErrorActionPreference='Stop'
if($RunId -notmatch '^[a-zA-Z0-9_.-]+$'){throw 'Invalid RunId'}
$env:ACCEPTANCE_RUN_ID=$RunId
$repoRoot=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$python=Join-Path $repoRoot 'services/ai-service/.venv/Scripts/python.exe'
$nodeScripts=@('security.cjs','realtime.cjs','ai.cjs','web.cjs')
foreach($script in $nodeScripts){& node (Join-Path $PSScriptRoot $script)}
foreach($script in @('model_checks.py','db_checks.py')){& $python (Join-Path $PSScriptRoot $script)}
if(Test-Path (Join-Path $PSScriptRoot "results/$RunId/rag-answer-review.json")){& $python (Join-Path $PSScriptRoot 'citation_grounding.py')}
if($IncludeOperations){
    & $python (Join-Path $PSScriptRoot 'operations.py')
    & $python (Join-Path $PSScriptRoot 'restart_recovery.py')
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'scheduled-backup.ps1') -RunId $RunId
}
if($IncludePerformance){foreach($script in @('performance.cjs','authenticated-load.cjs')){& node (Join-Path $PSScriptRoot $script)}}
& node (Join-Path $PSScriptRoot 'report.cjs') $RunId
exit $LASTEXITCODE
