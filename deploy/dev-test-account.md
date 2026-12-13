# Test account for local development

**For local development only.** The account exists only in the development database on this machine. Never use these credentials in a production or staging environment.

| Field | Value |
|---|---|
| Email address | `test@example.com` |
| Password | `Athena-Dev-7k2Qm9xP` |
| Username | `testartist` |
| Artist name | Test Artist |
| Role | `User` |

Sign in at <http://localhost:3000/login>.

## Admin account (local development)

| Field | Value |
|---|---|
| Email address | `admin@example.com` |
| Password | `Athena-Admin-4vR8nT2w` |
| Username | `athena-admin` |
| Role | `Admin` |

Admin endpoints (`/admin/reports`, `/admin/audit`) require two-step verification: after signing in, switch on MFA on the account page (authenticator app) and sign in again.

Create it (the API must be running, environment `Development`); the script also assigns the role directly in the local database:

```powershell
powershell -File deploy/create-dev-user.ps1 -Admin
```

## Creating the account (again)

If the database is empty or was set up anew, this script creates the account (the API must be running, environment `Development`):

```powershell
powershell -File deploy/create-dev-user.ps1
```

The script registers the account, confirms the email address through the dev mail file in `api/src/Athena.Api/.dev-mail` and checks the login. It is safe to run several times.
