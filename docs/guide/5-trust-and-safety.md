# 5. Trust and safety

Fifth guide document. Start with [README.md](README.md) for the map and the words. Read [1-product.md](1-product.md) first if you do not know what Ertad does; the money behind the rules is in [2-business.md](2-business.md).

Ertad has no staff who check orders every day. So every way to cheat must be stopped by a written rule that the system applies by itself. This document lists those rules: who could cheat, how, and what stops it. The exact rules, with their numbers, are in [../PRODUCT.md](../PRODUCT.md) (sections 5.5, 7.8 and Y-9); where this guide and PRODUCT.md differ, PRODUCT.md is right.

**Status, 11 Dec 2026, version 5.2.** Version 5 is built (see [README.md](README.md#where-version-5-stands)). Every rule below is marked:

| Mark | Meaning |
|---|---|
| **Running** | Built on the server and in the web, tested, and it runs in the app today |
| **Designed** | Written in PRODUCT.md and TECHNICAL.md, sometimes with its column already in the database, but the counting is not in the code yet. It cannot be seen in the app |

Almost every rule runs. What is still designed is one group: the fairer supplier records, and records that follow a card or an address ([below](#fair-records-for-suppliers)). The rules of versions 3 and 4 (the owner's "version 4" is read as the last two rounds of version 3) all run and still pass their tests (the counts: [README.md](README.md#where-version-5-stands)).

## 1. Three ideas behind every rule

| Idea | What it means |
|---|---|
| **Records follow people** | A household that claims too often gets less back. A supplier that misses deliveries is suspended. A payer and a captain have records of their own. That a record cannot be washed by making a new account is still *designed*, see section 4 |
| **Proof is the code** | Each delivery has a 6-digit **delivery code** that only the household has. A handover confirmed by that code is the strongest proof. Most trust rules count only orders "confirmed by code" |
| **Money waits at the provider** | Order money is taken into the supplier's **held account** at the payment provider and paid out only after the time to report problems. So refunds always have money to come from. True with the built-in test provider; a real provider must support it (not yet confirmed) |

## 2. Cheating by suppliers

| How someone could cheat | What stops it | Status |
|---|---|---|
| Win with a silly low price, then not deliver | **Bid floor**: no bid below half the ceiling. A bid 20 % or more below the lowest price asks once: "You bid 1.04, 28 % below the lowest price 1.45. You cannot take this back." | Running |
| Make a throwaway account and win many orders at once | **New-supplier limit**: until 3 deliveries of 50.00 or more (or 3 or more worth 150.00 together), open bids and orders may be worth at most the category's limit (300.00 for most; 3,000.00 Home and electronics and Fuel and water; 1,500.00 Home services; 1,000.00 Feasts and school) | Running |
| Lift that limit by buying from itself | A delivery counts towards lifting the limit only when its order had 3 or more households, none sharing a card, address or phone with the supplier | Designed. Today every delivered supplier order without a missed mark counts (`BidFlow.RecordShort`) |
| Win and never deliver | **Missed** deliveries count. 2 missed in 90 days suspend the supplier for 30 days. Its orders pass to the next-lowest bid at the winning price, or the households get all their money back | Running |
| Be late again and again | 3 late of its last 10 supplier orders suspend it | Running |
| Deliver bad goods | Households rate 1 to 5 stars. An average below 3.0 over the last 10 rated orders (at least 5 ratings) suspends it | Running |
| Dispute every problem a household reports | A supplier that lost disputes to 3 or more different households in 90 days has its next disputes decided as if the household had a clean record: refunded in full | Running |
| Sell outside Ertad to households it met | A household's address and phone are shown only from 10:00 the day before delivery until the report time ends. Version 5 adds the term "No direct deals with households met through Ertad", shown on Sell and at sign-up | Running (the wording needs a lawyer) |
| Not pay back a card dispute after payout | The debt comes off its next payouts. Not covered within 30 days, it stops new bids until paid | Running |

## 3. Cheating by households

| How someone could cheat | What stops it | Status |
|---|---|---|
| Claim "I did not get it" for goods it did get | The supplier can dispute. Then the household's **claim record** decides (see the diagram) | Running |
| Claim again and again | The claim record counts refunded disputed problems of the last 90 days: 0 or 1 → full refund, 2 → half, 3 or more → nothing | Running |
| Set a high limit so the supplier bids high | The ceiling uses the **middle** of the households' highest prices, not the highest one. And never above the shop price less 5 % | Running |
| One large wish (a cafe's 100 kg) moves the ceiling | Each household counts with at most the **median** amount of the group. Size can lower a price through quantity steps but never lift the ceiling | Running |
| Ask the bank to take the money back after getting the goods | Ertad sends the order's full delivery record to the provider by itself. A dispute the bank decides for the household counts on its claim record | Running |
| Say "not at home" twice and keep the money | A household that does not collect, or is not at home twice, gets no refund. Within 48 hours it may say "I was at home"; the claim record decides | Running |

```mermaid
flowchart TD
    P[Household reports a problem] --> A{Supplier answers<br/>within 24 h?}
    A -->|no answer| R1[Refund by itself]
    A -->|accepts| R1
    A -->|offers a part| B{Household accepts<br/>or says nothing in 24 h?}
    B -->|yes| R2[Part refunded]
    B -->|no| D
    A -->|disputes| D[Disputed]
    D --> E{Admin decides<br/>within 3 days?}
    E -->|yes| R3[Admin's decision]
    E -->|no| S{Supplier lost disputes to<br/>3+ households in 90 days?}
    S -->|yes| R1
    S -->|no| C{Household's refunded<br/>disputes in 90 days}
    C -->|0 or 1| F[Full refund]
    C -->|2| H[Half refund]
    C -->|3 or more| N[No refund]
```

## 4. New in version 5: the new roles and how they could cheat

Version 5 adds roles that give one person more power: a **payer** abroad, a **building captain**, a **business**, and households that report **shop prices** from receipts. Each one is a new way to cheat. The rules below are written so that no honest supplier carries the cost of someone else's cheating.

All rules in this section are **running** and tested, except the fair records, which are marked. The demo has one person of each new role (Dato the payer, Eka the captain, Corner Cafe and Hill Office the businesses), so each rule can be seen in the app.

### Payer abroad

A payer pays for a household in Georgia with a foreign card. Foreign cards are the classic pattern of stolen cards.

| Risk | Rule |
|---|---|
| A stolen card pays for goods | The foreign test card is approved with "3-D Secure (test)". A fraud dispute on such a payment, for an order confirmed by the household's code, is decided for the supplier: no debt and no missed mark for it. It counts on the payer's own record |
| A new payer spends a lot fast | A **new payer** may have at most 150.00 taken in 30 days, and its orders get no early payout, until 2 of its orders were confirmed by the household's own code with no dispute. Deliveries through a captain do not count for this |
| A payer disputes often | The payer has its **own claim record** over all homes it pays for. After 2 disputes decided for it in 90 days, its automatic yeses stop for 90 days, and a household's limit falls back to the new-payer 150.00 |
| A payer pays over the household's "no" | Refused: "Tamar's home said no. Nothing is held." The household decides what it buys |
| A household joins Plus to earn returns on a payer's orders | Payer orders get no return. Plus counts only the household's own card and is not offered when the payer paid every order of the last 30 days; the server refuses the join too |
| The payer's disputes spoil the household's record | They never mark the household. Problems the household reports count on the household's record |
| The payer sees too much | Never the household's address, phone, members or delivery code. It sees "Confirmed by code", not the code |

### A building captain

A captain receives the orders of neighbours at one door and hands them on. One door lowers the supplier's cost, but a captain could keep goods.

```mermaid
sequenceDiagram
    participant S as Supplier
    participant C as Captain (flat 3)
    participant N as Neighbour (flat 7)
    S->>C: One drop at the captain's door
    C->>C: Checks each flat's amount
    C->>S: Gives the captain code
    Note over S: Supplier's part is closed:<br/>counts for its record (and early payout).<br/>The payout waits for each neighbour's hand-on
    C->>N: Hands on within 48 h
    N->>C: Gives own code (captain types it)
    Note over N: The neighbour's 48 h to report<br/>start at the hand-on
```

| Risk | Rule |
|---|---|
| The captain keeps a neighbour's goods | After the captain code, "I did not get it" or "missing" from a neighbour is a **captain claim**. It is never refunded from the supplier's money and never counts for the supplier. It counts on the captain's record. The neighbour reads this before choosing "Collect from my captain" |
| The captain keeps doing it | The role ends by itself at captain claims from 2 different neighbours in 90 days, after 2 drops with no neighbour code at all, or after 2 drops where the captain was not at home twice. Each neighbour of an ordered drop then chooses its own door, pickup or a full refund |
| The captain is not at home twice | The supplier, who came twice, is paid with no missed mark. The neighbours get a full refund out of Ertad's commissions. It counts as a captain claim |
| A supplier says "nobody at home" falsely | The captain may answer "I was at home" within 48 hours. If it wins, the supplier is not paid for those orders and gets a missed mark |
| Made-up neighbours to earn free Plus | Free Plus needs at least **4 other households** of the building, each with its own card and flat, at least 2 earlier orders confirmed by its own code, paid by its own card in 2 different weeks, and 300.00 of orders handed on with their own codes in the period |
| The captain learns too much | It sees flat label, product and amount only. Never names or phones |
| A neighbour's bank decides against the supplier | The record sent to the bank includes the captain code and the hand-on. If the bank still decides for the neighbour, Ertad pays it from its commissions, never the supplier. **One card dispute per captain order** (5.2): a second one is refused, so Ertad cannot pay one order twice |
| The captain stops and starts again to wash her record | What happens to drops of the earlier role (a claim, a drop without codes, a drop missed twice, a hand-on) counts on the role active at that time, never on two roles and never on none (5.2). The 90-day wait before a new start reads every role she had |
| A neighbour claims twice for one order | After a captain claim the order takes no second report |
| A drop with many flats counts as many claims | A disputed "I was at home" is one admin case per drop, decided for the whole drop, and counts once on the captain household's record |

### A business

| Risk | Rule |
|---|---|
| A cafe wishes 100 kg, suppliers bid a large-quantity price, then the cafe does not pay | A business amount counts in the quantity suppliers bid on only while it is "sure": automatic yes, a saved card (or a payer whose limit covers the amount at the ceiling and whose automatic yeses are not stopped), a highest price at or above the ceiling (or none), and no "maybe" time running (next row). Once it is a yes at the auction's end it is **bound**: no lowering, no "no" |
| It fails anyway | If a counted amount is not bought by its own cause (the hold failed, its payer's limit or stopped automatic yeses, or the address or phone was missing), its amounts count only as "maybe" for 90 days |
| It sets the ceiling with its size | It counts like one typical household in the ceiling (the median rule; running) |

### Shop prices from receipts

| Risk | Rule |
|---|---|
| One household types a high shop price so bids can go higher | The receipts price counts only from 3 or more different households (different address and card), each with at least 2 orders confirmed by code |
| A supplier's own fake households report prices | Households sharing a card, address or phone with a supplier of that category do not count |
| Odd prices | Reports more than 40 % from the first median are left out. The result counts only while it is within 25 % of the admin's latest price; further away it becomes a case for the admin |

The receipt photo never leaves the browser. Only the typed lines are saved, without a name.

### Services

| Risk | Rule |
|---|---|
| A household keeps its code back and gets the work free | The worker asks for the code **on arrival, before starting**. No code, no start ("Nobody at home"). After "Arrived by your code", "No one came" is no longer possible |
| A supplier takes 20 boilers for one 4-hour window | Each window has a most number of visits. Households beyond it wait for the next group; once every window is full, the rows still asked end as No at once, with no Pay button (5.2) |
| A supplier hides visits it did not do | The public on-time % counts missed supplier orders as well as late ones (5.2) |

### Early payout

| Risk | Rule |
|---|---|
| The supplier is paid early, then refunds are due and the money is gone | Only 80 % is paid early; the rest and the commission stay held. The supplier qualifies with 5 or more supplier orders Done (paid out, not just delivered), no missed order and no lost dispute in 90 days, no open card-dispute or early-payout debt, and the new-supplier limit no longer applying to it. The order qualifies when it is goods, confirmed by the household's or the captain's code, and not paid by a new payer. And only while the supplier's other held money covers all it was paid early that is still in its report time (the cover rule). Money names what is missing. A larger refund still reaches the household in full at once: what the order no longer holds is fronted from Ertad's own balance, and the supplier owes it off its next payouts. A debt not covered in 30 days stops its new bids |

### Fair records for suppliers

| Risk | Rule |
|---|---|
| A large supplier is suspended for 2 misses of 80 orders | From 20 supplier orders in 90 days, missed is counted as a share: 5 % or more, with at least 2 missed |
| One household, or 5 fake households in one group, give 1 star and suspend a supplier | Ratings count one value per supplier order and one per household; suspension needs ratings from at least 5 households over at least 2 supplier orders |
| A household with a bad claim record makes a new account | The claim record counts by household, by **card** and, for an account made within 30 days after a claim at that address, by **address** (building and flat). A family that moves in later starts clean |
| 3 fresh accounts make an honest supplier refund everything | "Lost disputes to 3 households" counts only households with 2 or more orders confirmed by code |

**Status: designed, not built.** The median rule on the ceiling runs, but the four rules in this table do not yet: the database has the card fingerprint column, and the admin's household page already lists households linked by card, phone or address, but the counting is not in the code. Today a supplier is suspended at 2 missed supplier orders whatever its size, the last 10 ratings count whoever gave them, the claim record counts one household only, and "lost disputes to 3 households" counts every household (`SupplierFlow.Counts`, `ProblemFlow.ClaimRecord`, `ProblemFlow.LostTo`). Until they are built, the admin can lift a suspension early. These are checks (d), (f) and (g) of Y-9 below.

### Public pages and privacy

| Risk | Rule | Status |
|---|---|---|
| A share card or the weekly prices tell neighbours who bought what | A count, quantity or price for an area, building or street is shown only with at least 3 households behind it. Below that: "a few neighbours", with no number | Running on the share page and the weekly prices |
| A member learns another household's data | Never another household's name, address, phone or order. The server checks it; what a person may not see answers as if it did not exist | Running |
| Members work out what Ertad earns | No member screen, public page or the Sell page shows the commission or a rate | Running |

## 5. What is checked, and what is not yet

PRODUCT.md Y-9 lists 13 cheating checks with the new roles, (a) to (m). Each is meant to be a test.

| Check of Y-9 | State, 11 Dec 2026 |
|---|---|
| Version 3 checks: bid floor, new-supplier limit, claim record, card disputes, money only in held accounts | Tests pass |
| (a) a captain with made-up neighbours or a shared card gets no free Plus; (b) a captain who keeps goods, is not at home twice, or a supplier who says "nobody at home" falsely | Tested (`Flow/CaptainTests.cs`, 27 tests) |
| (c) a business that does not pay, or tries to set the ceiling with its size | Tested (`Flow/BusinessTests.cs`, `Domain/MoneyV5Tests.cs`) |
| (e) a new payer's limit, no early payout for it, a fraud dispute on a 3-D Secure order confirmed by code, the payer's own record | Tested (`Flow/PayerTests.cs`, `Flow/EarlyPayoutTests.cs`) |
| (h) receipts from too few or linked households, or too far from the admin's price | Tested (`Flow/ReceiptTests.cs`) |
| (i) no count on a share card or weekly price below 3 households | Tested |
| (j) Settings refuse a category rate that leaves Ertad below the provider fee | Tested (`CatalogueFlow`) |
| (k) a full refund after an early payout reaches the household at once and becomes a supplier debt | Tested (`Flow/EarlyPayoutTests.cs`) |
| (l) a service household that keeps its code back; (m) visit windows filled in join order | Tested (`Flow/ServiceTests.cs`) |
| (d) a supplier lifting its limit by buying from itself; (f) a new account inheriting a claim record; (g) one household or one group's ratings suspending a supplier | **Not built**: these are the fair records above |

**Walked in the running app (5.2)**, with screenshots before and after, on a copy of the demo:

| Who | Before | The cheating try | After |
|---|---|---|---|
| Eka, captain | "4 of 4, 316.68 of 300.00" toward free Plus | Two "not received" card disputes from flats 5 and 7, decided for the households | "You are not your building's captain now"; Household says when she can start again (90 days after the last claim) |
| Dato, payer | Claim record 0 | Two disputes on his card decided for Tamar | "2 claims in 90 days … your automatic yeses stop"; Tamar's limit falls back to 150.00 |
| Corner Cafe, business | Not in the rice auction | Joins the live auction with 40 kg and no automatic yes | The group stays at 14 kg; the supplier reads "+ 40 kg maybe from businesses, not counted for the price" |

Still proven by tests only, because the demo plan hands on every drop: a captain role that ends after 2 drops without any neighbour's code. The other rules the demo cannot reach by hand: [README.md](README.md#where-version-5-stands).

## 6. Questions only the owner can answer

| Question | Why it matters |
|---|---|
| Does a real provider support 3-D Secure with liability shift for foreign cards? | Without it, a stolen foreign card becomes a loss for someone |
| Does it give a card fingerprint per payment? | The "records follow the card" rule needs it |
| Does a bank accept the captain code and hand-on as proof of delivery? | If not, Ertad carries those disputes |
| Must foreign payers be checked for identity or sanctions? | Unverified |
| The wording of "No direct deals" | Needs a lawyer |

The full list is in [2-business.md](2-business.md#open-questions).

Back to the start: [README.md](README.md).
