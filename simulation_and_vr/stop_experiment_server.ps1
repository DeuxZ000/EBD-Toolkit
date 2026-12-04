# Stops the local experiment stack started by start_experiment_server.ps1.
# Kills cloudflared and whatever listens on the HTTP/WSS ports.

param(
    [int]$HttpPort = 8080,
    [int]$WssPort = 8010
)

$ErrorActionPreference = "SilentlyContinue"

Write-Host "Stopping Cloudflare tunnels..." -ForegroundColor Cyan
Get-Process cloudflared | Stop-Process -Force

foreach ($port in @($HttpPort, $WssPort)) {
    $conns = Get-NetTCPConnection -State Listen -LocalPort $port
    foreach ($procId in ($conns.OwningProcess | Sort-Object -Unique)) {
        if ($procId) {
            Write-Host "Stopping process $procId on port $port..." -ForegroundColor Cyan
            Stop-Process -Id $procId -Force
        }
    }
}

Write-Host "Stopped." -ForegroundColor Green
