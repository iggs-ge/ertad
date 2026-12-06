# Ertad 2.0: technical design and API contract

Works out `PRODUCT.md` (version 2); numbers like M-6.2, P-5, R-3 or "product 7.4" point there. Where this file is silent, `PRODUCT.md` decides. Who changes the contract changes this file in the same step. Version 1 of this file is in the backup `%USERPROFILE%\ertad-tools\backups\ertad-v1-source-2026-12-05.tgz`.

Contents: 0 What changes · 1 Frame · 2 Folders and routes · 3 Rules for writing · 4 Time · 5 Money · 6 Payments · 7 Data · 8 Transitions · 9 Worker · 10 Security · 11 Notifications, email, texts · 12 API: common · 13 API: visitor and account · 14 API: member · 15 API: supplier · 16 API: admin · 17 Live auction · 18 Demo · 19 Tests · 20 Build and run

## 0. What changes compared with version 1
| Part | Version 1 | Version 2 |
|---|---|---|
| Suppliers | Rows kept by the operator, private link per request (`/s/:token`) | Accounts (role `Supplier`) that sign up themselves; public profile; record and suspension |
| Price | Operator asks, compares, bargains, chooses; fee added on top | Live reverse auction per group; lowest valid bid wins; the bid is the all-inclusive price; commission comes out of the payout |
| Payment | Cash at collection, credit | Payment-provider interface, one implementation: the test provider (hold, take, release, refund, payout, charge) |
| Delivery | Ertad's pickup point, packing, codes run by Ertad | Supplier delivers (door or its pickup point); household gives a 6-digit delivery code |
| Order | One per household and day, many lines | One per wish in a group: one product, one supplier, one payment |
| Operator | 18 pages, daily work | Admin: Overview, Cases, Suppliers, Catalogue, Areas, Payments, Settings |
| Live | – | Auction pages poll every 3 s (17) |

**Removed code.** `Domain/Bargain.cs`, `Domain/OfferRules.cs`, `Flow/OfferFlow.cs`, `Flow/CreditFlow.cs`, `Config/Links.cs` (HMAC supplier links; tokens now come from `Config/Tokens.cs`), `Endpoints/OperatorEndpoints.cs` (replaced by `AdminEndpoints.cs`), `Views/Duties.cs`, `Views/GroupWork.cs`, `Views/OfferViews.cs`, `Views/DeliveryViews.cs`, `Views/AnswerViews.cs` (replaced by `PayViews.cs`), `Views/OperatorViews.cs`, `Views/MoneyViews.cs` (replaced). Tests of these (`OfferTests`, `OfferRulesTests`, operator parts of `OperatorTests`). Web: `pages/supplier/*`, `pages/operator/*`, `components/operator/*`, `components/member/CollectionChoice.tsx`, `layouts/OperatorShell.tsx`, `api/operator.ts`, `web/tests/operator/*`. Code may be copied from the backup where it fits (search, list parser, subscriptions, households, calendar, writer, mail).

**Tables.** Removed: `final_offers`, `wish_answers`, `closed_days`, `requests`, `offers`, `offer_rounds`, `counter_offers`, `collection_choices`, `order_lines`, `credit_entries`. Changed: `settings` (rules as jsonb, fee and home fee gone), `areas` (name and first day only), `users` (role `Supplier`, `Admin`), `households` (no block, credit, slot; `prefers` is a way; saved test card), `suppliers` (account, profile, plan, record), `groups` (auction), `supplier_orders`, `orders`, `problems`, `messages` (email copy of supplier notifications), `wishes` (answer columns). New: `categories`, `pickup_points`, `bids`, `bid_versions`, `pass_ons`, `record_events`, `periods`, `payments`, `checkouts`, `test_provider_methods`, `test_provider_ops`, `password_requests`, `demo_bids`. Kept as they are: `password_links`, `invitations`, `products`, `shop_prices`, `baskets`, `basket_items`, `subscriptions`, `subscription_items`, `subscription_days`, `notifications`, `history`, `request_log`, `job_errors`.

**Migration.** The three version 1 migrations stay. One new migration `Version2` (made by `dotnet ef migrations add Version2`) begins with `migrationBuilder.Sql("TRUNCATE <all version 1 tables> RESTART IDENTITY CASCADE")`, then the schema changes EF writes. Version 1 data is not carried over (product 0): after the migration the database is empty, so the next start seeds catalogue and (with demo) the version 2 demo. There is no real data anywhere; the backup keeps version 1.

**Changes made while building version 2** (the code follows these; the chapters below are updated where they name the detail):
- `Endpoints/Pick.cs` stays (enum values in routes, e.g. `/admin/categories/{category}`). `Config/Links.cs` is replaced by `Config/Tokens.cs` (random tokens for checkouts, links and invitations).
- `Auction.WhyRefused` returns `Refusal(code, text)`, so the endpoint answers with the right code (`aboveCeiling`, `bidTooHigh`, `minimumTooHigh`, `invalid`). `Calendar.CollectUntil` takes the rules (`collectDays`); `CanStartLate` and `LatestEnd` are named functions.
- Columns: `payments.reason` and `payments.quantity` (refunds, for the problem cap and the order page), `supplier_orders.cancel_text`. `checkouts.items` keeps each item with its result (`[{wishId, price, amount, way, result}]`), which the pay page shows after the return.
- Unique names (`lower(name)`) of suppliers and pickup points are checked in code. Sign-up and profile check that the areas exist.
- The contract records are in three files: `Contract/Shared.cs`, `Contract/Member.cs`, `Contract/Supplier.cs` (supplier and admin). Endpoint files are named `*Endpoints.cs`.
- Notifications are at G `/api/notifications` and P `/api/notifications/read` for every signed-in user (member, supplier, admin).
- A wrong delivery code at P `/supplier/deliveries/{orderId}/handover` is kept with its idempotency key as 409 `wrongCode` or 429 `tooManyTries`, and the wrong-code count is committed (the same key again gives the same answer and counts once).
- P `/account/forgot`: at most one open password case per email; the answer text is always the same.
- P `/supplier/plan` with Pro when the plan is Pro already → 409 `notPossibleNow`. Its answer is `PlanAnswer { checkout: CheckoutStart | null; money: SupplierMoney }`.
- `SavingsKind` is `order`, `plusReturn`, `plusFee`.
- Subscription days use the normal closing rule of their category; there are no closed days.
- `Texts.Price` writes money in sentences as the pages do ("1,319.12 ₾", DESIGN.md 8), `Texts.PricePer` a price with its unit ("1.31 ₾ per kg"); `Validation.MaxText` is the one limit for free texts.
- `GroupFlow.StopOpen` gives `tooLate` when the auction could not start late in time.
- Made while putting web and backend together: `Case.email` (the email of a password request, so the link dialog is filled in); a problem's `refundIfAccepted` is the refund made once it is accepted or decided; P `/account/forgot` answers "We will make you a new link; ask at <phone> or <email>." with the Help contact of Settings (M-1); the payout account checkout returns to `/supplier` (Auctions, where it is asked for before the first bid); pickup texts say "Collect by Mon 28 Dec" (the last day, `Texts.CollectBy`), not a midnight time; the pay page's M-6.5 sentence names the day, window and pickup point of each order. `AuctionPage` extends `Omit<AuctionRow, 'myBid'>` (its `myBid` is a `BidView`).
- Demo (chapter 18): the seed runs through the writer and the worker with a moved clock instead of one transaction; demo suppliers also hand over by plan from S on. Product 13 details that the seed shows differently: Big Barn's suspension lifts about S + 17 (30 days after its second missed order), the tomatoes group at S + 12 has a supplier (Kartli Fields serves fresh produce in Green Hill), and washing powder is served by one demo supplier (Clean Corner Supply).

## 1. Frame
| Part | Choice (versions of `../ge-deal-tracker` and of version 1, checked in the project files) |
|---|---|
| Backend | .NET SDK 10.0.404 (`global.json`), minimal API, one project. `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4, `EFCore.NamingConventions` 10.0.1, `Microsoft.EntityFrameworkCore`, `.Relational`, `.Design` 10.0.15. Nothing else: cookies, `PasswordHasher<T>`, data protection, rate limiting in the shared framework; email `System.Net.Mail.SmtpClient` |
| Tests | xunit 2.9.3, xunit.runner.visualstudio 3.1.4, Microsoft.NET.Test.Sdk 17.14.1, Microsoft.AspNetCore.Mvc.Testing 10.0.15 |
| Web | `web/package.json` stays: react and react-dom ^19.3.1, react-router ^7.18.7, @tanstack/react-query ^5.108.4, qrcode.react ^4.2.0; vite ^8.4.1, @tailwindcss/vite and tailwindcss ^4.3.5, typescript ^7.0.2, vitest ^5.1.2, happy-dom ^21.0.4, oxlint ^1.96.0, testing-library as now. No new package |
| Database | PostgreSQL 17 on 127.0.0.1:5434. Binaries `C:/Users/giorg/ge-deal-tools/postgres/pgsql/bin`, data `C:/Users/giorg/ertad-tools/pgdata`; .NET from `source ~/ge-deal-tools/env.sh` |
| Ports | App 5090, Vite 5183 (proxy `/api` → 5090). Agents use own copies on other ports and own databases; never 5080, 5174, 5433 |

One process on one PC: **all writes run one after the other** (3.1). That orders bids, joins and the worker without row versions or retries.

## 2. Folders and routes
```
src/Ertad.Api/
  Program.cs  Start.cs  LocalOnly.cs  Validation.cs  Problem.cs      as version 1
  Config/        ProjectPaths, JsonDefaults, AppClock, EmailOptions
  Data/          AppDb, Entities.cs, Enums.cs, Rules.cs (settings record, 7), Migrations/
  Domain/        pure: Calendar, Money, Auction (P-1 to P-8), Record (SU-1), ListParser, ProductSearch, Texts, Texts.Messages
  Payments/      IPaymentProvider.cs, TestProvider.cs, Payments.cs (the only caller of the provider, writes `payments`)
  Flow/          the only code that sets a state: Writer, Work, WishFlow, Placement, GroupFlow, BidFlow, SupplierOrderFlow,
                 OrderFlow, ProblemFlow, SupplierFlow, PeriodFlow, CheckoutFlow, SubscriptionFlow, HouseholdFlow, CatalogueFlow
  Worker/        Ticker, WorkerService, MailService
  Contract/      records of chapters 12 to 16: Shared, Account, Member, Supplier, Admin, TestProvider
  Endpoints/     Account, Public, Member, WishList, Supplier, Admin, TestProvider, DemoClock; helpers Call, Access
  Views/         queries that fill the records
  Seed/          Catalogue.cs (always), Demo.cs, DemoPast.cs, DemoPresent.cs (only with demo)
tests/Ertad.Tests/  Domain/, Flow/, Api/, Worker/, ApiFactory.cs, TestDatabase.cs, Build.cs
web/src/
  App.tsx        all routes, lazy pages
  api/           client.ts, types.ts (chapters 12 to 16 word for word), keys.ts, queryClient.ts, useAction.ts,
                 account.ts (13), member.ts (14), supplier.ts (15), admin.ts (16), testProvider.ts
  layouts/       MemberShell, SupplierShell, AdminShell, AppShell, gates
  components/    shared; components/member (member developer), components/supplier and components/admin (other developer)
  lib/           format.ts, labels.ts (enum names), theme.ts
  pages/member  pages/supplier  pages/admin  pages/public (start, sell, supplier profile, test-pay)  pages/dev
