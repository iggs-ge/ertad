# 4. Technical flows

What happens inside Ertad, step by step, for the main journeys. Each flow has a short text and a sequence diagram. The parts named here (Writer, flows, worker, test provider, held accounts) are explained in [3-system-design.md](3-system-design.md). The product side of the same journeys is in [1-product.md](1-product.md), the money side in [2-business.md](2-business.md), the rules against cheating in [5-trust-and-safety.md](5-trust-and-safety.md). [README.md](README.md) has the words.

Numbers come from the worked example of `docs/PRODUCT.md` chapter 6: potatoes in Green Hill, delivery Saturday 26 Dec, closing C = Sunday 20 Dec 20:00. All names and prices are made up. The demo tells the same story, dated from the day the demo was seeded.

All sections are **running**: they describe the code as it is on 11 Dec 2026 (version 5.2). Sections 1 to 10 are the core journeys, version 5 included where it touched them (the median cap of the ceiling, the minimum commission, the new categories' limits). Section 11 shows the flows of the new version 5 features, from `docs/TECHNICAL.md` chapter 8 (sections 8.9 to 8.15).

Three things are true for every flow below:

- **Every change runs in the Writer.** It takes one database lock, reads the time after the lock, runs one flow method and commits. So nothing happens at the same moment as something else.
- **Every change carries an `Idempotency-Key`.** The web makes one key per action of a person. If the same request comes twice, the stored answer is sent again and nothing is done twice.
- **Every payment has its own key** (table in [3-system-design.md](3-system-design.md) section 8). A step that runs again finds its payment row and does not call the provider a second time.

Paths below begin with `/api`. Web pages are shown as `page /path`.

## 1. Sign-up

### A household

A person signs up with name, email, password and the household (area, number of people, baby, pets). Address and phone come later; they are needed only for door delivery. The password is hashed **before** the lock, because hashing is slow on purpose. Account and household are saved in one run. The answer carries a **recovery code**: with it the person can set a new password without the admin. The web keeps it in memory and shows it once, after the household's first join or first saved list, not at sign-up (PRODUCT M-1); a supplier sees its code at the end of sign-up (S-1.1).

```mermaid
sequenceDiagram
    actor P as Person
    participant Web
    participant API as AccountEndpoints
    participant Wr as Writer
    participant HF as HouseholdFlow
    participant AF as AccountFlow
    participant DB as Database
    P->>Web: fills in the sign-up form
    Web->>API: POST /account/sign-up (Idempotency-Key)
    API->>API: check input, hash the password
    API->>Wr: RunAsync
    Wr->>DB: lock, read the time
    Wr->>HF: new user (role Member), create the household
    Wr->>AF: NewRecoveryCode (only its SHA-256 hash is stored)
    Wr->>DB: commit
    API-->>Web: cookie "ertad", session and the recovery code
    Web-->>P: Home (the code stays in memory)
    Note over Web,P: after the first join or saved list:<br/>"Your recovery code" shows the code once
```

Others join a household by an invitation link (`POST /account/join`); they get their own recovery code too. A forgotten password: `page /recover` with email, recovery code and a new password (`POST /account/recover`), or a password link made by another member of the same household.

### A supplier

A supplier signs up by itself on `page /sell/sign-up`: company name, 9-digit company code, contact, categories, areas, door delivery and pickup points (open days ticked, hours from–to), and accepts the terms. It starts on the Free plan, with automatic accept on unless it turned it off. It can bid once it has connected a **payout account** through the payment provider. That account is also its **held account**: the money of its orders waits there until payout. Ertad stores only a reference, never a bank number.

```mermaid
sequenceDiagram
    actor S as Supplier
    participant Web
    participant API
    participant Wr as Writer
    participant SF as SupplierFlow
    participant CF as CheckoutFlow
    participant TP as Test provider
    S->>Web: sign-up form
    Web->>API: POST /account/supplier-sign-up
    API->>Wr: RunAsync
    Wr->>SF: SignUp (plan Free, pickup points with open days)
    SF-->>S: notification "auctionsForYou" if live auctions fit its profile
    API-->>Web: cookie, session and the recovery code (shown once)
    S->>Web: Connect payout account
    Web->>API: POST /supplier/payout-account
    API-->>Web: hosted path /test-pay/{checkoutId}
    S->>Web: "Approve (test)"
    Web->>API: POST /test-provider/checkouts/{id}/approve
    API->>Wr: RunAsync
    Wr->>CF: Approved (purpose PayoutAccount)
    CF->>TP: AddMethod (PayoutAccount), returns a tpm_ reference
    opt it had an account before
        CF->>TP: MoveAccount: the held money moves to the new account
    end
    CF->>SF: ConnectPayout, then failed payouts are tried again at once
    API-->>Web: back to the supplier's page
```

## 2. A wish finding a group

A household says what it wants: an amount, an optional highest price and "buy automatically". `Placement` finds the group: the same product and area, and a delivery day that still takes wishes. If there is none, it makes one. Being in a group binds nobody.

Rules of the search (`docs/PRODUCT.md` 7.9):

- A one-time wish goes to the **earliest** group that still takes wishes (Open or Auction) and is not after its "needed by" date.
- If there is no such group, a new group is made on the first delivery day whose closing is at least 2 days away (14 days for a long-lead category, today Home and electronics; "long lead" is a column of the category row).
- If even that is too late for "needed by", the wish waits and says which day is the first possible.
- A subscription wish goes to the group of exactly its day.
- There is at most one taking group per product, area and day (a unique index makes sure).

```mermaid
sequenceDiagram
    actor M as Member
    participant API as MemberEndpoints
    participant Wr as Writer
    participant WF as WishFlow
    participant Pl as Placement
    participant DB as Database
    M->>API: POST /member/wishes (potatoes, 10 kg, up to 1.60, buy automatically)
    API->>Wr: RunAsync
    Wr->>WF: Add
    WF->>Pl: Place(wish)
    Pl->>DB: open or live groups of this product and area
    alt a group fits
        Pl->>DB: wish InGroup in that group
    else no group yet
        Pl->>DB: new group (Open), opens_at = C - 48 h, closes_at = C
        Pl->>DB: wish InGroup
    else too late for "needed by"
        Pl-->>WF: wish stays Waiting
    end
    API-->>M: the wish with its status sentence
    Note over Pl: The worker (step 11) tries again for Waiting wishes on every run
```

A member can also join a shared group directly (`POST /member/groups/{code}/join`). A join, change or leave during the auction changes the quantity, so the price lists are settled again in the same run (section 3).

## 3. The live auction with anti-sniping

At **C − 48 h** (Fri 18 Dec, 20:00) the worker opens the auction, if the group has a wish, a ceiling, at least one supplier that may bid, and enough value (alone or with the other groups of its trip). The **ceiling** is fixed now (P-3, `Money.Ceiling`): the lower of the shop price less 5 % and the middle of the households' highest prices, where each household counts with at most the median amount of the households that gave one (version 5: a cafe's 100 kg counts like 10 kg, so size cannot buy the ceiling). Here it is **1.60**. The group also copies the rules of this moment (commission rate, minimum commission 0.15, Plus return, bid floor) into `groups.rules`.

