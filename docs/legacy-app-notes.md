# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

JMR Portal is an admin management system for a small tuition and Quran-reading service. It tracks parents, their children, and monthly fees.

### Domain Rules

- **Two service tiers (extensible via `service_types` table — no code changes needed to add new services):**
  - Quran reading only: RM 30/month + RM 20 one-time registration
  - Tuition + Quran reading: RM 200/month + RM 50 one-time registration
- A parent can have multiple children. Children are always looked up via the parent.
- Parent must have at least 1 phone number. Additional phone numbers are optional.
- DOB is optional per child.
- Children are never deleted — use `is_active` toggle instead (preserves payment history for reports).

### User Roles & Permissions

```
superadmin (developer/you)
  — created via POST /auth/setup (one-time, blocked after first use)
  — can do everything admin can
  — only role that can create admin accounts
  — only role that can send onboarding links to parents

admin (client/owner)
  — can do everything user can
  — can create/manage parents, children, payments
  — can create user accounts

user (future staff role)
  — basic portal access
```

### Parent Login Flow (future)

- When a parent is registered, a `users` record is auto-created with `password = null` and `role = user`
- Parent cannot login until superadmin sends onboarding link (`POST /parents/{id}/send-onboarding`)
- Onboarding link uses the same `password_reset_tokens` table and `/auth/reset-password` endpoint
- If parent email is wrong, superadmin updates `parents.email` first — this also syncs `users.email`
- `parents.user_id` FK links the two records

## Tech Stack (Decided)

- **Frontend:** React (TypeScript) + Vite + Tailwind CSS
- **Backend:** FastAPI (Python), plain SQL with psycopg2 — no ORM (no SQLAlchemy, no Alembic)
- **Database:** PostgreSQL — db: `jmrportal`, user: `jmr`
- **Auth:** JWT via PyJWT — access token (480 min) + refresh token (7 days), bcrypt for password hashing
- **Email:** Resend — from address `jmr@dev-r.org`, domain already registered
- **File Storage:** Local VPS filesystem (receipts stored on disk, backed up externally)

## Infrastructure

### VPS (Hetzner CX23)

- 2 vCPU, 4GB RAM, 40GB SSD
- OS: Ubuntu 24.04 LTS
- Hosts both the FastAPI backend and PostgreSQL database
- Receipt files stored at `/var/www/jmr-portal/uploads/`

### File Storage Strategy

- Receipts (PDFs/images) stored directly on VPS local disk
- Automated backup to Backblaze B2 or Cloudflare R2 for disaster recovery
- Estimated storage growth: ~60MB/month, well within 40GB VPS disk

### Database Management

- **Local development:** pgAdmin or psql connecting directly to local PostgreSQL
- **Production access:** pgAdmin (local machine) → SSH tunnel → VPS PostgreSQL
- Always wrap production data edits in a transaction (`BEGIN` / `COMMIT` / `ROLLBACK`)
- Schema is managed via plain SQL files — no ORM, no Alembic

## Architecture

```
jmr-portal/
  frontend/              # React + Vite + Tailwind
  backend/
    app/
      main.py            # FastAPI entry point, CORS, router registration
      database.py        # psycopg2 connection, get_db() dependency
      config.py          # all env vars loaded here — import from here, never use os.getenv() elsewhere
      emails.py          # Resend client + HTML email templates (onboarding, reset password)
      routers/
        auth.py          # login, refresh, setup (superadmin), forgot-password, reset-password
        parents.py       # parent CRUD + send-onboarding endpoint
        children.py      # children CRUD + toggle active/inactive
        users.py         # user management (superadmin creates admin, admin creates user)
        dependencies.py  # get_current_user, require_admin, require_superadmin
    requirements.txt
    .env                 # never commit — see .env.example for required keys
    .env.example
  db/                    # at root level, NOT inside backend/
    init.sql             # idempotent — CREATE TABLE IF NOT EXISTS + ON CONFLICT DO NOTHING
    migration/           # sequential SQL files e.g. 001_add_service_types.sql
```

### .env Keys Required

```env
DATABASE_URL=postgresql://jmr:password@localhost:5432/jmrportal
SECRET_KEY=<long random hex>
ALGORITHM=HS256
ACCESS_TOKEN_EXPIRE_MINUTES=480
ALLOWED_ORIGINS=http://localhost:5173
RESEND_API_KEY=re_xxxxx
EMAIL_FROM=jmr@dev-r.org
FRONTEND_URL=http://localhost:5173
```

## Database Schema

