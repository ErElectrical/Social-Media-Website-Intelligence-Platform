
# Start-CdpChrome.ps1
# Starts a separate Chrome instance with Chrome DevTools Protocol enabled.

$ErrorActionPreference = "Stop"

# CDP configuration
$debuggingPort = 9222
$profilePath = Join-Path $env:TEMP "SocialWebIntelligence-CDP"
$debuggingEndpoint = "http://127.0.0.1:$debuggingPort"

# Locate Google Chrome.
$chromePaths = @(
    "$env:ProgramFiles\Google\Chrome\Application\chrome.exe",
    "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe",
    "$env:LOCALAPPDATA\Google\Chrome\Application\chrome.exe"
)

$chromePath = $chromePaths |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1

if (-not $chromePath) {
    throw "Google Chrome was not found. Please check its installation path."
}

# Check whether CDP is already running.
try {
    $existingBrowser = Invoke-RestMethod `
        -Uri "$debuggingEndpoint/json/version" `
        -TimeoutSec 3

    Write-Host "Chrome CDP is already running." -ForegroundColor Yellow
    Write-Host "Browser: $($existingBrowser.Browser)"
    return
}
catch {
    # No CDP endpoint found. Continue with browser startup.
}

# Create an isolated browser profile.
New-Item -ItemType Directory -Force -Path $profilePath | Out-Null

Write-Host "Starting Chrome with CDP enabled..." -ForegroundColor Cyan

# Start Chrome with remote debugging.
Start-Process -FilePath $chromePath -ArgumentList @(
    "--remote-debugging-port=$debuggingPort",
    "--user-data-dir=`"$profilePath`"",
    "--no-first-run",
    "--no-default-browser-check"
)

# Wait for the CDP endpoint to become available.
$connected = $false

for ($attempt = 1; $attempt -le 20; $attempt++) {
    Start-Sleep -Seconds 1

    try {
        $browserInfo = Invoke-RestMethod `
            -Uri "$debuggingEndpoint/json/version" `
            -TimeoutSec 2

        $connected = $true
        break
    }
    catch {
        # Chrome may still be starting.
    }
}

if (-not $connected) {
    throw "Chrome started, but the CDP endpoint did not become available."
}

Write-Host ""
Write-Host "Chrome CDP started successfully." -ForegroundColor Green
Write-Host "Browser: $($browserInfo.Browser)"
Write-Host "Endpoint: $debuggingEndpoint"
Write-Host "Profile: $profilePath"
Write-Host ""
Write-Host "Keep this Chrome window open while running the C# test."
