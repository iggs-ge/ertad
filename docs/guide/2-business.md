# 2. The business

Second of five guide documents. Start with [README.md](README.md) for the map, the state of version 5 and the words, and read [1-product.md](1-product.md) first if you do not know what Ertad does. How the software is built is in [3-system-design.md](3-system-design.md) and [4-technical-flows.md](4-technical-flows.md); how cheating is stopped is in [5-trust-and-safety.md](5-trust-and-safety.md).

All numbers here are the default settings of version 5. The admin can change each of them in Settings. All companies and prices are made up. Money is in lari (GEL, ₾). The exact rules are in [../PRODUCT.md](../PRODUCT.md) section 5; where this guide and PRODUCT.md differ, PRODUCT.md is right. Everything described here runs in the app with the built-in test provider.

## The business model in one paragraph

Ertad is a marketplace in the middle. Households bring demand: many small wishes added up into one large order. Suppliers bring supply: they compete for that order in a live reverse auction. Ertad owns no goods, no shop, no store room and no vans. It earns a **commission** on each order, taken out of the supplier's payout. It also earns two optional monthly fees, the supplier plan **Pro** and the household membership **Plus**, a small **extra-win fee** from busy suppliers on the free plan, and a fee for **early payout**. Households always see one all-inclusive price and never see what Ertad earns. Version 5 widens who buys (families abroad, small businesses, whole buildings) and what is bought (services, seasonal goods), and for the first time counts what a payment provider would charge Ertad.

## Where the money comes from

| Source | Who pays | How much (default) | When | State |
|---|---|---|---|---|
| **Commission** | The supplier, out of its payout | A rate per category, of what the household kept (paid minus refunds); **at least 0.15 per order** | At each payout | Running |
| **Extra-win fee** | A supplier on the Free plan | 3.00 for each counted win after the 5th in a month | Off the payout of that win's orders | Running |
| **Pro plan** | A supplier that chooses Pro | 49.00 per 30 days | At the start of each period | Running |
| **Plus membership** | A household that chooses Plus | 2.00 per 30 days | At the start of each period | Running |
| **Business Plus** | A business household that chooses Plus | 10.00 per 30 days | At the start of each period | Running |
| **Early-payout fee** | A supplier that switches early payout on | 1.5 % of the order payout (Pro 1.0 %) | Out of the rest paid after the report time | Running |

Commission, plans and Plus can each be switched off in Settings. With plans off, every supplier gets Pro's limits at the Free price.

Two costs come off this:

- The **Plus return**. A household with Plus gets 1.5 % of what it kept on each order back to its card at payout, paid out of the commission of that same order.
- The **provider fees** (new in version 5). A real payment provider charges per operation and per take. Nobody knows the real numbers yet, so the test provider has guessed settings, marked "a guess, not a provider's price": **2.0 % of each take, plus 1.0 % for a foreign card, and 0.05 per operation** (hold, take, refund, payout, Plus return, charge). Ertad pays them; nothing changes for members or suppliers.

So Ertad's revenue after fees is:

**commission + extra-win fees + early-payout fees + Pro fees + Plus fees − Plus returns − provider fees − commission given back after card disputes**

The admin's Overview shows this revenue, also after the guessed provider fees: in total, per order, per category and per source, marked "guessed fees".

### Commission rates

| Category | Kind | Rate | With Pro (1 point lower) | New-supplier limit |
|---|---|---|---|---|
| Fresh fruit and vegetables | Goods | 5 % | 4 % | 300.00 |
| Food basics | Goods | **4.5 %** (was 4 %) | 3.5 % | 300.00 |
| Dairy and breakfast | Goods | 5 % | 4 % | 300.00 |
| Cleaning | Goods | 6 % | 5 % | 300.00 |
| Baby | Goods | 6 % | 5 % | 300.00 |
| Pets | Goods | 6 % | 5 % | 300.00 |
| Home and electronics | Goods, long lead | **4.5 %** (was 3 %) | 3.5 % | 3,000.00 |
| Home services (new) | Service | 8 % | 7 % | 1,500.00 |
| Fuel and water (new) | Goods | 4.5 % | 3.5 % | 3,000.00 |
| Feasts and school (new) | Goods | 5 % | 4 % | 1,000.00 |

Categories are rows of data now, so the admin can add one without a change of code. The three new categories, the two raised rates and the minimum commission are running.

**Why two rates rose.** Plus is paid out of the commission, and the provider takes its fee from the same money. So every category must leave room for both: **rate − Pro reduction − Plus return ≥ take fee**, that is at least 1 + 1.5 + 2.0 = 4.5 %. Food basics at 4 % and Home and electronics at 3 % were below it: on a Pro order with Plus, Home and electronics left Ertad 0.5 % against a 2 % fee. Settings now refuse any change that breaks this rule (running).

**Why a minimum commission.** One operation costs about 0.05, and an order needs at least three (hold, take, its share of the payout). 0.15 covers them. It binds only on small orders: at 5 %, an order under 3.00, for example 2 kg of onions for 2.24 (5 % = 0.11, so 0.15). The bid form says it: "5 %, at least 0.15 per household order".

