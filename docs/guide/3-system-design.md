# 3. System design

How Ertad is built. Read [1-product.md](1-product.md) first for what it does, and [2-business.md](2-business.md) for why. The step-by-step flows are in [4-technical-flows.md](4-technical-flows.md), the rules against cheating in [5-trust-and-safety.md](5-trust-and-safety.md). [README.md](README.md) lists all documents and the words they use.

This guide explains. The exact rules are in `docs/TECHNICAL.md` (the contract: tables, state changes, every endpoint) and `docs/PRODUCT.md` (the product rules, with numbers like P-3 or R-8). When this guide and those files disagree, those files win. This guide describes the code as it is on 11 Dec 2026 (version 5.2): version 5 is built; only the fairer records and `ProviderQueue` are still **designed**, and this guide says so where they come up.

## 1. The big picture

Ertad is **one program and one database on one PC**. The program is a .NET web server. It serves the web pages, answers the API and runs a background worker. Nothing leaves the PC unless the operator sets up email, and then only messages to suppliers. No outside service is called: not for maps, fonts, pictures, speech or receipts.

```mermaid
flowchart LR
    subgraph Browser
        W["Web app<br/>React 19 + TanStack Query"]
        TP["Test payment page<br/>/test-pay/:id"]
        SH["Share page /s/:code<br/>(public)"]
    end
    subgraph Server["Ertad.Api (one .NET process, 127.0.0.1:5090)"]
        EP["Endpoints<br/>/api/..."]
        V["Views<br/>(read queries)"]
        WR["Writer<br/>(one write at a time)"]
        F["Flows<br/>(the only code that changes a state)"]
        WK["Worker<br/>(Ticker: at each event, at least every minute)"]
        PAY["Payments.cs<br/>(the only caller of the provider)"]
        PROV["IPaymentProvider<br/>= TestProvider"]
        MAIL["MailService<br/>(email outbox)"]
    end
    DB[("PostgreSQL 17<br/>127.0.0.1:5434")]
    SMTP["Email server<br/>(only if configured)"]

    W -- "GET (every 3 s while an auction is live)" --> EP
    W -- "POST / PUT / DELETE + Idempotency-Key" --> EP
    TP --> EP
    SH -- "GET /share/{code}, card.svg" --> EP
    EP --> V --> DB
    EP --> WR --> F
    WK --> WR
    F --> PAY --> PROV --> DB
    F --> DB
    MAIL --> DB
    MAIL -. "suppliers only" .-> SMTP
```

Main ideas:

| Idea | What it means |
|---|---|
| One process, one database | No message queue, no second service. The same server serves the built web files (`web/dist`). |
| One writer at a time | Every change runs inside `Writer.RunAsync`. It opens a transaction and takes one database lock (`pg_advisory_xact_lock(5090)`). So two bids, a bid and the end of the auction, or a person and the worker never act at the same moment. No row versions and no retries are needed. |
| Time is read after the lock | `Work.Now` is read only once the lock is held. A deadline check ("is it still before the end?") is therefore always fair. |
| Flows own the states | Only the classes in `Flow/` set a `state`. Each change of state is one method with a test. |
| The worker does everything that happens by time | Auctions open and end, deadlines pass, money is taken and paid out, all without a person. |
| The server decides | Who may see or do what is checked on the server. The browser shows what it gets. It formats money and times but never calculates them. Every sentence with a number or a date comes from the server (`Domain/Texts*.cs`). |
| Rules are data | Every number of the rules (deadlines, rates, limits, fees) is a setting in `settings.rules`, and categories are rows. A group copies the rules when its auction opens. |
| Money through one door | Only `Payments.cs` calls the payment provider. Every payment operation has its own key, so a repeated step never moves money twice. |
| Order money is not on Ertad's account (with the test provider) | Money is held on the card at yes, then taken into the **winning supplier's held account** at the provider. Of the order money only the commission reaches Ertad, at payout. With a real provider this holds only if it supports split settlement (not yet confirmed). Section 8. |

## 2. Parts of the backend

All backend code is in one project, `src/Ertad.Api` (.NET 10, minimal API, EF Core 10 with Npgsql).

