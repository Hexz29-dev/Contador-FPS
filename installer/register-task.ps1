# Cria a tarefa agendada "Contador de FPS" (iniciar com o Windows, elevada, sem UAC no login).
param([Parameter(Mandatory = $true)][string]$Exe)
$ErrorActionPreference = 'Stop'

# Usuario interativo = dono do explorer.exe na sessao atual (o instalador pode estar elevado com outra conta).
$user = "$env:USERDOMAIN\$env:USERNAME"
try {
    $sid = (Get-Process -Id $PID).SessionId
    $owner = Get-CimInstance Win32_Process -Filter "Name='explorer.exe'" |
        Where-Object { $_.SessionId -eq $sid } | Select-Object -First 1 |
        ForEach-Object { Invoke-CimMethod -InputObject $_ -MethodName GetOwner }
    if ($owner -and $owner.User) { $user = "$($owner.Domain)\$($owner.User)" }
} catch { }
$name      = 'Contador de FPS'
$action    = New-ScheduledTaskAction -Execute $Exe -WorkingDirectory (Split-Path -Parent $Exe)
$trigger   = New-ScheduledTaskTrigger -AtLogOn -User $user
$trigger.Delay = 'PT10S'
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings  = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew

Register-ScheduledTask -TaskName $name -Action $action -Trigger $trigger -Principal $principal `
    -Settings $settings -Force | Out-Null
