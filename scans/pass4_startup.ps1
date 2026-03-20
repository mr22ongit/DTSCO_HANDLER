Write-Host '=== STARTUP PROGRAMS (Registry HKCU) ==='
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' 2>$null | Format-List
Write-Host '=== STARTUP PROGRAMS (Registry HKLM) ==='
Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' 2>$null | Format-List
Write-Host '=== STARTUP FOLDER ==='
Get-ChildItem "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Startup" 2>$null
Write-Host '=== TOP MICROSOFT BACKGROUND PROCESSES ==='
Get-Process | Where-Object { $_.Company -match 'Microsoft' } | Select-Object Name, Id, CPU, Company | Sort-Object CPU -Descending | Select-Object -First 30 | Format-Table -AutoSize
