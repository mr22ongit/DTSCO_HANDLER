Write-Host '=== DELIVERY OPTIMIZATION ==='
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config' 2>$null | Format-List
Get-Service DoSvc | Select-Object Name, Status, StartType | Format-Table -AutoSize
Write-Host '=== DNS CLIENT SETTINGS ==='
Get-DnsClientServerAddress | Format-Table -AutoSize
Write-Host '=== FIREWALL RULES (Telemetry related) ==='
Get-NetFirewallRule | Where-Object { $_.DisplayName -match 'telemetry|diagnostic|feedback|cortana|copilot' } | Select-Object DisplayName, Direction, Action, Enabled | Format-Table -AutoSize
