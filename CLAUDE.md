# CLAUDE.md

Instructions for Claude Code in this repository. Read this fully at the start of every session.

## FIRST THING EVERY SESSION

When the user says "continue", "next", "where were we", "lets continue" or anything similar:

1. Read `docs/STATUS.md` (the handoff: what is built, tested, left, and the agreed next step).
2. Run `git status` and `git log --oneline -8`, and compare with STATUS.md. If they disagree, say so and trust git.
3. Tell the user in a few lines where things stand, then **recommend one next step** from STATUS.md. Do not hand them a menu.
4. When a chunk of work is done (or the user says "update the status"), update `docs/STATUS.md` and remind the user to commit and push it. Docs are not code, so you may edit them.

Other docs: `docs/PAYMENTS.md` (payment design and how it is built), `docs/SETUP.md` (new machine setup), `docs/legacy-app-notes.md` (the old FastAPI/React app notes).

## How to work with the owner (applies to all code)

The owner is learning C#/.NET and Angular by doing. This is the most important section.

- **Do NOT edit or create code files.** Show the code in chat. The owner types it and runs every command.
  - A file they do not have yet: show the WHOLE file and say which folder it goes in.
  - Edits to an existing file: name the file and the line numbers (or show the exact old and new text).
  - After they say "done", "check my files" or "try check": read the files read-only, list exact line fixes (they make typos like `TaskCancelledException`, `SaveChangeAsync`, `Reqeust`), and you may run a build to verify. Build into a temp output folder (`dotnet build -o "$TEMP/..."`, `ng build --output-path "$TEMP/..."`) so the running app is not disturbed.
  - Never run installs, scaffolds, `git commit`, `git push` or system updates unprompted.
- **One-time exceptions:** if they say "do it for me" / "fix it for me", edit just that, once, then go back to show-only.
- **The payment gateway code is always show-and-explain, never edited by Claude.** It is their learning goal.
- Docs and memory notes may be written freely.
- Give each PowerShell command in its own fenced block (a block with `Read-Host` swallows the next pasted line). The shell is PowerShell on Windows.
- Explain syntax with a small example and no jargon ("what does `??=` / `null!` / a `when` filter mean?" is normal). Short answers. Tables for flows.
- Never put real secrets or personal details in chat. Remind them to crop screenshots that show bank account numbers.
- Mobile-only UI requests must NOT change the desktop layout. If the scope is unclear, ask.
- Always write best-practice code with proper error handling. Never let errors fail silently; show friendly messages and never expose raw error details to the client.

## UI rules (two of the three admins are elderly)

- Buttons always have a visible text label (icon plus words). Tooltips (`title`) are a desktop bonus only.
- Big text (root font 18px), tap targets 44px or more, high contrast, never colour alone (icon plus words).
- Multi-step tasks are wizards: one question per screen, "Step 2 of 3", a summary before saving.
- Plain wording ("Record payment", not "Create payment session"). Errors say what to fix.
- **Loading = skeleton placeholders** (`shared/ui/skeleton-cards`), never "Loading…" text. Keep a screen-reader "Loading" text.
- Extract any repeated UI into a shared component instead of copy-pasting.
- Test idea: have the other admins do one task unassisted.

## Project overview

JMR Portal is a management system for a small tuition and Quran-reading service. It tracks parents, their children, and monthly fees, and now takes online payments.

### Domain rules

- Services live in the `ServiceTypes` table (add a service by inserting a row, no code change). Current two: **Quran reading** RM 30/month + RM 20 registration, **Tuition and Quran reading** RM 200/month + RM 50 registration.
- A child cannot take two services of the same `ExclusiveGroup` (Quran and Tuition+Quran are both group `lesson`).
- A parent has many children. Children are never deleted (`IsActive` toggle) so payment history stays.
- Registration fee is per child per service, paid once. `ChildService.FirstChargeMonth` is the first MONTHLY fee month (admin picks "next month" or "this month" at registration).
- **What is owed is calculated, never stored:** months from `FirstChargeMonth` to the current month (Malaysia time, UTC+8) minus months that have a live (not voided) fee line. Price = `MonthlyFeeOverride ?? ServiceType.MonthlyFee`.
- Parents may pay ahead, up to 12 months from the current month.
- Roles: `superadmin` (the developer; everything, creates admins), `admin` (the owner and staff; parents, children, payments), `user` (a parent, own data only).
- Parent sign-in: admin registers the parent, the parent activates with a 6-digit code, then signs in with phone or email plus password.

## Repository map

| Folder | What |
|---|---|
| `api/` | **Active backend.** ASP.NET Core (net10.0) Web API, EF Core 10 + Npgsql, Identity. Namespace `api`. |
| `web/` | **Active frontend.** Angular 21, Tailwind v4, signals, OnPush, lazy `loadComponent` routes. |
| `backend/`, `frontend/`, `db/` | **Legacy** FastAPI + React app, still deployed until cutover. Do not touch. The deploy workflow triggers on `backend/**` and `db/**` pushes to `main`. |
| `docs/` | Handoff and design docs (see above). |

