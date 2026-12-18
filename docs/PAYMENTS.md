# Payments: design and how it is built

The owner is implementing this personally as a learning goal (Claude shows and explains, never edits the gateway code). This file can later become the README payment section.

## Core ideas

- What is owed is **calculated**, never stored (`PaymentCalculator`): per `ChildService`, months from `FirstChargeMonth` up to the current month (Malaysia time), minus months with a live fee line. Price = `MonthlyFeeOverride ?? ServiceType.MonthlyFee`. Registration fee owed once per `ChildService` until a live `RegistrationPayment` exists (per child per service, RM 20 / RM 50).
- The server calculates every amount and status. The browser only says what to pay.
- One `PaymentSession` per attempt or visit. `FeePayment` and `RegistrationPayment` lines belong to it. A line with `IsVoided = true` no longer counts and frees the month. A filtered unique index allows one live line per service and month, and one live registration per service.
- Records are never deleted. Failed and Expired attempts stay in the parent's history (with their lines).
- "Pay until [month]": the server fills every unpaid month from the first unpaid through the chosen month (no gaps), at most 12 months ahead. Paid-ahead months keep the price at payment time.

## Three ways to pay

1. **Cash** (admin records): session is created `Paid` straight away. Idempotent by `RequestId`; `ExpectedTotal` must match the server total or the answer is `total_changed`.
2. **QR with receipt upload** (parent), **not built yet**: the parent pays with their own banking app and uploads a receipt, session `AwaitingReview` (months locked, no expiry timer). Admin compares with the bank statement: approve gives `Paid` (`ReviewedBy/At`), reject gives `Failed` with `ReviewNote` shown to the parent and lines voided. Receipt rules: images only (decide by decoding, not by file name or Content-Type), size and pixel limits, re-encode to WebP, random file name outside the web root, served only through a protected endpoint (own parent or admin). iPhone HEIC to handle then. `Channel` shows which bank or QR.
3. **Online banking, FPX via ToyyibPay** (parent, automatic) as below.

## Online flow (built)

1. Parent chooses what to pay on `/home/my/pay`. `POST /api/my/payments/online` with `{requestId, items, expectedTotal}`:
   - Same `RequestId` seen before: return the same link (`still_preparing` if the bill is not made yet, `already_finished`, `request_id_reused`).
   - Else quote on the server (`invalid_selection`, `nothing_to_pay`, `total_changed` when the amount differs).
   - Save the session as `Pending` **before** calling ToyyibPay (so it holds the months), with unique `Reference` (= `billExternalReferenceNo`) and `ExpiresAt` = 1 hour.
   - Call `createBill` (`billAmount` in **cents**, `billExpiryDate` as `dd-MM-yyyy HH:mm:ss` in Malaysia time, bill title and description from `BillText`). Store `ProviderBillCode`. If createBill fails: session `Failed`, lines voided, answer 503 `gateway_unavailable`.
   - Answer `{reference, total, paymentUrl}`; the browser redirects to the payment URL.
2. The parent pays at the bank. ToyyibPay sends the browser back to `ReturnUrl` (`/home/my/payment-result?status_id=&billcode=&order_id=`, no hash). The page uses only `order_id` and shows what **our database** says.
3. Three independent ways to learn the result, all ending in the same `PaymentConfirmer`:
   - **Callback** (`POST /api/payments/toyyibpay/callback`, form fields `refno, status, reason, billcode, order_id, amount, transaction_time, hash`; status 1 success, 2 pending, 3 fail).
   - **Check now** (`POST /api/my/payments/{reference}/check`, called by the result page every 4 s for ~2 minutes and by the dashboard): asks ToyyibPay itself, so it works without any callback.
   - **Reconciliation job** (`ReconciliationWorker` every 5 min): for Pending online bills whose bill expired 5 minutes to 3 days ago, ask `PaymentConfirmer`; paid gives Paid, `not_confirmed` (or no bill code) gives `Expired` with lines voided, `amount_mismatch` is only logged as an error and **never expired** (money may have moved), `gateway_unavailable` is retried next run.

### Callback pipeline (cheapest check first; every step records an outcome in `PaymentCallbackLogs`; the caller gets 200 except 503 when ToyyibPay is unreachable)