Suppliers bid a price per unit, with optional quantity steps and a minimum to deliver. Rules a bid must pass (`Auction.WhyRefused`, after the lock):

| Rule | Example |
|---|---|
| Not above the ceiling | at most 1.60 |
| Not below the **bid floor**, half the ceiling (also every step price) | at least 0.80 |
| At least one step (1 %) below the lowest price | lowest 1.45: 1.43 or less |
| Far below the lowest price (20 % or more): asks once to confirm | "You bid 1.04, 28 % below the lowest price 1.45. You cannot take this back." |
| New supplier: its open bids and orders in a category stay under the category's limit | 300.00 (Home and electronics, Fuel and water 3,000.00; Home services 1,500.00; Feasts and school 1,000.00) |

Before a bid is sent, the bid form asks the server for a **preview** (`POST /supplier/auctions/{groupId}/preview`) and shows the totals. The preview counts the commission per household order, as the payout will (`Money.OrdersAt`), so the 0.15 minimum is in it. A bid binds and cannot be taken back.

**Price lists.** A supplier can keep standing bids: product, areas and its own lowest price ("my limit", never shown to anyone). After the auction opens and after every bid, join or change, `PriceListFlow.Settle` lets each row bid or lower to one step under the lowest price, never under its limit. With no bid yet, a row opens at the ceiling, or at the last winning price of the product in the area within 90 days if that is lower; so a lone row wins at that price, not at its limit. It runs in the same writer run, so a row's answer is ordered like a hand bid.

