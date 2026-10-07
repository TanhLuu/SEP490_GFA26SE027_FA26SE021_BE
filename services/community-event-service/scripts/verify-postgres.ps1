param(
    [string]$PostgresBin = "",
    [string]$TestFilter = "Category=PostgreSQL"
)
$ErrorActionPreference = 'Stop'
$serviceRoot = Split-Path $PSScriptRoot -Parent
if (!$PostgresBin) { $PostgresBin = Split-Path (Get-Command pg_ctl -ErrorAction Stop).Source }
$testRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$clusterRoot = Join-Path $testRoot ("communityevent-pg-" + [guid]::NewGuid().ToString('N'))
$clusterData = Join-Path $clusterRoot 'data'
$secretFile = Join-Path $clusterRoot 'password'
$testUser = 'ce_test_' + [guid]::NewGuid().ToString('N')
$testPassword = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
$testDatabase = 'communityevent_test_' + [guid]::NewGuid().ToString('N')
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$testPort = $listener.LocalEndpoint.Port
$listener.Stop()
$previousConnection = $env:COMMUNITYEVENT_POSTGRES_TEST_CONNECTION
$previousPassword = $env:PGPASSWORD
$started = $false
$created = $false
try {
    New-Item -ItemType Directory -Path $clusterRoot | Out-Null
    $created = $true
    [IO.File]::WriteAllText($secretFile, $testPassword)
    & (Join-Path $PostgresBin 'initdb.exe') -D $clusterData -U $testUser "--pwfile=$secretFile" --auth=scram-sha-256 --encoding=UTF8 --locale=C > (Join-Path $clusterRoot 'init.log') 2>&1
    if ($LASTEXITCODE -ne 0) { throw 'Disposable PostgreSQL initdb failed; see init.log.' }
    Remove-Item -LiteralPath $secretFile
    & (Join-Path $PostgresBin 'pg_ctl.exe') -D $clusterData -l (Join-Path $clusterRoot 'server.log') -o "-h 127.0.0.1 -p $testPort" -w -t 30 start
    if ($LASTEXITCODE -ne 0) { throw 'Disposable PostgreSQL startup failed.' }
    $started = $true
    $env:PGPASSWORD = $testPassword
    & (Join-Path $PostgresBin 'createdb.exe') -h 127.0.0.1 -p $testPort -U $testUser $testDatabase
    if ($LASTEXITCODE -ne 0) { throw 'Disposable test database creation failed.' }
    $env:COMMUNITYEVENT_POSTGRES_TEST_CONNECTION = "Host=127.0.0.1;Port=$testPort;Database=$testDatabase;Username=$testUser;Password=$testPassword;Timeout=10;Command Timeout=30;Include Error Detail=false"
    & (Join-Path $PostgresBin 'postgres.exe') --version
    # Do not print the connection or credentials. The fixture rejects non-test/non-empty databases.
    & dotnet test (Join-Path $serviceRoot 'BizConnect.CommunityEvent.sln') --no-restore --filter $TestFilter --logger 'trx;LogFilePrefix=phase8' --verbosity minimal
    $testExit = $LASTEXITCODE
    if ($testExit -ne 0) { throw "PostgreSQL verification failed (exit $testExit)." }
}
finally {
    $env:COMMUNITYEVENT_POSTGRES_TEST_CONNECTION = $previousConnection
    $env:PGPASSWORD = $previousPassword
    $stopped = !$started
    if ($started) {
        & (Join-Path $PostgresBin 'pg_ctl.exe') -D $clusterData -m fast -w -t 30 stop
        $stopped = $LASTEXITCODE -eq 0
    }
    # Delete only the uniquely generated, owned directory after PostgreSQL has stopped.
    $resolved = [IO.Path]::GetFullPath($clusterRoot)
    if ($created -and $stopped -and $resolved.StartsWith($testRoot, [StringComparison]::OrdinalIgnoreCase) -and
        (Split-Path $resolved -Leaf) -match '^communityevent-pg-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
