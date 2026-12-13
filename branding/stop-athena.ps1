# Stops the locally running API (8081) and website (3100).
foreach ($port in 8081, 3100) {
    Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
}
Write-Host 'ATHENA beendet.'