**Anti-sniping:** a bid in the last 5 minutes moves the end to the bid's minute + 5 minutes, but never past C + 60 minutes. Joining closes at the same moment. The web asks the server again every 3 seconds while the auction is live.

```mermaid
sequenceDiagram
    participant T as Worker
    actor K as Kartli Fields
    actor R as Mountain Root
    participant API as SupplierEndpoints
    participant BF as BidFlow
    participant PL as PriceListFlow
    participant G as Group
    T->>G: OpenAuction at Fri 18 Dec 20:00 (ceiling 1.60, ends_at = C = Sun 20:00)
    T->>PL: Settle (price-list rows of this product may bid)
    T-->>K: notification "auctionsOpened"
    T-->>R: notification "auctionsOpened"
    R->>API: POST /supplier/auctions/{groupId}/preview, then /bid 1.45
    API->>BF: Place (after the lock)
    BF->>BF: may bid? not above the ceiling, not below the floor, OK
    BF->>G: lowest 1.45
    BF->>PL: Settle
    K->>API: bid 1.40
    BF->>BF: step 1 % of 1.45 = 0.02, needed 1.43 or less, OK
    BF-->>R: "outbid" (at most once an hour per auction)
    R->>API: Sun 19:00 lowers to 1.33
    K->>API: Sun 19:57 lowers to 1.31
    BF->>G: bid in the last 5 min, ends_at = 20:02
    Note over G: A bid at 19:59 would move it to 20:04, never past 21:00
    T->>G: EndAuction at 20:02
    G->>G: quantity at the end Q1 = 120 kg, winner Kartli Fields, P = 1.31
    T-->>K: "auctionWon"
    T-->>R: "auctionLost"
```

When two bids arrive together, the lock puts them in a row. The second is checked against the new lowest price and may get "Your price must be 1.31 or lower". A bid that arrives after `ends_at` gets "The auction has ended". Equal prices: the bid placed first leads (lower `seq`). On the Free plan, a win from the 6th counted win of a month costs a fee of 3.00 out of that order's payout; it never refuses a bid.

## 4. Pay and hold

At the end of the auction (in the same worker run) each wish is handled:

- **Automatic yes**: buy automatically, P at or below the highest price, a saved test card, the winner's day not after "needed by", and a way that fits. The money is **held** on the saved card at once. Held means blocked on the card, not taken.
- **Asked**: everyone else, with the reason ("0.12 above your highest price", "No saved test card" ...). They have 24 hours.

Each order has its own hold, amount and key.

```mermaid
sequenceDiagram
    participant T as Worker
    participant WF as WishFlow
    participant OF as OrderFlow
    participant Pay as Payments
    participant TP as Test provider
    actor N as Nino
    actor K as Keti
    T->>WF: AtEnd for each wish
    WF->>OF: Hold (Nino, 10 kg x 1.31 = 13.10, saved card)
    OF->>Pay: Run hold:{orderId}:1
    Pay->>TP: Hold(key, tpm_..., 13.10)
    TP-->>Pay: ok, tpo_...
    OF-->>N: "yesForYou": 13.10 held, can still say no until Mon 21 Dec 20:02
    WF-->>K: Asked, "payNeeded"
    K->>K: page /pay shows lines, total 13.10 and the pay terms
    K->>Pay: POST /member/pay (price seen 1.31)
    Note over Pay: Price changed? 409 "changed". Else a checkout is made
    Pay-->>K: /test-pay/{checkoutId}
    K->>TP: "Approve (test)", optionally "Save this test card"
    TP->>WF: CheckoutFlow.Approved, then WishFlow.Pay per line
    WF->>OF: Hold hold:{orderId}:1
    OF-->>K: back to /pay, "Held on your test card"
```

Until the deadline a household can say **No** (the hold is released) or **lower** the amount (the difference is released). A hold whose answer failed is first checked with the provider (`Find`); if it really failed, the wish becomes Asked with "The hold on your card failed".

## 5. Take

At the answer deadline (E + 24 h, Mon 21 Dec 20:02) the worker ends the answers. It first adds up the **held** amounts. Only if that is above 0 and at least the winner's minimum does it take any money. So a group below the minimum is stopped with nothing taken.

