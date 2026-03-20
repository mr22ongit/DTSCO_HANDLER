## AI CONNECT — Helper to send commands through AiInterface protocol
## Usage: .\ai_connect.ps1 <command> [args...]

param(
    [Parameter(Position=0)]
    [string]$Command,
    [Parameter(Position=1, ValueFromRemainingArguments)]
    [string[]]$CmdArgs
)

$root = "C:\Users\userroman\Documents\vm_swapspace\claude_space\DSTCO"
$cmdFile = "$root\ai_cmd.json"
$outFile = "$root\ai_out.json"
$tokenFile = "$root\ai_token.txt"

if (-not (Test-Path $tokenFile)) {
    Write-Host "ERROR: No token file. Start AI interface first." -ForegroundColor Red
    exit 1
}

$token = (Get-Content $tokenFile -Raw).Trim()

if (-not $Command) {
    Write-Host "Usage: ai_connect.ps1 <command> [args...]" -ForegroundColor Yellow
    Write-Host "Token: $token" -ForegroundColor Cyan
    exit 0
}

$request = @{
    Token = $token
    Command = $Command
    Args = if ($CmdArgs) { $CmdArgs } else { @() }
    RequestId = [guid]::NewGuid().ToString("N").Substring(0,8)
    Timestamp = (Get-Date).ToString("o")
} | ConvertTo-Json

$request | Out-File $cmdFile -Encoding utf8

# Wait for response
$timeout = 30
$waited = 0
while ($waited -lt $timeout) {
    Start-Sleep -Milliseconds 500
    $waited += 0.5

    if (Test-Path $outFile) {
        try {
            $response = Get-Content $outFile -Raw | ConvertFrom-Json
            if ($response.RequestId -eq ($request | ConvertFrom-Json).RequestId) {
                Write-Host "[$($response.Status)] $($response.Command) (${$response.ExecutionMs}ms)" -ForegroundColor Cyan
                foreach ($line in $response.Output) {
                    Write-Host $line
                }
                exit 0
            }
        } catch {}
    }
}

Write-Host "TIMEOUT: No response after ${timeout}s" -ForegroundColor Red
exit 1
