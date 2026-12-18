# STATUS: START HERE

Last updated: **2026-12-18**. Branch: `angular-frontend`. This is the handoff file: read it, then check `git status` and `git log` (git wins if they disagree).

## One-paragraph summary

The rewrite of JMR Portal (ASP.NET Core API in `api/` plus Angular in `web/`, replacing the FastAPI/React app) has **all parent screens and the whole online-payment core working in the ToyyibPay sandbox**: parents sign in, see what they owe, pay by online banking, get confirmed (by callback, by a "check now" call from the result page, or by a background job), and see their history. Admins can register parents, find them, and record cash payments. Left: email receipts, QR-receipt payments, some admin screens, then deployment.

## Commits (newest first, as of writing)

- `d6af690` Add parent payment history page (`/home/my/payments`)
- `f0509e1` Parent dashboard (real fees), pay screen, payment result page
- `f990b2e` Bill text, my-payments endpoints, `PaymentConfirmer` and the "check" endpoint
- `66ba1f6` Online payment bill creation
- `6c95b1f` ToyyibPay callback with hash check and confirmation
- `6ec366f` Block conflicting services, changed cash totals
- `011075a` Admin cash payments + `FirstChargeMonth`
- `ccf59fd` and earlier: sign-in (admin + parent), rate limits, register-parent wizard, activation by code, find parent

### Uncommitted when this file was written (check `git status`)

- Reconciliation job: `api/Payments/PaymentReconciler.cs`, `api/Payments/ReconcilliationWorker.cs` (file name has a typo, the class inside is `ReconciliationWorker`; rename when convenient), registered in `api/Program.cs`.
- Dashboard "Pay now" button fix (it was invisible: `bg-primary` equals the page colour) and clearer wording **Expired / Failed** in the history badge and result page (`dashboard.html`, `payments.ts`, `payment-result.html`).
- `CLAUDE.md` and `docs/*` (this handoff).
- The local branch was 3 commits ahead of `origin/angular-frontend`: **push it** so the other machine can pull.

## What is built

**API (`api/`)**
- Auth: Identity, login/refresh/logout, activation by 6-digit code, rate limiting, login guard (cheap checks before the slow password hash), dev admin seeder.
- Parents and children: register parent (wizard), find parent, services per child with `FirstChargeMonth`, exclusive service groups.
- Admin cash payments (idempotent by `RequestId`, `ExpectedTotal` mismatch gives `total_changed`).
- Parent online payments: `GET /api/my/payable`, `POST /api/my/quote`, `POST /api/my/payments/online`, `GET /api/my/payments`, `GET /api/my/payments/{reference}`, `POST /api/my/payments/{reference}/check`.
- ToyyibPay: `ToyyibPayClient` (createBill, getBillTransactions), callback controller, `CallbackHash`, `PaymentConfirmer` (shared "ask ToyyibPay, then mark Paid once" step used by callback, check endpoint and job), `PaymentReconciler` + `ReconciliationWorker` (every 5 min, first run 30 s after start).
- Outbox rows (`PaymentReceiptEmail`) are written when a payment becomes Paid. **Nothing sends them yet.**