The category rate is fixed on a group when its auction opens. The Pro reduction is the one of the supplier's plan when it first bids in that auction. A supplier sees its rates on its profile and on every bid form before it bids. Rates are never shown on public pages or to members: a member could work out Ertad's earnings from them, and the owner ruled that out.

## Where the money is, step by step

Order money does not sit on Ertad's own account: true with the test provider; with a real provider only if it supports split settlement (not yet confirmed). It moves like this:

| Moment | What happens to the money | Where it is |
|---|---|---|
| The household says yes (or buys automatically) | **Hold**: the amount is blocked on the card. Nothing moves yet | On the household's card (or a payer's card), blocked |
| The household says no before the pay deadline, or the group stops | **Release**: the block is let go | Back free on the card |
| Pay deadline, 24 h after the auction ends | **Take**: the amount is taken into the winning supplier's **held account** at the provider | Supplier's held account, which the supplier cannot spend yet |
| A problem is refunded before payout | **Refund** from the held account | Back on the card that paid |
| 20:00 of the handover day, early payout on | **Early payout**: 80 % of the order's payout to the supplier | The rest and the commission stay held |
| First 20:00 after the 48-hour report time | **Payout**: one transfer per supplier per day. The provider splits it: the supplier's share to the supplier, the commission (minus any Plus return) to Ertad, the Plus return to the household's card | Supplier, Ertad, household |

So of the order money Ertad receives only its commission. The exceptions are card disputes after payout, refunds Ertad pays when a captain is not at home twice or a bank decides a captain-drop dispute for the neighbour, and the part of a refund after an early payout that the order no longer holds (Ertad fronts it and the supplier owes it back). All of these come from Ertad's own balance. Ertad's own fees (Plus, Pro, supplier debts) are normal card charges to Ertad's account, so Ertad still needs its own merchant account at the provider.

## A worked example in numbers

This is the potatoes example of [../PRODUCT.md](../PRODUCT.md) section 6. Kartli Fields (Free plan) wins the Green Hill potatoes auction at **1.31 per kg**. The commission for fresh produce is 5 %. Nino's household has Plus and orders 10 kg.

**The whole group:** 12 households pay for 102 kg. **133.62** is taken into Kartli Fields' held account at the test provider. Ertad's account gets nothing at this point.

**Nino's order:**

| Step | Calculation | Amount |
|---|---|---|
| Held at yes, taken at the pay deadline | 10 kg × 1.31 | 13.10 |
| Refund: 2 kg were rotten, Kartli accepts | 2 kg × 1.31 | − 2.62 |
| **Kept** | 13.10 − 2.62 | **10.48** |
| Commission | 10.48 × 5 % = 0.524, rounded half up; above the 0.15 minimum | 0.52 |
| **Payout to Kartli Fields** | 10.48 − 0.52 | **9.96** |
| Plus return to Nino | 10.48 × 1.5 % = 0.157, rounded down | 0.15 |
| **Ertad keeps** | 0.52 − 0.15 | **0.37** |
| Nino's saving against the shop price of 1.80 | (1.80 − 1.31) × 8 kg | 3.92 |

Check: 2.62 + 9.96 + 0.37 + 0.15 = 13.10. Every tetri of Nino's payment has a place.

**After the guessed provider fees** (the admin sees both on Overview):

| | Nino's order | The whole group (12 orders) |
|---|---|---|
| Commission | 0.52 | about 6.55 |
| − Plus returns | − 0.15 | − 0.15 |
| − Take fee, 2 % of what was taken | − 0.26 | − 2.67 |
| − Operations at 0.05 | − 0.20 (hold, take, refund, Plus return) | − 1.35 (about 27) |
| **Ertad keeps** | **− 0.09** | **about 2.38**, 1.8 % of what was kept |

One small order with a refund and Plus loses a few tetri; the group as a whole earns, but thinly, and only on guessed fees. The real fee table decides whether rates must rise. That is why version 5 counts fees at all.

Every order is calculated on its own. The group's commission is the sum of its 12 order commissions, each rounded alone. Had this been Kartli Fields' 6th counted win of the month on Free, 3.00 would have come off the payout of this supplier order. Nino pays the same either way.

### The money flow

```mermaid
flowchart LR
    N["Nino's card"] -->|"1. Hold 13.10 at yes<br/>2. Take 13.10 at the pay deadline"| H["Kartli Fields' held account<br/>at the payment provider"]
    H -->|"3. Refund 2.62"| N
    H -->|"4. Payout 9.96<br/>(Mon 28 Dec, 20:00)"| K["Kartli Fields"]
    H -->|"4. Commission 0.52 − Plus return 0.15 = 0.37"| E["Ertad"]
    H -->|"4. Plus return 0.15"| N
    E -.->|"provider fees (guessed)"| PF["Payment provider"]
```

