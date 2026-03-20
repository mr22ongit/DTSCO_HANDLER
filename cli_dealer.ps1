## DSTCO CLI DEALER — Elevated command relay
## Watches cli_cmd.txt, executes via DSTCO, writes to cli_output.txt

$root = "C:\Users\userroman\Documents\vm_swapspace\claude_space\DSTCO"
$exe = "$root\bin\Release\net10.0-windows\DTSCO_HANDLER.exe"
$cmdFile = "$root\cli_cmd.txt"
$outFile = "$root\cli_output.txt"
$lockFile = "$root\cli_lock.txt"

Write-Host "=== DSTCO CLI DEALER ===" -ForegroundColor Cyan
Write-Host "Watching: $cmdFile" -ForegroundColor DarkGray
Write-Host "Output:   $outFile" -ForegroundColor DarkGray
Write-Host "Press Ctrl+C to stop." -ForegroundColor DarkGray
Write-Host ""

# Clear stale state
if (Test-Path $cmdFile) { Remove-Item $cmdFile -Force }
if (Test-Path $lockFile) { Remove-Item $lockFile -Force }
"DEALER_READY" | Out-File $outFile -Encoding utf8 -NoNewline:$false

while ($true) {
    if (Test-Path $cmdFile) {
        $raw = Get-Content $cmdFile -Raw -ErrorAction SilentlyContinue
        if ($raw) {
            $cmd = $raw.Trim()
        } else {
            $cmd = ""
        }

        if ($cmd -ne "") {
            "RUNNING" | Out-File $lockFile -Encoding utf8

            Write-Host "[$(Get-Date -Format 'HH:mm:ss')] >> $cmd" -ForegroundColor Green

            # Remove command file immediately so we don't re-run
            Remove-Item $cmdFile -Force

            try {
                # Use Start-Process to capture output properly
                $tempOut = "$root\cli_temp_out.txt"
                $proc = Start-Process -FilePath $exe -ArgumentList $cmd.Split(' ') `
                    -NoNewWindow -Wait -PassThru `
                    -RedirectStandardOutput $tempOut `
                    -RedirectStandardError "$root\cli_temp_err.txt"

                $result = ""
                if (Test-Path $tempOut) {
                    $result = Get-Content $tempOut -Raw -ErrorAction SilentlyContinue
                    Remove-Item $tempOut -Force -ErrorAction SilentlyContinue
                }
                if (Test-Path "$root\cli_temp_err.txt") {
                    $errContent = Get-Content "$root\cli_temp_err.txt" -Raw -ErrorAction SilentlyContinue
                    if ($errContent) { $result += "`nSTDERR: $errContent" }
                    Remove-Item "$root\cli_temp_err.txt" -Force -ErrorAction SilentlyContinue
                }

                if (-not $result) { $result = "OK|NO_OUTPUT" }
                $result | Out-File $outFile -Encoding utf8
                Write-Host $result -ForegroundColor Gray
            }
            catch {
                "ERROR|$($_.Exception.Message)" | Out-File $outFile -Encoding utf8
                Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
            }

            if (Test-Path $lockFile) { Remove-Item $lockFile -Force }
            Write-Host "[$(Get-Date -Format 'HH:mm:ss')] << Done" -ForegroundColor DarkGray
        }
        else {
            # Empty file, clean up
            Remove-Item $cmdFile -Force -ErrorAction SilentlyContinue
        }
    }
    Start-Sleep -Milliseconds 500
}
