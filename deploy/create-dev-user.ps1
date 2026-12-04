<#
  Legt den Test-Benutzer fuer die lokale Entwicklung an (Registrierung, Bestaetigung ueber die Dev-Mail, Login-Test).
  Nur fuer die Entwicklung: braucht die laufende API in der Umgebung "Development" (Mails landen als Dateien in
  api/src/Athena.Api/.dev-mail). Die Zugangsdaten stehen in deploy/dev-test-account.md.

  Aufruf:  powershell -File deploy/create-dev-user.ps1
#>
param(
    [string]$ApiBase = 'http://localhost:8081'
)

$ErrorActionPreference = 'Stop'

$email = 'test@example.com'
$password = 'Athena-Dev-7k2Qm9xP'
$username = 'testartist'
$displayName = 'Test Artist'
$mailDir = Join-Path $PSScriptRoot '..\api\src\Athena.Api\.dev-mail'

$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession

function Invoke-AthenaPost([string]$path, $body) {
    # Das CSRF-Token ist an den Anmeldezustand gebunden: vor jedem Schreibzugriff frisch holen.
    $csrf = (Invoke-RestMethod -Uri "$ApiBase/api/auth/csrf" -WebSession $session).token
    Invoke-RestMethod -Method Post -Uri "$ApiBase$path" -WebSession $session `
        -ContentType 'application/json' -Headers @{ 'X-XSRF-TOKEN' = $csrf } `
        -Body ($body | ConvertTo-Json)
}

# 1. Registrieren (antwortet auch bei bereits vorhandener Adresse mit 202).
try {
    Invoke-AthenaPost '/api/auth/register' @{
        email = $email; password = $password; username = $username
        displayName = $displayName; acceptTerms = $true
    } | Out-Null
    Write-Host 'Registrierung gesendet.'
} catch {
    $status = [int]$_.Exception.Response.StatusCode
    if ($status -eq 409) {
        Write-Host "Benutzername '$username' ist schon vergeben (Konto existiert vermutlich)."
    } else {
        throw
    }
}

# 2. Bestaetigung ueber den Link aus der neuesten Dev-Mail (falls es eine gibt).
$mail = Get-ChildItem -Path $mailDir -Filter "*-$email.txt" -ErrorAction SilentlyContinue |
    Sort-Object Name | Select-Object -Last 1
if ($mail) {
    $text = Get-Content -Raw $mail.FullName
    if ($text -match 'confirm-email\?userId=(?<id>[0-9a-f-]{36})&token=(?<token>[A-Za-z0-9_-]+)') {
        try {
            Invoke-AthenaPost '/api/auth/confirm-email' @{ userId = $Matches['id']; token = $Matches['token'] } | Out-Null
            Write-Host 'E-Mail-Adresse bestaetigt.'
        } catch {
            Write-Host 'Bestaetigung nicht noetig oder Link nicht mehr gueltig.'
        }
    }
}

# 3. Login testen.
$me = Invoke-AthenaPost '/api/auth/login' @{ email = $email; password = $password }
Write-Host "Login ok: $($me.email) (@$($me.profile.username))"
Write-Host 'Zugangsdaten: siehe deploy/dev-test-account.md'
