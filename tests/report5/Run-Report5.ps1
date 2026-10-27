param(
    [ValidateSet('all', 'Tính năng', 'E2E', 'Chuyển trạng thái', 'Phi chức năng')]
    [string]$Group = 'all',
    [switch]$List
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$pythonPath = Join-Path $repoRoot 'services\ai-service\.venv\Scripts\python.exe'
if (-not (Test-Path -LiteralPath $pythonPath -PathType Leaf)) {
    throw 'Chưa có môi trường Python của AI. Chuẩn bị .venv theo hướng dẫn dự án.'
}
$runnerArguments = @((Join-Path $PSScriptRoot 'run.py'), '--group', $Group)
if ($List) { $runnerArguments += '--list' }
& $pythonPath @runnerArguments
exit $LASTEXITCODE
