# Starts the local experiment stack:
#   - static WebGL server on 8080
#   - Ubiq RoomServer (WSS) on 8010
#   - two Cloudflare quick tunnels (page + WSS)
# and prints the final participant link.
#
# Run:  powershell -ExecutionPolicy Bypass -File start_experiment_server.ps1
#
# Optional:
#   -Roles "1,1,0"        role composition (doctor,nurse,coordinator)
#   -BuildDir "..."       WebGL build folder
#   -ServerDir "..."      folder holding cert.pem / key.pem / config/local.json

param(
    [string]$BuildDir = "C:\Users\zhuo\EBD-Toolkit\simulation_and_vr\unity_files\WebGL",
    [string]$ServerDir = "C:\EBD-Server\ubiq-wss",
    [string]$Roles = "2,2,1",
    [int]$HttpPort = 8080,
    [int]$WssPort = 8010
)

$ErrorActionPreference = "Stop"

$npx = "C:\Program Files\nodejs\npx.cmd"
$cloudflared = "C:\Program Files (x86)\cloudflared\cloudflared.exe"
$openssl = "C:\Program Files\Git\usr\bin\openssl.exe"

function Test-Port([int]$port) {
    return [bool](Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
}

function Wait-Port([int]$port, [int]$seconds = 40) {
    for ($i = 0; $i -lt $seconds; $i++) {
        if (Test-Port $port) { return $true }
        Start-Sleep -Seconds 1
    }
    return $false
}

# ---------------------------------------------------------------------------
# 1. Persistent RoomServer folder + self-signed certificate
# ---------------------------------------------------------------------------
New-Item -ItemType Directory -Force $ServerDir | Out-Null
New-Item -ItemType Directory -Force (Join-Path $ServerDir "config") | Out-Null

$cert = Join-Path $ServerDir "cert.pem"
$key = Join-Path $ServerDir "key.pem"

if (-not (Test-Path $cert) -or -not (Test-Path $key)) {
    Write-Host "Generating self-signed certificate for localhost..." -ForegroundColor Cyan
    $oldEap = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & $openssl req -x509 -newkey rsa:2048 -nodes `
        -keyout $key -out $cert -days 365 `
        -subj "/CN=localhost" `
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" 2>&1 | Out-Null
    $ErrorActionPreference = $oldEap
    if (-not (Test-Path $cert)) { throw "Failed to generate certificate in $ServerDir" }
}

$configPath = Join-Path $ServerDir "config\local.json"
$config = @{
    roomserver = @{
        wss = @{
            port = $WssPort
            cert = ($cert -replace '\\', '/')
            key  = ($key -replace '\\', '/')
        }
    }
} | ConvertTo-Json -Depth 5

[IO.File]::WriteAllText($configPath, $config, (New-Object Text.UTF8Encoding $false))

# ---------------------------------------------------------------------------
# 2. Static server on 8080
# ---------------------------------------------------------------------------
if (-not (Test-Port $HttpPort)) {
    Write-Host "Starting static server on $HttpPort..." -ForegroundColor Cyan
    $serveOut = Join-Path $env:TEMP "serve-$HttpPort.log"
    $serveErr = Join-Path $env:TEMP "serve-$HttpPort.err"
    Start-Process -FilePath $npx `
        -ArgumentList "-y", "serve", $BuildDir, "-l", "$HttpPort" `
        -RedirectStandardOutput $serveOut -RedirectStandardError $serveErr `
        -WindowStyle Hidden | Out-Null
    if (-not (Wait-Port $HttpPort)) {
        throw "Static server did not start on $HttpPort. See $serveOut / $serveErr"
    }
} else {
    Write-Host "Static server already running on $HttpPort." -ForegroundColor Green
}

# ---------------------------------------------------------------------------
# 3. Ubiq RoomServer (WSS) on 8010
# ---------------------------------------------------------------------------
if (-not (Test-Port $WssPort)) {
    Write-Host "Starting Ubiq RoomServer on $WssPort..." -ForegroundColor Cyan
    $rsOut = Join-Path $ServerDir "roomserver.log"
    $rsErr = Join-Path $ServerDir "roomserver.err"
    Start-Process -FilePath $npx `
        -ArgumentList "-y", "@ucl-vr/ubiq-server" `
        -WorkingDirectory $ServerDir `
        -RedirectStandardOutput $rsOut -RedirectStandardError $rsErr `
        -WindowStyle Hidden | Out-Null
    if (-not (Wait-Port $WssPort)) {
        throw "RoomServer did not start on $WssPort. See $rsOut / $rsErr"
    }
} else {
    Write-Host "RoomServer already running on $WssPort." -ForegroundColor Green
}

# ---------------------------------------------------------------------------
# 4. Cloudflare tunnels (restart to get fresh, readable URLs)
# ---------------------------------------------------------------------------
Get-Process cloudflared -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 1

$wssOut = Join-Path $env:TEMP "cf-wss.log"
$wssErr = Join-Path $env:TEMP "cf-wss.err"
$pageOut = Join-Path $env:TEMP "cf-page.log"
$pageErr = Join-Path $env:TEMP "cf-page.err"
foreach ($f in @($wssOut, $wssErr, $pageOut, $pageErr)) {
    Remove-Item $f -Force -ErrorAction SilentlyContinue
}

Write-Host "Starting Cloudflare tunnels..." -ForegroundColor Cyan
Start-Process -FilePath $cloudflared `
    -ArgumentList "tunnel", "--url", "https://localhost:$WssPort", "--no-tls-verify" `
    -RedirectStandardOutput $wssOut -RedirectStandardError $wssErr -WindowStyle Hidden | Out-Null

Start-Process -FilePath $cloudflared `
    -ArgumentList "tunnel", "--url", "http://localhost:$HttpPort" `
    -RedirectStandardOutput $pageOut -RedirectStandardError $pageErr -WindowStyle Hidden | Out-Null

$wssUrl = $null
$pageUrl = $null
for ($i = 0; $i -lt 45; $i++) {
    Start-Sleep -Seconds 1
    if (-not $wssUrl) {
        $m = (Get-Content $wssOut, $wssErr -Raw -ErrorAction SilentlyContinue |
              Select-String -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -AllMatches).Matches.Value
        $wssUrl = $m | Select-Object -First 1
    }
    if (-not $pageUrl) {
        $m = (Get-Content $pageOut, $pageErr -Raw -ErrorAction SilentlyContinue |
              Select-String -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -AllMatches).Matches.Value
        $pageUrl = $m | Select-Object -First 1
    }
    if ($wssUrl -and $pageUrl) { break }
}

if (-not $wssUrl -or -not $pageUrl) {
    throw "Could not read the tunnel URLs. Check $wssErr and $pageErr"
}

$wssHost = ([Uri]$wssUrl).Host
$pageHost = ([Uri]$pageUrl).Host
$link = "https://$pageHost/?ws=$wssHost&roles=$Roles"

# Cloudflare quick-tunnel DNS is sometimes cached as NXDOMAIN locally.
ipconfig /flushdns | Out-Null

$linkFile = Join-Path $ServerDir "last_link.txt"
[IO.File]::WriteAllText($linkFile, $link, (New-Object Text.UTF8Encoding $false))

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " Experiment server is running" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Write-Host " Page tunnel : $pageUrl"
Write-Host " WSS tunnel  : $wssUrl"
Write-Host ""
Write-Host " Participant link:" -ForegroundColor Yellow
Write-Host $link -ForegroundColor Yellow
Write-Host ""
Write-Host " Local check   : http://localhost:$HttpPort/?ws=$wssHost&roles=$Roles"
Write-Host ""
Write-Host " Keep this machine awake. Stop with stop_experiment_server.ps1" -ForegroundColor DarkGray
