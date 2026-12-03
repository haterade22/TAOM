<#
.SYNOPSIS
Registers (or removes) the Windows scheduled task that keeps the AI review's checklists up to date.

.DESCRIPTION
The task runs `tools/review_refresh.py run` from this checkout once a day with pythonw (no console window), only while
you are logged on: the claude and gh logins are yours, and the notification needs your desktop. On most days nothing is
due and the run ends in seconds without a model call. When a refresh is due it takes some hours, and it ends with a pull
request and a notification. Register it from the main checkout: a linked worktree is removed after its merge.
Doc: docs/features/review-refresh.md.

.EXAMPLE
pwsh tools/register_review_refresh_task.ps1
pwsh tools/register_review_refresh_task.ps1 -At 04:20
pwsh tools/register_review_refresh_task.ps1 -Unregister
#>
param(
    [string]$At = '03:20',
    [string]$Name = '',
    [switch]$Unregister
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script = Join-Path $repo 'tools\review_refresh.py'
$python = (Get-Command python -ErrorAction Stop).Source
if ($python -like '*\WindowsApps\*') { throw "python resolves to the Microsoft Store alias ($python); put a real Python first on PATH." }

$config = Join-Path $repo 'tools\review_refresh_kit\config.toml'
$values = & $python -c "import sys,tomllib;d=tomllib.load(open(sys.argv[1],'rb'));print(d['name']);print(d['state_dir'])" $config
if ($LASTEXITCODE -ne 0) { throw "cannot read $config" }
if (-not $Name) { $Name = "$($values[0]) review refresh" }

if ($Unregister) {
    if (Get-ScheduledTask -TaskName $Name -ErrorAction SilentlyContinue) {
        Unregister-ScheduledTask -TaskName $Name -Confirm:$false
        Write-Host "Removed the task '$Name'."
    } else {
        Write-Host "No task named '$Name'."
    }
    return
}

$gitDir = git -C $repo rev-parse --path-format=absolute --git-dir
$commonDir = git -C $repo rev-parse --path-format=absolute --git-common-dir
if ($LASTEXITCODE -ne 0 -or -not $gitDir) { throw "$repo is not a git checkout." }
if ($gitDir -ne $commonDir) { throw "$repo is a linked worktree, which is removed after its merge. Run this from the main checkout." }
$pythonw = Join-Path (Split-Path $python) 'pythonw.exe'
if (-not (Test-Path $pythonw)) { throw "No pythonw.exe beside $python." }
foreach ($tool in 'gh', 'claude', 'git') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not on PATH." }
}
& $python $script due
if ($LASTEXITCODE -gt 1) { throw 'review_refresh.py cannot tell if a refresh is due; correct that first.' }

$log = Join-Path $values[1] 'refresh.log'
New-Item -ItemType Directory -Force -Path $values[1] | Out-Null
$arguments = "`"$script`" run --log `"$log`""
$action = New-ScheduledTaskAction -Execute $pythonw -Argument $arguments -WorkingDirectory $repo
$trigger = New-ScheduledTaskTrigger -Daily -At $At
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable `
    -ExecutionTimeLimit (New-TimeSpan -Hours 10) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$principal = New-ScheduledTaskPrincipal -UserId ([System.Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive
Register-ScheduledTask -TaskName $Name -Action $action -Trigger $trigger -Settings $settings -Principal $principal `
    -Description 'Keeps the AI review checklists up to date and opens a pull request (tools/review_refresh.py). Merges nothing.' -Force | Out-Null
Write-Host "Registered '$Name': every day at $At while you are logged on."
Write-Host "  $pythonw $arguments"
Write-Host "State and log: $($values[1])   Status: python tools/review_refresh.py status   Remove: pwsh tools/register_review_refresh_task.ps1 -Unregister"