1. Save the raw body first (`RequestSizeLimit(8192)`).
2. Hash: `MD5(userSecretKey + status + order_id + refno + "ok")`, constant-time compare (`bad_hash`). The hash does **not** cover amount or billcode.
3. Only status `1` matters (`not_successful` otherwise; status 3 leaves the session Pending because the customer can try again on the same bill).
4. Our own records: session by `Reference` exists (`unknown_reference`), method is online banking (`wrong_method`), not already Paid (`duplicate`), still Pending (else `late_payment`, money arrived for an expired session, needs a manual refund), bill code matches (`bill_mismatch`).
5. `PaymentConfirmer`: ask `getBillTransactions` (billCode + userSecretKey): a row with status "1", the same `billExternalReferenceNo` and the same amount as our `TotalAmount` (RM string like "10.00"), else `not_confirmed` / `amount_mismatch`.
6. One transaction: `ExecuteUpdate ... WHERE Status = Pending` sets Paid, `PaidAt`, `ProviderTransactionRef`, `Channel` (0 rows = `duplicate`) plus an `OutboxMessage` of type `PaymentReceiptEmail` in the same transaction.

A forged callback can at most cause one check against ToyyibPay, which answers "not paid". Needed at deploy: `ForwardedHeaders` so the rate limiter sees the real IP, and a cleanup job for old log rows.

## Statuses

`Pending` (waiting for the gateway) goes to `Paid` | `Expired` (or `Failed` if the bill could not be created); `AwaitingReview` (QR) goes to `Paid` | `Failed`; cash is `Paid` at once. `Paid` is final. Parent wording: Paid, Waiting for payment, Being checked, Being reviewed, Expired, Failed (raw gateway reasons stay in the log).

## Retry rules

- No limit on attempts within a bill's life, no attempt counter (a late success on a closed bill would be rejected).
- **Continue paying** = same link while `Pending`. **Try again** (Failed/Expired, not built): `POST /api/payments/{id}/retry` rebuilds a new session from the old lines with prices recalculated, skipping months paid meanwhile; owner check; old session stays in history.

## Outbox queue (worker not built yet)

`OutboxMessage` is saved in the same transaction as the change. The worker retries up to **5 times** with growing waits (about 1 min, 5 min, 30 min, 2 h, 12 h), then status `Dead` (the dead-letter queue, shown to admins).

## ToyyibPay facts (verified in sandbox)

- Sandbox is `dev.toyyibpay.com` (separate account); production is `toyyibpay.com`. The API answers HTTP 200 even on errors; check the body.
- `createBill` amount is in **cents**; `getBillTransactions` amount is RM like "10.00".
- After an unsuccessful attempt on a bill, ToyyibPay shows "Please wait 10 minutes before make your new payment".
- `billExpiryDate` in Malaysia time gives a real 1-hour expiry. No countdown shows on their page. No fee is added to the payer. The bill header shows the ToyyibPay account owner's name, email, phone.
- localhost return and callback URLs are accepted by createBill, but callbacks cannot reach localhost (use a tunnel). Callback retries are not documented, so assume none (hence the job).
- The sandbox bank page has Success / Failed buttons.
- Payer email falls back to `ToyyibPay:PayerEmail` when the parent has none.

## Reminders the owner asked for

- When testing in the sandbox, **test the FPX per-transaction limit** with a whole-year amount (a family can pay a few thousand RM; limits vary by bank), confirm the shortest `billExpiryDate` accepted, and whether customer-borne fees change the amount. The QR route is the fallback for large amounts.
- ToyyibPay also has its own DuitNow QR channel (`enableDuitNowQR`); the owner chose the manual QR-with-receipt flow instead.

## Gateway checklist (owner implements; status)

- [x] Payment record with states and a unique reference (`billExternalReferenceNo`)
- [x] Amount calculated on the server, never taken from the browser
- [x] Callback: verify hash, match amount and bill code to our record, confirm with `getBillTransactions`
- [x] Return URL only displays status, never marks a payment as paid
- [x] Idempotent processing backed by database unique constraints
- [ ] Email after successful payment (outbox rows are written; the worker is not built)
- [ ] Queue with retry, backoff and dead-letter (same worker)
- [x] Reconciliation job for payments stuck in Pending (expired path tested; paid path still to test)
- [x] Log of raw callbacks for audit
- [ ] Public tunnel for local testing
- [ ] Tests: duplicate callback (done by hand), wrong hash, missing callback (check endpoint and job cover it), failed then successful payment
- [x] Secrets kept out of git
