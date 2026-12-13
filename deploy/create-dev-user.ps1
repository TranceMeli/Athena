<#
  Creates the test user for local development (registration, confirmation through the dev mail, login test).
  For development only: needs the running API in the environment "Development" (mails end up as files in
  api/src/Athena.Api/.dev-mail). The credentials are in deploy/dev-test-account.md.

  Usage:   powershell -File deploy/create-dev-user.ps1
           powershell -File deploy/create-dev-user.ps1 -Admin   (creates the admin account and assigns the Admin role)
#>
param(
    [string]$ApiBase = 'http://localhost:8081',
    [switch]$Admin
)

$ErrorActionPreference = 'Stop'

if ($Admin) {
    $email = 'admin@example.com'
    $password = 'Athena-Admin-4vR8nT2w'
    $username = 'athena-admin'
    $displayName = 'Athena Admin'
} else {
    $email = 'test@example.com'
    $password = 'Athena-Dev-7k2Qm9xP'
    $username = 'testartist'
    $displayName = 'Test Artist'
}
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
    Write-Host 'Registration sent.'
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

# 3. Admin only: assign the role directly in the local development database.
if ($Admin) {
    $psql = 'C:\Program Files\PostgreSQL\19\bin\psql.exe'
    $env:PGPASSWORD = 'change-me-local-only'
    $sql = "insert into user_roles (user_id, role_id) select u.id, r.id from users u, roles r where u.email = '$email' and r.name = 'Admin' on conflict do nothing;"
    & $psql -h localhost -U athena -d athena -c $sql
    Write-Host 'Admin role assigned.'
}

# 4. Test the login.
$me = Invoke-AthenaPost '/api/auth/login' @{ email = $email; password = $password }
Write-Host "Login ok: $($me.email) (@$($me.profile.username))"
Write-Host 'Credentials: see deploy/dev-test-account.md'
