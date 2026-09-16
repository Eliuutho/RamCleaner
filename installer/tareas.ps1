# tareas.ps1 - registra o elimina las tareas programadas de RamCleaner.
# Lo invoca el instalador (Inno Setup) con privilegios de administrador.
#   -Mode install   [-Dir <carpeta>] [-CpuWatch]   registra RamCleanerTray (y CpuWatch)
#   -Mode uninstall                                elimina RamCleanerTray, CpuWatch y la antigua RamCleaner
param(
    [Parameter(Mandatory = $true)][ValidateSet('install', 'uninstall')][string]$Mode,
    [string]$Dir = (Split-Path -Parent $PSCommandPath),
    [switch]$CpuWatch
)

$ErrorActionPreference = 'SilentlyContinue'

if ($Mode -eq 'uninstall') {
    foreach ($t in 'RamCleanerTray', 'CpuWatch', 'RamCleaner') {
        Unregister-ScheduledTask -TaskName $t -Confirm:$false | Out-Null
    }
    exit 0
}

$user = "$env:USERDOMAIN\$env:USERNAME"

# Sin limite de ejecucion (el default de 72 h mataria un proceso residente al tercer dia),
# arranca aunque este con bateria y no duplica instancias.
$settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew

$exe = Join-Path $Dir 'RamCleanerTray.exe'
if (Test-Path $exe) {
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $trigger.Delay = 'PT10S'
    Register-ScheduledTask -TaskName 'RamCleanerTray' -Action (New-ScheduledTaskAction -Execute $exe) `
        -Trigger $trigger -Settings $settings -RunLevel Highest -Force | Out-Null
}

$wexe = Join-Path $Dir 'CpuWatch.exe'
if ($CpuWatch -and (Test-Path $wexe)) {
    $wtrigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $wtrigger.Delay = 'PT20S'
    # RunLevel Highest: CpuWatch escribe CpuWatch.ini/.log junto al exe (Program Files) y lee la CPU de
    # procesos de otros usuarios; sin elevacion ninguna de las dos cosas funciona.
    Register-ScheduledTask -TaskName 'CpuWatch' -Action (New-ScheduledTaskAction -Execute $wexe) `
        -Trigger $wtrigger -Settings $settings -RunLevel Highest -Force | Out-Null
}
else {
    # componente no seleccionado (o quitado al reinstalar): no dejar una tarea huerfana
    Unregister-ScheduledTask -TaskName 'CpuWatch' -Confirm:$false | Out-Null
}

exit 0