```mermaid
sequenceDiagram
    participant H as Nino (household)
    participant P as Payment provider (held account)
    participant S as Kartli Fields
    participant E as Ertad
    H->>P: Says yes: 13.10 held on the card
    Note over P: Pay deadline, 24 h after the auction ends
    P->>P: Take 13.10 into Kartli's held account
    S->>H: Delivers, Nino gives her code
    P->>H: Refund 2.62 (problem accepted)
    Note over P: 48 h report time ends, then the next 20:00
    P->>S: Payout 9.96 (one line of Kartli's daily payout)
    P->>E: Commission 0.52 minus Plus return = 0.37
    P->>H: Plus return 0.15
```

### When the household's bank takes the money back

A household can also ask its own bank to take a payment back (a **card dispute**, or chargeback). Ertad sends the order's full delivery record to the provider by itself. What happens next depends on timing:

| When | Who carries it |
|---|---|
| Before payout | The amount comes out of the order's held money, like a refund |
| After payout (or after an early payout) | The provider takes it from Ertad's balance. The supplier owes its share and repays it from its next payouts. Ertad gives back its commission on that amount. A Plus return already paid stays with the household (Ertad bears it) |

Example: the bank takes back Nino's 13.10 after payout. The disputed amount is what she kept, 10.48. Kartli Fields owes 9.96, Ertad gives back 0.52, Nino keeps her 0.15. A supplier debt not repaid within 30 days stops its new bids until it pays. With the minimum commission, the supplier's share is counted so that it never owes more than it was paid: a fully disputed 2.24 order splits into 0.15 for Ertad and 2.09 for the supplier.

## The money of the new features

### Payer abroad

| | |
|---|---|
| What Ertad earns | The normal commission. No new fee |
| What it costs | A foreign card costs about 1 % more to take (guess). So a payer's order gets **no Plus return**: with one, a Pro supplier's order would leave Ertad below zero. Since version 5.2 the household's Plus page counts only its own-card orders, and Plus is not offered when the payer paid every order of the last 30 days: the household would pay 2.00 for returns it can never get |
| Numbers | A foreign order on Free: 5 % commission − 3 % fees (take 2 + foreign 1) = **2 %** left. On Pro: 4 % − 3 % = **1 %**. With a Plus return of 1.5 % it would be −0.5 % |
| Demo | Tamar's 5 kg of potatoes at 1.31 = 6.55, held and taken on Dato's card. Commission 5 % = 0.33, no Plus return. Guessed fees: take 3 % ≈ 0.20, hold and take 0.10. About 0.03 is left for Ertad before its share of the payout operation |
| Risk carried | Stolen foreign cards are the classic fraud. The payer's card goes through 3-D Secure (test), which moves fraud losses to the card's bank; a new payer may have at most 150.00 taken per 30 days. See [5-trust-and-safety.md](5-trust-and-safety.md#payer-abroad) |

### Services

| | |
|---|---|
| What Ertad earns | 8 % on Home services: visits cost more per order and have no packing to cover, so a higher rate still leaves suppliers a fair share |
| Example | In the demo, the boiler service of 14 Vine Street: reference price 75.00, ceiling 71.25 (5 % below it), Warm Home Service's price list bids 58.00. Each visit: commission 8 % × 58.00 = 4.64 |
| Money a bid can earn | Only the visits its windows have room for. With 8 households and windows for 7 visits, the bid form counts 7 × 58.00 = 406.00, not 464.00. A household that finds every window full is not asked to pay; its wish waits for the next group |
| Limit | New service suppliers may have up to 1,500.00 open per category, so a boiler group of 20 flats (about 1,200.00) can be a first win. At 300.00 no service company could ever start |
| No early payout | Work cannot be taken back like goods, so the reserve must stay until the report time ends |

### Seasonal staples

| | |
|---|---|
| What Ertad earns | The normal commission: Fuel and water 4.5 %, Feasts and school 5 % |
| Example | In the demo, the firewood group: 7 households, 14 m³, shop price 180.00, ceiling 171.00; Forest Edge Wood's price list bids 171.00, so 2,394.00. That needs a new-supplier limit of 3,000.00, hence the category's limit |
| Why closing stays D − 6 | Closing earlier would hold households' money for weeks, past what a card hold can last |

### Small businesses

| | |
|---|---|
| What Ertad earns | The normal commission on larger orders, and **Business Plus** at 10.00 per 30 days |
| Why a separate Plus fee | At the household fee of 2.00 the cap is 10.00; a cafe ordering 2,000.00 a month would hit it at 667.00 |
| Numbers | Cafe with 2,000.00 a month: returns 1.5 % = 30.00, fee 10.00, so it gains 20.00. Ertad: 10.00 + commission about 100.00 − fees about 40.00 − returns 30.00 = **40.00**, against 60.00 without Plus, and 0 if the cafe buys elsewhere. Business Plus pays off for the business from about 667.00 of orders a month |
| Risk carried | A large amount that is never paid would make suppliers bid a large-quantity price for a small delivery. So a business amount counts only when it is "sure", and binds once it counted |

### Building captains

| | |
|---|---|
| What Ertad gives | **Free Plus** for the captain, by rule: at most 2.00 + the 10.00 return cap per period, typically 2.00 + 1.5 % of about 150.00 = **4.25** |
| What Ertad gets | 300.00 or more of neighbours' orders through the captain (the rule's minimum) at about 2 % after fees: about **6.00** |
| What suppliers get | One stop instead of five. Over time that lowers bids (the group still has one price) |
| What suppliers give up | A later payout: it runs from each neighbour's hand-on, up to 48 h after the captain code, so up to about 2 days later than a door drop (early payout still counts from the captain code) |
| What Ertad carries | When a captain is not at home twice, the neighbours are refunded in full **from Ertad's commissions** and the supplier, who came twice, is still paid. If the captain then shows within 48 hours that it was at home, that part of the supplier's payout goes to Ertad instead. When a captain keeps goods, the in-app claim is not refunded and counts on the captain's record; Ertad pays only if a neighbour's bank decides a card dispute for the neighbour. The supplier never pays. Hence the strict rules for free Plus and the role ending by itself |

