# Scheduling and updating

Two commands run unattended from `release/`: `run` at the times you choose, and `listen` all the time. Only one `listen` may run per bot; Telegram refuses a second.

Windows is the setup in daily use. On Linux, setup, `doctor` and `fetch` are tested on Ubuntu 24.04; cron, `listen` and scoring are not. macOS is untested.

## Windows

In PowerShell, from the repository root:

```powershell
$root = (Get-Location).Path
$listen = New-ScheduledTaskAction -Execute conhost.exe -Argument '--headless cmd.exe /c dotnet release\JobFinder.dll listen >> data\listener.log 2>&1' -WorkingDirectory $root
$run = New-ScheduledTaskAction -Execute conhost.exe -Argument '--headless cmd.exe /c dotnet release\JobFinder.dll run >> data\run.log 2>&1' -WorkingDirectory $root
$always = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
$daily = New-ScheduledTaskSettingsSet -ExecutionTimeLimit (New-TimeSpan -Hours 2) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -MultipleInstances IgnoreNew
Register-ScheduledTask -TaskName 'JobFinder Listener' -Action $listen -Trigger (New-ScheduledTaskTrigger -AtLogOn -User "$env:USERDOMAIN\$env:USERNAME") -Settings $always
Register-ScheduledTask -TaskName 'JobFinder Run' -Action $run -Trigger @((New-ScheduledTaskTrigger -Daily -At 12:00), (New-ScheduledTaskTrigger -Daily -At 17:00)) -Settings $daily
Start-ScheduledTask -TaskName 'JobFinder Listener'
```

`conhost --headless` keeps a console window from opening. Logs go to `data\listener.log` and `data\run.log`. A run missed while the PC was off or asleep starts when it wakes. To run now instead of waiting, use `Start-ScheduledTask -TaskName 'JobFinder Run'`.

## Linux and macOS

Run `crontab -e` and add these lines. Cron starts jobs with a minimal `PATH`, so the first line gives them yours: paste the output of `echo $PATH` there, which also covers `claude` and the `node` an npm install of it needs. Replace `/home/you/JobFinder` with the repository path.

```bash
PATH=/home/you/.local/bin:/usr/local/bin:/usr/bin:/bin
0 12,17 * * * cd /home/you/JobFinder && dotnet release/JobFinder.dll run >> data/run.log 2>&1
@reboot cd /home/you/JobFinder && dotnet release/JobFinder.dll listen >> data/listener.log 2>&1
```

`@reboot` starts `listen` at the next boot; start it now with `nohup dotnet release/JobFinder.dll listen >> data/listener.log 2>&1 &`.

## How do I install a new version?

On Windows, stop the listener first; it holds the files in `release/` open. Stopping the task ends only `conhost`, so the second line ends the `dotnet` process it started; without it, starting the task again runs a second listener, which Telegram refuses.

```powershell
Stop-ScheduledTask -TaskName 'JobFinder Listener'
Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe' AND CommandLine LIKE '%JobFinder.dll listen%'" | Invoke-CimMethod -MethodName Terminate
git pull
dotnet publish src/JobFinder -c Release -o release
Start-ScheduledTask -TaskName 'JobFinder Listener'
```

On Linux and macOS, publish while the listener runs, restart it, and run `dotnet release/JobFinder.dll install-browser`: a newer Playwright needs its own Chromium build, and the command downloads nothing when the current one is there.

Every command upgrades the database in `data/` before it starts.
