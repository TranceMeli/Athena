# Starts ATHENA locally: API (8081) and Nuxt (3000), if they are not running yet, and then opens the browser.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Test-Port([int]$port) {
    [bool](Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
}

function Wait-Url([string]$url, [int]$seconds) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) {
        try { if ((Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 5).StatusCode -lt 500) { return $true } } catch { }
        Start-Sleep -Seconds 2
    }
    return $false
}

$pg = Get-Service -Name 'postgresql*' -ErrorAction SilentlyContinue | Select-Object -First 1
if ($pg -and $pg.Status -ne 'Running') {
    Write-Host 'PostgreSQL is not running. Please start the service (administrator rights needed).' -ForegroundColor Yellow
}

if (-not (Test-Port 8081)) {
    Write-Host 'Starting API ...'
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Start-Process -FilePath 'dotnet' -ArgumentList 'run', '--no-launch-profile', '--urls', 'http://localhost:8081' `
        -WorkingDirectory (Join-Path $root 'api\src\Athena.Api') -WindowStyle Minimized
}

if (-not (Test-Port 3000)) {
    Write-Host 'Starting website ...'
    Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', 'npm run dev' -WorkingDirectory (Join-Path $root 'web') -WindowStyle Minimized
}

Write-Host 'Waiting for the application ...'
if (Wait-Url 'http://localhost:3000/' 180) {
    Start-Process 'http://localhost:3000/'
} else {
    Write-Host 'The website is not responding. See the opened console windows.' -ForegroundColor Red
    Read-Host 'Press Enter to close'
}