### Share cards, weekly prices and receipts

No money of their own. Share cards bring households at no cost. Weekly prices show the saving with Ertad's own numbers. Receipts remove a daily job of the owner: about 50 products (48 goods) need a fresh shop price every 45 days; households' confirmed receipt lines can now set them.

### Demand forecast

No money of its own; it is a reason to pay for Pro. Pro sees 4 weeks ahead as a range, Free only next week's high number ("up to 9 kg for deliveries from Mon 14 Dec") with "Pro shows 4 weeks with a range".

### Early payout

The fee is for paying before the report time ends. Say Kartli Fields had early payout on for Nino's potatoes (13.10, commission 5 %):

| Nino's order, early payout on, no problem | Amount |
|---|---|
| Payout (13.10 − 0.66 commission) | 12.44 |
| 80 % at 20:00 of the handover day, Sat 26 Dec | **9.95** |
| Fee 1.5 % × 12.44 | 0.19 |
| Rest at the payout after the report time, Mon 28 Dec | **2.30** |

On Pro (commission 4 %, payout 12.58) the fee is 0.13.

**Why 80 % and not all:** the rest and the commission (13.10 − 9.95 = 3.15) stay held, so a refund in the next 48 hours still has money to come from. Two cases from [../PRODUCT.md](../PRODUCT.md) section 6 (P-22 decides who fronts a refund):

| After the early payout | What happens |
|---|---|
| Nino gets 2 kg refunded (2.62) | 2.62 comes out of the 3.15 still held. At the report time the payout is 9.96, less the fee 1.5 % × 9.96 = 0.15, so 9.81 is due. 9.95 was paid, so **0.14** comes off Kartli's next payout ("Early payout settled, Potatoes: −0.14") |
| All 10 kg are refunded (13.10) | Nino gets 13.10 back at once: 3.15 from her order and 9.95 **fronted from Ertad's own balance**. Kartli then owes 9.95 off its next payouts. A debt not covered in 30 days stops its new bids |

So that the supplier can always pay it back, an order is paid early only while the supplier's other held money (delivered orders not paid early and not paid out yet) is at least all its early-paid amounts still in their report time. Money says why when an order waits.

In the demo, White Cow Dairy (Pro, fee 1.0 %) has early payout on, and one of its milk orders shows an "Early payout settled" line after a 1 l refund.

**What a real provider must support** (from [../DECISIONS.md](../DECISIONS.md) "Version 5, backend" and "Version 5.1, early payout, backend"): (1) a **partial release** of a held split to the supplier before the hold period ends, and a second release of the rest later; (2) a **refund after a partial release**, with the part the held account no longer has paid from Ertad's balance, and a day's payout whose Ertad line is below zero; (3) a fee per release, or none, as the 20:00 batch is one payout per supplier; (4) **delivery proof** it accepts in a "not received" dispute (code confirmation, captain code and hand-on); (5) payout to the supplier's account under its **legal ID**. Without (1) early payout stays off for real money.

## The owner's question: can we only block the money?

The owner asked: *"Can we just block the amount, so we never get their money on our account?"* The short answer:

1. **Blocking is already what happens up to the order.** At yes the amount is only blocked on the card. It is taken at the pay deadline.
2. **A block alone does not keep money off Ertad's account.** When a block is taken, the money goes to the shop that took it (the "merchant of record"). By default that would be Ertad.
3. **What keeps it off is split settlement at the provider.** The money is taken straight into the supplier's held account (or the supplier is the merchant and Ertad's fee is taken off). That is how Ertad works with the test provider. A real Georgian provider must confirm it can do this.
4. **Ertad still needs its own merchant account.** Plus, Pro and supplier debts are paid to it, and card disputes after payout are taken from it.

Blocking **until the supplier's first delivery mark** is possible in principle, but is not built. The marks are: the code at the door, "Handed over without code", the first "Nobody at home", or "Ready for pickup". So for pickup and for "Nobody at home" the money is taken before the goods change hands.

```mermaid
flowchart TB
    subgraph Today["Today (built)"]
        A1[Yes: block on card] --> A2[Pay deadline: take into<br/>supplier's held account]
        A2 --> A3[Delivery] --> A4[Payout after report time]
    end
    subgraph Option["Option: block until the first delivery mark (not built)"]
        B1[Yes: block on card] --> B2[Order placed on blocks only]
        B2 --> B3[First delivery mark:<br/>take into supplier's held account<br/>weekly categories only]
        B3 --> B4[Payout after report time]
    end
```

