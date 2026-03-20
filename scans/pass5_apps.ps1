Write-Host '=== INSTALLED APPX PACKAGES ==='
Get-AppxPackage | Select-Object Name, Version, Publisher | Sort-Object Name | Format-Table -AutoSize
Write-Host '=== PROVISIONED PACKAGES (reinstall on updates) ==='
Get-AppxProvisionedPackage -Online | Select-Object DisplayName | Format-Table -AutoSize
