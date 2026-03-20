Write-Host '=== COPILOT ==='
Get-AppxPackage *copilot* | Select-Object Name, Version | Format-Table -AutoSize
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -Name ShowCopilotButton -ErrorAction SilentlyContinue
Write-Host '=== WIDGETS ==='
Get-AppxPackage *WebExperience* | Select-Object Name, Version | Format-Table -AutoSize
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -Name TaskbarDa -ErrorAction SilentlyContinue
Write-Host '=== RECALL ==='
Get-AppxPackage *recall* | Select-Object Name, Version | Format-Table -AutoSize
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced' -Name EnableRecall -ErrorAction SilentlyContinue
Write-Host '=== CONTENT DELIVERY / SUGGESTIONS ==='
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager' -ErrorAction SilentlyContinue | Format-List
Write-Host '=== ACTIVITY HISTORY ==='
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' -Name EnableActivityFeed -ErrorAction SilentlyContinue
Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System' -Name PublishUserActivities -ErrorAction SilentlyContinue
Write-Host '=== USER PROFILE ENGAGEMENT (Tips/Suggestions) ==='
Get-ItemProperty 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\UserProfileEngagement' -ErrorAction SilentlyContinue | Format-List