Each take goes **into the winning supplier's held account** at the provider (split settlement), not to Ertad: true with the test provider; with a real provider only if it supports split settlement (not yet confirmed). In the example 133.62 is taken into Kartli Fields' held account. The group had 120 kg at the auction end (Q1) but only 102 kg is taken (Q2): one household said no (8 kg) and one did not answer (10 kg).

```mermaid
sequenceDiagram
    participant T as Worker
    participant GF as GroupFlow
    participant OF as OrderFlow
    participant Pay as Payments
    participant TP as Test provider
    participant SOF as SupplierOrderFlow
    actor K as Kartli Fields
    actor N as Nino
    T->>GF: EndAnswers at Mon 21 Dec 20:02
    GF->>GF: unanswered Asked wishes become No
    GF->>GF: held quantity 102 kg, minimum none, OK
    loop each held order
        GF->>OF: Take
        OF->>Pay: take:{orderId}
        Pay->>TP: Take(key, hold, amount, Kartli's held account)
        alt ok
            OF->>OF: Ordered, held_by Kartli, Plus noted, address copied for door
        else failed (checked with Find first)
            OF->>OF: Released, the wish is handled as a No
        end
    end
    GF->>GF: quantity taken Q2 = 102 kg, group Ordered
    GF->>SOF: Place (12 orders, 133.62 taken)
    alt automatic accept on (the default)
        SOF->>SOF: Accept at once, orders join their drops, codes made
        SOF-->>K: "acceptedAutomatically"
        SOF-->>N: "ordered" with day, window and the drop's code
    else off
        SOF-->>K: "orderToAccept", 12 h to accept
        GF-->>N: "paid", waiting for the supplier
    end
```

If the winner declines, misses its 12 hours, presses "I cannot deliver" later, or is suspended, the order is **passed on**: the next lost bids are offered the same orders at the same price P, 6 hours each, at most 2 offers in all. When another supplier accepts, each order's money **moves** to that supplier's held account (`move:{orderId}:{n}`), and its payout waits until the move has succeeded. If nobody takes it, every order is refunded in full from the held account and the group stops.

## 6. Delivery code

All orders of one household with one supplier, on one day, by one way and in one window (or at one pickup point) form a **drop**. A drop has one random 6-digit code. The household shows it (or its QR code) at handover. The supplier types it, or scans the QR, which opens `page /supplier/handover?code=...`. The page lists the drop's orders with nothing ticked; the supplier ticks what it hands over and can enter a smaller amount.

```mermaid
sequenceDiagram
    actor N as Nino
    actor K as Kartli Fields
    participant API as SupplierEndpoints
    participant OF as OrderFlow
    participant DB as Database
    N->>K: shows code 482 913
    K->>API: GET /supplier/codes/482913
    API-->>K: the drop and its orders (only if they are Kartli's)
    K->>API: POST /supplier/drops/{dropId}/handover (code, ticked orders with amounts)
    API->>OF: Handover
    alt code wrong
        OF->>DB: drops.wrong_codes + 1 (committed)
        API-->>K: 409 wrongCode, from 5 wrong codes tooManyTries
    else code already used
        API-->>K: 409 "This code was used at 18:10. Ask the household for its new code."
    else code right
        OF->>OF: ticked orders Confirmed, late if after the delivery day
        OF->>OF: report_until = now + 48 h
        opt delivered less than ordered
            OF->>OF: Refund shortHandover for the missing amount
        end
        opt orders not ticked
            OF->>DB: they move to a new drop with a new code
        end
        OF-->>N: "codeUsed": what the code confirmed, and the new code if any
        API-->>K: done
    end
```

A code confirms in one handover only, so a forgotten item cannot be confirmed later with the same code. Other ways to finish a delivery, all from the start of the delivery day:

| Supplier action | Result |
|---|---|
| "Handed over without code" | Handed over. The household confirms ("Yes, I got it"), or it is confirmed by itself after 48 h. The household can say "I did not get it". |
| "Nobody at home" (door) | Second try the next day. A second mark makes it Not collected. No second try by the end of that day: Not delivered. |
| "Ready for pickup" | The household collects with the code until the end of D + 2 days, moved on to the next day the point is open. A reminder at 10:00 of the last day. Otherwise Not collected. |
| Nothing by the next day 12:00 | Not delivered: refunded in full, counts as missed for the supplier. |