web/tests/       app.tsx, contract.test.ts, member/, supplier/, admin/
scripts/         start.ps1, stop.ps1, reset-demo.ps1
```
| For | Web routes (notifications and texts link to exactly these) |
|---|---|
| All | `/` · `/sign-in?to=` · `/start` · `/g/:code` · `/join/:token` · `/password/:token` · `/how` · `/help` · `/suppliers/:id` (public profile) · `/sell` · `/sell/sign-up` · `/test-pay/:id` (hosted page of the test provider) · `/s/:token` (shows "This link no longer works") |
| Member | `/groups` · `/want` · `/list` · `/list/subscriptions` · `/baskets/:id` · `/subscriptions/:id` · `/pay` · `/orders` · `/orders/:id` · `/savings` · `/household` · `/plus` · `/notifications` |
| Supplier | `/supplier` (auctions) · `/supplier/auctions/:groupId` · `/supplier/orders` · `/supplier/orders/:id` · `/supplier/handover?code=` · `/supplier/problems` · `/supplier/money` · `/supplier/profile` · `/notifications` |
| Admin | `/admin` · `/admin/cases` · `/admin/suppliers` · `/admin/suppliers/:id` · `/admin/catalogue` · `/admin/areas` · `/admin/payments` · `/admin/settings` |

The QR of a delivery code holds `{origin}/supplier/handover?code=482913`.

## 3. Rules for writing
### 3.1 One writer at a time
`Writer.RunAsync<T>(actor, Func<Work, Task<T>>)` is the only way to save. It opens a READ COMMITTED transaction, runs `SELECT pg_advisory_xact_lock(5090)`, answers from `request_log` if the `Idempotency-Key` was done (3.2), makes `Work` (`Db`, `Now` read **after** the lock, `Actor`, `Rules`, `Notify`, `Payments`, `History`), runs the function, saves, writes the request log, commits. An exception rolls back everything, provider operations of the test provider included (they live in the same transaction, 6). One exception to throwing: a wrong delivery code (10) returns the failure as a result, so its counter is committed, and the endpoint answers 409 `wrongCode` (or `tooManyTries`) after the commit. Nothing slow inside: no email, no password hashing.

Reads: each GET runs in one REPEATABLE READ read-only transaction (filter `Snapshot`), `AsNoTracking`, projected, no query per row.

### 3.2 Same request twice (G-5)
As version 1: every P, U, D carries `Idempotency-Key` (UUID per user action, up to 100 characters; missing → 400 `missingKey`). `request_log(scope, key)` keeps status and encrypted body one day; scope `u{userId}`. Account endpoints need the header but store nothing; previews store nothing. Every provider operation also has its own key (6.3), so a repeated step never moves money twice.

### 3.3 Things that happen at the same moment (Y-3, Y-4)
- **Bids.** Two bids arrive together: the lock orders them. The second loads the bids after the lock, so it is checked against the new lowest price (P-5) and gets `bidTooHigh` with the sentence of S-3.3. Each placed version takes `nextval('bid_seq')` into `bids.seq`; ties of P-6 go to the lower `seq` of the present version.
- **Bid or join against the end.** `BidFlow.Place` and `WishFlow.Join` compare with `groups.ends_at` after the lock: `now < ends_at` counts (and may extend the end), else `auctionEnded` / `groupClosed`. `GroupFlow.EndAuction` runs only when `ends_at <= now`, also after the lock, so a bid that extended the end in the meantime keeps the auction live.
- **Supplier and worker.** Accept against the accept deadline, handover against "not delivered", problem answer against its deadline: the action checks `now < deadline` after the lock; the worker checks `deadline <= now` and the state after the lock. Exactly one wins.
- **Admin and worker.** Admin actions are guarded by state (decide a disputed problem; suspend; lift). No versions.

### 3.4 Who may what
Policies: `SignedInMember` (member, maybe without household), `Member` (with household), `Supplier`, `Admin`. Every member query starts from the household of the user, every supplier query from the supplier of the user. A thing the person may not see → 404, never 403. 401 without sign-in; 403 `wrongRole` for a wrong role on a whole path.

## 4. Time
`AppClock : TimeProvider` = real time + `settings.clock_offset_seconds` (0 without demo). Times `timestamptz` UTC, days `date` in Tbilisi (constant UTC+4). A person may act while `now < deadline`; the worker ends what has `deadline <= now`.

`Domain/Calendar.cs`, pure (`r` = the rules of 7, `Rules`):
```csharp
DateTimeOffset At(DateOnly day, TimeOnly time);                       // Tbilisi -> UTC
DateTimeOffset Minute(DateTimeOffset now);                            // down to the minute
DateTimeOffset In(DateTimeOffset now, int hours);                     // Minute(now) + hours: every "N h" deadline
DateOnly Day(DateTimeOffset t);                                       // Tbilisi day
int DayNumber(DateOnly first, DateOnly day); bool Fits(Rhythm r, int n);   // as version 1
DateTimeOffset ClosesAt(DateOnly d, Category c, Rules r);             // C: D - 6 (homeElectronics D - 13) at 20:00
DateTimeOffset OpensAt(DateTimeOffset c, Rules r);                    // C - auctionHours (48)
DateTimeOffset MakeWishesAt(DateOnly d, Category c, Rules r);       // ClosesAt(d, c, r) - 7 days (product 7.7)
DateTimeOffset Extended(DateTimeOffset endsAt, DateTimeOffset bidAt, DateTimeOffset c, Rules r);
    // bidAt >= endsAt - 5 min ? min(Minute(bidAt) + 5 min, c + 60 min) : endsAt   (never earlier than endsAt)
DateOnly[] BidDays(DateOnly d, DateTimeOffset c, Rules r);
    // D - 2, D - 1, D, only days d with !TooLate(c + 60 min + answerHours + acceptHours, d): the EndAuction test at the latest end
DateTimeOffset StartOf(DateOnly d);  DateTimeOffset EndOf(DateOnly d);   // 00:00 of d and of d + 1
DateTimeOffset LateUntil(DateOnly d);                                 // d + 1 at 12:00 (delivered late / not delivered)
DateTimeOffset CollectUntil(DateOnly d, Rules r);                     // EndOf(d + collectDays), collectDays 2
bool CanStartLate(DateTimeOffset c, DateTimeOffset now);              // c - now >= 12 h (late start)
DateTimeOffset LatestEnd(DateTimeOffset c, Rules r);                  // c + antiSnipingMaxMinutes
bool TooLate(DateTimeOffset decidedBy, DateOnly d);                   // decidedBy + 24 h > StartOf(d): the supplier would learn of the order less than 24 h before its day
```
Late start (product 4): an auction whose `opens_at` passed opens at once if `closes_at - now >= 12 h`, with `ends_at = closes_at`; else the group stops `tooLate`. The same idea holds after the auction: a step that finds the winner's or an offered bid's day `TooLate` stops instead of moving money (8.2, 8.4, 9). A deadline that follows an event is counted from the run that handles the event (`In(now, …)`), never from the planned time. Days off: 9.

## 5. Money
Only `Domain/Money.cs` rounds. Columns: money `numeric(12,2)`, amounts `numeric(12,3)`, percent `numeric(5,2)` (5.00 = 5 %). JSON numbers. The browser formats, never calculates; previews come from the server.
```csharp
decimal Half(decimal x);                                  // 2 decimals, MidpointRounding.AwayFromZero
decimal Down(decimal x); decimal Up(decimal x);           // 2 decimals, floor / ceiling
decimal PriceAt(decimal basePrice, IReadOnlyList<PriceStep> steps, decimal q);   // P-2
decimal? Ceiling(decimal? shop, IReadOnlyList<(decimal Max, decimal Amount)> limits);
    // P-3: middle = walk limits sorted by Max desc, add Amount, first Max where sum*2 >= total; min(shop, middle); null = neither
decimal MinStep(decimal lowest, decimal percent);         // max(0.01, Up(lowest * percent / 100))   (1.45 -> 0.02)
decimal MaxAllowed(decimal? lowest, decimal step, decimal ceiling);   // lowest == null ? ceiling : min(ceiling, lowest - step)
decimal Line(decimal price, decimal amount);              // Half(price * amount)   (P-9, R-3 to R-6)
decimal Rate(decimal categoryPercent, decimal reduction); // max(0, categoryPercent - reduction)   (P-12)
decimal Commission(decimal kept, decimal percent);        // Half(kept * percent / 100)   (P-13)
decimal Payout(decimal kept, decimal commission);         // kept - commission
decimal PlusReturn(decimal commission, decimal percent);  // Down(commission * percent / 100)   (P-18)
decimal Saving(decimal shop, decimal price, decimal kept);// Half((shop - price) * kept), may be negative (P-17)
int? PercentBelow(decimal shop, decimal price);           // whole percent rounded down, null below 1
decimal RoundUpTo(decimal amount, decimal smallest);      // baskets, pasted lists
```
`Domain/Auction.cs`, pure:
```csharp
record Terms(int BidId, decimal Price, PriceStep[] Steps, decimal? Minimum, long Seq);
Terms? Leader(IEnumerable<Terms> active, decimal q);      // lowest PriceAt(q), then lowest Seq (P-6)
record Refusal(ErrorCode Code, string Text);
Refusal? WhyRefused(BidInput b, Terms? own, Terms? leader, decimal q, decimal ceiling, decimal stepPercent, decimal autoQuantity, Unit u);
    // null or the code and sentence of S-3.3 (invalid, aboveCeiling, bidTooHigh, minimumTooHigh); order: steps valid (P-1), any price > ceiling (P-4: "Above the ceiling 1.60"),
    // not first bid and PriceAt(q) > lowest - step (P-5: "Your price must be 1.31 or lower";
    //   tie case "Someone bid 1.31 first. Your bid must be 1.29 or lower."), minimum > autoQuantity (P-8: "Your minimum can be at most 120 kg");
    //   autoQuantity = AutoQuantity at BidForm.maxPrice (= minimumMost, already shown), never at the bid's own price (section 10)
PriceStep[] KeptSteps(decimal newBase, PriceStep[] steps);// drops steps not below the new base (P-1)
decimal AutoQuantity(IEnumerable<(decimal Amount, decimal? Max, bool Auto)> wishes, decimal price); // auto and Max >= price
```
- **Q** (present quantity) = sum of `amount` of wishes InGroup of the group. **Q1** = Q at E, stored. **Q2** = sum of `orders.amount` taken (Ordered) at the answer deadline.
- **Order total** = `Line(P, amount)`, written at hold and after each lowering. **Kept** = total − `refunded`. At payout: `commission`, `payout`, `plus_return` are stored on the order; group and supplier sums are sums of these rows (product 6, each rounded alone).
- **Savings** (`Views/Savings.cs`): rows of orders PaidOut with a group shop price: `Saving(shop, P, amount − refunded_quantity)` in the month of `paid_out_at`; plus `plus_return` of the order; minus Plus charges that succeeded (P-19).

## 6. Payments
### 6.1 Interface
```csharp
public interface IPaymentProvider          // one implementation in this version: TestProvider
{
    string Name { get; }                                                       // "Test provider"
    string HostedPath(Checkout checkout);                                      // "/test-pay/{checkout.Id}"
    Task<ProviderResult> Hold(string key, string methodRef, decimal amount);   // automatic yes with a saved card
    Task<ProviderResult> Release(string key, string holdRef, decimal amount);  // part (lowered amount) or all
    Task<ProviderResult> Take(string key, string holdRef, decimal amount);
    Task<ProviderResult> Refund(string key, string takeRef, decimal amount);   // also the Plus return
    Task<ProviderResult> Payout(string key, string accountRef, decimal amount);
    Task<ProviderResult> Charge(string key, string methodRef, decimal amount); // Pro and Plus periods
}
public record ProviderResult(bool Ok, string? Ref, string? Error);          // Error: a sentence
```
It is the one interface of the project, because the brief fixes a second implementation later. Registered scoped; the test provider uses the same `AppDb` as the `Work`, so its rows commit or roll back with the flow.

### 6.2 Test provider
- `test_provider_methods`: references `tpm_` + 20 random characters for a saved card or a payout account. Never a number. `removed_at` set when the owner removes it.
- `test_provider_ops`: the provider's own book. Same `key` again → the stored result (idempotent). Refs `tpo_` + 20 characters. Rules: Hold, Charge fail with "The test card was removed." when the method is removed; Payout fails when the account is removed; Release, Take, Refund fail when the amount exceeds what is left on the referenced operation ("More than is held."). Otherwise Ok.
- Hosted page `/test-pay/:id` (web, `pages/public/TestPayPage.tsx`): banner "Test payment: no real money", the lines and total, buttons "Approve (test)" and "Decline (test)", for purpose `pay` the box "Save this test card for automatic yes". No card field exists. Approve makes the methods and holds in the provider and calls `CheckoutFlow.Approved` in the same writer run.
- Nothing in this version can reach a real provider: there is no HTTP client in `Payments/`. A real Georgian provider is a later step: a second implementation, a callback endpoint for its hosted page, calls outside the writer lock with the same keys (`payments` row Pending first). Not designed here.

### 6.3 `Payments.cs`
`Payments.Run(kind, key, amount, refs, links)`: if a `payments` row with this key exists, return it, or, when it Failed, the newest Succeeded row of its `retry_of` chain if there is one; else call the provider, write the row (Succeeded with `provider_ref`, or Failed with `error`). Keys:

| Operation | Key |
|---|---|
| Hold (automatic yes) | `hold:{orderId}:{holdNumber}` |
| Hold made on the hosted page | `hold:{orderId}:{holdNumber}` (row written by `CheckoutFlow`) |
| Release | `release:{orderId}:{holdNumber}:{n}` (n counts releases of that hold) |
| Take | `take:{orderId}` |
| Refund | `refund:{orderId}:{reason}:{problemId or 0}` |
| Plus return | `plusReturn:{orderId}` |
| Payout | `payout:{orderId}` |
| Charge | `charge:{periodId}` |

A failed operation is a case (A-2). What a failure means: Hold → the wish is Asked with "The hold on your card failed"; Take → the order is Released and the wish is handled as a No at the deadline (8.2 `EndAnswers`), case; Refund, Plus return, Payout → the order waits (`paid_out_at` stays empty), case, retry; Charge → period Failed (P-11, P-15). Only Refund, Plus return and Payout can be retried; the others are final because the flow already moved on. "Retry" (A-6) runs the same operation with key `{key}#{attempt}`, links the new row by `retry_of` and, in the same writer run, calls `OrderFlow.PayOut` for the order when it waits for its payout. `PayOut` can run again safely: it stores `commission`, `payout`, `plus_return` on its first run and finishes (PaidOut, `paid_out_at`, wish `SetReceived`, notifications, `SupplierOrderFlow.FinishIfDone`) only once every refund, Plus return and payout of the order succeeded; the worker also runs it again each minute.

## 7. Data
Snake case by `EFCore.NamingConventions`, enums as text in the spelling of the C# member, ids `integer identity`, foreign keys `RESTRICT` unless named, every table has `created_at`. `?` = nullable. Text limits of 12.2.

**`Rules`** (`Data/Rules.cs`, column `settings.rules jsonb`, defaults in code; product 4, A-7):
```ts
interface Rules {
  closeDaysBefore: number /*6*/; closeDaysBeforeHomeElectronics: number /*13*/; auctionHours: number /*48*/
  antiSnipingMinutes: number /*5*/; antiSnipingMaxMinutes: number /*60*/; minStepPercent: number /*1*/
  answerHours: number /*24*/; acceptHours: number /*12*/; takeoverHours: number /*6*/; takeoverMax: number /*2*/
  confirmWithoutCodeHours: number /*48*/; reportHours: number /*48*/; supplierAnswerHours: number /*24*/; decideDays: number /*7*/
  rateDays: number /*14*/; cancelAfterTakeoverHours: number /*12*/; collectDays: number /*2*/; shopPriceDays: number /*45*/; wishDays: number /*60*/
  suspendMissed: number /*2*/; suspendLate: number /*3, of the last 10*/; suspendRatingBelow: number /*3.0*/; suspendMinRatings: number /*5*/
  warnRatingBelow: number /*3.5*/; recordDays: number /*90*/; suspendDays: number /*30*/
  commissionOn: boolean; plansOn: boolean; plusOn: boolean; proFee: Money /*49.00*/; freeAuctions: number /*10*/; freeAreas: number /*2*/
  proReduction: number /*1 point*/; plusFee: Money /*4.00*/; plusReturnPercent: number /*50*/ }
```
A group copies `Rules` into `groups.rules` when its auction opens and uses that copy for all its later deadlines and its commission; periods copy their fee. So a change counts only for auctions that open and periods that start later (A-7).

