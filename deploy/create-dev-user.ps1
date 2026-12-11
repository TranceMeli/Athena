<#
  Creates the test user for local development (registration, confirmation through the dev mail, login test).
  For development only: needs the running API in the environment "Development" (mails end up as files in
  api/src/Athena.Api/.dev-mail). The credentials are in deploy/dev-test-account.md.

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
    # The CSRF token is bound to the sign-in state: fetch a fresh one before every write.
    $csrf = (Invoke-RestMethod -Uri "$ApiBase/api/auth/csrf" -WebSession $session).token
    Invoke-RestMethod -Method Post -Uri "$ApiBase$path" -WebSession $session `
        -ContentType 'application/json' -Headers @{ 'X-XSRF-TOKEN' = $csrf } `
        -Body ($body | ConvertTo-Json)
}

# 1. Register (also answers 202 when the address already exists).
try {
    Invoke-AthenaPost '/api/auth/register' @{
        email = $email; password = $password; username = $username
        displayName = $displayName; acceptTerms = $true
    } | Out-Null
    Write-Host 'Registrierung gesendet.'
} catch {
    $status = [int]$_.Exception.Response.StatusCode
    if ($status -eq 409) {
        Write-Host "Username '$username' is already taken (the account probably exists)."
    } else {
        throw
    }
}

# 2. Confirm through the link from the latest dev mail (if there is one).
$mail = Get-ChildItem -Path $mailDir -Filter "*-$email.txt" -ErrorAction SilentlyContinue |
    Sort-Object Name | Select-Object -Last 1
if ($mail) {
    $text = Get-Content -Raw $mail.FullName
    if ($text -match 'confirm-email\?userId=(?<id>[0-9a-f-]{36})&token=(?<token>[A-Za-z0-9_-]+)') {
        try {
            Invoke-AthenaPost '/api/auth/confirm-email' @{ userId = $Matches['id']; token = $Matches['token'] } | Out-Null
            Write-Host 'Email address confirmed.'
        } catch {
            Write-Host 'Confirmation not needed or the link is no longer valid.'
        }
    }
}

# 3. Login testen.
$me = Invoke-AthenaPost '/api/auth/login' @{ email = $email; password = $password }
Write-Host "Login ok: $($me.email) (@$($me.profile.username))"
Write-Host 'Credentials: see deploy/dev-test-account.md'