The supplier sees a door household's address and phone only from 10:00 the day before delivery until the report time ends.

## 7. Problem and refund

Within 48 h of Confirmed (or Not collected) the household can report a problem: missing, damaged, wrong, bad quality, or the all-or-nothing kinds "I did not get it", "I was at home", "The goods were not there". The supplier has 24 h to accept, offer a part (only for missing, damaged, wrong and bad quality), or dispute.

A disputed problem is **not** decided by a person by default. The admin may decide within 3 days. Without that, the **claim record** decides at the end of the 3 days: refunded disputes of this household in the last 90 days, 0 or 1 → the claimed amount, 2 → half, 3 or more → refused. A supplier that lost disputes to 3 or more different households in 90 days has its disputes refunded in full.

```mermaid
sequenceDiagram
    actor N as Nino
    actor K as Kartli Fields
    actor A as Admin
    participant T as Worker
    participant PF as ProblemFlow
    participant OF as OrderFlow
    participant Pay as Payments
    N->>PF: POST /member/orders/{id}/problem (2 kg rotten)
    PF-->>K: "problemReported", answer by +24 h
    alt supplier accepts
        K->>PF: POST /supplier/problems/{id}/answer (accept)
        PF->>OF: Refund 2 x 1.31 = 2.62
    else no answer in 24 h
        T->>PF: Accept (by time), same refund
    else supplier offers a part (1 kg)
        K->>PF: answer (part, 1 kg)
        PF-->>N: "partOffered"
        alt household accepts, or no answer in 24 h
            N->>PF: POST /member/problems/{id}/part (accept)
            PF->>OF: Refund 1 x 1.31 = 1.31
        else household declines
            N->>PF: part (decline), now Disputed, never below the part
        end
    else supplier disputes
        K->>PF: answer (dispute, reason)
        alt admin decides within 3 days (optional)
            A->>PF: POST /admin/cases/problems/{id}/decide (quantity or refuse)
        else no decision
            T->>PF: AutoDecide after 3 days by the claim record: all, half or nothing
        end
    end
    OF->>Pay: refund:{orderId}:Problem:{problemId}, out of the held account
    alt provider ok
        Pay-->>N: "2.62 refunded to your card"
    else failed
        Pay-->>N: "2.62 is on its way back", tried again after 15 min, 2 h, 24 h
    end
```

The refund counts for the order at once, even before the provider says yes. A refund never gives back more than the order still keeps. While a problem is open, the order is not paid out.

### Card dispute

After the report time the household's only route is its bank. When the provider reports a **card dispute** (in the test setup: the admin's "Simulate a card dispute (test)" on `page /admin/payments`), `DisputeFlow.Open` takes at most what the order kept, ends its open problems, and sends the order's delivery record to the provider as the supplier's answer (`answer:{disputeId}`). Before payout the money comes out of the order's held money; after payout it comes from Ertad's balance, and the supplier owes its share from its next payouts. A share not covered in 30 days stops new bids until the supplier pays it on its Money page. Decided for the supplier, the money comes back and the order is paid out at the next 20:00.

## 8. Payout and commission

Every day at **20:00** the worker makes **one payout per supplier** for all its orders that are due: the 48-hour report time has ended, no problem or card dispute is open, every refund and move of the order has succeeded. A problem that ends after a 20:00 is paid at the next 20:00. The numbers are stored on each order once, so the step can run again safely.

| Number | Formula | Nino's order |
|---|---|---|
| Kept | total − refunded − disputed | 13.10 − 2.62 = **10.48** |
| Commission | kept × rate, rounded half up; at least the group's minimum (0.15), never more than kept | 10.48 × 5 % = 0.524 → **0.52** |
| Payout | kept − commission | **9.96** |
| Plus return | kept × 1.5 %, rounded down (only if the order has Plus), within the period's cap (P-18) | 0.1572 → **0.15** |
| Ertad keeps | commission − Plus return | **0.37** |

What the supplier owes (an extra-win fee of the Free plan, a card-dispute share) is covered from the same payout first: card disputes, then fees, oldest first.

