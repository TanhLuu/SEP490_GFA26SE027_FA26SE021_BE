param([Parameter(Mandatory=$true)][string]$ConfigPath,[Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$cfg=Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$started=[DateTimeOffset]::UtcNow.ToString('o')
try {
    $env:PGPASSWORD=$cfg.db.password
    $archive=Join-Path $OutputDirectory 'scheduled-community.dump'
    & 'C:/Program Files/PostgreSQL/18/bin/pg_dump.exe' -h $cfg.db.host -p $cfg.db.port -U $cfg.db.user -d community_event_db -Fc --no-owner --no-acl --file $archive 2> (Join-Path $OutputDirectory 'pg_dump.private.log')
    if($LASTEXITCODE -ne 0){throw 'Scheduled pg_dump failed'}
    $hash=(Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash
    @{status='PASS';startedAtUtc=$started;endedAtUtc=[DateTimeOffset]::UtcNow.ToString('o');bytes=(Get-Item -LiteralPath $archive).Length;sha256=$hash;database='community_event_db'} | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $OutputDirectory 'scheduled-result.json')
} catch {
    @{status='FAIL';startedAtUtc=$started;reason='Scheduled database backup failed; inspect private worker log'} | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $OutputDirectory 'scheduled-result.json')
    exit 1
} finally {Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue}