| Table | Columns | Constraints and indexes |
|---|---|---|
| `settings` | id, rules jsonb, phone, email, clock_offset_seconds, is_demo, seeded_on?, last_tick_at? | check id = 1 |
| `categories` | key (Category, primary key), commission_percent | 0 to 20 |
| `areas` | name, first_delivery_day | unique lower(name) |
| `users` | name, email?, password_hash?, role (Member, Supplier, Admin), household_id?, joined_household_at?, session_number, deleted_at? | unique email (lower case); index household_id |
| `password_links`, `invitations` | as version 1 | unique token_hash |
| `password_requests` | email, done_at? | index done_at |
| `households` | name, area_id, people, has_baby, has_pets, save_on text[], address?, phone?, prefers (Door, Pickup), card_ref?, card_saved_at?, closed_at?, demo_answer? (Pay, No, None) | people 1 to 8; index area_id |
| `products`, `shop_prices`, `baskets`, `basket_items` | as version 1 | as version 1 |
| `subscriptions`, `subscription_items`, `subscription_days` | as version 1 | as version 1 |
| `wishes` | household_id, made_by?, product_id?, free_text?, free_amount?, subscription_id?, group_id?, joined_group_at?, day?, amount?, max_price?, auto_buy, needed_by?, lasts_until?, ending_told_for?, state, asked_reason?, keep_wish (default true), way? (chosen), stop_told_for? (StopReason told once, 7.2), end_reason?, end_text?, ended_at?, demo_answer? | as version 1: product_id or free_text; auto_buy needs max_price; InGroup to Ordered need group_id; unique (household_id, product_id) where subscription_id is null and state in (Waiting, InGroup); unique (subscription_id, product_id, day) where state <> 'Ended'; index (group_id, state), (household_id, state), (state, lasts_until) |
| `groups` | code, product_id, area_id, day, state, opens_at, closes_at, ends_at?, rules jsonb?, ceiling?, commission_percent?, eligible int[] (supplier ids at opening), waiting_for? (NoSupplier, NoPriceLimit), quantity_at_end?, winning_bid_id?, price?, answer_until?, reminded_at?, shop_price?, shop_source?, shop_seen_on?, ordered_at?, ended_at?, stop_reason? | unique code (10 of a-z 2-9 without l, o); **unique (product_id, area_id, day) where state in (Open, Auction)**; index (state, opens_at), (state, ends_at), (state, answer_until) |
| `suppliers` | user_id, name, company_code char(9), contact, phone, categories text[], area_ids int[], door_area_ids int[], door_from? time, door_to? time, payout_ref?, card_ref?, card_saved_at?, terms_at, state (Active, Suspended), suspended_until?, suspended_reason?, suspended_by_admin, counting_from, warned_for? (Missed, Late, Rating), demo_accepts | unique user_id; unique lower(name); unique company_code; check company_code ~ '^[0-9]{9}$'; door_from < door_to when set; index state |
| `pickup_points` | supplier_id (cascade), name, address, hours, active | unique (supplier_id, lower(name)) |
| `bids` | group_id, supplier_id, state, price, steps jsonb `[{from,price}]`, minimum?, delivery_day, door_from? time, door_to? time, pickup_point_id?, commission_percent, seq bigint, first_at, placed_at, offered_at?, offer_until?, answered_at?, removed_reason?, outbid_told_at? | **unique (group_id, supplier_id)**; index (group_id, state); check door_from or pickup_point_id set; price > 0 |
| `bid_versions` | bid_id, price, steps jsonb, at | only inserts; index (bid_id, at). The history of S-3.1 |
| `supplier_orders` | group_id, supplier_id, bid_id, state, quantity, price, placed_at, accept_until?, accepted_at?, delivering_at?, cancelled_at?, cancel_reason?, cancel_text? ("I cannot deliver" reason), ended_at?, told_day_before | **unique group_id**; index (state, accept_until), (supplier_id, state) |
| `pass_ons` | supplier_order_id, supplier_id, bid_id, reason (Declined, NoAnswer, Suspended), counts_as_missed, at | index supplier_order_id |
| `orders` | wish_id, household_id, group_id, supplier_order_id?, state, amount, price, total, way, door_from?, door_to?, pickup_point_id?, delivery_day?, address?, phone?, code char(6)?, wrong_codes (0), hold_number, hold_ref?, take_ref?, plus, taken_at?, refunded (0), refunded_quantity (0), delivered?, handed_over_at?, confirmed_at?, nobody_home_at?, second_try_day?, ready_at?, not_collected_at?, late, report_until?, cancel_until?, commission?, payout?, plus_return?, paid_out_at?, stars?, rating_text?, rated_at?, told_day_before, ended_at? | **unique (wish_id, group_id)**; **unique code where state in (Ordered, ReadyForPickup, HandedOver, NobodyHome)**; index (group_id, state), (household_id, state), (supplier_order_id, state), (state, report_until); 0 <= refunded <= total; stars 1 to 5 |
| `problems` | order_id, household_id, kind, quantity, text, state, answer_until, supplier_reason?, answered_at?, decide_until?, decided_quantity?, admin_reason?, decided_at?, refund? | quantity > 0; index (state, answer_until), (state, decide_until), order_id |
| `record_events` | supplier_id, supplier_order_id, kind (Missed, Late), at | **unique (supplier_id, supplier_order_id)**: a Missed replaces a Late; index (supplier_id, at) |
| `periods` | kind (Pro, Plus), supplier_id?, household_id?, starts_at, ends_at, fee, renew, state (Active, Ended, Failed) | exactly one owner; **unique (kind, supplier_id) and (kind, household_id) where state = 'Active'**; index (state, ends_at) |
| `payments` | key, kind, state (Succeeded, Failed), amount, order_id?, supplier_id?, household_id?, period_id?, problem_id?, reason? (refunds: RefundReason), quantity? (refunds: amount of product), provider_ref?, error?, retry_of? | unique key; index (state, created_at), order_id |
| `checkouts` | id text (32 random bytes base64url), purpose, user_id, household_id?, supplier_id?, items jsonb? (`pay`: `[{wishId, price, amount, way}]` as sent), amount? (total), state, return_path, expires_at (30 min), done_at? | index (state, expires_at) |
| `test_provider_methods` | ref (primary key), kind (Card, PayoutAccount), owner text (`household:3`, `supplier:5`), removed_at? | |
| `test_provider_ops` | key (primary key), kind, method_ref?, parent_ref?, amount, ref, ok, error? | unique ref |
| `notifications` | user_id (cascade), household_id?, kind, day?, title, lines jsonb, link, updated_at, read_at? | index (user_id, created_at desc) |
| `messages` | supplier_id, notification_id?, to_email?, subject, body, state (Waiting, Sent, Failed, NotSent), tries, next_try_at?, error?, sent_at? | index (state, next_try_at) |
| `history` | group_id?, household_id?, order_id?, supplier_id?, actor_kind, actor_user_id?, text | only inserts |
| `request_log`, `job_errors` | as version 1 | |
| `demo_bids` | group_id, supplier_id, at, price, steps jsonb, minimum?, delivery_day, door, pickup_point_id?, done_at? | index (done_at, at) |

Derived, never stored: Q, households of a group, lowest price and leader, the plan of a supplier (Pro when an Active Pro period covers now, else Free; when `plansOn` is false there are no limits and the reduction is 0, so the rate is the category rate), Plus of a household, record counts, ratings, cases, the newest shop price.

## 8. Transitions
Each method checks its guard after the lock, throws `DomainException(code, sentence)` when it fails, writes `history`, notifications and payments. No other code sets a `state`. M member, S supplier, A admin, T worker. Every row of the tables below has a test (19).

### 8.1 Wishes (`WishFlow`, `Placement`)
| Method | From → to | Guard and effect |
|---|---|---|
| `Add`, `Place`, `Join`, `Change`, `Leave`, `Keep`, `End` | as version 1 | Without block, merge, split, move of day (W-7, W-8 gone). `Join`: group Open or Auction and `now < (ends_at ?? closes_at)`, else `groupClosed`. `Change` while Auction: amount and limits free (they change Q and the lowest price) |
| `AtEnd` | InGroup → Yes, Asked | From `EndAuction`. Yes when all of product 7.1 hold; then `OrderFlow.Hold` with the saved card; a failed hold → Asked, `asked_reason` "The hold on your card failed". Asked reasons: "0.12 above your highest price", "Add your address for door delivery", "No saved test card", "The supplier delivers on Sat 26 Dec, after your date", "Only pickup: please choose" |
| `Pay` | Asked, No → Yes | From `CheckoutFlow.Approved`; group Answering, `now < answer_until`, seen price = P. Makes or re-holds the order |
| `SayNo` | Asked, Yes → No | `now < answer_until`; Yes: `OrderFlow.Release`. Stores `keep_wish` |
| `Lower` | Asked, Yes: amount down | Multiple of `smallest`, > 0, < amount. Yes: `OrderFlow.Lower` |
| `FinishAnswers` | Asked → No; No → Waiting (one-time and `keep_wish`, then `Place`, never the same group) or Ended (saidNo, noAnswer) | T at `answer_until`, before orders are placed |
| `SetOrdered` | Yes → Ordered | From `GroupFlow.EndAnswers` |
| `SetReceived` | Ordered → Received | Order Confirmed or PaidOut (also after partial refunds) |
| `OrderEnded` | Ordered → Waiting (one-time, then `Place` with group day excluded) or Ended (`refunded`, `notCollected`) | Order Refunded in full (R-2) or Not collected |
| `GroupStopped` | InGroup, Asked, Yes, No → Waiting (one-time, `Place` excluding this day) or Ended (`groupStopped`) | `OrderFlow.Release` only for the wish's order when it is Held; orders already Released or Refunded are left as they are. Wishes in other states (already Waiting or Ended through `OrderEnded`) are skipped. Notification once per wish for noSupplier and noPriceLimit (`stop_told_for`) |

### 8.2 Groups (`GroupFlow`)
| Method | From → to | Who | Guard and effect |
|---|---|---|---|
| `OpenAuction` | Open → Auction or stays Open | T at `opens_at` (late start 4) | Needs a wish, a ceiling (`Money.Ceiling` with the shop price if `seen_on >= Day(now) - shopPriceDays`, and the highest prices of InGroup wishes) and at least one eligible supplier with a payout account. Eligible = Active, category and area served; the payout account is checked at the bid (S-1.2), so a supplier that connects it after the opening can still bid. Else `waiting_for` = NoSupplier or NoPriceLimit and the wish texts and cases follow. Sets `rules`, `ceiling`, `commission_percent` (0 when `commissionOn` is false), `eligible`, `ends_at = closes_at`. Notifies members (once) and the eligible suppliers (one per day) |
| `StopOpen` | Open → Stopped | T at `closes_at` | Reason: `waiting_for`, or `noWishes` |
| `EndAuction` | Auction → Answering or Stopped | T at `ends_at` | No wish: Stopped (`noWishes`). No active bid: Stopped (`noValidBid`), bids Lost. `TooLate(In(now, answerHours) + acceptHours, leader's delivery_day)`: Stopped (`tooLate`), bids Lost, no hold made. Else `quantity_at_end` = Q, leader Won, others Lost, `price` = PriceAt(Q1), `winning_bid_id`, shop price copy (P-16), `answer_until = In(now, answerHours)` (now of this worker run: a late end still gives the full time), each wish `AtEnd` |
| `EndAnswers` | Answering → Ordered or Stopped | T at `answer_until` | `TooLate(In(now, acceptHours), winner's delivery_day)`: Stop(`tooLate`) (holds released, nothing taken). Else `FinishAnswers`; each Held order `OrderFlow.Take` (a failed take: order Released, wish as a No at the deadline: `keep_wish` → Waiting and `Place`, else Ended `saidNo`); Q2 = sum of `amount` of the orders now Ordered; Q2 = 0 → Stopped (`nobodyPaid`); Q2 < winner's minimum → each Ordered order `RefundAll(belowMinimum)`, then `Stop(belowMinimum)` (the wishes are still Yes and go through `GroupStopped`); else wishes `SetOrdered`, `SupplierOrderFlow.Place` |
| `Stop` | Open, Auction, Answering, Ordered → Stopped | flows | Wishes `GroupStopped`; Auction: active bids Lost |
| `FinishIfDone` | Ordered → Done | any | Supplier order Done |

Stop reasons: `noSupplier`, `noPriceLimit`, `noWishes`, `noValidBid`, `nobodyPaid`, `belowMinimum`, `supplierFailed`, `tooLate`.

### 8.3 Bids (`BidFlow`)
| Method | Guard and effect |
|---|---|
| `Place(group, input)` | S: supplier Active (`suspended`), in `eligible` (`notEligible`), payout connected (`noPayoutAccount`), group Auction and `now < ends_at` (`auctionEnded`). New bid: on Free with plans on, auctions with a bid this Tbilisi month < `freeAuctions` and `area_ids.length <= freeAreas` (`planLimit`). `Auction.WhyRefused` (`invalid` for steps, `aboveCeiling`, `bidTooHigh`, `minimumTooHigh`). Delivery day in `BidDays`; door window only if the area is in `door_area_ids`; pickup point own and active; at least one way. New: `commission_percent = Rate(group, reduction of the plan now; 0 with plans off)`, `first_at`. Lowered: steps by `KeptSteps`, rate stays. Writes `seq`, `placed_at`, `bid_versions`, `ends_at = Extended(...)`. Notifies the supplier that led before ("outbid", at most once per hour per auction: `outbid_told_at`) |
| `Remove(bid, reason)` | Active → Removed: supplier suspended (T or A) |
| `Win`, `Lose` | From `EndAuction` |
| `Offer` | Lost → Offered, `offer_until = In(now, takeoverHours)` |
| `TakeOver` / `NoThanks` | Offered → TookOver (S, `now < offer_until`) / Declined (S, or T at `offer_until`, or suspension) |

