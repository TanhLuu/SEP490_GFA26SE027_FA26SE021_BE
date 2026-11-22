[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
& dotnet run --project (Join-Path $PSScriptRoot 'Bootstrap/Bootstrap.csproj') --configuration Release -- $repoRoot
if ($LASTEXITCODE -ne 0) { throw 'Local configuration failed. No service was started.' }
& dotnet dev-certs https --trust
if ($LASTEXITCODE -ne 0) { throw 'Configuration saved, but HTTPS developer certificate is not trusted yet.' }
Write-Host 'Development configuration is ready. Restart your existing service processes to load user-secrets.'