```mermaid
sequenceDiagram
    participant T as Worker
    participant PF as PayoutFlow
    participant Pay as Payments
    participant TP as Test provider
    actor K as Kartli Fields
    actor N as Nino
    Note over T: Report time of Nino's order ends Mon 28 Dec 18:10
    T->>PF: Make(Kartli) at Mon 28 Dec 20:00
    PF->>PF: due orders, each with commission, payout and Plus return stored
    PF->>PF: extra-win fees, then cover what Kartli owes
    PF->>PF: split: Supplier = payouts - covered, Ertad = commissions - Plus returns + covered, Returns
    PF->>Pay: payout:{supplierId}:2026-12-28
    Pay->>TP: Payout(key, Kartli's held account, split)
    alt ok
        PF->>PF: orders PaidOut (Not collected keeps its name), wishes Received
        PF-->>K: "supplierPaid": one line for the day and its orders
        PF-->>N: "Potatoes: 0.15 back to your card with Plus"
    else failed
        PF-->>K: "payoutFailed": connect your payout account again
        Note over PF: The orders stay in this payout. Retried by itself (step 7) or at once when the account is connected again
    end
```

The money of a payout always balances: the kept money of its orders = supplier share + Ertad's part + Plus returns. So a held account never pays out the money of other orders. Members never see the commission; suppliers see it on the bid form and on their Money page.

## 9. Subscriptions

A subscription is a list of products with a rhythm (every week, every 2 weeks, every 4 weeks). It makes one wish per product per delivery day, 7 days before the closing of that day (in a normal week Sunday 20:00, D − 13). These wishes go straight into the group of exactly that day and copy the item's highest price, "buy automatically" and where the limit came from.

```mermaid
sequenceDiagram
    actor N as Nino
    participant API as MemberEndpoints
    participant SF as SubscriptionFlow
    participant T as Worker
    participant Pl as Placement
    N->>API: POST /member/subscriptions (items, rhythm)
    API->>SF: Create, Active
    loop every worker run (step 10)
        T->>SF: MakeWishes
        SF->>SF: day fits the rhythm, not skipped, time to make wishes, not closed yet?
        SF->>Pl: OpenGroup(product, area, day)
        SF->>SF: one wish per product, highest price and automatic buy copied
    end
    T-->>N: "subscriptionSoon" 2 days before C
    N->>API: skip a day, pause, resume, cancel
    Note over SF: Skip, pause or cancel ends the wishes of that day that are not ordered yet, holds released. Only a skip can be undone, until E
```

A subscription wish that is not bought ends, and the subscription goes on: "Milk was not bought this week; your subscription goes on. Next: Sat 19 Dec." It does not move to another day. After paying an item by hand, the household can tap "Next time buy automatically up to 2.84 (this price)" (`POST /member/pay/{wishId}/next-time`), which changes the subscription item for later days.

## 10. Suspension

