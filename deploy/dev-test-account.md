# Test-Konto für die lokale Entwicklung

**Nur für die lokale Entwicklung.** Das Konto existiert nur in der Entwicklungsdatenbank auf diesem Rechner. Diese Zugangsdaten niemals in einer Produktions- oder Staging-Umgebung verwenden.

| Feld | Wert |
|---|---|
| E-Mail-Adresse | `test@example.com` |
| Passwort | `Athena-Dev-7k2Qm9xP` |
| Benutzername | `testartist` |
| Künstlername | Test Artist |
| Rolle | `User` |

Anmelden unter <http://localhost:3000/login>.

## Konto (neu) anlegen

Falls die Datenbank leer ist oder neu aufgesetzt wurde, legt dieses Skript das Konto an (API muss laufen, Umgebung `Development`):

```powershell
powershell -File deploy/create-dev-user.ps1
```

Das Skript registriert das Konto, bestätigt die E-Mail-Adresse über die Dev-Mail-Datei in `api/src/Athena.Api/.dev-mail` und prüft den Login. Es kann gefahrlos mehrfach laufen.