**Web (`web/`)**
- Admin: sign-in, dashboard, register parent wizard, find parent, record cash payment (3-step wizard).
- Parent: sign-in, activate (code wizard), dashboard (children's fee cards, banner for an unfinished payment), `/home/my/pay` (2-step wizard, then redirect to ToyyibPay), `/home/my/payment-result` (polls the check endpoint for ~2 minutes), `/home/my/payments` (history).
- Shared: Button, FormField, SkeletonCards, BillSummary, PaymentLines, `core/payments/bill.ts` helpers.

## Tested

| What | Result |
|---|---|
| Admin cash payment, repeat with same RequestId, two-tab `total_changed` | works |
| Online payment end to end in sandbox, **no callback sent**: result page flips to Paid via the check endpoint | works |
| Hand-sent callback: `paid`, then `duplicate`; callback on unpaid bill: `not_confirmed` | works |
| Reconciliation job, **expired path**: abandoned bill was expired, lines voided, banner gone | works |
| Result page, history page, dashboard states (paid / due / waiting / checking) | work |

**NOT tested yet**
- A callback sent by ToyyibPay itself (needs a public URL: tunnel or a deployed server). The hash was built from the docs and only checked with hand-made callbacks.
- Reconciliation job, **paid path** (a bill that was paid but never reported). Test: pay on the sandbox page and close the tab before it returns, move `ExpiresAt` back with `UPDATE "PaymentSessions" SET "ExpiresAt" = "ExpiresAt" - interval '2 hours' WHERE "Reference" = '...'`, restart the API, wait ~30 s, expect log `Reconciled ...: it was paid`.
- FPX per-transaction limit with a large amount; shortest `billExpiryDate`; whether customer-borne fees change the amount (see PAYMENTS.md reminders).

## Test data on the previous machine (not in git)

- Test Parent1: phone login, portal `home`. Test Child1, Quran reading, paid through Dec 2027 (the 12-month window is full).
- Test Parent 2 ("TEst Child 2", Tuition and Quran, first charge Jan 2027, registration RM 50 unpaid). Bill `JMR-CD0E3BEB2D5E` was expired by the job.
- On a new machine the database is empty. See `docs/SETUP.md` to recreate it or copy it with `pg_dump`.
- Each payment test uses up months (a paid month stays paid, max 12 months ahead). Register a fresh test parent and child for more tests.

## NEXT STEPS (agreed order; recommend the first one when the user says "next")

1. **Commit and push** the uncommitted work above.
2. **Public tunnel (step 4)**, about 10 minutes, no code: `cloudflared tunnel --url http://localhost:5080`, then `dotnet user-secrets set "ToyyibPay:CallbackUrl" "https://<random>.trycloudflare.com/api/payments/toyyibpay/callback" --project api`, restart the API, pay a NEW bill in the sandbox, then `SELECT "ReceivedAt","Reference","HashValid","Outcome" FROM "PaymentCallbackLogs" ORDER BY "Id" DESC LIMIT 3;` expect a row with `HashValid = true`. Afterwards `dotnet user-secrets remove "ToyyibPay:CallbackUrl" --project api`. Also use it to test the job's paid path. The user was deciding whether to do this now or skip to step 3; it is optional until deploy.
3. **Email receipt worker (step 6):** background worker over `OutboxMessages` (Type `PaymentReceiptEmail`, payload = session id). Retry 5 times with growing waits (about 1 min, 5 min, 30 min, 2 h, 12 h), then status `Dead` (the dead-letter queue, later shown to admins). Needs a Resend API key and verified sender (`jmr@dev-r.org` was the old app's sender). Also move the activation code email from "printed in the API console" to Resend. Show the code, the user types it.
4. **QR payment with receipt upload** (parent) + admin review (`AwaitingReview` then Paid or Failed). Design in PAYMENTS.md.
5. **Admin screens:** payment history, "who has not paid" (the dashboard "Overdue" tile links to a route that does not exist yet), a "needs attention" list for payments stuck on `amount_mismatch` (currently only logged as an error).
6. **Also planned:** "Change service" (Quran to Tuition: old service ends, new starts after the last paid month, registration RM 0 by default; needs `ChildService.EndMonth` + `RegistrationFeeOverride`); price list with a "from month" so old months keep the old price (**do not edit `MonthlyFee` in the DB until this is built**); Services admin page (choose the exclusive group from a list, not typed); admin "Reset password" (no forgot-password exists); "Try again" for Failed/Expired payments (`POST /api/payments/{id}/retry`, rebuild from old lines with prices recalculated); admin refund/credit action for prepaid months when a child leaves.
7. **Before deploy:** Cloudflare Turnstile (the API already answers `challenge_required`, the Angular side must show the challenge), Resend email, `ForwardedHeaders` for real client IPs behind the proxy, common-password blocking, MFA for admin/superadmin, production first-admin creation, a cleanup job for old callback logs, fill `appsettings.Production.json` ReturnUrl/CallbackUrl (they are empty on purpose so startup fails if forgotten), live ToyyibPay account in the business owner's name/SSM (ask ToyyibPay support how to show the business name on the bill page; the bill header shows the ToyyibPay account owner).
8. **Deploy and later:** move JMR from the shared box `pentao` to `Project-RN` (4 vCPU, 7.6 GiB; Postgres on 5433 because 5432 is taken; traffic via Cloudflare Tunnel). k3s for learning (`--disable=traefik --disable=servicelb`, NodePort behind cloudflared; k3s is too heavy for the shared 4 GB box). Angular on Cloudflare Pages. Then PWA, then Capacitor for Google Play and App Store (needs a body-based refresh endpoint plus secure storage because the HttpOnly cookie does not work in the app origin; CORS for `capacitor://localhost`; Apple needs real native features and in-app account deletion).

## Decisions already made (do not re-litigate)

- Online banking is `PaymentMethod.BankTransfer`; QR is `PaymentMethod.Qr`; cash is `Cash`.
- Bill expiry is **1 hour**. Do not shorten it: ToyyibPay blocks a retry on the same bill for 10 minutes after a failed try. The "Continue paying" screens warn about this.
- No "3 tries" counter for parents. Expiry only. The 5 retries is for background jobs.
- The result page never marks a payment paid by itself from the URL. It asks the server, which asks ToyyibPay (`getBillTransactions`). `status_id` only changes the wording.
- After `gateway_unavailable` (createBill failed) the server marks that attempt `Failed`, so the pay screen creates a NEW `RequestId`.
- Auth is ASP.NET Core Identity, not Clerk. No admin-editable scripts (that would be remote code execution by design). Caching: in-memory first, maybe Redis later, no Kafka.
- Postgres outbox table is the queue (no RabbitMQ on a small box).
- The reconciler only looks at bills that expired between 5 minutes and 3 days ago, so one stuck payment cannot block the batch or fill the log forever.

## Small open items

- `shared/ui/button/button.ts`: `hover-bg-red-800` should be `hover:bg-red-800`.
- Unused `first` import in `core/parents/parent.service.ts`.
- `AuthController` still has its own `FindUserAsync` (there is an `Auth/UserLookup.cs`).
- Admin `record-payment` has its own copy of the bill rows code; it could use `core/payments/bill.ts` and `BillSummary`.
- `home-layout` and `admin-layout` are near copies; admin and parent sign-in forms are near duplicates.
- Unanswered: a "date paid" field for cash entered late; a tick to leave out the registration fee on a cash payment.
- Rename `ReconcilliationWorker.cs` to `ReconciliationWorker.cs`.