| For the option | Against the option |
|---|---|
| When another supplier takes over an order, no money has to move between held accounts | It changes the owner's own line "taken only when the order is placed" |
| A short handover becomes a smaller take instead of a take plus a refund: fewer operations and fees | A card block lasts only some days, often about 7 (unverified for Georgia). The block would run from the auction end E (D − 6, 20:00, up to +60 min) to the latest mark at D + 1, 12:00: about 6 days 16 hours (15 hours if anti-sniping moved the end) for weekly goods. Home and electronics need about 14 days and do not fit. Card schemes also know marked pre-authorisations of up to about 30 days, often only for some kinds of business (unverified) |
| | A take can fail after the goods were handed over: goods delivered, not paid. That needs a new path |
| | The supplier's minimum and quantity are planned on blocks, which can still fall away |
| | At each handover the supplier waits for the provider to confirm the take before giving the goods: two steps at the door or pickup point |

What decides it is questions to a real provider, which only the owner may ask (list under [Open questions](#open-questions)). One more question is legal: does a held split keep Ertad outside payment-service licensing by the National Bank of Georgia? This is unverified.

## One area for one month

An illustration with made-up inputs, only to show how the parts add up: fresh produce in Green Hill, default settings, guessed provider fees.

Inputs: 36 groups a month, each with 12 households and 130.00 kept (the potatoes group took 133.62). Three suppliers win them: Kartli Fields (Free) 12, Valley Harvest (Free) 10, Mountain Root (Pro) 14. 20 households have Plus, each keeping about 60.00 a month in about 5 orders. No refunds, no foreign cards.

| Step | Calculation | Amount |
|---|---|---|
| Orders | 36 groups × 12 households | 432 |
| Kept | 36 × 130.00 | 4,680.00 |
| Commission, Free winners | 22 groups × 130.00 × 5 % | 143.00 |
| Commission, Pro winner | 14 groups × 130.00 × 4 % | 72.80 |
| Extra-win fees | Kartli 7 × 3.00 + Valley 5 × 3.00 | 36.00 |
| Pro fee | 1 × 49.00 | 49.00 |
| Plus fees | 20 × 2.00 | 40.00 |
| Plus returns | 20 × 60.00 × 1.5 % | − 18.00 |
| **Net before provider fees** | | **322.80** |
| Take fees | 2 % × (4,680.00 + 89.00 of charges) | − 95.38 |
| Operations | (432 holds + 432 takes + 36 payouts + 100 Plus returns + 21 charges) × 0.05 | − 51.05 |
| **Net after provider fees** | | **about 176.37** |

That is about 0.41 per order, or 3.8 % of the money kept. But at about 60.00 a month these Plus households are below Plus's pay-off line (about 134, [below](#plus-for-households)): each gets 0.90 back for 2.00 and is told so every period. Without them the area makes about 161.17: **about 0.37 per order, or 3.4 %**. The provider's take fee is by far the largest cost, which is why the real fee table is the first [open question](#open-questions).

## What it takes to be worth running

**A guess, like the provider fees.** None of these costs has been asked for or researched; they only show how to count.

| Monthly fixed cost (made up) | Amount |
|---|---|
| Hosting, backups, email | 150.00 |
| Merchant account at the provider | 100.00 |
| Accounting and legal | 500.00 |
| **Without pay for the owner** | **750.00** |
| Owner's time, if paid | 2,000.00 |
| **With pay for the owner** | **2,750.00** |

At about 0.37 per order (the area above, without the Plus fees it tells households to stop), 750.00 needs about 2,030 orders a month, about **5 areas** like Green Hill; 2,750.00 needs about 7,400 orders, about **17 areas**. Every real input (fee table, rates, group sizes) moves these numbers.

**Starting a new area** (a plan, not tested): (1) one supplier per main category with a price list for the area's staples, so every group gets a bid from the first day; (2) the first households through a few building captains and share cards posted in the area's own Viber and Facebook groups; (3) open the area's first delivery day only when the staples' groups can reach the minimum group value.

## Plans for suppliers

| | **Free** | **Pro** |
|---|---|---|
| Fee | 0.00 | 49.00 per 30 days |
| Wins | No limit. 5 counted wins a month without a fee, then 3.00 per further counted win | No limit, no extra-win fee |
| What counts as a win | A won auction that became its order, was not passed on, and was worth at least 50.00 (price × quantity at the end). Small groups stay free | |
| Areas | At most 2 a month | No limit |
| Commission | The category rate | 1 point lower |
| Forecast ("Demand ahead") | Next week's high number | 4 weeks as a range |
| Early-payout fee | 1.5 % | 1.0 % |

Free never refuses a bid for the number of wins. It only charges for volume. When a win could become the 6th counted one, the bid form says so before the supplier bids. Members see nothing of this.

**When does Pro pay off?** Take a Free farm with wins of about 130.00. At 12 counted wins a month it pays 7 × 3.00 = 21.00 in fees. On Pro it would pay 49.00 and save 1 point on 12 × 130.00 = 15.60, so 33.40 net. Free is still cheaper. Pro pays off from about 15 counted wins a month. The supplier's Money page shows the comparison for its own last 30 days.

## Plus for households

| | Home | Business |
|---|---|---|
| Fee | 2.00 per 30 days | 10.00 per 30 days |
| What it gives | 1.5 % of what the household kept on each order back to its card, at payout | The same |
| Cap | Returns of one period are at most 5 fees: 10.00 | 50.00 |
| Pays off from | 2.00 ÷ 1.5 % = 133.33, shown as "about 134 ₾ of orders per 30 days" | about 667 ₾ |
| Not for | Orders paid by a payer abroad. Not offered when the payer paid every order of the last 30 days | |
| Join and stop | One tap each. Stopping runs to the end of the paid period | |

Members read it as "1.5 % of what you pay for orders back to your card, up to 10.00 per 30 days", never as a share of the commission.

**Why Ertad never loses on one Plus order's commission:** Plus can only be on while commission is on, and every category rate minus the Pro reduction minus the Plus return must be at least the provider's take fee. So the return is never more than the commission of the same order. (A card dispute after payout is the one case where Ertad pays a return it no longer earns; small orders with refunds can still lose a few tetri to operation fees, as Nino's does.)

**Why the cap:** without it, one television returned 18.79 for one 2.00 fee, and Plus can be joined and stopped in one tap.

**Honest by design:** when a period returned less than its fee, the household is told once: "Your Plus period 21 Nov to 20 Dec returned 1.10 for a fee of 2.00. Stop Plus?" No pressure either way.

## Why households come and stay

| Reason | How the product delivers it |
|---|---|
| **A lower price** | The ceiling is never above the shop price less 5 %. Where a recent shop price exists, any winning price saves at least 5 %. The weekly prices page shows it with Ertad's own numbers |
| **One clear price** | The price shown is all the household pays. No fee line, door and pickup cost the same |
| **Little effort** | A list in plain words, in English or Georgian. Subscriptions repeat by themselves. "Buy automatically" means no answer is needed each week. One Due on Home |
| **Safe payment** | Money is only blocked at yes and taken when the order is placed. Until delivery it waits at the payment provider, not with Ertad (with the test provider; a real provider must split, not yet confirmed) |
| **Money back by rules** | Most problems are refunded by themselves. A disputed one is decided by a written rule within 3 days, not by a person who may never answer |
| **Honest numbers** | Every saving compares with a stored shop price with its source and date. No shop price, no claim |
| **No pressure** | No countdowns, no invented demand. Joining binds nobody. Leaving is as easy as joining |
| **Reasons to stay** | Subscriptions, the Savings page, Plus returns, "Add to my calendar" for deadlines that cost money; seasonal goods and services |
| **Reasons to invite** | A share page with a picture to post in Viber or Facebook groups. A small group says "about 16 kg more. Share it?" |
| **Family abroad** | A payer abroad pays from its own card and sees what was delivered and saved |

## Why suppliers come and stay

| Reason | How the product delivers it |
|---|---|
| **Visible demand** | The public Sell page shows open groups per area and category, and groups that stopped because nobody bid. Pro sees 4 weeks ahead |
| **Fast start** | Sign-up in minutes, bidding at once, also in auctions that are already live |
| **Large, sure orders** | Many households in one order, and groups of one area and day as **one trip**. Orders are paid before delivery. A minimum to deliver protects the supplier. A building captain is one stop for a whole building |
| **Little work** | A **price list** bids by itself down to the supplier's own secret limit. Won orders are accepted by themselves. One code per household per delivery. A printable delivery list. One Due on Auctions |
| **No chasing money** | One payout a day at 20:00 for every order whose report time has ended ([when exactly](1-product.md#6-payout)). Early payout for a fee |
| **A fair contest** | The lowest bid wins. Nobody sees who bid. Rules and the commission rate are shown before bidding |
| **Fair disputes** | A household that claims often gets less; a supplier that loses disputes to many households loses its next ones. Neither side can game it alone |
| **A record that sells** | Public profile with on-time %, orders and ratings, built only from real orders |

## Competition

This has not been researched with market data. In plain terms, a household in Georgia can buy the same things from:

| Alternative | Ertad's answer |
|---|---|
| Neighbourhood shops and supermarkets | A lower price for the same product, delivered or at a nearby point. But not today: delivery is days later |
| Open markets | Less effort, a fixed price, no carrying. The market may still be cheaper on a good day |
| Online grocery delivery | Cheaper by grouping, but slower and less choice |
| Neighbours buying together in a chat | Ertad does the adding up, the asking, the payment and the refunds; the share card brings the chat to Ertad |
| Money sent home by transfer | A payer pays for the groceries directly and sees what arrived |
| Calling a boiler or cleaning company alone | One visit date for the whole building, a lower price by grouping, money back by rules |

For suppliers, the alternative is their own sales and their usual buyers. Ertad must bring volume they would not get otherwise.

## Risks

| Risk | What we see | What protects against it now |
|---|---|---|
| **No provider can split** | The whole "not on Ertad's account" promise rests on a split at the provider. Unverified for Georgia | The test provider shows that the bookkeeping adds up; it proves nothing about a real provider. Texts say "at the payment provider, not with Ertad" and claim no more |
| **Licensing** | Holding other people's money may need a payment licence | A held split is meant to avoid it. Unverified; needs a legal check |
| **Payment fees eat the commission** | On guessed fees, the potatoes group keeps 1.8 % and the month example about 3.4 % (3.8 % with Plus fees households are told to stop) | Minimum commission, rates of at least 4.5 %, no Plus return on foreign cards, one payout per supplier per day. The real fee table decides |
| **Too few households or suppliers** | Groups stop when nobody bids or too few join | Minimum group value counted with the trip, price lists, buy automatically, the demand board on Sell, share cards. How a new area starts: [What it takes to be worth running](#what-it-takes-to-be-worth-running) |
| **Throwaway supplier accounts** | A fake account could win at a silly price and not deliver | Bid floor, confirmation far below the lowest price, a value limit for new suppliers per category, suspension after 2 misses. [5-trust-and-safety.md](5-trust-and-safety.md) |
| **Stolen foreign cards** | Payers abroad are the classic fraud pattern | 3-D Secure (test), a limit for new payers, the payer's own claim record |
| **Captains who keep goods** | No in-app refund; Ertad pays only a card dispute a bank decides for the neighbour, and a captain not at home twice, from its commissions | Strict free-Plus rule, the role ends by itself after 2 claims |
| **Suppliers agree on prices** | Few suppliers per area and category | The ceiling below the shop price caps the harm. Detection is left for later |
| **Bad delivery or quality** | The lowest bid wins; quality is not weighed | Refund rules, public ratings, automatic suspension |
| **Suppliers sell outside Ertad** | Once a supplier knows a household's address, it could sell directly | Address and phone only from the day before until the report time ends. A "No direct deals" term (wording needs a lawyer) |
| **Households do not answer in time** | Members get no email or SMS; silence means no | Buy automatically on every row, one Due on Home, a reminder 4 hours before, "Add to my calendar" |
| **Work for the owner creeps back** | Every case the rules cannot decide lands on the admin | Automatic refunds, retries, claim-record decisions, suspensions, recovery codes, seasons that open by themselves, receipts as a source of shop prices |
| **Shop prices go stale** | A shop price counts for 45 days; the admin types them in | A recent winning price plus 5 % stands in for the ceiling, but then no saving is claimed. Households' receipts |
| **Proven only in a demo** | Every version 5 feature runs, is tested and was walked in the demo ([README.md](README.md#where-version-5-stands)). But nothing has met a real household, supplier or provider | A test runs the story from the first day to four weeks later. The real tests are a provider's answers and a first area ([Open questions](#open-questions)) |
| **Fair records not built** | Large suppliers are still suspended at 2 missed orders, one household's ratings count like many, and a household with a bad claim record could start again with a new account | Designed (see [5-trust-and-safety.md](5-trust-and-safety.md#fair-records-for-suppliers)); until built, the admin can lift a suspension early and decides cases |

## The owner's decisions

The owner fixed these lines in [../BRIEF.md](../BRIEF.md). Everything else must stay inside them:

1. Ertad is only the service in the middle. It never buys, stores, delivers or handles cash.
2. Online payment: held at yes, taken when the order is placed, paid out after delivery, minus Ertad's share.
3. Members see one all-inclusive price, and nothing is charged that they did not see before paying.
4. A live reverse auction. The lowest bid wins.
5. Suppliers sign up themselves, bid at once and deliver themselves.
6. No daily work at Ertad: only marketing and rare exceptions.
7. Revenue from commission per category, supplier plans and a household membership; each can be switched off.
8. Version 5: the twelve features of [1-product.md](1-product.md#the-new-features-of-version-5); no data, photo or audio leaves the PC; no outside service is called from the app.

Team decisions inside these lines, which the owner may take back: the money is taken into the supplier's held account so only the commission of the order money reaches Ertad (if a real provider can split); Free charges a fee per extra win instead of locking the supplier out; two category rates rose to 4.5 % and a minimum commission of 0.15 per order was added, because of provider fees.

## The decisions log in short

[../DECISIONS.md](../DECISIONS.md) records each decision and its reason, newest first. The main ones:

| Decision | Why |
|---|---|
| **v5:** provider fees modelled (guesses); rate floor rate − Pro − Plus ≥ take fee; Food basics and Home and electronics 4.5 %; minimum commission 0.15 | Ertad's net per order was unknown and below zero on low-rate categories |
| **v5:** each household counts with at most the median amount in the ceiling | One large buyer (a business, or a supplier's fake households) could set the ceiling alone |
| **v5:** payers get their own claim record and no Plus return; 3-D Secure; a limit while new | Foreign cards are the classic fraud pattern; fees leave no room for Plus |
| **v5:** a captain's failure is never charged to the supplier; free Plus only by a strict rule | One door must lower costs without putting a neighbour's loss on an honest supplier |
| **v5:** receipts typed beside the photo, not read by the app; spoken wishes not built | No data or audio may leave the PC, and no local reader or speech model with checked Georgian exists |
| **v5:** the demo hands over by plan for every drop but the presenter's | 11 of 12 potato orders were refunded as not delivered and the story's supplier was suspended |
| **v5.1:** a refund after an early payout is paid at once, the part the order no longer holds from Ertad's own balance; the supplier owes it back | The household must never wait for the supplier's other money |
| **v5.1:** a business amount that was not bought by its own fault counts as "maybe" for 90 days; suppliers see it apart | Suppliers must bid on amounts that will really be paid |
| **v5.1:** a captain not at home twice: neighbours refunded in full from Ertad's commissions, the supplier paid; a false "Nobody at home" costs the supplier | An honest supplier who came twice must not pay for the captain; a dishonest one must not gain |
| **v5.1:** the forecast is worked out when it is read, from subscriptions and the last 4 rounds; below 3 households no number | It never goes stale and never shows one household's habits |
| **v5.1:** receipts are typed, never uploaded; their median counts only within 25 % of the admin's price | No photo leaves the PC, and a few households cannot move a ceiling |
| **v5.1:** the demo story's numbers are the ones the seed gives by the rules, checked by a test | The written story and the screens disagreed in places |
| **v5.2:** a captain who stops keeps her page while drops are on their way; after a new start, the old drops count on the new role; one card dispute per captain order | She could not read the captain code the supplier asked for; stopping and starting could wipe a record; Ertad once paid one order twice |
| **v5.2:** Plus counts only the household's own card and is not offered when a payer paid everything | A household was invited to pay for returns it could never get |
| **v5.2:** a payer can see and make a recovery code | A payer abroad gets no email; without the code a forgotten password locked it out |
| **v5.2:** a service row whose windows are all full ends as No at once; a bid's money counts only the visits it can book | A Pay button could only fail, and a bid promised money it could not earn |
| **v5.2:** one savings total on Home and Savings, after Plus fees; the public on-time % counts missed orders too | Two different "in total" numbers broke trust; a supplier with visits not done showed 100 % on time |
| **v5.2:** the demo makes its ids in a fixed order | Two resets of the same demo gave different early payouts |
| Money is taken into the supplier's held account; one payout per supplier per day; card disputes have a path | The owner does not want households' money on Ertad's account. Fewer provider operations |
| Members never see the commission or its rate. Plus became 1.5 % back for 2.00 | Members could work out the rate. The old Plus always lost money for one side |
| The ceiling is at least 5 % below the shop price | With one bidder, the bid was the shop price and nobody saved anything |
| Free: a 3.00 fee per counted win after 5, instead of a lockout | In a new area with one supplier, every group stopped from week 2 |
| Price lists (standing bids down to a secret limit) | Suppliers had to open the app for every auction; auctions got too few bids |
| Bid floor, confirmation, a limit for new suppliers | One 0.01 bid won and spoiled the ceiling for 90 days |
| Disputed problems decided by the claim record after 3 days | With no admin, every dispute ended as a full refund, and honest suppliers paid twice |
| One delivery code per drop | A household had four codes for one supplier and one window |
| Automatic accept; "I cannot deliver" passes the order to the next bid | Forgetting to tap Accept lost orders |
| Refunds and payouts retry by themselves and say "refunded" only when it really happened | Saying "done" before it was done is a false statement about money |
| Plus is capped at 5 fees per period | One large order returned many fees |

## Open questions

**Waiting for the owner** (from [../DECISIONS.md](../DECISIONS.md) "Needs the owner" and [../HANDOFF.md](../HANDOFF.md)):
1. **A real payment provider.** Split at the take and held until payout; partial takes; moving held money between suppliers; three-way payouts; card disputes. Its **real fee table** (percent and per operation, domestic and foreign cards, who pays them with a split); **3-D Secure** with liability shift; a **card fingerprint** per payment; **early and partial release**, refunds after release and a payout whose Ertad line is below zero; whether a bank accepts a **captain code and hand-on** as proof of delivery; the **legal ID** of a payout account. Only the owner may ask a provider.
2. **Block until the supplier's first delivery mark?** See [the owner's question](#the-owners-question-can-we-only-block-the-money).
3. **Legal checks:** payment-service licensing; VAT or waybill rules for suppliers selling to businesses; identity or sanctions checks for payers abroad; the wording of "No direct deals".
4. **Hosting** for share previews (a public address), and any outside service for speech or receipt reading: both would send data off the PC.
5. **What "version 4" means.** It is not in the code or the documents; the team reads it as version 3's cycles 4 and 5.
6. Older points: push notifications, shop prices from the neighbouring price project, quality weighting of the winner, email to members.

**Left for later** (from [../DECISIONS.md](../DECISIONS.md)): internet and mobile plans as services; a "send home" Plus for payers; a bid's "most I can deliver" for goods and a bond for new suppliers; a monthly CSV for suppliers; replies to ratings; collusion detection and an automatic ceiling margin; a waiting list for new areas; photos with problems.

Next: [3-system-design.md](3-system-design.md), how the software is built.