After each missed or late supplier order and after each rating, the record is checked over the last 90 days (`SupplierFlow.CheckRecord`; the fairer v5 counting by share and by household is designed and not built, [5-trust-and-safety.md](5-trust-and-safety.md#fair-records-for-suppliers)). One step before a limit the supplier gets a warning. At the limit it is suspended for 30 days. The admin can also suspend with a reason, and lift early.

```mermaid
sequenceDiagram
    participant X as Flow (missed, late or rating)
    participant SF as SupplierFlow
    participant BF as BidFlow
    participant SOF as SupplierOrderFlow
    actor B as Big Barn
    actor A as Admin
    participant T as Worker
    X->>SF: CheckRecord
    SF->>SF: 2 missed, 3 late of the last 10, or rating below 3.0?
    alt one below a limit
        SF-->>B: "recordWarning" (once per kind)
    else at a limit
        SF->>SF: Suspend for 30 days
        SF->>BF: live bids Removed, lowest price worked out again
        SF->>BF: takeover offers Declined, next bid offered
        SF->>SOF: orders waiting to accept passed on (not counted again)
        SF-->>B: "suspended" with the reason and the end date
    end
    Note over B: Accepted orders must still be delivered
    A->>SF: POST /admin/suppliers/{id}/lift (or /suspend with a reason)
    T->>SF: Lift at suspended_until (step 9)
    SF->>SF: Active, counting starts again
    SF-->>B: "lifted"
```

A supplier order counts as **missed** when it was passed on (not by suspension), an order was not delivered, a "did not get it", "was at home" or "goods were not there" problem was refunded (with exceptions for orders confirmed by code, `docs/PRODUCT.md` 7.8), or a card dispute decided for the household counts by R-9. It counts as **late** when an order was delivered after its delivery day and it is not missed.

## 11. Flows of version 5

These flows are written in `docs/TECHNICAL.md` chapter 8 (sections 8.9 to 8.15) and built in `PayerFlow`, `CaptainFlow`, `ServiceFlow`, `BusinessFlow`, `ReceiptFlow` and `PayoutFlow`, with their worker steps in `Worker/Ticker.cs`. They follow the same three rules as everything above: one writer at a time, one key per request, one key per payment. What each one guards against is in [5-trust-and-safety.md](5-trust-and-safety.md).

### Payer abroad: a hold on the payer's card

At the auction end, `WishFlow.AtEnd` asks `HoldSource(household)` whose card pays. With an active payer link it is the payer's saved card, if the order fits the payer's **room**: the lower of its monthly limit for this household minus what it used in the last 30 days, and, while the payer is new, 150.00 minus what it used over all its homes. The room is counted after the lock, so two automatic yeses in one run never pass the limit together.

```mermaid
sequenceDiagram
    participant T as Worker
    participant WF as WishFlow
    participant PF as PayerFlow
    participant OF as OrderFlow
    participant TP as Test provider
    actor Ta as Tamar (household)
    actor D as Dato (payer)
    T->>WF: AtEnd (Tamar's potatoes, 6.55)
    WF->>PF: HoldSource(Tamar's household)
    PF-->>WF: Dato's foreign test card, room 34.20
    alt fits the room and Dato's automatic yeses are not stopped
        WF->>OF: Hold on Dato's card (orders.payer_id = Dato)
        OF->>TP: Hold(hold:{orderId}:1, Dato's card, 6.55)
        OF-->>Ta: "Dato pays: 6.55 is held on his card, not taken. You pay nothing."
        OF-->>D: "Tamar: potatoes, 6.55 held" (no code, no address)
    else above the room
        WF-->>Ta: Asked. Tamar (own card) or Dato (his /pay) can pay
    end
    Note over Ta: At delivery Tamar gives her own code. Dato reads "Confirmed by code at 18:10"
```

Ending the link releases the holds of orders not yet placed and makes those rows Asked for the household; placed orders go on and their refunds go to the payer's card. A payer order gets no Plus return, so `HouseholdViews.Plus` counts only own-card orders and refuses a join (`notPossibleNow`) when the payer paid every order of the last 30 days. A payer cannot pay a row the household answered No (`PayerFlow.CheckPayable`), and a second checkout of a row already held holds nothing and says so (`checkout.held` false).

### Captain drop and hand-on

Neighbours who chose "Collect from my captain" have their orders in one **captain drop** at the captain's door, with one captain code. The supplier ticks per flat label; the captain code confirms the ticked orders (`confirmed_by` Captain), which closes the supplier's part. Each neighbour's order then waits for the hand-on.

```mermaid
sequenceDiagram
    actor S as Supplier
    actor C as Eka (captain)
    actor N as Neighbour, flat 7
    participant OF as OrderFlow
    participant CF as CaptainFlow
    participant T as Worker
    S->>OF: Handover with the captain code, ticks flats 5, 7, 9, 12
    OF->>OF: orders Confirmed (by Captain), hand_on_until = now + 48 h
    OF-->>N: "With your captain"
    N->>C: comes by, gives her own code
    C->>CF: HandOn(order, code)
    CF->>CF: code right and before hand_on_until? report_until = now + 48 h
    CF-->>N: "Handed on by your code at 19:02"
    T->>CF: HandOnByTime for orders nobody handed on
    CF-->>N: "Handed on without code. Not received? Tell us by ..."
    Note over CF: A later "I did not get it" is a captain claim: no refund from the supplier, counts on the captain. 2 claims from different neighbours in 90 days end the role
```

**Stopping and starting again.** `CaptainViews.Page` reads every captain row of the household, so a captain who stops keeps her page while any drop of hers is still on its way; with no drop left it answers `CaptainAnswer` with `page` null and a sentence, not a 404. After a new start, `CaptainFlow.CountsOn` puts each event of an older drop (claim, drop without codes, missed drop, hand-on) on the row active at its time, so it counts on exactly one role. A captain order takes one card dispute only (`DisputeFlow.Open`).

If the captain is not at home twice, `CaptainMiss` makes each neighbour's order Not collected (`captain_miss`) and refunds it in full **from Ertad's own balance** (`ertad_refunded`, `refund:{orderId}:CaptainMiss:0`), the supplier is paid as for Not collected with no missed mark, and it counts as one captain claim. The captain may answer "I was at home" within 48 hours; if that is refunded, the supplier's payout of those orders goes to Ertad and it gets a missed mark.

### Service visit

A service group is per building or street. At the auction end each automatic yes books the first window of the winning bid with room, in the order the households joined; when all windows are full, the wish becomes No and waits for the next group. `ServiceFlow.CloseFull` runs after the auction end and after every paid visit: once no window has room, every row still Asked becomes No with its wish kept ("This supplier can visit 5 homes. Your wish waits for the next group."), and `PayItem.canPay` is false, so nobody is asked to pay for a visit that cannot be booked.

```mermaid
sequenceDiagram
    actor S as Warm Home Service
    actor H as Household, flat 9
    participant OF as OrderFlow
    S->>OF: NameWorker (by 10:00 the day before): "Giorgi"
    OF-->>H: "Giorgi from Warm Home Service comes Sat 19 Dec, 10:00-14:00"
    S->>H: arrives in the window, asks for the code before starting
    alt household gives the code
        S->>OF: Handover with the code: "Arrived by your code"
        Note over H: "No one came" is no longer possible. Problems: "Not finished" or "Done badly"
    else no code
        S->>OF: Nobody at home (time recorded, only inside the window)
        Note over S: second visit the next day in the same hours
    end
```

### Early payout

In the 20:00 daily payout, `PayoutFlow` also pays early the orders confirmed by code that day, when the supplier has early payout on and qualifies, and when its other held money covers all its early-paid amounts still in their report time (the cover rule).

```mermaid
sequenceDiagram
    participant T as Worker
    participant PF as PayoutFlow
    participant TP as Test provider
    actor K as Kartli Fields
    Note over T: Sat 26 Dec 18:10, Nino's drop confirmed by code
    T->>PF: Make(Kartli) at Sat 26 Dec 20:00
    PF->>PF: early due? confirmed by code today, goods, qualified, cover rule
    PF->>TP: payout:{supplierId}:2026-12-26 with early 9.95 (80 % of 12.44)
    PF-->>K: "Paid early tonight: 9.95"
    Note over T: report time ends Mon 28 Dec 18:10
    T->>PF: Make(Kartli) at Mon 28 Dec 20:00
    PF->>PF: settle: payout 12.44, fee 1.5 % = 0.19, rest 2.30
    PF->>TP: payout:{supplierId}:2026-12-28 rest 2.30 to Kartli, commission 0.66 + fee 0.19 (less any Plus return) to Ertad
```

A refund larger than what the order still holds is paid in full at once: the part the held account no longer has comes from Ertad's own balance (`OrderFlow.FrontedByErtad`, payment key ending in `:ertad`). At the settlement the supplier owes it as an `EarlySettle` charge off its next payouts; a day's payout may then have an Ertad line below zero.

### Receipts, seasons and businesses, in short

- **Receipts.** "Check a receipt" sends only the typed lines as JSON: `POST /member/receipts/check` (read only: what the area paid last, and the saving), then `POST /member/receipts` (stores shop-price reports). No endpoint takes a file. `ShopPrices.Recent`, the one reader of a shop price, uses the receipts median when 3 or more trusted households reported and it stays within 25 % of the admin's latest price.
- **Seasons.** `Placement` of a wish for a seasonal product looks only at delivery days inside its event; before the event the wish waits ("Opens on 1 Sep. You are not bound."). When the event ends, worker step 11 ends waiting wishes with "The season is over. Keep your wish for next year?".
- **Businesses.** `BusinessFlow` decides per row whether a business amount counts in the quantity suppliers bid on (automatic yes, a saved card or a payer with room, a highest price at or above the ceiling or none, and no "maybe" time running). At the auction end a counted row that becomes Yes is **bound** (`bound`): it can no longer be lowered or turned to No. A counted row Asked at the end by its own cause (hold failed, payer limit, missing address or phone) is not bound, and the business's amounts count as "maybe" for 90 days.

Back to the start: [README.md](README.md). Next: [5-trust-and-safety.md](5-trust-and-safety.md).