| Folder | What is in it |
|---|---|
| `Program.cs`, `Start.cs`, `LocalOnly.cs`, `Validation.cs` | Start-up. Listens only on 127.0.0.1. Runs the database migrations before the port opens. The commands `reset-demo` and `create-admin`. Input checks shared by endpoints (category keys are checked against the table). |
| `Config/` | `AppClock` (real time plus the demo offset), paths, JSON options, email options, `Tokens` (random link tokens and their hashes). |
| `Data/` | `AppDb` (EF Core), `Entities.cs` (tables), `Enums.cs` (all states), `Rules.cs` (the settings with their defaults), `Migrations/` (last: `AddressFields`). |
| `Domain/` | Pure code with no database: `Money` (all rounding, the ceiling with the median cap, the minimum commission, the receipts median), `Auction` (who leads, why a bid is refused), `Calendar` (deadlines, anti-sniping, payout time, Orthodox Easter and season dates), `ListParser` and `ProductSearch` (plain words, English and Georgian), `Texts` (every sentence with a number or a date). |
| `Flow/` | The only code that changes state. `Writer` and `Work` (one unit of work: database, time, actor, rules, notifications, payments, history). The flows: `WishFlow`, `Placement`, `GroupFlow`, `BidFlow`, `PriceListFlow`, `SupplierOrderFlow`, `OrderFlow` (with delivery drops), `ProblemFlow`, `PayoutFlow`, `DisputeFlow`, `SupplierFlow`, `PeriodFlow`, `CheckoutFlow`, `SubscriptionFlow`, `HouseholdFlow`, `CatalogueFlow` (categories, settings and their checks), `AccountFlow` (recovery codes: made, hashed, checked), and `Reconcile` (the nightly check against the provider). New in v5: `PayerFlow` (links, the payer's card and limit), `CaptainFlow` (captain drops, hand-on, free Plus, the role ending), `ServiceFlow` (building and street groups, visit windows, the worker's name), `BusinessFlow` (counted, "maybe" and bound amounts, statements), `ReceiptFlow` (receipt lines and shop-price reports). |
| `Payments/` | `IPaymentProvider` (the interface), `TestProvider` (the only implementation), `Payments.cs` (the only caller; writes the `payments` table). |
| `Worker/` | `WorkerService` (the loop), `Ticker` (the steps), `MailService` (sends supplier emails). |
| `Endpoints/` | The API: account and visitor (with `/prices` and `/share`), member, payer (`PayerEndpoints`), supplier, admin, test provider, demo clock. Helpers `Call` (keys, stored answers), `Access` (sign-in, roles), `Pick` (enum values in routes). |
| `Contract/` | The JSON records the API sends (`Shared.cs`, `Member.cs`, `Supplier.cs` for supplier and admin). |
| `Views/` | Read queries that fill those records. New in v5: `PublicViews` (weekly prices, the start line, the privacy minimum helper), `ShareViews` (the share page and its SVG card), `PayerViews`, `CaptainViews`, `Forecast` (demand ahead, worked out on each read), `ShopPrices` (the one reader of a shop price: the admin's or the receipts median). Also `Domain/Addresses` (building and street keys). |
| `Seed/` | The catalogue (always: categories, products, baskets, seasons) and the demo story (`Demo.cs`, `DemoPast.cs`, `DemoPresent.cs`, and for v5 `DemoPayer`, `DemoCaptain`, `DemoBusiness`, `DemoService`, `DemoSeason`, `DemoForecast`, `DemoEarly`, `DemoReceipt`; only with demo on). |

**Designed, not built yet** (named in `docs/TECHNICAL.md`): `Records`, the fairer supplier records and claim records by card and address (decisions 15 and 16; the payer's own record is built in `PayerFlow`), and `Payments/ProviderQueue.cs`. Their columns already exist (migration `Version5`).

A request that **changes** something goes: endpoint → `Writer` → a flow method → database. A request that **reads** goes: endpoint → a view → database, in one read-only snapshot (REPEATABLE READ).

```mermaid
flowchart LR
    R1["POST /api/..."] --> C["Call<br/>(key, stored answer?)"] --> WR["Writer.RunAsync<br/>lock, Now, Rules"] --> FL["Flow method<br/>(guard, new state)"] --> DB[(Database)]
    FL --> N["Notifications, history,<br/>payments"]
    R2["GET /api/..."] --> VW["View<br/>(read-only snapshot)"] --> DB
```

## 3. Parts of the web

The web app is in `web/`. It is TypeScript with React 19, React Router 7, TanStack Query 5, Tailwind 4 and Vite. No package was added in version 5.

| Folder | What is in it |
|---|---|
| `src/App.tsx` | All routes. Pages load lazily. |
| `src/api/` | `client.ts` (fetch, adds the `Idempotency-Key`), `types.ts` (the contract word for word), `keys.ts`, `queryClient.ts`, one file of hooks per role (`account.ts`, `member.ts`, `payer.ts`, `supplier.ts`, `admin.ts`, `testProvider.ts`), `useAction.ts` (one key per action of a person, kept when it is sent again). |
| `src/layouts/` | The shells of each role: `MemberShell`, `PayerShell`, `SupplierShell`, `AdminShell`, `AppShell`, with their navigation. |
| `src/pages/` | `member/` (with `CaptainPage`, `ReceiptPage`), `payer/`, `supplier/` (auctions, price list, orders, deliveries, handover, problems, money, profile, `ForecastPage`), `admin/` (with `SeasonsPage`), `public/` (start, sell, supplier sign-up and profile, the test payment page, `SharePage`, `PricesPage`, `SendHomePage`) and `dev/` (a kit page of the parts). |
| `src/components/` | Shared parts (`ui.tsx`: buttons, chips, the pay bar, folds; `drawings/`: one drawing per product family; `share.tsx`; `charts.tsx`), and parts per role. |
| `src/lib/` | `format.ts` (money and time), `labels.ts` (enum names), `theme.ts`, `calendar.ts` ("Add to my calendar": an .ics file made in the browser), `shareCard.ts` (draws the share SVG on a canvas and saves a PNG). |

Two kinds of automatic refresh, both stop while the browser tab is hidden:

| When | How often | Where |
|---|---|---|
| A shown group is in its live auction | every 3 s (`LIVE_MS`) | `web/src/api/account.ts`, `member.ts`, `supplier.ts` |
| An answer says something waits for the provider, or the page came back from the test payment page | every 1 s for at most 30 s (`PENDING_MS`, `PENDING_FOR_MS`) | `web/src/api/member.ts`, `supplier.ts` |

There are no server-sent events. Polling is simpler and is tested with the normal GET requests.

## 4. Data model

Names are snake case in the database. Every table has `id` and `created_at`. Money is `numeric(12,2)` in GEL, amounts `numeric(12,3)`. States are stored as text. Below are the main tables only; `docs/TECHNICAL.md` chapter 7 has every column. Tables marked **v5** came with migration `Version5`; only the columns of the fairer records are not used yet.

```mermaid
erDiagram
    AREAS ||--o{ HOUSEHOLDS : "lives in"
    HOUSEHOLDS ||--o{ USERS : "has members"
    HOUSEHOLDS ||--o{ WISHES : wants
    HOUSEHOLDS ||--o{ SUBSCRIPTIONS : has
    SUBSCRIPTIONS ||--o{ WISHES : makes
    CATEGORIES ||--o{ PRODUCTS : groups
    SEASONS ||--o{ PRODUCTS : "opens (v5)"
    PRODUCTS ||--o{ WISHES : "for"
    PRODUCTS ||--o{ SHOP_PRICES : "compared with"
    PRODUCTS ||--o{ PRICE_REPORTS : "receipt lines (v5)"
    PRODUCTS ||--o{ GROUPS : "for"
    AREAS ||--o{ GROUPS : "in"
    GROUPS ||--o{ WISHES : collects
    GROUPS ||--o{ BIDS : "auction of"
    USERS ||--o| SUPPLIERS : "signs in as"
    USERS ||--o| PAYERS : "signs in as (v5)"
    PAYERS ||--o{ PAYER_LINKS : "pays for (v5)"
    HOUSEHOLDS ||--o{ PAYER_LINKS : "paid by (v5)"
    HOUSEHOLDS ||--o| CAPTAINS : "is captain (v5)"
    SUPPLIERS ||--o{ PRICE_ROWS : "standing bids"
    PRICE_ROWS ||--o{ BIDS : "placed"
    SUPPLIERS ||--o{ BIDS : places
    SUPPLIERS ||--o{ PICKUP_POINTS : runs
    GROUPS ||--o| SUPPLIER_ORDERS : "ends in"
    SUPPLIER_ORDERS ||--o{ ORDERS : contains
    WISHES ||--o{ ORDERS : "paid as"
    DROPS ||--o{ ORDERS : "one code for"
    CAPTAINS ||--o{ DROPS : "captain drop (v5)"
    ORDERS ||--o{ PROBLEMS : "reported on"
    ORDERS ||--o{ PAYMENTS : "money of"
    ORDERS ||--o{ CARD_DISPUTES : "bank took back"
    SUPPLIERS ||--o{ PAYOUTS : "paid daily"
    PAYOUTS ||--o{ ORDERS : "pays out"
    SUPPLIERS ||--o{ SUPPLIER_CHARGES : owes
    SUPPLIERS ||--o{ PERIODS : "Pro plan"
    HOUSEHOLDS ||--o{ PERIODS : "Plus"

    CATEGORIES {
        string key "camelCase, e.g. homeServices"
        string name
        string kind "Goods or Service"
        bool long_lead "closes D - 13"
        string drawing
        decimal commission_percent
        decimal new_supplier_limit
    }
    HOUSEHOLDS {
        int area_id
        string kind "Home or Business (v5)"
        string company_code "business only (v5)"
        string street "v5"
        string number "v5"
        string flat "v5"
        string building_key "v5"
        string phone
        string card_ref "tpm_ reference, never a number"
        string card_fingerprint "v5"
    }
    WISHES {
        int product_id
        int group_id
        decimal amount
        decimal max_price "highest price"
        bool auto_buy "buy automatically"
        bool bound "counted business row (v5)"
        int added_by_payer_id "v5"
        string state
    }
    GROUPS {
        string code "10 letters, for share links"
        date day "delivery day D"
        string place_key "building or street of a service (v5)"
        int season_id "v5"
        string state
        timestamptz ends_at "E, moved by anti-sniping"
        decimal ceiling
        decimal price "winning price P"
        jsonb rules "copy of the settings at opening"
    }
    BIDS {
        int group_id
        int supplier_id
        decimal price
        jsonb steps "quantity steps"
        jsonb windows "service windows (v5)"
        decimal minimum "minimum to deliver"
        decimal commission_percent
        bigint seq "order of placing, breaks ties"
        string state
    }
    SUPPLIERS {
        string company_code "9 digits"
        string_array categories
        string payout_ref "its held account at the provider"
        bool auto_accept
        bool early_payout "v5"
        string state
    }
    DROPS {
        int household_id
        int supplier_id
        string way "Door, Pickup, Captain or Visit (v5)"
        string code "6 digits"
        int captain_id "v5"
    }
    ORDERS {
        int drop_id
        decimal total
        int held_by "supplier whose held account has the money"
        int payer_id "v5"
        decimal refunded
        decimal commission
        decimal payout
        decimal plus_return
        decimal early_amount "v5"
        string hand_on "captain hand-on (v5)"
        string state
    }
    PAYMENTS {
        string key "unique, one per operation"
        string kind
        string state "Succeeded or Failed"
        decimal amount
        int tries
    }
    PAYER_LINKS {
        int payer_id
        int household_id
        string state
        decimal monthly_limit
    }
    CAPTAINS {
        int household_id
        string building_key
        int free_periods
        string end_reason
    }
    SEASONS {
        string name
        string rule "Fixed or Easter"
        int from_month
        int from_offset "days from Easter"
    }
    PRICE_REPORTS {
        int household_id
        int product_id
        decimal unit_price
        date seen_on
    }
```

Other tables, in short:

| Table | What it keeps |
|---|---|
| `settings` | One row: the rules (`jsonb`, with the 26 version 5 keys such as `minCommission`, `publicMinHouseholds`, `feeTakePercent`), Help contact, the demo clock offset, `is_demo`, the last worker run, the last reconciliation. |
| `bid_versions` | Every price a bid had, for the history on the auction page. |
| `pass_ons` | Who gave a supplier order up and why ("passed on" is a record, not a state). |
| `problems`, `card_disputes`, `supplier_charges`, `payouts`, `periods` | Problems and their answers; card disputes (v5: kind, liability shift, payer); what a supplier owes (extra-win fee, card dispute, v5 early settle); one payout per supplier per day; Pro and Plus periods (v5: waived for a captain). |
| `checkouts` | One visit of the test payment page: what it is for (pay, save a card, Pro, payout account, debt; v5 payer card), the lines, 30 minutes to live. |
| `test_provider_methods`, `test_provider_ops` | The test provider's own book: saved test cards and held accounts (references only; v5: fingerprint, foreign, 3-D Secure), and every operation by key. |
| `reconcile_mismatches` | Differences the nightly reconciliation found. Each is a case for the admin. |
| `notifications`, `messages` | In-app notices, and the email copies for suppliers. |
| `history` | An insert-only log of what happened, by whom. |
| `request_log` | Answers of done requests by `Idempotency-Key`, kept one day. |
| `job_errors` | Worker units that failed. Each is a case for the admin. |
| `demo_bids` | Planned hand bids of the demo story. |

Some numbers are **never stored**, because they are always worked out fresh: the present quantity of a group, the lowest price and the leader, who may bid, a supplier's plan, a household's Plus, record counts, ratings, claim records, what a supplier owes, the weekly prices, and the list of cases.

A group **copies the rules** (deadlines, commission, minimum commission, bid floor, Plus return, ceiling margin, extra-win fee) when its auction opens. A change in Settings only counts for auctions that open later.

## 5. State machines

Who moves things: **M** member, **S** supplier, **A** admin, **T** time (the worker). Each arrow is one flow method with a test.

### 5.1 Group

A group is all wishes for one product, in one area (a service: one building or street), for one delivery day D. C is its closing (normally D − 6 at 20:00), E the real end of its auction.

```mermaid
stateDiagram-v2
    [*] --> Open: first wish for product, area and day
    Open --> Auction: T at C - 48 h, if it has a wish, a ceiling, a supplier that may bid and enough value
    Open --> Stopped: T at C (no supplier, no price limit, no wishes, too small, too late)
    Auction --> Answering: T at E with a valid bid
    Auction --> Stopped: T at E (no valid bid, no wishes, too late)
    Answering --> Ordered: T at the answer deadline, money taken, paid quantity above 0 and at least the minimum
    Answering --> Stopped: T at the answer deadline (nobody paid, below the minimum, too late)
    Ordered --> Done: every order ended
    Ordered --> Stopped: supplier order cancelled (no supplier left)
    Done --> [*]
    Stopped --> [*]
```

When a group stops, held money is released and taken money is refunded in full. One-time wishes look for the next group (never the same day). Subscription wishes end, and the subscription goes on. Version 5: a service group also needs 3 households; a seasonal group exists only for delivery days inside its event; the states stay the same.

### 5.2 Bid

One bid per supplier and auction. It can only be lowered. A bid may come from the supplier's hand or from one of its price-list rows (a standing bid that lowers itself, never below the supplier's own limit).

```mermaid
stateDiagram-v2
    [*] --> Active: S places a bid, or a price-list row bids
    Active --> Active: lowered by S or by its row
    Active --> Won: T at E, it leads
    Active --> Lost: T at E, it does not lead
    Active --> Removed: supplier suspended
    Lost --> Offered: takeover, the order is offered at the winning price
    Offered --> TookOver: S accepts within 6 h
    Offered --> Declined: S says no, T after 6 h, or supplier suspended
    Won --> [*]
    Lost --> [*]
    TookOver --> [*]
    Declined --> [*]
    Removed --> [*]
```

### 5.3 Supplier order

All orders of one group for the supplier that delivers them. "Passed on" is not a state: a row in `pass_ons` records who gave the order up and why.

```mermaid
stateDiagram-v2
    [*] --> WaitingToAccept: T at the answer deadline
    WaitingToAccept --> Accepted: at once with automatic accept, or S accepts (winner within 12 h, offered supplier within 6 h)
    WaitingToAccept --> WaitingToAccept: winner declines, misses 12 h or is suspended, the next bid is offered
    WaitingToAccept --> Cancelled: no bid left to offer (all orders refunded)
    Accepted --> WaitingToAccept: S presses "I cannot deliver", passed on
    Accepted --> Delivering: T at the start of the delivery day
    Delivering --> Done: every order paid out, refunded or released
    Done --> [*]
    Cancelled --> [*]
```

### 5.4 Order

One household's purchase in one group: one product, one supplier, one hold and one take. The orders of one household with one supplier, day, way and window (or pickup point) share a **drop**, and the drop has one delivery code.

```mermaid
stateDiagram-v2
    [*] --> Held: yes, money held on the card
    Held --> Released: M says no, group stops, or the take failed
    Held --> Ordered: T at the answer deadline, money taken into the supplier's held account
    Ordered --> Confirmed: S types the drop's code and ticks this order
    Ordered --> HandedOver: S "handed over without code"
    Ordered --> NobodyHome: S, door, nobody at home
    Ordered --> ReadyForPickup: S, pickup, goods are ready
    Ordered --> Refunded: not delivered, no supplier, way not kept, cancelled after takeover
    NobodyHome --> Confirmed: code at the second try
    NobodyHome --> HandedOver: without code at the second try
    NobodyHome --> NotCollected: S marks nobody at home again
    NobodyHome --> Refunded: T, no second try by the end of that day
    ReadyForPickup --> Confirmed: S types the code
    ReadyForPickup --> NotCollected: T at the end of the last collect day
    HandedOver --> Confirmed: M "Yes, I got it", or T after 48 h
    HandedOver --> Refunded: "I did not get it" refunded in full
    Confirmed --> PaidOut: T at the first 20:00 after the 48 h report time, nothing open
    Confirmed --> Refunded: problems or a card dispute leave nothing kept
    NotCollected --> NotCollected: T pays the supplier out, the order keeps its name
    NotCollected --> Refunded: "I was at home" or "goods were not there" refunded in full
    Refunded --> Confirmed: card dispute decided for the supplier (back to its last mark)
    Released --> [*]
    PaidOut --> [*]
    Refunded --> [*]
```

A partial refund does not change the state; the order shows it. A late mark, once set, is never cleared. An order's money that is "kept" is its total minus refunds minus what a card dispute took back before payout.

**Version 5, no new states:**
- **Captain drop.** The captain code makes the ticked orders Confirmed for the supplier's record (and early payout). For the neighbour the order reads "With your captain" until the captain types the neighbour's code ("Handed on by your code") or 48 h pass ("Handed on without code"). The neighbour's report time and the payout run from the hand-on. A captain not at home twice: the neighbours' orders become Not collected (`captain_miss`), refunded in full from Ertad's own balance (`ertad_refunded`, key `refund:{id}:CaptainMiss:0`); the supplier is paid as for Not collected, with no missed mark.
- **Service visit.** "Arrived by your code" is Confirmed; "Arrived without code" is Handed over; "Nobody at home" only inside the window.
- **Early payout.** Confirmed by code, early payout on: 80 % of the payout is paid at the 20:00 of that day; the order stays Confirmed and settles the rest when it is Paid out.

### 5.5 Payment

Every call to the provider becomes one row in `payments`, with a unique key. Today a row is written **Succeeded** or **Failed** right after the call (the enum also has Pending, for the planned queue of section 8). What happens after a failure depends on the kind:

| Kind | A failure means |
|---|---|
| Hold | First the provider is asked about the key (`Find`). Still failed: the wish is asked instead ("The hold on your card failed"). |
| Take | First `Find`. Still failed: the order is released, and the wish is handled like a No. |
| Charge (Pro, Plus, a debt) | The period fails (back to Free, or no Plus), or the debt stays owed. |
| Release, Move, Refund, Payout, Answer | **Tried again by itself**, see below. |

```mermaid
stateDiagram-v2
    [*] --> Try: call the provider with key k
    Try --> Succeeded: ok
    Try --> Waiting: failed, next try in 15 min, then 2 h, then 24 h
    Waiting --> AskProvider: T at next_try_at, admin "Retry", or a new payout account
    AskProvider --> Succeeded: provider shows the last key went through
    AskProvider --> Try: not done, a new try with a numbered key
    Try --> Case: fourth try failed
    Case --> AskProvider: admin "Retry", or the nightly reconciliation (releases)
    Succeeded --> [*]
```

A refund counts for the order at once. The household reads "on its way" until the provider said yes, and "delayed" after the last try. A failed payout tells the supplier to connect its payout account again; connecting it tries again at once.

The life of one order's money, as operations:

```mermaid
stateDiagram-v2
    [*] --> Held: Hold at yes
    Held --> Free: Release (no, stop, lower amount)
    Held --> InHeldAccount: Take at the pay deadline (split to the supplier's held account)
    InHeldAccount --> InHeldAccount: Move (takeover to another supplier), Refund (part)
    InHeldAccount --> Back: Refund in full
    InHeldAccount --> EarlyPaid: early payout 80 %
    EarlyPaid --> EarlyPaid: Refund (from what the order holds, the rest fronted by Ertad, supplier owes it)
    EarlyPaid --> PaidOut: rest at the daily payout
    InHeldAccount --> PaidOut: daily payout split (supplier, Ertad, Plus return)
    PaidOut --> PaidOut: card dispute after payout (supplier owes, from Ertad's balance)
    Free --> [*]
    Back --> [*]
    PaidOut --> [*]
```

### 5.6 Supplier account

```mermaid
stateDiagram-v2
    [*] --> Active: supplier signs up
    Active --> Active: one step below a limit, a warning (once per kind)
    Active --> Suspended: T at a limit, or A with a reason
    Suspended --> Active: T after 30 days, or A lifts it early. Counting starts again
```

The limits, counted over the last 90 days (running): **2 missed** supplier orders, **3 late** among the last 10, or an **average rating below 3.0** over the last 10 ratings (with at least 5). On suspension the supplier's live bids are removed, its takeover offers are declined, and its orders waiting to be accepted are passed on. Orders it already accepted must still be delivered. Its price-list rows place no bids while it is suspended. A card-dispute debt not covered in 30 days stops new bids too, without a suspension.

Designed for v5 (decision 15, not built): from 20 supplier orders in 90 days, missed counts as a share (5 % or more, with at least 2 missed); ratings count one value per supplier order and one per household, and need 5 different households over 2 supplier orders. See [5-trust-and-safety.md](5-trust-and-safety.md#fair-records-for-suppliers).

Wishes, problems, subscriptions, plan and Plus periods, payer links and captains have states too. They are in `docs/PRODUCT.md` chapter 7 and `docs/TECHNICAL.md` chapter 8, and the problem steps are in [4-technical-flows.md](4-technical-flows.md) section 7.

## 6. The worker and the demo clock

The worker (`Worker/WorkerService.cs`) runs `Ticker.RunAsync` at start, then at the next event, and at least every minute. A gate (`Ticker.Gate`) lets only one run go on at a time; the demo clock uses the same gate.

Each **unit** (one group, one order, one payment chain, one payout, one period ...) is its own `Writer` run. It loads the thing again after the lock and checks the state and the deadline. So a step can run twice without a second effect, and one broken unit does not stop the others: its error goes to `job_errors` and becomes a case for the admin.

| Step | What it does |
|---|---|
| 0 | Demo only: planned bids, answers and accepts; **handovers by plan** for every drop but the presenter's (door drops with their code on the delivery day, pickup orders ready, seeded households collect); from S + 7, the price-list rows still off of the suppliers that act by plan switch on. |
| 1 | Open auctions that are due (then price-list rows bid); stop open groups at C. |
| 2 | End auctions at E: winner, price, automatic holds, everyone else asked. |
| 3 | End the answer time: take the money into the winner's held account, place the supplier order (automatic accept happens in the same run). |
| 4 | Accept and takeover deadlines; start delivering on the delivery day. |
| 5 | Way not kept, not delivered, not collected, confirmed without code after 48 h. |
| 6 | Problems: supplier did not answer in 24 h, part not answered in 24 h, disputed problems decided by rule after 3 days. |
| 7 | Failed payment chains due for another try; then the **daily payout** at 20:00, one per supplier. |
| 8 | Renew or end Pro and Plus periods; Plus review. |
| 9 | Lift suspensions that ended. |
| 10 | Subscriptions: resume paused ones, make the wishes of the next days. |
| 11 | Wishes: end those past their date; place waiting ones in a group; answer free-text wishes nobody matched in 7 days. |
| 12 | Reminders: pay soon, subscription soon, tomorrow (one per drop), last day to collect, wish ends soon. |
| 14 | Once a night from 03:00: reconciliation with the provider (runs before 13). |
| 13 | Expire old checkouts; delete old request log rows; store the time of this run. |

Version 5 work inside these steps (`Worker/Ticker.cs`): in 5, captain orders not handed on in 48 hours; in 7, early payout lines in the 20:00 batch of the code day and their settlement; in 8, captain periods and free Plus by rule; in 11, seasons opening for their waiting wishes and "Keep it for next year?" when an event ends; in 12, visit reminders the day before their own window; and a step 15 for payers: invitations past their time end, and on the 1st of a month each payer hears what it sent and saved. In the demo, step 0 also hands over captain drops and service visits by plan.

**Days off.** The worker stores the time of its last run. A supplier deadline that passed while the app was off counts against nobody: the supplier gets a new deadline and is told again. Member deadlines and payment tries are not moved.

### The demo clock

With demo on, the admin can move time forward (`POST /api/admin/clock`: to the next event, one hour or one day). `AppClock` is real time plus `settings.clock_offset_seconds`.

```mermaid
flowchart TD
    A["Admin presses 'Next event'"] --> B["Take the worker gate, pin the clock"]
    B --> C["Run the worker once at the present time"]
    C --> D{"Next event before the target?"}
    D -- yes --> E["Pin the clock to that event exactly<br/>store the new offset<br/>run the worker"]
    E --> D
    D -- no --> F["Move to the target, run the worker"]
    F --> G["Unpin: the clock runs on from there"]
```

The clock never goes back. Every event runs at its own minute, just as it would in real time. Events include the 20:00 payout, the 03:00 reconciliation and the planned handovers; the answer names every event of that moment ("Auctions open: Potatoes, Onions, +2"). A live auction has an event 3 minutes before its end, so a story can stop at 19:57 and show anti-sniping.

The seed builds the demo the same way: it runs the real flow methods and the worker, with the clock moved step by step from 120 days back (S − 120) to today 10:00 (S). It checks Kartli Fields' record at S as the rules give it (10 supplier orders done, 2 delivering, none late or missed) and throws if it is not so. `reset-demo` empties the database and seeds again. All people, suppliers and prices of the demo are made up and say so.

## 7. Security and privacy

| Topic | How |
|---|---|
| Network | Listens only on 127.0.0.1 (set in code). The Host must be `127.0.0.1` or `localhost`. Changing requests from another origin get 403. No CORS. Strict headers (CSP, no referrer, no caching of `/api`). |
| Nothing leaves the PC | No outside service is called. Fonts are local files. The share card is an SVG made by the server, turned into a PNG by the browser; a receipt photo is shown through a browser object URL and never sent (Check a receipt; no endpoint takes a file). Spoken wishes are not built for this reason. |
| Sign-in | Cookie `ertad`: HttpOnly, SameSite=Strict, 30 days sliding. Role (Member, Payer, Supplier, Admin), household and supplier are read from the database on each request. |
| Passwords | `PasswordHasher`, 10 to 200 characters, hashed before the write lock (it is slow on purpose). An unknown email takes the same time and gives the same text as a wrong password. 5 wrong tries in 15 minutes wait 15 minutes. |
| Recovery codes | Every new member, payer and supplier gets a one-time recovery code (12 characters). A member sees it after its first join or list, a supplier at sign-up, a payer on every payer page until "I saved it"; a payer can make a new one on Card. Only its SHA-256 hash is stored. It is checked in constant time and counts in the same 5-tries limit. Using it sets a new password and makes a new code. |
| Links | Invitation and password tokens are 32 random bytes, stored only as a SHA-256 hash, shown once. Another member of the same household can make a password link for a member. Payer links work the same way. |
| Same request twice | Every change carries an `Idempotency-Key`. The answer is stored one day (encrypted) and sent again for the same key. |
| Rate limits | The account requests (sign-up, sign-in, forgot password, join, new password, reading a link) share a window of 120 requests a minute. Delivery codes: 5 wrong codes lock one drop; 20 wrong codes in an hour stop a supplier for a while. |
| Roles | Every member query starts from the person's household, every supplier query from its supplier, every payer query from its accepted links. Something a person may not see answers **404**, as if it did not exist. |
| Privacy of households | A member never sees another household's name, address, phone or order. A supplier sees the household name only for its own accepted orders, and for door delivery the address and phone only **from 10:00 the day before delivery until the report time ends**. Nobody sees who else bid, anyone's highest price, a price-list limit, or a household's claim count. A payer never sees the household's address, phone, members or code; a captain sees only flat labels. |
| Public pages | The share page, its card, the weekly prices and the start line show a count, quantity or price only with **3 or more households** behind it (`publicMinHouseholds`, helper `PublicViews.Few`); below that "a few neighbours". They never name a household or a supplier. |
| Commission | Members and visitors never see the commission or a rate. Tests search the answers to prove it. |
| Card and bank numbers | Never stored. Only `tpm_` and `tpo_` references of the test provider, and (v5 column) a card fingerprint. One payout account per supplier account. |
| Card dispute record | What is sent to the provider holds only that order's own marks, problems and refunds; no other household. |
| Secrets | Only in `.secrets/` (connection string, optional email, data protection keys). |
| Email | Only to suppliers, only when configured and demo is off. Otherwise kept as "not sent". Bodies have paths, never tokens (except a password link the supplier asked for itself). |
| Logs | Ids only, no personal data. |

How the rules stop cheating, role by role, is in [5-trust-and-safety.md](5-trust-and-safety.md).

## 8. Money and payments

### Where the money sits

The owner's question "can we just block the amount?", the reasoning and the questions for a real provider are in [2-business.md](2-business.md#the-owners-question-can-we-only-block-the-money). Technically: the hold is made at yes and taken at the answer deadline (the pay deadline) into the winning supplier's held account (split settlement). Plus, Pro and debt charges and card disputes after payout go through Ertad's own balance at the provider.

```mermaid
flowchart LR
    Card["Household's card<br/>(or a payer's)"] -- "1 Hold at yes<br/>(blocked, not taken)" --> Card
    Card -- "2 Take at the answer deadline" --> HA["Winning supplier's<br/>held account<br/>at the provider"]
    HA -- "Move (takeover)" --> HB["New supplier's<br/>held account"]
    HA -- "3 Refund" --> Card
    HA -- "Early payout 80 %<br/>at 20:00 of the code day" --> S
    HA -- "4 Daily payout at 20:00<br/>(one split)" --> S["Supplier's bank<br/>(its share)"]
    HA -- "4 commission minus Plus returns" --> E["Ertad"]
    HA -- "4 Plus return" --> Card
```

### The interface

All money goes through one interface (`Payments/IPaymentProvider.cs`):

```csharp
public interface IPaymentProvider
{
    string Name { get; }
    string HostedPath(Checkout checkout);
    Task<ProviderResult> Hold(string key, string methodRef, decimal amount);
    Task<ProviderResult> Release(string key, string holdRef, decimal amount);
    Task<ProviderResult> Take(string key, string holdRef, decimal amount, string heldAccountRef);
    Task<ProviderResult> Move(string key, string takeRef, decimal amount, string toHeldAccountRef);
    Task<ProviderResult> Refund(string key, string takeRef, decimal amount, bool fromErtad = false);
    Task<ProviderResult> Payout(string key, string heldAccountRef, PayoutSplit split);
    Task<ProviderResult> Charge(string key, string methodRef, decimal amount);
    Task<ProviderResult> Answer(string key, string disputeRef, string record);
    Task<ProviderResult?> Find(string key);
    Task<IReadOnlyList<ProviderOp>> Operations(DateTimeOffset since);
}
```

A refund comes out of the held account that holds the take; with `fromErtad = true` it comes out of Ertad's own balance instead (the captain-not-at-home-twice refund, and the part of a refund after an early payout that the order no longer holds, key ending `:ertad`). `PayoutSplit` has three parts: the supplier's share, Ertad's part, and the Plus returns to the cards. `Find` asks the provider what happened to a key (used when an answer was lost). `Operations` lists what the provider did since a time (used by the nightly reconciliation).

### The test provider

`Payments/TestProvider.cs` is the only implementation. It moves no real money.

- Its book is two tables (`test_provider_methods`, `test_provider_ops`) in the same database. Today it shares the flow's database context, so a flow that fails rolls its test operations back with it.
- It knows which held account holds each take, so the admin's Payments page can show each supplier's held balance.
- The same key again returns the stored result. So nothing is ever done twice.
- It refuses only for clear reasons: a removed test card or payout account, or "More than is held."
- It can **simulate a card dispute** and its decision (buttons on the admin's Payments page).
- Its hosted page `/test-pay/:id` shows "Test payment: no real money" and two buttons, "Approve (test)" and "Decline (test)". There is no card field. For a payer it shows a "Foreign test card" with a "3-D Secure (test)" step.
- Its **fees** are settings (`feeTakePercent` 2.0, `feeForeignPercent` 1.0, `feeOperation` 0.05), marked as guesses. They are used by the Settings check of the Plus floor and by the admin's Overview, which shows revenue after these fees in total, per order, per category and per source.
- There is no HTTP client in `Payments/`. Nothing can reach a real provider.

### Payment keys

One key per operation. A retry adds `#2`, `#3` ... to the first key.

| Operation | Key |
|---|---|
| Hold | `hold:{orderId}:{holdNumber}` |
| Release | `release:{orderId}:{holdNumber}:{n}` |
| Release of a hold no order owns (reconciliation) | `release:orphan:{providerRef}` |
| Take | `take:{orderId}` |
| Move (takeover) | `move:{orderId}:{n}` |
| Refund | `refund:{orderId}:{reason}:{problemId or 0}`, for example `refund:12:Problem:5` |
| Daily payout | `payout:{supplierId}:{day}` |
| Charge of a Pro or Plus period | `charge:{periodId}` |
| Charge of a card-dispute debt | `charge:debt:{chargeId}:{checkoutId}` |
| Answer to a card dispute | `answer:{cardDisputeId}` |

### Where a real provider plugs in

A real Georgian provider would be a second class that implements `IPaymentProvider`, registered in `Program.cs` instead of `TestProvider`. It needs more than the class:

| Needed | State today |
|---|---|
| A provider that supports split settlement into held supplier accounts, moving held money, a three-way payout, partial capture and chargebacks | Unknown. Only the owner may ask one ("Needs the owner" in `docs/DECISIONS.md`). |
| For version 5: a real fee table, 3-D Secure with liability shift, a card fingerprint per payment, partial release before the hold period ends and refunds after it (early payout), refunds out of Ertad's own balance (`fromErtad`), delivery proof in disputes, payouts under a legal ID | Unknown; listed in `docs/DECISIONS.md` "Version 5, backend". |
| A callback endpoint for its hosted page and its card disputes | Not built. Today the test page answers through `/api/test-provider/checkouts/{id}/approve` or `/decline`, and the admin simulates disputes. |
| Provider calls **outside** the write lock: a `payments` row Pending first, a `ProviderQueue` makes the call and records the answer | **Not built (planned)**, `docs/TECHNICAL.md` 6.4. Today flows call the provider inside their writer run (`Payments.Run`). A call that throws rolls the run back with no row. Early payout is designed to stay in the 20:00 batch so it does not need the queue. |
| The test provider in its own database context, committing at once like a real one | Not built (planned). |
| `Find` before a failed hold or take counts, retries with `Find` first, nightly reconciliation | Built. |
| Code that asks for the test provider directly (`Payments.Test`, for saved methods, the hosted page and simulated disputes) | Must be replaced by the real provider's pages and callbacks. |

## 9. Build, run and test

You need a .NET 10 SDK on PATH, PostgreSQL 17 on port 5434 with the `ertad` database, `.secrets/appsettings.Local.json` and Node; [First set-up](../../README.md#first-set-up) makes the database and the secrets file. Commands are for Git Bash, from the project folder.

| Task | Command |
|---|---|
| Build and test the backend | `dotnet build Ertad.sln && dotnet test Ertad.sln` |
| Check and test the web | `cd web && npm run lint && npm test` |
| Build the web | `cd web && npm run build` (makes `web/dist`, which the server serves) |
| Web in development | `cd web && npm run dev` (port 5183, sends `/api` to 5090) |
| Member pages against made-up data | `cd web && npx vite --config dev/member/vite.config.ts` (port 5191; Nino, Keti, Dato, Eka) |
| Supplier and admin pages against made-up data | `cd web && npx vite --config dev/supplier/vite.config.ts` (port 5192) |
| Start the app | `powershell -ExecutionPolicy Bypass -File scripts/start.ps1`, then open http://127.0.0.1:5090 |
| Stop the app | `scripts/stop.ps1` |
| Fresh demo data | `scripts/reset-demo.ps1`, or `dotnet Ertad.Api.dll reset-demo` with the app stopped |
| First admin without demo | `dotnet Ertad.Api.dll create-admin --name "..." --email "..."` (prints a one-time password link) |

`scripts/start.ps1` starts PostgreSQL if needed, installs and builds the web, builds the server in Release, starts it with a log in `logs/`, and waits for `/api/health`.

While the app on 5090 is in use, team members do not build into what it serves: they build .NET in Debug and check the web with `npx tsc --noEmit` and `npx vite build --outDir <a temporary folder>`. For a running copy of their own they use another port and another database.

Settings: `src/Ertad.Api/appsettings.json` has `Demo:Enabled` (on) and `Limits:PerMinute` (120). `.secrets/appsettings.Local.json` has the connection string and the optional `Email` section. `--Port` and `--ConnectionStrings:Default` on the command line let a copy run on its own port and database.

**Demo sign-in.** With demo on, the sign-in page has one-tap buttons for Nino, Keti, Eka (captain), Tamar, Corner Cafe and Hill Office (households), Dato (payer abroad), Kartli Fields, White Cow Dairy, Warm Home Service and Mountain Root (suppliers) and Admin. All people, suppliers and prices are made up; every page says so.

**Tests.**

| Where | What |
|---|---|
| `tests/Ertad.Tests/Domain` | Money (with the v5 ceiling cap, minimum commission, receipts median), auction rules, calendar (with Easter and seasons), list parsing: pure code, exact numbers. |
| `tests/Ertad.Tests/Flow` | Every state change, the worked example of the product, payments, retries, payouts, card disputes, reconciliation, migrations (also `Version5` on a database with data), and the findings of each review round. |
| `tests/Ertad.Tests/Worker` | Every worker step twice = once, days off, email. |
| `tests/Ertad.Tests/Api` | Sign-in, access of every endpoint for every role, the demo story with clock jumps from S to S + 28, answers kept as fixtures. |
| `web/tests` | Formatting, each page in its states, the pay page, the bid form, polling, `contract.test.ts` (checks the server's saved answers against `types.ts`) and `serverShapes.test.tsx` (draws pages with the server's own fixtures). |

The .NET tests run against a real PostgreSQL, each in its own `ertad_test_*` database, with a clock the test can move and the worker off (tests call the `Ticker` themselves). The counts of the last full check: [README.md](README.md#where-version-5-stands).
