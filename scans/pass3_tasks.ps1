Write-Host '=== ALL ACTIVE MICROSOFT SCHEDULED TASKS ==='
Get-ScheduledTask | Where-Object { $_.TaskPath -match 'Microsoft|Windows' -and $_.State -ne 'Disabled' } | Select-Object TaskPath, TaskName, State | Format-Table -AutoSize