### 8.4 Supplier orders (`SupplierOrderFlow`)
| Method | From → to | Guard and effect |
|---|---|---|
| `Place` | → WaitingToAccept | Winner's supplier and bid, `quantity` = Q2, `accept_until = In(now, acceptHours)`. Winner suspended → `PassOn(suspended)` at once |
| `Accept` | WaitingToAccept → Accepted | S = current supplier, `now < accept_until` and no `pass_ons` row for this supplier order (winner) or its bid Offered and `now < offer_until`. Takeover: `supplier_id`, `bid_id` change, bid TookOver; orders get the new day, window or point by way; where one changed: `cancel_until = min(In(now, cancelAfterTakeoverHours), StartOf(day))`; members told "Your supplier changed". Codes made on accept (random 6 digits, unique among active orders); notification "Ordered" with code |
| `Decline` / T at the deadline | WaitingToAccept stays | Winner: `PassOn(declined or noAnswer, counts_as_missed)`, `record_events` Missed. Offered: bid Declined (does not count), then `OfferNext` |
| `PassOn` | | Row in `pass_ons`; `OfferNext` |
| `OfferNext` | | Next Lost bid by PriceAt(Q1), then seq, skipping: supplier suspended, delivery day after the winner's, `TooLate(In(now, takeoverHours), its day)`, missing a way some order has, minimum > Q2. At most `takeoverMax` offered in total. None → `Cancel(noSupplier)` |
| `CannotDeliver(reason)` | Accepted → Cancelled | S, `now < StartOf(delivery_day)` (from then on it is Delivering, and a failed delivery is Not delivered). Record Missed. `Cancel` |
| `Cancel` | → Cancelled | Each order not ended → `OrderFlow.RefundAll(reason)`; group Stopped (`supplierFailed`, or `tooLate` for reason `tooLate`) |
| `StartDelivering` | Accepted → Delivering | T at `StartOf(delivery_day)` of the bid |
| `FinishIfDone` | Delivering → Done | Every order PaidOut, Refunded or Released; record Late if any order `late` and not Missed; `SupplierFlow.CheckRecord` |

### 8.5 Orders (`OrderFlow`)
| Method | From → to | Guard and effect |
|---|---|---|
| `Hold` | → Held | Made at yes (automatic or hosted page). `amount`, `price` = P, `total`, `way`, `hold_number + 1`, `hold_ref`. One order per wish and group: a Released order of the wish in the same group is held again (No then Pay); a wish in a new group always gets a new order. `Wish.orderId` is its newest order |
| `Lower` | Held | `Release` of the difference, new `total` (P-9) |
| `Release` | Held → Released | Release of the whole hold (R-1) |
| `Take` | Held → Ordered | `take:{id}`, `taken_at`, `plus` = household has Plus now, copies address and phone for door |
| `Handover(code, delivered)` | Ordered, ReadyForPickup, NobodyHome → Confirmed | S of the order; code equal, else `wrong_codes + 1` and a `wrongCode` result that is committed (3.1, 10); 0 < delivered <= amount; delivered < amount → `Refund(shortHandover, amount − delivered)`. `late` when after `EndOf(delivery_day)` (second try: after `EndOf(second_try_day)`); refused from the handover limit on (`notPossibleNow`: it is Not delivered). **Handover limit** = `EndOf(second_try_day)` when `second_try_day` is set, else `LateUntil(delivery_day)`. `report_until = In(now, reportHours)` |
| `WithoutCode` | Ordered, NobodyHome → HandedOver | S; `handed_over_at`; same late rule and handover limit |
| `NobodyHome` | Ordered (door) → NobodyHome; NobodyHome → NotCollected | S on the delivery day (or later until `LateUntil`, late); first: `second_try_day` = `delivery_day + 1` when marked on the delivery day, else `Day(now) + 1`; second: on the second-try day: NotCollected, `report_until = In(now, reportHours)` |
| `Ready` | Ordered (pickup) → ReadyForPickup | S from `StartOf(delivery_day)` until `LateUntil`; after `EndOf` it is late |
| `GotIt` | HandedOver → Confirmed | M; `confirmed_at = now`, `report_until = In(now, reportHours)` |
| `AutoConfirm` | HandedOver → Confirmed | T at `handed_over_at + confirmWithoutCodeHours`; `confirmed_at = now`, `report_until = In(now, reportHours)`, as `GotIt` |
| `NotDelivered` | Ordered (no mark), NobodyHome (second try passed) → Refunded | T at `LateUntil(delivery_day)` or `EndOf(second_try_day)`; `RefundAll(notDelivered)`; record Missed |
| `NotCollected` | ReadyForPickup → NotCollected | T at `CollectUntil(delivery_day)`; `report_until = In(now, reportHours)`, as the second `NobodyHome` (payout and R-7 reports wait for it) |
| `CancelAfterTakeover` | Ordered → Refunded | M, `now < cancel_until`; `RefundAll(cancelledAfterTakeover)`; not counted |
| `Refund(reason, quantity, problem?)` | same state | `Line(P, quantity)`, never more than total − refunded; adds `refunded`, `refunded_quantity`; when `refunded_quantity` reaches `amount` the refund is the rest (total − refunded) instead, so separate rounding never leaves a cent; whole total → Refunded and, only when the wish is Ordered, `WishFlow.OrderEnded` (a Yes wish of `belowMinimum` goes through `GroupStopped`; a wish Ended by Not collected stays Ended) |
| `RefundAll(reason)` | → Refunded | Rest of the total, as `Refund` (same `OrderEnded` rule) |
| `PayOut` | Confirmed, NotCollected → PaidOut | T at `report_until` and each minute after until done (6.3), no problem Open or Disputed. kept, `Commission(kept, bid.commission_percent)`, `Payout`, Payout op to the supplier's `payout_ref` (kept 0: no payout op); Plus return (refund to the household's card) when `orders.plus` is true, also if Plus ended since (P-18). Wish `SetReceived` when it is Ordered (a Not collected wish is already Ended), notifications `paidOut`, `supplierPaid` |
| `Rate` | Confirmed, PaidOut | M once, `now < confirmed_at + rateDays`; `SupplierFlow.CheckRecord` |

