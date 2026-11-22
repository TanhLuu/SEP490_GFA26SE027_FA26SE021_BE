param([string]$RunId='acceptance-20261120-system')
$ErrorActionPreference='Stop'
if($RunId -notmatch '^[a-zA-Z0-9_.-]+$'){throw 'Invalid run id'}
$taskName='BizConnect-Acceptance-Backup-'+[guid]::NewGuid().ToString('N').Substring(0,10)
$config=Join-Path $PSScriptRoot '.local/config.json'
$worker=Join-Path $PSScriptRoot 'scheduled-backup-worker.ps1'
$private=Join-Path $PSScriptRoot ".local/scheduled/$RunId"
$out=Join-Path $PSScriptRoot "results/$RunId/scheduled-backup.json"
$registered=$false
try {
    if(Test-Path -LiteralPath (Join-Path $private 'scheduled-result.json')){throw 'Existing scheduler evidence found. Choose a fresh RunId instead of reusing old results.'}
    $action=New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File "'+$worker+'" -ConfigPath "'+$config+'" -OutputDirectory "'+$private+'"')
    $at=(Get-Date).AddMinutes(1)
    $trigger=New-ScheduledTaskTrigger -Once -At $at
    $principal=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Principal $principal -Description 'Temporary requested BizConnect scheduled backup acceptance drill; removed after observation' | Out-Null
    $registered=$true
    Write-Output ('Scheduled isolated backup drill at '+$at.ToString('o'))
    $deadline=(Get-Date).AddMinutes(3)
    $proof=Join-Path $private 'scheduled-result.json'
    while((Get-Date) -lt $deadline -and -not (Test-Path -LiteralPath $proof)){Start-Sleep -Seconds 2}
    if(-not (Test-Path -LiteralPath $proof)){throw 'Scheduler did not create backup evidence before timeout'}
    $result=Get-Content -LiteralPath $proof -Raw | ConvertFrom-Json
    $info=Get-ScheduledTaskInfo -TaskName $taskName
    @{runId=$RunId;category='scheduled-backup';tests=@(@{id='OPS-06';category='operations';description='Windows scheduler executes a real database backup at the scheduled time';status=$result.status;evidence=@{worker=$result;taskLastResult=$info.LastTaskResult;scheduledAt=$at.ToString('o');lastRunTime=$info.LastRunTime.ToString('o');scope='Temporary one-shot Windows task; not proof that a recurring production cron job is deployed'}})} | ConvertTo-Json -Depth 7 | Set-Content -Encoding UTF8 -LiteralPath $out
    Write-Output ($result.status+' OPS-06')
} catch {
    @{runId=$RunId;category='scheduled-backup';tests=@(@{id='OPS-06';category='operations';description='Scheduled database backup drill';status='BLOCKED';reason=$_.Exception.Message})} | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath $out
    Write-Output 'BLOCKED OPS-06'
} finally {
    if($registered -and $taskName -match '^BizConnect-Acceptance-Backup-[0-9a-f]{10}$'){Unregister-ScheduledTask -TaskName $taskName -Confirm:$false;Write-Output 'Removed owned temporary scheduled task'}
}
