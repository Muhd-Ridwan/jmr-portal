# Setup on a new machine

Everything below uses PowerShell on Windows. The code is in git; **secrets and the database are not**, so you recreate them.

## 1. Install

- Git, and sign in to GitHub (repo `Muhd-Ridwan/jmr-portal`).
- **.NET SDK 10 or newer** (the API targets `net10.0`; the previous machine had SDK 11.0.101). Visual Studio 2026 Community is what the owner uses.
- **Node 24** (previous machine 24.22.1) and npm.
- **PostgreSQL 18** (any recent version works) and pgAdmin or psql.
- Optional: `dotnet tool install --global dotnet-ef` if you prefer the CLI to Visual Studio's Package Manager Console.
- Optional, for testing the real ToyyibPay callback: `winget install Cloudflare.cloudflared`.

## 2. Get the code

```powershell
git clone https://github.com/Muhd-Ridwan/jmr-portal.git
cd jmr-portal
git checkout angular-frontend
```

(The branch must have been pushed from the old machine first.)

## 3. Database

Create a role and an empty database (pick your own password; do not commit it):

```powershell
psql -U postgres -c "CREATE USER jmr WITH PASSWORD 'choose-a-password';"
psql -U postgres -c "CREATE DATABASE jmr_api_dev OWNER jmr;"
```

Create all tables from the EF migrations (from the repo root):

```powershell
dotnet ef database update --project api
```

(or `Update-Database` in Visual Studio's Package Manager Console with the `api` project selected).

The service types are **not** seeded by the migrations. Insert them once:

```sql
INSERT INTO "ServiceTypes" ("Name","Description","MonthlyFee","RegistrationFee","ExclusiveGroup","IsActive","CreatedAt")
VALUES ('Quran reading', NULL, 30, 20, 'lesson', true, now()),
       ('Tuition and Quran reading', NULL, 200, 50, 'lesson', true, now());
```

The three roles (`superadmin`, `admin`, `user`) and the first superadmin are created at startup in Development by `DevSeeder` from the `Seed:*` secrets below.

### Alternative: copy the old machine's data

On the old machine:

```powershell
pg_dump -U jmr -Fc jmr_api_dev -f jmr_api_dev.dump
```

Copy the file to the new machine privately (never commit it; it holds test users and hashed passwords), then:

```powershell
pg_restore -U jmr -d jmr_api_dev --no-owner jmr_api_dev.dump
```

## 4. Secrets (.NET user secrets, from the repo root)

The project already has a `UserSecretsId`. Set each key (values are yours; `Jwt:Key` should be a long random string):

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=jmr_api_dev;Username=jmr;Password=choose-a-password;Maximum Pool Size=10" --project api
```

```powershell
dotnet user-secrets set "Jwt:Key" "<a long random string, 64+ characters>" --project api
```

```powershell
dotnet user-secrets set "Seed:AdminEmail" "<your admin email>" --project api
```

```powershell
dotnet user-secrets set "Seed:AdminPassword" "<at least 8 characters>" --project api
```

```powershell
dotnet user-secrets set "ToyyibPay:SecretKey" "<sandbox user secret key>" --project api
```

```powershell
dotnet user-secrets set "ToyyibPay:CategoryCode" "<sandbox category code>" --project api
```

Get the two ToyyibPay values from your **sandbox** account at `dev.toyyibpay.com` (a separate account from production; create a category there). Non-secret settings (issuer, audience, return and callback URLs, sandbox base URL) are already in `api/appsettings*.json`. On the production server the same keys are environment variables written with double underscores (for example `ToyyibPay__SecretKey`, `ConnectionStrings__Default`).

## 5. Run

```powershell
dotnet run --project api
```

API: http://localhost:5080 (health: `/api/health`).

```powershell
cd web
npm install
npm start
```

Web: http://localhost:4200 (it forwards `/api` to the API through `web/proxy.conf.json`).

## 6. First checks

- Sign in at http://localhost:4200/admin/sign-in with the seeded admin.
- Register a test parent and child (admin wizard). In Development the activation code is printed in the API console. Activate at `/home/activate`, then sign in at `/home/sign-in` with the phone or email and password.
- Pay online in the sandbox. On the ToyyibPay sandbox bank page use the Success button. The result page confirms it by itself (no callback needed).

## Testing the real ToyyibPay callback (optional)

ToyyibPay cannot reach `localhost`. Run `cloudflared tunnel --url http://localhost:5080`, set `ToyyibPay:CallbackUrl` as a user secret to `https://<random>.trycloudflare.com/api/payments/toyyibpay/callback`, restart the API and pay a NEW bill (the callback URL is sent when the bill is created). Remove the secret afterwards. Details in `docs/STATUS.md`.

## Useful SQL

```sql
-- latest payments and their state
SELECT "Reference","Status","Method","TotalAmount","ExpiresAt" FROM "PaymentSessions" ORDER BY "Id" DESC LIMIT 10;
-- what the callback endpoint decided
SELECT "ReceivedAt","Reference","HashValid","Outcome","Note" FROM "PaymentCallbackLogs" ORDER BY "Id" DESC LIMIT 10;
-- email jobs waiting
SELECT "Type","Status","Attempts" FROM "OutboxMessages" ORDER BY "Id" DESC LIMIT 10;
```

Always wrap data edits in `BEGIN; ... COMMIT;` (or `ROLLBACK;`).