### 8.6 Problems (`ProblemFlow`)
`Report` (M; order Confirmed, NotCollected, or HandedOver for `didNotGet`; `now < report_until`, or any time while HandedOver; quantity <= amount − quantity refunded by `shortHandover` − the order's other problems not refused (Decided with a refund: `decided_quantity`; else `quantity`), the same number as `reportMost`; Open, `answer_until = In(now, supplierAnswerHours)`) · `Accept` (S, Open → Accepted, `Refund(problem)`) · `Dispute(reason)` (S, Open → Disputed, `decide_until = now + decideDays`) · `AutoAccept` (T at `answer_until`) · `Decide(quantity?, reason)` (A, Disputed → Decided; quantity null = refuse; quantity <= claimed) · `AutoDecide` (T at `decide_until`, refund of the claimed quantity). Kinds `wasAtHome` and `goodsNotThere` only for NotCollected; `didNotGet` only for HandedOver (quantity = all).

### 8.7 Suppliers and periods (`SupplierFlow`, `PeriodFlow`, `CheckoutFlow`)
- `SignUp`: user (role Supplier) and supplier in one run; `terms_at`, `counting_from = now`, Free. Payout account later by checkout `payoutAccount`.
- `ChangeProfile`: all but `company_code`; areas on Free at most `freeAreas` when plans are on (`planLimit`); counts for auctions that open later (they copy `eligible`).
- `CheckRecord(supplier)` after each `record_events` row and each rating: counts since `max(counting_from, now − recordDays)`: missed; late among the last 10 supplier orders that ended or were passed on; average of the last 10 ratings when at least `suspendMinRatings`. Threshold → `Suspend(by: time)`. One below (missed = threshold − 1, late = threshold − 1, rating below `warnRatingBelow`) → `warned_for` and a warning once per kind until it changes.
- `Suspend(reason, byAdmin)`: Active → Suspended, `suspended_until = now + suspendDays`; bids Active → Removed; an Offered bid → Declined and `OfferNext` for its supplier order, as an offered `Decline`; supplier orders WaitingToAccept where it is current → `PassOn(suspended)` (not counted). `Lift` (A early, or T at `suspended_until`): → Active, `counting_from = now`.
- `PeriodFlow`: `StartPro` (from checkout `pro`: period, Charge with the new card), `ToFree` (`renew = false`; plan stays Pro until `ends_at`), `JoinPlus` (needs `card_ref`, else `noSavedCard`; Charge; failure → `paymentFailed`, nothing made), `CancelPlus` (`renew = false`), `Renew` (T at `ends_at`: `renew` and setting on → new period with the fee now, Charge; failure → Failed, notification), `End` (T: `renew` false → Ended). Removing the household card sets `renew = false` on Plus (M-10.2).
- `CheckoutFlow`: `Start(purpose, ...)` makes the row and returns `HostedPath`; `Approved(checkout, saveCard)` and `Declined` are called by the test provider endpoint; an expired, done or foreign checkout → 404.

## 9. Worker
`WorkerService` waits for the next event or one minute and runs `Ticker.RunAsync()`; a `SemaphoreSlim` taken by the service and by `/admin/clock` lets one run at a time. Each unit (one group, one supplier order, one order, one problem, one period, one supplier, one subscription, one wish) is its own `Writer.RunAsync`, which loads it again and checks state and deadline after the lock: running twice has no second effect (Y-2). An exception rolls back that unit, is logged and kept in `job_errors` (a case); success deletes the row.

Steps in this order:
0 demo plans (18) · 1 `OpenAuction`, `StopOpen` · 2 `EndAuction` · 3 `EndAnswers` · 4 accept and offer deadlines (`Decline` as T, `NoThanks` as T), `StartDelivering` · 5 `NotDelivered`, `NotCollected`, `AutoConfirm` · 6 `AutoAccept`, `AutoDecide` · 7 `PayOut` · 8 `Renew`, `End` of periods · 9 `Lift` · 10 subscriptions: `Resume`, `MakeWishes` · 11 wishes: needed by or `lasts_until` passed → Ended; `Place` for Waiting · 12 reminders · 13 checkouts Open past `expires_at` → Expired; `request_log` older than a day deleted.

| Reminder | When | Once, because of |
|---|---|---|
| Pay (member) | `answer_until − 4 h`, not after it | `groups.reminded_at` |
| Subscription soon | C − 2 days | `subscription_days.told_at` |
| Wish ends in 7 days | `lasts_until − 7 days` | `wishes.ending_told_for` |
| Tomorrow (member and supplier) | `delivery_day − 1`, 10:00 | `orders.told_day_before`, `supplier_orders.told_day_before` |

**Days off** (Y-7, product 4). `Ticker.RunAsync` reads `settings.last_tick_at` (L) at its start and writes its `now` there at its end. A supplier deadline d *passed while off* when `L < d < now − 2 min` (the demo clock runs each event at its own time, so never there). Such a deadline counts against nobody: `accept_until` and `offer_until` become `In(now, acceptHours or takeoverHours)` and the supplier is told again, unless the new deadline is `TooLate` for the bid's day: then the winner's supplier order is `Cancel(tooLate)` and an offered bid is Declined, both not counted, the offer followed by `OfferNext`; a problem's `answer_until` becomes `In(now, supplierAnswerHours)`; `NotDelivered` still refunds but records no Missed and no Late. Member deadlines are not moved.

`Ticker.NextEventAsync(after)` = the earliest time strictly after `after` of all deadlines above (and, with demo, `ends_at − 3 min` of live auctions and planned demo times). Used by the service and the demo clock.

## 10. Security
- **Local only**, as version 1: Kestrel on `IPAddress.Loopback` 5090 set in code; Host must be `127.0.0.1` or `localhost` (400); for every method but GET and HEAD an `Origin`, if sent, must be `http://127.0.0.1:5090` or `http://localhost:5090` (dev also 5183), else 403. Headers: the CSP of version 1 (`default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'`), `nosniff`, `Referrer-Policy: no-referrer`, `Cache-Control: no-store` on `/api`. No CORS.
- **Cookie** `ertad`: HttpOnly, `SameSite=Strict`, path `/`, 30 days sliding, `SameAsRequest`; holds user id and `session_number`; each request loads the user (deleted or other number → signed out); role, household and supplier come from the database. 401/403 without redirect. Data protection keys `.secrets/keys`, application name `Ertad`.
- **Passwords**: `PasswordHasher<User>`, 10 to 200 characters; unknown email verifies a fixed dummy hash (same text, same time). A used password link raises `session_number`. Invitation and password tokens: 32 random bytes base64url, SHA-256 in the database, shown once. Only the newest unused password link of a person works.
- **CSRF**: SameSite=Strict, the origin check, JSON bodies only, `Idempotency-Key` header (needs a CORS preflight another site cannot pass).
- **Rate limits**: 5 wrong passwords per email (known or not) in 15 minutes → `tooManyTries` for 15 minutes (memory, real time, cleared by a good sign-in). Sign-up, supplier sign-up, forgot, join, password and token reads share a fixed window `Limits:PerMinute` (120; tests raise it) → `tooManyRequests`. Forgot: at most 3 requests per email per day stored, the answer is always the same. Delivery codes: a wrong code on P `/deliveries/{orderId}/handover` adds 1 to `orders.wrong_codes` (committed although the answer is 409, see 3.1); from 5 on that order takes no code any more (`tooManyTries`, `retryAt` null, `detail` points to "Handed over without code", which lets the household confirm or say it did not get it). Per supplier at most 20 wrong codes per hour over both code calls (memory, real time) → `tooManyTries`.
- **Checkouts**: the id is a 32-byte random token; only the user who started it may read or answer it (404 otherwise); 30 minutes.
- **No card or bank numbers** anywhere: only `tpm_` and `tpo_` references.
- Old supplier links `/api/supplier/{token}` of version 1: no route; `/s/:token` in the web shows "This link no longer works".
- First admin without demo: command `create-admin` (20). Sign-up makes members or suppliers only.

**Personal data per answer** (tests search answers for test names, 19):
| Answers for | May have |
|---|---|
| Visitor, member of another area | Groups: households count, quantity, live price, ceiling. No household data. No winner or supplier name of a group (`GroupPage.winner` null; `stateText`, `deliveryText` and timeline labels without name or point). Public supplier profiles |
| Member | Own household, own orders, names of its own members. Supplier name and profile from E on; supplier phone only on its own door orders from Ordered on |
| Supplier | Groups it is eligible for: counts, quantities, `automaticAtLowest`, ceiling, lowest price, bid history as price and time, own bids, `AutoQuantity` only at `BidForm.maxPrice` (the preview never answers it for a price of its choice). Never who bid, never single highest prices. For its own orders only (it is the supplier order's current supplier and accepted it): household name, and for door address and phone (from Accepted until 14 days after the order ended). A winner that passed the order on sees the page without households; a supplier whose offer ended in Declined gets 404 |
| Admin | All, read. Household address and phone only on supplier order pages and problems |

Log lines have ids only.

## 11. Notifications, email, texts
- **The server writes every sentence with numbers or deadlines** (`Domain/Texts.cs`): wish and group states (product 7), pay terms (M-6.5), order states, refusals of bids, notifications, emails, cases. The web writes labels, headings and fixed help. Formats: `Sun 20 Dec, 20:00`, `Sat 26 Dec`, `1.31 ₾ per kg`, `1,319.12 ₾`, `10 kg`, `0.5 kg`, `2 packs`.
- `Notify.Member(household, kind, day, title, line, link)`: one row per member of the household. `Notify.Supplier(supplier, ...)`: one row for its user and, if email is set up and demo off, a `messages` row Waiting (else NotSent). An unread row of the same kind and day changed in the last 5 minutes gets the new line and a plural title ("5 deliveries tomorrow", "6 products ordered"); a title that names a product always comes with its plural, and each line starts with the product. 90 days shown.
- **Email outbox** (`MailService`, as version 1): every 20 s, outside the writer lock, sends Waiting messages with `next_try_at <= now`; tries at once, after 5 and 30 minutes, then Failed (a case). Section `Email` in `.secrets/appsettings.Local.json` (`Host`, `Port`, `User`, `Password`, `From`, `Tls`). No section = not set up. Bodies have paths only (`http://127.0.0.1:5090/supplier/orders/12`), never tokens. Members get no email.
- `ListParser`, `ProductSearch`: as version 1.

## 12. API: common
### 12.1 Form
Paths begin with `/api`. JSON camelCase, enums camelCase strings, every member always present (`null` when empty); `?` marks the only request members that may be left out. 200 with the named type, or 204 where it says "–". `G P U D` = GET POST PUT DELETE; P, U, D need `Idempotency-Key`. After a change the answer is the new state of the thing; hooks then invalidate their side (`['member']`, `['supplier']`, `['admin']`).
```ts
type Day = string      // "2026-12-26"
type Time = string     // "2026-12-20T16:00:00Z"
type Clock = string    // "17:00", Tbilisi
type Money = number    // GEL, 2 decimals
type Amount = number   // unit of the product, up to 3 decimals
type Percent = number  // 5 = 5 %, up to 2 decimals
interface Problem { status: number; title: string; detail: string | null; code: ErrorCode | null
  errors: Record<string, string[]> | null; retryAt: Time | null; wish: ExistingWish | null }
interface ExistingWish { productId: number; productName: string; amount: Amount; unit: Unit; wishId: number | null; day: Day | null
  subscriptionId: number | null; subscriptionName: string | null }
```
### 12.2 Errors
`detail` is always a sentence to show. After a 409 the page shows `detail` and loads again. Limits: names 1 to 80 in one line, email 254, phone 30 (digits, space, + -), address and notes 300, hours 100, free text 200, pasted list 4000 and 50 rows, texts and reasons 1000, amounts > 0 and ≤ 100000, prices > 0 and ≤ 100000 with 2 decimals, company code exactly 9 digits.

| Status | `code` | When |
|---|---|---|
| 400 | `invalid`, `missingKey` | Input (with `errors`); header missing |
| 401 | `notSignedIn`, `wrongSignIn` | No cookie; wrong email or password |
| 403 | `wrongRole`, `noHousehold` | Wrong role on a path; member without household |
| 404 | `notFound`, `linkNotFound` | Also all a person may not see |
| 409 | `changed` | The price or total seen is not the one now (pay) |
| 409 | `emailInUse`, `companyCodeInUse` | Sign-up, profile |
| 409 | `groupClosed`, `otherArea`, `alreadyWanted`, `inOtherGroup`, `inSubscription` | Joining and wishes, as version 1 |
| 409 | `notPossibleNow` | State or deadline does not allow it any more; `detail` says what is true now |
| 409 | `householdHasOrders`, `answersOpen`, `ownerOnly`, `inUse` | As version 1 (`answersOpen`: change of area while Asked, Yes or Ordered) |
| 409 | `auctionEnded`, `bidTooHigh`, `aboveCeiling`, `minimumTooHigh` | Bids (S-3.3 sentences) |
| 409 | `notEligible`, `planLimit`, `noPayoutAccount`, `suspended` | Supplier may not bid or act; `detail` says why and what helps |
| 409 | `noSavedCard`, `paymentFailed` | Automatic buy and Plus; a charge the test provider refused |
| 409 | `wrongCode` | Code of another order or unknown |
| 429 | `tooManyTries`, `tooManyRequests` | With `retryAt` |
| 500 | null | Never details |
```ts
type ErrorCode = 'invalid' | 'missingKey' | 'notSignedIn' | 'wrongSignIn' | 'wrongRole' | 'noHousehold' | 'notFound' | 'linkNotFound'
  | 'changed' | 'emailInUse' | 'companyCodeInUse' | 'groupClosed' | 'otherArea' | 'alreadyWanted' | 'inOtherGroup' | 'inSubscription'
  | 'notPossibleNow' | 'householdHasOrders' | 'answersOpen' | 'ownerOnly' | 'inUse' | 'auctionEnded' | 'bidTooHigh' | 'aboveCeiling'
  | 'minimumTooHigh' | 'notEligible' | 'planLimit' | 'noPayoutAccount' | 'suspended' | 'noSavedCard' | 'paymentFailed' | 'wrongCode'
  | 'tooManyTries' | 'tooManyRequests'
```
### 12.3 Enums
```ts
type Role = 'member' | 'supplier' | 'admin'
type DemoPerson = 'nino' | 'keti' | 'kartli' | 'admin'
type Category = 'foodBasics' | 'freshProduce' | 'dairyBreakfast' | 'cleaning' | 'baby' | 'pets' | 'homeElectronics'
type Unit = 'kg' | 'l' | 'pack' | 'piece'
type Rhythm = 'weekly' | 'every2Weeks' | 'every4Weeks'
type HowOften = 'once' | Rhythm
type BasketFor = 'everyone' | 'baby' | 'pets' | 'cleaning' | 'dairyBreakfast' | 'freshProduce'
type Way = 'door' | 'pickup'
type WishState = 'waiting' | 'inGroup' | 'asked' | 'yes' | 'no' | 'ordered' | 'received' | 'ended'
type WishEnd = 'cancelled' | 'leftGroup' | 'saidNo' | 'noAnswer' | 'groupStopped' | 'datePassed' | 'cannotGet' | 'refunded'
  | 'notCollected' | 'skipped' | 'movedArea'
type GroupState = 'open' | 'auction' | 'answering' | 'ordered' | 'done' | 'stopped'
type StopReason = 'noSupplier' | 'noPriceLimit' | 'noWishes' | 'noValidBid' | 'nobodyPaid' | 'belowMinimum' | 'supplierFailed' | 'tooLate'
type BidState = 'active' | 'won' | 'lost' | 'offered' | 'tookOver' | 'declined' | 'removed'
type SupplierOrderState = 'waitingToAccept' | 'accepted' | 'delivering' | 'done' | 'cancelled'
type PassOnReason = 'declined' | 'noAnswer' | 'suspended'
type OrderState = 'held' | 'released' | 'ordered' | 'readyForPickup' | 'handedOver' | 'nobodyHome' | 'confirmed' | 'notCollected'
  | 'paidOut' | 'refunded'
type RefundReason = 'shortHandover' | 'problem' | 'notDelivered' | 'supplierCancelled' | 'noSupplier' | 'cancelledAfterTakeover' | 'belowMinimum' | 'tooLate'
type ProblemKind = 'missing' | 'damaged' | 'wrong' | 'badQuality' | 'didNotGet' | 'wasAtHome' | 'goodsNotThere'
type ProblemState = 'open' | 'accepted' | 'disputed' | 'decided'
type SubscriptionState = 'active' | 'paused' | 'cancelled'
type SupplierState = 'active' | 'suspended'
type Plan = 'free' | 'pro'
type PaymentKind = 'hold' | 'release' | 'take' | 'refund' | 'plusReturn' | 'payout' | 'charge'
type PaymentState = 'succeeded' | 'failed'
type CheckoutPurpose = 'pay' | 'saveCard' | 'pro' | 'payoutAccount'
type CheckoutState = 'open' | 'approved' | 'declined' | 'expired'
type CaseKind = 'disputedProblem' | 'passwordRequest' | 'freeText' | 'noSupplier' | 'noPriceLimit' | 'oldShopPrice' | 'failedPayment'
  | 'failedEmail' | 'systemError'
type Tone = 'neutral' | 'good' | 'warn' | 'bad'
type NotificationKind =
  | 'auctionOpened' | 'payNeeded' | 'yesForYou' | 'payReminder' | 'paid' | 'ordered' | 'supplierChanged' | 'notOrdered' | 'refunded'
  | 'tomorrow' | 'readyForPickup' | 'handedOverWithoutCode' | 'nobodyHome' | 'notCollected' | 'problemAnswered' | 'paidOut'
  | 'subscriptionSoon' | 'wishEnding' | 'freeTextAnswered' | 'plusCharged' | 'plusFailed'                       // member
  | 'auctionsOpened' | 'outbid' | 'auctionWon' | 'auctionLost' | 'orderToAccept' | 'takeoverOffered' | 'deliveryTomorrow'
  | 'problemReported' | 'problemDecided' | 'supplierPaid' | 'recordWarning' | 'suspended' | 'lifted' | 'planCharged' | 'planFailed' // supplier
```
### 12.4 Shared parts
```ts
interface Status { tone: Tone; text: string }
interface Product { id: number; name: string; category: Category; unit: Unit; smallest: Amount; most: Amount; accept: string }
interface ShopPrice { price: Money; source: string; seenOn: Day }
interface Comparison extends ShopPrice { percentBelow: number | null; difference: Money /* per unit, may be negative */; forAmount: Money | null }
interface Area { id: number; name: string; nextDeliveryDay: Day }
interface Window { from: Clock; to: Clock }
interface PriceStep { from: Amount; price: Money }
interface PickupPoint { id: number; name: string; address: string; hours: string }
interface SupplierBrief { id: number; name: string; rating: number | null /* 4.7 */; ratings: number; isNew: boolean }
interface Delivery { way: Way; day: Day; window: Window | null; point: PickupPoint | null
  collectUntil: Time | null /* pickup: CollectUntil(day) */; text: string } // "Sat 26 Dec, 17:00-20:00 at your door"
interface Notification { id: number; kind: NotificationKind; at: Time; title: string; lines: string[]; link: string; read: boolean }
interface CheckoutStart { checkoutPath: string }   // "/test-pay/<id>"; the browser navigates there
```
Notifications, for member and supplier: G `/notifications` → `Notification[]`; P `/notifications/read` `{ids: number[] | null}` → `{unread: number}`.

## 13. API: visitor and account
### 13.1 Account (key needed, answers not stored)
| Call | Who | Request → answer | Errors |
|---|---|---|---|
| G `/session` | all | → `Session` | |
| P `/account/sign-up` | visitor | `SignUp` → `Session` | `emailInUse` |
| P `/account/supplier-sign-up` | visitor | `SupplierSignUp` → `Session` (role supplier) | `emailInUse`, `companyCodeInUse`, `planLimit` (areas) |
| P `/account/sign-in` | visitor | `{email, password}` → `Session` | `wrongSignIn`, `tooManyTries` |
| P `/account/sign-out` | signed in | – | |
| P `/account/forgot` | visitor | `{email}` → `{text: string}` (always the same text, M-1) | `tooManyRequests` |
| P `/account/demo` | all, demo only (else 404) | `{as: DemoPerson}` → `Session` | |
| G `/invitations/{token}` · P `/account/join` · P `/account/accept-invitation` · G `/password-links/{token}` · P `/account/password` | as version 1 | as version 1 (`InvitationView`, `{token,name,email,password}`, `{token}`, `{name}`, `{token,password}` → `Session`) | `linkNotFound`, `emailInUse`, `householdHasOrders` |
```ts
interface Session { now: Time; today: Day; user: { id: number; name: string; role: Role } | null
  household: Household | null; supplier: SupplierSelf | null; unread: number; help: { phone: string; email: string }
  plusOn: boolean; plansOn: boolean; demo: { people: DemoPerson[] } | null }
interface Household { id: number; name: string; areaId: number; areaName: string }
interface SupplierSelf { id: number; name: string; state: SupplierState; plan: Plan; payoutConnected: boolean }
interface SignUp { name: string; email: string; password: string; household: { areaId: number; people: number; hasBaby: boolean; hasPets: boolean } }
interface SupplierProfileInput { companyName: string; contact: string; phone: string; categories: Category[] /* 1+ */; areaIds: number[] /* 1+ */
  door: { areaIds: number[] /* subset of areaIds */; window: Window } | null
  pickupPoints: { id: number | null; name: string; address: string; hours: string }[] }  // door or at least one point
interface SupplierSignUp extends SupplierProfileInput { companyCode: string; email: string; password: string; acceptTerms: true }
interface SupplierProfileChange extends SupplierProfileInput { email: string }   // S-7.1
interface InvitationView { invitedBy: string; householdName: string; shared: string[]; expiresAt: Time; alreadyMember: boolean
  leaving: { householdName: string; refused: string | null; texts: string[] } | null }
```
### 13.2 Visitor
| Call | Who | Request → answer | Errors |
|---|---|---|---|
| G `/start` | all | → `{areas: Area[]; groups: GroupCard[] /* at most 3 */}` | |
| G `/areas` | all | → `Area[]` | |
| G `/groups/{code}` | all | → `GroupPage` | `notFound` |
| G `/products?q=&category=&limit=20` | all | → `ProductHit[]` (`group` only for a member, own area) | |
| G `/suppliers/{id}` | all | → `SupplierProfile` | `notFound` |
| G `/sell/terms` | all | → `SupplierTerms` (S-1.3) | |
| G `/health` | all | → `{status: 'ok'}` | |
```ts
interface ProductHit { product: Product; shopPrice: ShopPrice | null; group: { code: string; day: Day; closesAt: Time } | null; lastAmount: Amount | null }
type GroupPrice =
  | { kind: 'none'; opensAt: Time; text: string }                  // before the auction; text: "No price yet. Suppliers bid from Fri 18 Dec, 20:00." or the waiting reason
  | { kind: 'live'; price: Money | null /* null: no bid yet */; bids: number; ceiling: Money
      next: { from: Amount; price: Money; missing: Amount } | null } // leading bid's next lower step (M-4)
  | { kind: 'final'; price: Money }
interface GroupCard { code: string; product: Product; areaName: string; day: Day; deliveryText: string /* G-11 */
  state: GroupState; stateText: string /* 7.2 */; // both name the supplier and point only for a viewer that would get GroupPage.winner, else "Ordered. Delivery on Sat 26 Dec"
  closesAt: Time; endsAt: Time | null; households: number; quantity: Amount
  price: GroupPrice; shopPrice: ShopPrice | null; comparison: Comparison | null; mine: Amount | null }
interface GroupPage extends GroupCard {
  viewer: 'visitor' | 'ownArea' | 'otherArea' | 'supplier' | 'admin'; otherAreaText: string | null; canJoin: boolean; suggestedAmount: Amount
  myWishes: Wish[]; waitingFor: 'noSupplier' | 'noPriceLimit' | null; stopReason: StopReason | null
  winner: { supplier: SupplierBrief; deliveryDay: Day; ways: Way[]; window: Window | null; point: PickupPoint | null } | null
    // from E on, only for 'ownArea', 'admin' and a 'supplier' that is the winner or the current supplier; else null
    // (S-3.5: a losing supplier must not read the name, also not signed out as a visitor)
  timeline: { key: 'auctionOpens' | 'joiningEnds' | 'payUntil' | 'ordered' | 'delivery'; label: string; at: Time | null; day: Day | null; done: boolean }[]
  sharePath: string }
interface SupplierProfile { id: number; name: string; categories: Category[]; areas: string[]; ways: Way[]; delivered: number
  onTimePercent: number | null; rating: number | null; ratings: number; isNew: boolean /* below 3 orders */
  texts: { stars: number; text: string; day: Day }[] /* last 20, never a household */ }
interface SupplierTerms { categories: { category: Category; commissionPercent: Percent }[]; commissionOn: boolean
  plans: { plan: Plan; fee: Money; auctionsPerMonth: number | null; areas: number | null; reduction: Percent; text: string }[] | null // null: plans off
  payoutText: string; refundRules: string[] /* R-1 to R-7 */; thresholds: string[] /* SU-1 with missed and late */ }
```
Comparison of a live group uses the live price; `null` without a bid.

## 14. API: member
Policy `Member`, paths below `/api/member`. Every P and U may answer `notFound`, `notPossibleNow`, `invalid`; the tables name the others.

### 14.1 Home, groups, wishes, subscriptions
| Call | Request → answer | Errors |
|---|---|---|
| G `/home` | → `HomePage` | |
| G `/groups?category=&q=&sort=closing\|saving\|households` | → `GroupCard[]` (Open and Auction, own area) | |
| P `/groups/{code}/join` | `JoinGroup` → `Saved` | `groupClosed`, `otherArea`, `inOtherGroup`, `alreadyWanted` |
| G `/wishes` · P `/wishes/parse` · G `/wishes/day?productId=&neededBy=` · P `/wishes` · U `/wishes/{id}` · P `/wishes/{id}/leave` · P `/wishes/{id}/keep` | as version 1 (`ListRow[]`, `PossibleDay`, `{rows: WishInput[]}` → `Saved`, `WishChange` → `Wish`, `{}` → `Wish`) | `alreadyWanted`, `inSubscription` |
| G `/baskets` · `/baskets/{id}` · `/subscriptions` · `/subscriptions/first-days` · `/subscriptions/{id}`; P `/subscriptions`; U `/subscriptions/{id}`; P `/subscriptions/{id}/effect` · `/skip` · `/unskip` · `/pause` · `/resume` · `/cancel` · `/start-again`; P `/days/{day}/skip` · `/unskip` | as version 1, types `Basket`, `SubscriptionCard`, `SubscriptionPage`, `SubscriptionInput`, `ItemInput`, `Effect` unchanged | `inSubscription` |
```ts
interface HomePage { isNew: boolean; toPay: { count: number; until: Time; text: string } | null  // "3 prices to pay by Mon 21 Dec, 20:02"
  deliveries: OrderCard[] /* next 3 */; savedThisMonth: Money /* order savings and Plus returns paid out this month, without Plus fees (those are their own row on /savings) */; live: GroupCard[] /* own groups in Auction */; groups: GroupCard[] /* 3 others */ }
interface JoinGroup { amount: Amount; maxPrice: Money | null; autoBuy: boolean; move?: boolean }
interface Saved { things: { text: string; wish: Wish | null; subscriptionId: number | null; addedTo: string | null }[]; note: string }
interface Wish { id: number; state: WishState; status: Status; product: Product | null; freeText: string | null; freeAmount: string | null
  matchedFrom: string | null; amount: Amount | null; maxPrice: Money | null; autoBuy: boolean; neededBy: Day | null; lastsUntil: Time | null
  subscription: { id: number; name: string } | null
  group: { code: string; state: GroupState; day: Day; closesAt: Time; endsAt: Time | null; price: GroupPrice } | null
  orderId: number | null; endReason: WishEnd | null; endText: string | null; endedAt: Time | null
  can: { change: boolean; limits: boolean; lower: boolean; leave: boolean; keep: boolean; pay: boolean; sayNo: boolean; wishAgain: boolean } }
interface ListRow { written: string; product: Product | null; amount: Amount | null; howOften: HowOften; freeText: string; freeAmount: string | null
  near: { product: Product; amount: Amount; notes: string[]; shopPrice: ShopPrice | null }[]; maxPrice: Money | null; notes: string[]
  shopPrice: ShopPrice | null; existing: ExistingWish | null; possible: PossibleDay | null }
interface PossibleDay { day: Day | null; closesAt: Time | null; groupCode: string | null; firstDay: Day; text: string }
interface WishInput { productId: number | null; freeText: string | null; freeAmount: string | null; amount: Amount | null; howOften: HowOften
  maxPrice: Money | null; autoBuy: boolean; neededBy: Day | null }
interface WishChange { amount: Amount; maxPrice: Money | null; autoBuy: boolean; neededBy: Day | null }
```
Removed from version 1: `blocked`, `/answers/{day}`, `/collection`, credit. A household without saved card may choose `autoBuy`; the wish text then says it needs a card (M-7.4) and at E it is Asked.

### 14.2 Pay (M-6)
| Call | Request → answer | Errors |
|---|---|---|
| G `/pay?checkout=` | → `PayPage` (`checkout` filled when the id is given: back from the hosted page) | |
| P `/pay` | `PayInput` → `CheckoutStart`. Checks each item, makes no hold yet | `changed`, `notPossibleNow` |
| P `/pay/{wishId}/no` | `{keepWish: boolean}` → `PayPage` | |
| P `/pay/{wishId}/amount` | `{amount: Amount}` → `PayPage` (only lower) | |
| P `/pay/{wishId}/way` | `{way: Way}` → `PayPage` (Yes: until the deadline; no new approval) | |
```ts
interface PayPage { items: PayItem[] /* to answer first, then yes, then ended */; toPayTotal: Money /* items with canPay that are not answered yet (a No is not pushed again) */; held: Money
  terms: string[] /* M-6.5 */; checkout: { state: CheckoutState; text: string } | null; needsAddress: boolean }
interface PayItem { wishId: number; groupCode: string; product: Product; amount: Amount; price: Money; total: Money; comparison: Comparison | null
  maxPrice: Money | null /* the wish's highest price */; aboveBy: Money | null /* price − maxPrice when above */; supplier: SupplierBrief; deliveryDay: Day; ways: Way[]; window: Window | null; point: PickupPoint | null
  way: Way | null /* chosen, else preferred if offered */; payUntil: Time; answer: 'asked' | 'yes' | 'no'; automatic: boolean
  status: Status /* "Yes, because 1.31 is at or below your 1.60. 13.10 is held." */
  canPay: boolean; canNo: boolean; canLower: boolean; canKeepWish: boolean; keepWish: boolean; result: string | null /* M-6.7 */ }
interface PayInput { items: { wishId: number; price: Money /* as seen */; amount: Amount; way: Way }[] }
```
P `/pay` makes a checkout `pay` with `items` as sent and `amount` = their total; approval (`CheckoutFlow.Approved`) checks each item again after the lock (wish Asked or No, group Answering, `now < answer_until`, price = P, amount allowed, way offered), holds one order per item that passes (P-9) and gives the others their `result` sentence, sets `way`, and with the approval's `saveCard` (the box on the hosted page, M-6.2) stores the card. Door needs address and phone (`invalid` on `items[i].way` with "Add your address for door delivery").

### 14.3 Orders, savings, household, Plus
| Call | Request → answer | Errors |
|---|---|---|
| G `/orders` | → `{coming: OrderCard[]; past: OrderCard[]}` | |
| G `/orders/{id}` | → `OrderPage` | |
| P `/orders/{id}/got-it` | `{}` → `OrderPage` (M-8.3) | |
| P `/orders/{id}/problem` | `{kind: ProblemKind; quantity: Amount; text: string}` → `OrderPage` | |
| P `/orders/{id}/rating` | `{stars: number; text: string \| null}` → `OrderPage` | |
| P `/orders/{id}/cancel` | `{}` → `OrderPage` (after a takeover) | |
| G `/orders/{id}/again` | → `ListRow[]` | |
| G `/savings` · G `/savings/lines?month=&category=` | → `SavingsPage` · `SavingsLine[]` | |
| G `/household` · U `/household` · U `/household/save-on` | → / `HouseholdInput` / `{categories}` → `HouseholdPage` | |
| P `/household` · P `/household/invitation` · P `/household/people/{userId}/remove` · G `/household/area/{areaId}` · P `/household/area` · G `/account` · P `/account/delete` | as version 1 | `ownerOnly`, `answersOpen`, `householdHasOrders` |
| P `/card` | `{returnPath: '/household' \| '/plus' \| '/list' \| '/pay' \| null}` → `CheckoutStart` (purpose `saveCard`; back to that page, null = `/household`) | |
| D `/card` | → `HouseholdPage` | |
| G `/plus` | → `PlusPage` (404 when Plus is off) | |
| P `/plus/join` · P `/plus/cancel` | `{}` → `PlusPage` | `noSavedCard`, `paymentFailed` |
```ts
interface OrderCard { id: number; product: Product; supplierName: string | null; state: OrderState; status: Status
  delivery: Delivery | null; total: Money; refunded: Money }
interface OrderPage extends OrderCard { groupCode: string; amount: Amount; price: Money; comparison: Comparison | null
  code: string | null /* from Accepted */; supplierPhone: string | null /* door */; supplierId: number | null
  refunds: { at: Time; amount: Money; quantity: Amount; reason: RefundReason; text: string }[]
  problems: { id: number; kind: ProblemKind; quantity: Amount; text: string; state: ProblemState; steps: string[]; refund: Money | null }[]
  canGotIt: boolean; canReport: boolean; reportKinds: ProblemKind[]; reportMost: Amount; reportUntil: Time | null
  canCancel: boolean; cancelUntil: Time | null; cancelRefund: Money | null /* total − refunded when canCancel */; canRate: boolean; rateUntil: Time | null; stars: number | null; ratingText: string | null }
interface SavingsPage { thisMonth: Money /* as months: without Plus fees */; total: Money /* with Plus fees */; months: { month: string; saved: Money /* orders and Plus returns, no Plus fee */; plusFees: Money /* <= 0, its own row */ }[] /* 12 */
  categories: { category: Category; saved: Money }[]; plusReturns: Money; plusFees: Money /* <= 0 */; costMore: Money /* <= 0 */
  notCompared: number; method: string[] }
interface SavingsLine { kind: 'order' | 'plusReturn' | 'plusFee'; orderId: number | null; date: Day; name: string; category: Category | null
  amount: Amount | null; unit: Unit | null; price: Money | null; shopPrice: ShopPrice | null; saved: Money | null /* null = not compared */ }
interface HouseholdPage extends Household { people: number; hasBaby: boolean; hasPets: boolean; saveOn: Category[]; address: string | null
  phone: string | null; prefers: Way; area: Area; card: { savedAt: Time } | null
  persons: { id: number; name: string; isOwner: boolean; isMe: boolean; since: Day; canRemove: boolean }[]
  history: { at: Time; who: string; text: string }[] }
interface HouseholdInput { name: string; people: number; hasBaby: boolean; hasPets: boolean; address: string | null; phone: string | null; prefers: Way }
interface PlusPage { fee: Money; returnPercent: Percent; member: { since: Day; paidUntil: Time; renews: boolean } | null
  paid: Money; gotBack: Money; canJoin: boolean; needsCard: boolean; text: string /* M-10.3 */; endedText: string | null }
```
`total` of `SavingsPage` = sum of `saved` of all lines.

### 14.4 Test provider (any signed-in user, only own checkouts; `TestProvider` endpoints)
| Call | Request → answer |
|---|---|
| G `/api/test-provider/checkouts/{id}` | → `TestCheckout` |
| P `/api/test-provider/checkouts/{id}/approve` | `{saveCard: boolean}` → `{returnPath: string}` |
| P `/api/test-provider/checkouts/{id}/decline` | `{}` → `{returnPath: string}` |
```ts
interface TestCheckout { id: string; purpose: CheckoutPurpose; title: string; lines: { text: string; amount: Money }[]; total: Money | null
  canSaveCard: boolean; state: CheckoutState; returnPath: string }   // returnPath: "/pay?checkout=<id>", "/household", "/supplier/money", "/supplier/profile"
```
The page belongs to the member developer and is used by suppliers too.

## 15. API: supplier
Policy `Supplier`, paths below `/api/supplier`. While suspended only these answer `suspended`: P `/auctions/{groupId}/bid` and P `/orders/{id}/accept` (new orders and takeovers). Everything else stays open, so it can finish its accepted orders, answer problems and get paid: `/deliveries/*`, `/cannot-deliver`, `/decline`, `/problems/{id}/answer`, `/payout-account`, `/plan`, D `/card`, U `/profile`, preview.

| Call | Request → answer | Errors |
|---|---|---|
| G `/auctions` | → `AuctionsPage` | |
| G `/auctions/{groupId}` | → `AuctionPage` (404 if not eligible and no own bid; eligible = in `eligible` from Auction on, and for an Open group the supplier's current categories, areas and state, with `form` null and `cannotBid` "Bidding opens Fri 18 Dec, 20:00"; the web loads it again at `opensAt`) | |
| P `/auctions/{groupId}/preview` | `BidInput` → `BidPreview`, saves nothing | |
| P `/auctions/{groupId}/bid` | `BidInput` → `AuctionPage` | `auctionEnded`, `bidTooHigh`, `aboveCeiling`, `minimumTooHigh`, `notEligible`, `planLimit`, `noPayoutAccount`, `suspended` |
| G `/orders` | → `{toAccept: SupplierOrderRow[]; active: SupplierOrderRow[]; past: SupplierOrderRow[]; waitingForPayout: SupplierOrderRow[]}`. `active`: Accepted or Delivering with something left to deliver; `waitingForPayout`: Accepted or Delivering with every order handed over (with or without code, not collected) or ended, its `status` says the payout and by when | |
| G `/orders/{id}` | → `SupplierOrderPage` | |
| P `/orders/{id}/accept` · `/decline` | `{}` → `SupplierOrderPage` (winner and takeover offer alike) | |
| P `/orders/{id}/cannot-deliver` | `{reason: string}` → `SupplierOrderPage` | |
| G `/codes/{code}` | → `CodeHit` | `wrongCode`, `tooManyTries` (10) |
| P `/deliveries/{orderId}/handover` | `{code: string; delivered: Amount}` → `SupplierOrderPage` | `wrongCode`, `tooManyTries` (10) |
| P `/deliveries/{orderId}/without-code` · `/nobody-home` · `/ready` | `{}` → `SupplierOrderPage` | |
| G `/problems` | → `SupplierProblem[]` (open first) | |
| P `/problems/{id}/answer` | `{accept: boolean; reason: string \| null /* needed to dispute */}` → `SupplierProblem` | |
| G `/money?from=&to=` | → `SupplierMoney` (default: this month) | |
| P `/plan` | `{plan: Plan}` → `{checkout: CheckoutStart \| null; money: SupplierMoney}` (pro: checkout; free: `renew` off) | `notPossibleNow` (plans off) |
| D `/card` | → `SupplierMoney` | |
| G `/profile` · U `/profile` | → / `SupplierProfileChange` → `SupplierOwnProfile`. The password is changed with the link of P `/account/forgot`, as for members | `planLimit`, `emailInUse` |
| P `/payout-account` | `{}` → `CheckoutStart` (purpose `payoutAccount`) | |
```ts
interface AuctionRow { groupId: number; code: string; product: Product; areaName: string; day: Day; state: GroupState
  opensAt: Time; endsAt: Time | null; households: number; quantity: Amount; automaticAtLowest: Amount; ceiling: Money | null
  lowest: Money | null; bids: number; myPrice: Money | null /* at the present quantity */; leading: boolean; myBid: BidState | null }
interface AuctionsPage { usage: { used: number; limit: number } | null /* null: no limit */; coming: AuctionRow[]; live: AuctionRow[]
  ended: AuctionRow[] /* last 7 days */; text: string /* S-2.1 */ }
interface AuctionPage extends Omit<AuctionRow, 'myBid'> { stateText: string /* for the supplier: "Bidding opens …", "No bids yet. / Lowest price 1.45 ₾ per kg. Ends …, later if bids come in the last 5 minutes.", "Ended at … Households pay until …"; later as GroupPage */; history: { price: Money; at: Time; mine: boolean }[] /* newest first */
  myBid: BidView | null; form: BidForm | null /* null: cannot bid now; cannotBid says why */; cannotBid: string | null
  result: string | null /* S-3.5 */; rules: string[] /* S-3.4 */ }
interface BidView { id: number; state: BidState; price: Money; steps: PriceStep[]; minimum: Amount | null; deliveryDay: Day
  door: Window | null; pickupPoint: PickupPoint | null; commissionPercent: Percent; placedAt: Time; priceNow: Money }
interface BidForm { maxPrice: Money /* allowed now */; commissionPercent: Percent; rateText: string; days: Day[]
  door: Window | null /* own usual window, null: no door here */; points: PickupPoint[]; minimumMost: Amount /* P-8 at maxPrice */ }
interface BidInput { price: Money; steps: PriceStep[] /* 0 to 3 */; minimum: Amount | null; deliveryDay: Day; door: Window | null; pickupPointId: number | null }
interface BidPreview { priceNow: Money; total: Money; commission: Money; payout: Money; removedSteps: PriceStep[]
  refusal: string | null /* the S-3.3 sentence the bid would get */ }
interface SupplierOrderRow { id: number; groupId: number; product: Product; areaName: string; state: SupplierOrderState; takeover: boolean
  quantity: Amount; households: number; price: Money; total: Money; commission: Money; payout: Money; deliveryDay: Day; ways: Way[]
  acceptUntil: Time | null; status: Status }
interface SupplierOrderPage extends SupplierOrderRow { window: Window | null; point: PickupPoint | null
  deliveries: DeliveryRow[] /* filled only for the current supplier_id once it accepted; [] for everyone else (waitingToAccept, a winner that passed on) */
  can: { accept: boolean /* false after a pass-on for the winner */; decline: boolean; cannotDeliver: boolean }; declineText: string /* missed or not */; passedOn: { at: Time; reason: PassOnReason } | null
  waitingForPayout: boolean /* nothing left to deliver, as in the waitingForPayout list */ }
interface DeliveryRow { orderId: number; amount: Amount; way: Way
  household: string | null; address: string | null /* door */; phone: string | null /* door */ // section 10: current supplier, from Accepted until 14 days after the order ended, else null
  state: OrderState; status: Status; delivered: Amount | null; secondTryDay: Day | null
  can: { handover: boolean; withoutCode: boolean; nobodyHome: boolean; ready: boolean } }
interface CodeHit { supplierOrderId: number; product: Product; delivery: DeliveryRow }
interface SupplierProblem { id: number; orderId: number; product: Product; household: string; kind: ProblemKind; quantity: Amount; text: string
  refundIfAccepted: Money /* the refund made once accepted or decided */; state: ProblemState; answerUntil: Time; reason: string | null; decision: string | null; canAnswer: boolean }
interface SupplierMoney { from: Day; to: Day; totals: { taken: Money; refunds: Money; commission: Money; payout: Money; waiting: Money /* sum of coming payouts, whatever days */ }
  orders: { orderId: number; supplierOrderId: number; product: string; day: Day; taken: Money; refunds: Money; commission: Money | null
    payout: Money | null; state: 'waiting' | 'held' | 'paid' | 'refunded' | 'failed'; until: Time | null /* waiting: report_until; held: answer_until of the open problem, or decide_until of the disputed one */; paidAt: Time | null
    held: string | null /* held only: "Held: Giorgi's home reported a problem. Ertad decides by Fri 11 Dec, 13:00. A refund lowers the payout." (OrderFlow.PayOut waits for open and disputed problems; payout is then the most) */ }[]
  plan: Plan; plansOn: boolean; pro: { fee: Money; paidUntil: Time; renews: boolean } | null; proFee: Money
  charges: { at: Time; amount: Money; state: PaymentState }[]; card: { savedAt: Time } | null
  coming: SupplierMoney['orders'] /* handed over, confirmed or not collected: payout still to come, whatever from/to say; commission and payout as they will be, until = report_until (null while handed over without code) */
  paidOut: SupplierMoney['orders'] /* payouts made in from..to (by paid_out_at), whatever day the money was taken; newest first */; paidOutTotal: Money }
interface SupplierOwnProfile extends SupplierProfileInput { companyCode: string; email: string; payoutConnected: boolean; plan: Plan
  public: SupplierProfile; record: RecordView }
interface RecordView { state: SupplierState; tone: Tone; missed: number; late: number; lateOf: number; rating: number | null; ratings: number
  thresholds: string[]; warning: string | null; suspended: { reason: string; until: Time; byAdmin: boolean; lifts: string } | null }
```

## 16. API: admin
Policy `Admin`, paths below `/api/admin`.

| Call | Request → answer | Errors |
|---|---|---|
| G `/overview?from=&to=` | → `Overview` (default last 30 days) | |
| G `/cases` | → `Case[]` (oldest first) | |
| P `/cases/problems/{id}/decide` | `{quantity: Amount \| null /* null = refuse */; reason: string}` → `Case[]` | |
| P `/cases/password-requests/{id}/done` | `{}` → `Case[]` | |
| P `/cases/wishes/{id}/match` | `{productId: number; amount: Amount}` → `Case[]` | |
| P `/cases/wishes/{id}/cannot-get` | `{text: string}` → `Case[]` | |
| G `/suppliers` · G `/suppliers/{id}` | → `AdminSupplierRow[]` · `AdminSupplier` | |
| P `/suppliers/{id}/suspend` | `{reason: string}` → `AdminSupplier` | |
| P `/suppliers/{id}/lift` | `{}` → `AdminSupplier` | |
| G `/categories` · U `/categories/{category}` | → `CategoryRow[]` · `{commissionPercent: Percent}` → `CategoryRow[]` | |
| G `/products` · P `/products` · U `/products/{id}` · G/P `/products/{id}/shop-prices` · D `/shop-prices/{id}` · G `/baskets` · U `/baskets/{id}` | as version 1 (`ProductInput`, `ProductRow`, `ShopPriceRow`, `BasketInput`, `BasketRow`) | `inUse` |
| G `/areas` · P `/areas` · U `/areas/{id}` | `{name: string; firstDeliveryDay: Day}` → `AreaRow` (list `AreaRow[]`) | `inUse` |
| G `/payments?state=&limit=200` | → `PaymentRow[]` newest first | |
| P `/payments/{id}/retry` | `{}` → `PaymentRow` (failed refund, Plus return or payout not retried with success; 6.3) | |
| G `/settings` · U `/settings` | `SettingsInput` → `Settings` | |
| P `/password-link` | `{email: string}` → `{path: string; expiresAt: Time}` (member or supplier; shown once) | |
| P `/clock` | `{to: 'hour' \| 'day' \| 'nextEvent'}` → `{now: Time; text: string}`; 404 without demo | |
```ts
interface Overview { from: Day; to: Day
  numbers: { key: 'householdsWithOrder' | 'groupsOrdered' | 'groupsStopped' | 'bidsPerAuction' | 'suppliersActive' | 'suppliersSuspended'
    | 'taken' | 'refunded' | 'paidOut' | 'saved'; label: string; value: number; unit: 'number' | 'money'; how: string }[]
  stops: { reason: StopReason; count: number }[]
  revenue: { commission: Money; plans: Money; plusFees: Money; plusReturns: Money /* <= 0 */; total: Money; how: string } }
interface Case { kind: CaseKind; id: number /* of the problem, request, wish, group, product, payment, message or job */; at: Time
  title: string; text: string; refundsBy: Time | null; link: string | null
  problem: { orderId: number; product: string; household: string; supplierName: string; quantity: Amount; refundIfAll: Money
    householdText: string; supplierReason: string } | null
  wish: { freeText: string; freeAmount: string | null; household: string; areaName: string } | null
  email: string | null /* password request: the email that asked */ }
interface AdminSupplierRow { id: number; name: string; companyCode: string; plan: Plan; state: SupplierState; record: RecordView; joined: Day }
interface AdminSupplier extends AdminSupplierRow { contact: string; email: string; phone: string; profile: SupplierProfile; payoutConnected: boolean
  bids: { groupId: number; product: string; areaName: string; day: Day; state: BidState; price: Money; at: Time }[] /* last 50 */
  orders: SupplierOrderRow[] /* last 50 */; history: { at: Time; text: string }[] }
interface CategoryRow { category: Category; commissionPercent: Percent; products: number }
interface AreaRow { id: number; name: string; firstDeliveryDay: Day; firstDayFixed: boolean; households: number; suppliers: number }
interface PaymentRow { id: number; kind: PaymentKind; state: PaymentState; amount: Money; key: string; reference: string | null; error: string | null
  at: Time; orderId: number | null; supplierId: number | null; supplierName: string | null; household: string | null; canRetry: boolean
  provider: string /* "Test provider" */ }
interface SettingsInput { rules: Rules; phone: string; email: string }
interface Settings extends SettingsInput { emailSetUp: boolean; note: string /* "Counts for auctions that open and periods that start later." */ }
interface ProductInput { name: string; searchWords: string; category: Category; unit: Unit; smallest: Amount; most: Amount; accept: string; active: boolean }
interface ProductRow extends ProductInput { id: number; unitFixed: boolean; shopPrice: ShopPrice | null; shopPriceIsOld: boolean; openGroups: number }
interface ShopPriceRow extends ShopPrice { id: number; canRemove: boolean }
interface BasketInput { name: string; rhythm: Rhythm; items: { productId: number; amount: Amount; perPerson: boolean }[] }
interface BasketRow { id: number; name: string; rhythm: Rhythm; suggestFor: BasketFor; items: { product: Product; amount: Amount; perPerson: boolean }[] }
```
`Rules` is the type of chapter 7. Cases are computed: disputed problems; password requests not done; free text wishes Waiting; groups Open with `waiting_for`; products in Open or Auction groups whose newest shop price is older than `shopPriceDays`; failed payments not retried; failed emails; `job_errors`.

## 17. Live auction
Short polling, because it is simpler and testable with the normal GETs (Y-5): the web refetches G `/supplier/auctions/{groupId}`, G `/groups/{code}`, G `/member/groups`, G `/member/home` and G `/supplier/auctions` every **3 s** while any shown group has `state === 'auction'` (TanStack Query `refetchInterval`, stopped when the tab is hidden: `refetchIntervalInBackground: false`). Reads are snapshots, one query set each, no writes. No server-sent events.

## 18. Demo
- `Demo:Enabled` in `appsettings.json`; `settings.is_demo` set at first fill; a mismatch stops the start with the command to use. Only the test provider exists; with demo on no email is sent.
- **Seeding uses the flow methods** through the `Writer` and the `Ticker`, as the app does, with the demo clock moved from S − 120, 08:00 to S 10:00: planned actions (people, shop prices, wishes, subscriptions, bids, handovers at 18:00, late handovers the next morning, ratings, problems) and worker events run in the order of their time (`Seed/Demo.cs`, `DemoPast.cs`, `DemoPresent.cs`). Not one transaction: each step is a writer run of its own. The clock is pinned during the seed (`AppClock.Pin`): it moves only from step to step, never with real time, so a slow database cannot change the demo. A failure empties all tables again, so the next start seeds again instead of opening a half demo. About 2 minutes. Policy bids by the supplier that usually serves a category keep 4 of the 10 Free auctions of a month for the story groups at S + 5, whatever the day of the month. It ends with a check that throws if a row of "Groups at S" is not as described. Notifications older than 2 days are read.
- S = Tbilisi day of seeding, clock to S 10:00. First delivery day of Green Hill = S + 12 − 7 × 28 (S + 12 has number 28, so all rhythms meet; S − 2 and S + 5 are delivery days), of River Side = S − 7 × 28. Suppliers have emails `@example.invalid`, people `@example.com`, company codes starting `000`. Demo people sign in with one tap (`/account/demo`): Nino, Keti, Kartli Fields, Admin.
- **Planned actions** (worker step 0, never for Nino, Keti, Kartli Fields after S): `demo_bids` with `at <= now` and `done_at` empty run through `BidFlow.Place` (a refused one is marked done and logged); households with `demo_answer` answer 1 h after being asked (Pay with the saved test card or a test checkout approved in code; No; None); suppliers with `demo_accepts` accept 1 h after placement (also an offered takeover) and, for delivery days from S on, hand over with the code at 18:00 of the delivery day, so the demo goes on after S (Kartli Fields has `demo_accepts` off from S − 5). Potatoes plan: Mountain Root 1.45 with "from 160 kg 1.35" at S + 4 20:30, Valley Harvest 1.36 at S + 5 18:00, Mountain Root 1.33 at S + 6 19:00.
- **Clock** (`P /admin/clock`): takes the worker semaphore, checks the key in `request_log`, pins the clock and runs `Ticker.RunAsync()` once at now (what fell due in real time since the last run, e.g. planned accepts a few milliseconds after another), then `while (next = NextEventAsync(now)) <= target`: clock pinned to `next` exactly, `Ticker.RunAsync()`; then to the target; then the clock runs again from there (offset rounded up to a second, stored). Each step its own writer run. The clock never goes back. `nextEvent` includes `ends_at − 3 min` of live auctions (D-2), so the story stops at 19:57.
- Reset: `dotnet Ertad.Api.dll reset-demo` (refuses when demo is off), `scripts/reset-demo.ps1` around it.

## 19. Tests that must exist
Real PostgreSQL, `ertad_test_*` databases (`TestDatabase`), `ApiFactory` with a movable clock, worker off (tests call `Ticker`), demo off unless the test is about it. Written before the code.

| Area | Tests |
|---|---|
| Money | `PriceAt` at and between steps; `Ceiling`: middle example of product 6 (1.60 with largest 1.70), only shop, only limits, neither; `MinStep` 1.45 → 0.02, 0.50 → 0.01; `Line`, `Commission` 10.48 × 5 % = 0.52, `Payout` 9.96, `PlusReturn` 0.26, `Saving` 3.92 and negative; `Rate` not below 0; P 1.11, amount 0.6 (total 0.67): refunds of 0.3 and 0.3 give 0.33 and 0.34, order Refunded |
| Auction | Every sentence of `WhyRefused`; ties to the lower seq; lowest recalculated when Q crosses a step; `KeptSteps` of product 6 (1.35 removed); minimum check against `AutoQuantity` at `maxPrice` only |
| Calendar | Normal week of product 4 to the minute; `Extended` (19:57 → 20:02, capped at C + 60 min); `BidDays` (with `answerHours` 40, D − 2 is not offered); late start with 12 h left and without; `LateUntil`, `CollectUntil` |
| Worked example | Product 6 through flows and worker: ceiling 1.60, bids, E 20:02, 13.10 held, 133.62 taken, takeover branch, 2.62 refund, payout 9.96, Plus return 0.26, saving 3.92 |
| Wishes | Each row of 8.1; every Asked reason of product 7.1; keep for next group never lands in the same group; amount only lower after E; one-time wish per product |
| Groups | Each row of 8.2 with each stop reason; `belowMinimum` and `supplierFailed` end every wish Waiting or Ended exactly once; no auction without ceiling or supplier and the notice only once per wish |
| Bids | Each row of 8.3; Free limit 10 per month and 2 areas; rate fixed at first bid after a plan change; suspended supplier's bids Removed and the lowest recalculated |
| Supplier orders | Each row of 8.4; takeover skips (suspended, later day, missing way, minimum), at most 2, then all refunded; passing on by suspension not counted; the winner declines, then its accept → `notPossibleNow`; suspension during an offer offers the next bid |
| Orders | Each row of 8.5; R-1 to R-7 each with its amount; late and not delivered borders at 12:00; second try (first mark on the day and on d + 1 morning; handover on the second-try day after 12:00 allowed, at its end refused); cancel after takeover only when terms changed; pickup Not collected → `report_until` → `wasAtHome` report and payout, and Not collected → payout without throwing; Not collected then a full refund by a `wasAtHome` problem leaves the wish Ended once; without code and no answer → `AutoConfirm` → report window → payout |
| Problems | Each row of 8.6; the cap of product 5.5 over two problems (10 kg, 2 kg short at handover, first problem 2 kg accepted: 6 kg left; first problem 3 kg decided for 1 kg: 7 kg left); refund after payout impossible |
| Records | SU-1a, b, c at the threshold and one below (warning once); counting restarts after a lift; lift after 30 days |
| Payments | Every key used once although the step runs twice; a failed hold → Asked; failed payout → case → retry pays once; the test provider never stores a number (search all columns); no HTTP client in `Payments/` |
| Periods | Pro approve, decline, renew, failed charge → Free; Plus join without card refused; failed charge ends Plus; return after Plus ended still paid |
| Worker | Every step twice = once; one broken group does not stop the others and is a case; reminders once; clock 3 days past `ends_at` in one jump: households get the full `answerHours` from now, accept and offer deadlines move, no Missed recorded; a jump that makes the winner's day `TooLate` stops the group `tooLate` with all holds released |
| Concurrency | 20 bids in parallel on one auction: every accepted bid beat the lowest before it, the rest got `bidTooHigh`; bids and the end in parallel: none accepted after `ends_at`, extended ends respected; 20 joins and the end: Q1 = sum of joined; same key twice: one effect |
| Access | Table of **all** endpoints (read from the endpoint list) × visitor, member, member of another household, supplier, other supplier, admin, with the expected status. Answers never hold other households' names, addresses, phones, other bidders' names, or highest prices (searched as text with unmistakable test names); previews and bids refused by the minimum check, at many prices and minimums, give the same answer whatever the highest prices below `maxPrice` are; an offered supplier sees no deliveries; the winner declines, the next bid accepts, the old winner sees no household; a losing supplier or visitor finds the winner's name nowhere in the answer |
| Sign-in | Same text for unknown email and wrong password; 6th try waits; 6th wrong delivery code on one order refused also when right, 21st wrong code of a supplier in an hour refused; forgot gives the same text for any email and makes one case; password link once; foreign origin and host refused; missing key |
| Email | Not set up → NotSent; demo → NotSent; three failures → Failed; a local fake SMTP listener, never a real server |
| Demo | Seed check on each weekday; reset twice the same; the story of product 13 through the API with clock jumps (133.62, 9.96, 0.26, 3.92 at the end); clock never back |
| Contract | The story test deserializes strictly; `DemoTests.Answers_are_kept_for_the_web_contract` writes the answer of every read endpoint, as the role that reads it, to `tests/fixtures/*.json` (rewritten only when the form changes); `web/tests/contract.test.ts` assigns them to `types.ts` |
| Web (vitest) | Format of money and time; each page loading, empty, error, gone; 409 shows what is true now; same key on repeat; pay page: "Pay" and "No" same size, total shown before paying; bid form shows refusal and keeps input; polling every 3 s while an auction is live and not otherwise (fake timers); test-pay page has no card field |

## 20. Build and run
`appsettings.json`: `Demo:Enabled`, `Limits:PerMinute`, logging as now. `.secrets/appsettings.Local.json`: `ConnectionStrings:Default` (database and role `ertad` on 127.0.0.1:5434), optional `Email`. Config keys `SecretsFolder`, `WebDist` for tests, and `Port` (default 5090; always 127.0.0.1) for an own copy. Command-line arguments (`--Port 5097 --ConnectionStrings:Default "..."`) override the secrets file, so a copy can run on its own port with its own database.

Pipeline as version 1: `UseExceptionHandler`, `UseStatusCodePages`, `UseLocalOnly`, static files of `web/dist` (index.html `no-cache`), `UseRateLimiter`, `UseAuthentication`, `UseAuthorization`, `/api` groups with their policy, `/api/{**path}` → 404, fallback `index.html`. JSON with `RespectNullableAnnotations` and `RespectRequiredConstructorParameters` as in ge-deal-tracker. `MigrateAsync` before the port opens.

| Command | Does |
|---|---|
| `scripts/start.ps1` | As now: checks tools and secrets, starts PostgreSQL `-D C:\Users\giorg\ertad-tools\pgdata` if `pg_isready -p 5434` fails, `npm ci` if needed, `npm run build`, Release build, starts hidden with a log in `logs/`, waits for `/api/health` on 5090 |
| `scripts/stop.ps1 [-KeepDatabase]` · `scripts/reset-demo.ps1` | As now |
| `dotnet Ertad.Api.dll create-admin --name "..." --email "..."` | Makes an admin, prints a one-time password link (was `create-operator`) |
| `dotnet Ertad.Api.dll reset-demo` | 18 |
| `dotnet ef migrations add Version2 --project src/Ertad.Api -o Data/Migrations` | Then add the TRUNCATE line of chapter 0 at the top of `Up` |
| `source ~/ge-deal-tools/env.sh && dotnet build Ertad.sln && dotnet test Ertad.sln` | No warnings |
| `cd web && npm run lint && npm test && npm run build` · `npm run dev` | Dev server 5183 with the proxy |

Agents may not run the scripts with `-ExecutionPolicy Bypass` (CLAUDE.md); they start the built dll on another port with an own database.

**Who builds what at the same time.** Backend: everything outside `web/`, starting with `Contract/` from chapters 12 to 16 and the fixtures. Member developer: chapters 13, 14 (also `/test-pay/:id`, `/sell` and `/suppliers/:id` pages are shared: the member developer makes `/test-pay/:id`, the other `/sell`, `/sell/sign-up`, `/suppliers/:id`). Supplier and admin developer: chapters 15, 16. `types.ts`, `client.ts`, `format.ts`, `labels.ts` and the shells are made first from this file; later changes are small and named in the handoff.
