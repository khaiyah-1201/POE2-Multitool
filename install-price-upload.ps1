# Sets this PC up to collect the prices once an hour and publish them on the "prices" branch of this repository.
# It uses the Git name, address and account of this checkout. Run it again after changing src/Collector or src/Core.
# Windows wants an administrator window for creating the task. The task itself runs with normal rights.
# To stop: Unregister-ScheduledTask -TaskName "POE2-Multitool price upload"
param([string]$Folder = (Join-Path (Split-Path $PSScriptRoot) "poe2-price-upload"))
$ErrorActionPreference = "Stop"
$task = "POE2-Multitool price upload"
$app = Join-Path $Folder "app"; $prices = Join-Path $Folder "prices"

function Get-Setting($name) { $v = git -C $PSScriptRoot config $name; if (-not $v) { throw "Set $name in this repository first." }; $v }
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole("Administrators")) { throw "Run this in a PowerShell window opened with Run as administrator." }
$email = git -C $PSScriptRoot config --local user.email
if ($email -notlike "*@users.noreply.github.com") { throw "This repository should use a GitHub noreply address, because the prices are public." }

dotnet publish (Join-Path $PSScriptRoot "src/Collector") -c Release -o $app --nologo -v q
if ($LASTEXITCODE) { throw "The build failed." }
if (-not (Test-Path (Join-Path $prices ".git"))) { git init -q $prices }
git -C $prices config user.email $email
git -C $prices config user.name (Get-Setting user.name)
git -C $prices config core.autocrlf false
git -C $prices config remote.origin.url (Get-Setting remote.origin.url)
git -C $prices config credential.https://github.com.username (Get-Setting credential.https://github.com.username)

$run = New-ScheduledTaskAction -Execute (Join-Path $app "Collector.exe") -Argument "`"$prices`" --if-old --push" -WorkingDirectory $prices
$hourly = New-ScheduledTaskTrigger -Once -At (Get-Date).Date.AddMinutes(47) -RepetitionInterval (New-TimeSpan -Hours 1)
$how = New-ScheduledTaskSettingsSet -StartWhenAvailable -RunOnlyIfNetworkAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10)
Register-ScheduledTask -TaskName $task -Action $run -Trigger $hourly -Settings $how -Principal (New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited) -Description "Collects POE2 prices from poe.ninja and publishes them for POE2-Multitool." -Force | Out-Null
"Ready. Log: " + (Join-Path $prices ".git\upload.log")
