[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$configPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure/ai.environment.json'
if (!(Test-Path -LiteralPath $configPath)) { throw 'Run Configure-LocalDevelopment.ps1 first.' }
$settings = Get-Content -LiteralPath $configPath -Raw | ConvertFrom-Json
$saved = @{}
$redisConfigPath = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure/redis.environment.json'
if (Test-Path -LiteralPath $redisConfigPath) {
    $redisSettings = Get-Content -LiteralPath $redisConfigPath -Raw | ConvertFrom-Json
    foreach ($entry in $redisSettings.PSObject.Properties) {
        if ($entry.Name.StartsWith('AI_REDIS_')) { $settings | Add-Member -NotePropertyName $entry.Name -NotePropertyValue $entry.Value -Force }
    }
}
try {
    foreach ($entry in $settings.PSObject.Properties) {
        $saved[$entry.Name] = [Environment]::GetEnvironmentVariable($entry.Name, 'Process')
        [Environment]::SetEnvironmentVariable($entry.Name, [string]$entry.Value, 'Process')
    }
    $pythonPath = Join-Path $repoRoot 'services/ai-service/.venv/Scripts/python.exe'
    if (!(Test-Path -LiteralPath $pythonPath)) { throw 'AI virtual environment missing. Install the existing AI project dependencies first.' }
    Push-Location (Join-Path $repoRoot 'services/ai-service')
    try { & $pythonPath -m uvicorn app.main:create_app --factory --host 127.0.0.1 --port 5901 }
    finally { Pop-Location }
} finally {
    foreach ($name in $saved.Keys) { [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process') }
}