```sql
-- roles
id, name ('superadmin' | 'admin' | 'user')

-- users
id, name, email (unique), address, phone_num, password (bcrypt hashed, nullable = not activated), role_id (FK → roles), created_at

-- service_types
id, name (unique), monthly_fee, registration_fee, created_at
-- seeded: quran_only (RM30/month, RM20 reg), tuition_and_quran (RM200/month, RM50 reg)
-- add new services (e.g. transport) by inserting a new row — no code changes needed

-- parents
id, user_id (FK → users, nullable), parent_name, email (unique, nullable), address, created_at
-- user_id links parent to their portal login account
-- email on parents and users must stay in sync — updating parents.email must also update users.email

-- phone_numbers (at least 1 required per parent)
id, parent_id (FK → parents), phone_num

-- children
id, parent_id (FK → parents), name, dob (nullable), service_type_id (FK → service_types), is_active (default TRUE), created_at
-- never delete children — toggle is_active instead to preserve payment history

-- password_reset_tokens (shared by forgot-password and parent onboarding flows)
id, user_id (FK → users), token, expires_at, created_at
-- forgot-password token expires in 15 min, onboarding token expires in 30 min
-- token is deleted after use

-- payment_sessions (one per payment visit/transaction)
id, parent_id (FK → parents), total_amount, payment_method CHECK ('cash','bank_transfer','online'), notes, paid_at, created_by (FK → users), created_at

-- fee_payments (one per child per month — UNIQUE on child_id + month + year)
id, session_id (FK → payment_sessions), child_id (FK → children), month, year, amount, created_at

-- registration_payments (one-time per child — UNIQUE on child_id)
id, child_id (FK → children), amount, payment_method CHECK ('cash','bank_transfer','online'), paid_at, created_by (FK → users), created_at
```

### DB Notes
- `init.sql` is idempotent — safe to re-run in CI/CD without wiping data
- Migrations live in `db/migration/` named sequentially
- DB user is `jmr`, database is `jmrportal`

## Payment Logic

- Admin always starts from the **parent**, not individual children
- One `payment_session` per visit → multiple `fee_payments` (one per child per month)
- Admin selects which children and which month each payment covers
- A `fee_payment` record existing = that month is paid. No record = unpaid.
- Registration fee is tracked separately in `registration_payments` (one-time, one per child)
- Overdue detection: query children where current/past months have no `fee_payments` record

## Coding Conventions

- **Error handling:** always wrap DB calls in try/except, re-raise `HTTPException` before the generic `except Exception` catches it, rollback on write errors
- **No SQLAlchemy models** — write raw SQL strings via psycopg2 cursor
- **Pydantic** — used only for request body validation, not ORM
- **Config** — all `os.getenv()` calls live in `config.py` only. All other files import from `config.py`
- `RealDictCursor` — query results return as dicts (`row["name"]`) not tuples

## Password Hashing

- **Library:** `bcrypt` (Python), salt rounds: 12 (default from `bcrypt.gensalt()`)
- `password = null` in `users` table means account exists but is not activated yet — login is blocked

### Manual password reset (developer use only)

```python
import bcrypt
hashed = bcrypt.hashpw("newpassword".encode(), bcrypt.gensalt()).decode()
print(hashed)
```

```sql
UPDATE users SET password = '<paste hashed value here>' WHERE email = 'user@email.com';
```

## Auth & Email Flows

### Forgot Password
1. `POST /auth/forgot-password` — user submits email, token generated (15 min), sent via Resend
2. `POST /auth/reset-password` — user submits token + new password, token deleted after use
3. Always returns same message regardless of whether email exists (prevents enumeration)

### Parent Onboarding
1. Admin registers parent → `users` record auto-created with `password = null`
2. Superadmin calls `POST /parents/{id}/send-onboarding` → token generated (30 min), sent via Resend
3. Parent clicks link → frontend shows password setup form → `POST /auth/reset-password`
4. After password set, parent can login

## Commands

### Backend

```bash
cd backend
venv\Scripts\activate          # activate virtual env (Windows)
pip install -r requirements.txt
uvicorn app.main:app --reload  # dev server (run from backend/ folder)
```

### Frontend

```bash
cd frontend
npm install
npm run dev    # dev server
npm run build  # production build
```

### Database

```bash
# Run init script (from repo root)
psql -U jmr -d jmrportal -f db/init.sql

# Run a migration
psql -U jmr -d jmrportal -f db/migration/001_add_service_types.sql

# Connect to local PostgreSQL
psql -U jmr -d jmrportal
```


## Roadmap and Working Agreement (added 2026-12-11)

Where this section disagrees with "Tech Stack" or "Architecture" above, this section is the newer plan.

- Frontend: moving from React (`frontend/`) to Angular (`web/`). Keep `frontend/` until `web/` matches it.
- Backend: moving from FastAPI (`backend/`) to ASP.NET Core (C#). Not started yet.
- Kubernetes for the backend, mainly as a learning goal.
- Order: refactor frontend and backend first, payment gateway after.

### How to work with the owner (applies to all code)

Do NOT edit or create code files. Show the code in chat, naming each file and what to add or change. The owner reads it and types it in manually.

### Payment gateway (later): the owner implements this personally

The same rule applies here: show and explain, never edit files.

ToyyibPay sandbox is already available for local testing. To cover:

- [ ] Payment record with states (pending / success / failed) and a unique reference (`billExternalReferenceNo`)
- [ ] Amount calculated on the server, never taken from the browser
- [ ] Callback: verify hash, match amount and bill code to our record, confirm with `getBillTransactions`
- [ ] Return URL only displays status, it never marks a payment as paid
- [ ] Idempotent processing, backed by database unique constraints
- [ ] Email after successful payment (outbox + queue)
- [ ] Queue, retry with backoff, dead letter queue
- [ ] Reconciliation job for payments stuck in pending
- [ ] Log of raw callbacks for audit
- [ ] Public tunnel for local testing (callbacks cannot reach localhost)
- [ ] Tests: duplicate callback, wrong hash, missing callback, failed then successful payment
- [ ] Secrets kept out of git
