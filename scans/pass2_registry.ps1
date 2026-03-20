Write-Host '=== TELEMETRY REGISTRY KEYS ==='
$paths = @(
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection',
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Privacy',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\AdvertisingInfo',
    'HKCU:\SOFTWARE\Microsoft\Input\TIPC',
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppCompat',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced',
    'HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent',
    'HKCU:\SOFTWARE\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy',
    'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack',
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Diagnostics\DiagTrack'
)
foreach ($p in $paths) {
    if (Test-Path $p) {
        Write-Host "`n[$p]"
        Get-ItemProperty $p | Format-List
    } else {
        Write-Host "`n[$p] - NOT FOUND"
    }
}