Branch for the rewrite: `angular-frontend`.

### api/ layout

`Controllers/` thin controllers (primary-constructor injection). `Auth/` token, refresh token, activation, login guard. `Data/` entities, `AppDbContext`, `DevSeeder`. `Payments/` calculator, confirmer, reconciler, ToyyibPay client, bill text. `Migrations/` EF migrations.

### web/src/app layout

`core/` (auth, parents, payments: services + models + `bill.ts`), `features/admin/*` and `features/home/*` (screens), `shared/layout/*` (admin and home layouts), `shared/ui/*` (Button, FormField, SkeletonCards, BillSummary, PaymentLines).

## Tech stack and key facts

- API on http://localhost:5080, Angular on http://localhost:4200 with `web/proxy.conf.json` forwarding `/api`.
- Login: `POST /api/auth/login` body `{identifier, password, portal, challengeToken?}`, **portal is `"admin"` or `"home"`** (not "parent"). Returns `{accessToken, user}`. Access token (15 min) is kept in memory; refresh token (7 days) is an HttpOnly cookie `jmr_refresh` (Path `/api/auth`, SameSite=Strict). Errors carry `code`: `invalid_credentials` (401), `challenge_required` (403), `too_many_attempts` (429), `busy` (503). JWT claims are not remapped (`MapInboundClaims = false`: use `"sub"`, `"role"`).
- Two sides: `/home` (parents, `/home/my/...`) and `/admin`. Separate sign-in, role-checked on the server on every endpoint. A parent may only ever see their own data (answer 404 for someone else's reference).
- Rate limiting policies: `login` (10/min/IP), `callback` (60/min/IP), `check` (30/min/IP). The limiter runs before authentication, so it partitions by IP.
- Online payments: ToyyibPay (FPX). Sandbox `dev.toyyibpay.com`, production `toyyibpay.com`. See `docs/PAYMENTS.md`.
- Database: PostgreSQL (local dev DB `jmr_api_dev`). Schema by EF Core migrations; the owner runs `Add-Migration` / `Update-Database` in Visual Studio's Package Manager Console. `db/` is legacy.
- Secrets live in .NET user secrets locally and environment variables on the server. Never in git. Keys are listed in `docs/SETUP.md`.
- Planned (not built): Resend email, Cloudflare Turnstile, Cloudflare Tunnel, k3s on the server `Project-RN`, Angular PWA then Capacitor mobile apps. Details in `docs/STATUS.md`.

## Coding conventions

**API (C#)**
- The server calculates every amount and status. The browser only says what to pay. Line `Amount` is a copy of the price at payment time.
- Idempotency: the screen makes one random `RequestId` per pay attempt and resends the same one on retry. Unique indexes in the database back this up.
- Changing a payment's status uses one atomic `ExecuteUpdate ... WHERE Status = Pending`. Zero rows updated means someone else got there first (`duplicate`).
- Errors are JSON `{ code: "snake_case" }` with a sensible HTTP status. Never leak exception text to clients.
- Parameterised queries only. Validate input at the boundary (data annotations on request records).
- Options classes are validated on start (`ValidateOnStart`).
- ToyyibPay answers HTTP 200 even for errors, so always check the body.

**Web (Angular)**
- Standalone components, signals, `ChangeDetectionStrategy.OnPush`, `@if/@for/@switch` blocks (note: it is `} @else {`, a missing `@` gives a confusing "Unclosed block" error).
- Services return Promises (`firstValueFrom`), screens use `signal()` and `computed()`.
- Handle every API failure with a plain message and a way to retry.
- Home/admin screens that wait for data show `app-skeleton-cards`.

### Design system (Tailwind v4 tokens in `web/src/styles.css`)

`primary #4f8c5c`, `primary-dark #3d6e48`, `page #4f8c5c`, `surface #2a4f35`, `surface-raised #3d6e48`, `accent #86efac`. Cards: `bg-surface border border-surface-raised rounded-xl`. Inputs: class `field-input`.

**Gotcha:** `primary` and `page` are the same colour. A `bg-primary` button sitting directly on the page is invisible. Use it only inside cards (surface). On the page use `bg-accent text-surface` or `bg-surface-raised`.

## Commands

```powershell
# API (from repo root). The owner usually runs it from Visual Studio.
dotnet run --project api
dotnet build api

# Web
cd web
npm install
npm start          # ng serve on :4200
npm run build

# Database (psql). Local dev DB is jmr_api_dev.
psql -U jmr -d jmr_api_dev
```

Always wrap production data edits in a transaction (`BEGIN` ... `COMMIT` / `ROLLBACK`).
