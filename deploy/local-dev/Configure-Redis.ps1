[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SecretsFile,
    [switch]$EnableDistributedRateLimits,
    [switch]$EnableSignalRBackplane
)
$ErrorActionPreference = 'Stop'
$secrets = @{}
foreach ($line in Get-Content -LiteralPath $SecretsFile) {
    if ($line -match '^(REDIS_CACHE_PASSWORD|REDIS_CONTROL_PASSWORD)=([a-fA-F0-9]{32,128})$') {
        $secrets[$Matches[1]] = $Matches[2]
    }
}
if (!$secrets['REDIS_CACHE_PASSWORD'] -or !$secrets['REDIS_CONTROL_PASSWORD']) {
    throw 'Redis password file requires two hex-encoded secrets with at least 128 bits.'
}
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'BizConnect/DevelopmentInfrastructure'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$values = @{
    Redis__Cache__Enabled = 'true'
    Redis__Control__Enabled = 'true'
    Redis__Cache__Connection = "127.0.0.1:6379,password=$($secrets['REDIS_CACHE_PASSWORD'])"
    Redis__Control__Connection = "127.0.0.1:6380,password=$($secrets['REDIS_CONTROL_PASSWORD'])"
    Redis__KeyPrefix = 'bizconnect'
    Redis__RateLimits__Enabled = $EnableDistributedRateLimits.IsPresent.ToString().ToLowerInvariant()
    Redis__SignalR__Enabled = $EnableSignalRBackplane.IsPresent.ToString().ToLowerInvariant()
    AI_REDIS_CACHE_ENABLED = 'true'
    AI_REDIS_CACHE_URL = "redis://:$($secrets['REDIS_CACHE_PASSWORD'])@127.0.0.1:6379/0"
    AI_REDIS_CONTROL_URL = "redis://:$($secrets['REDIS_CONTROL_PASSWORD'])@127.0.0.1:6380/0"
    AI_REDIS_KEY_PREFIX = 'bizconnect'
}
$path = Join-Path $folder 'redis.environment.json'
$values | ConvertTo-Json | Set-Content -LiteralPath $path -Encoding UTF8
# Scope secret access to the current Windows identity and SYSTEM.
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
& icacls $path /inheritance:r /grant:r "${identity}:(F)" 'SYSTEM:(F)' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not restrict local Redis configuration permissions.' }
Write-Host 'Redis local configuration saved outside repositories. Restart services through their local-dev launchers.'
