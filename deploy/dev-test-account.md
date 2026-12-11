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

## Creating the account (again)

If the database is empty or was set up anew, this script creates the account (the API must be running, environment `Development`):

```powershell
powershell -File deploy/create-dev-user.ps1
```

The script registers the account, confirms the email address through the dev mail file in `api/src/Athena.Api/.dev-mail` and checks the login. It is safe to run several times.
