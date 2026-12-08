# Ertad: the guide

Start here if Ertad is new to you. Read the five guide documents in order. Each one takes 10 to 20 minutes. Go to the reference documents only when you need the exact rule.

## Where version 5 stands (8 Dec 2026)

Version 5 is **half built**: the rules are written and the web has screens for all 12 of the owner's new features, but the server runs only some of them, so a normal build hides the others. The guide marks each feature **Running** (in the app), **Designed** (rules, tables and screens made, server part not built) or **Not built (decided)**.

- **Running:** share cards (6), weekly prices (7), the new look (12).
- **Also running, not one of the twelve:** the demo fix (all 12 potato orders are handed over, so none is refunded and Kartli Fields gets no missed mark).
- **Designed:** payer abroad (1), services (2), seasons (3), businesses (4), captains (5), forecast (8), early payout (9), receipt photo as typing from the photo (10).
- **Not built (decided):** spoken wishes (11), because speech cannot be recognised without sending audio off the PC.

Details and next steps: [../HANDOFF.md](../HANDOFF.md).

## Read in this order

| # | Document | Read it to learn |
|---|---|---|
| 1 | [1-product.md](1-product.md) | What Ertad is, for whom, how each role uses it, and each new feature of version 5. With screenshots |
| 2 | [2-business.md](2-business.md) | How Ertad makes money, the numbers of one order, plans, Plus, provider fees, and the money of each new feature |
| 3 | [3-system-design.md](3-system-design.md) | How the software is built: parts, data model, state machines, worker, security, payments, build and test |
| 4 | [4-technical-flows.md](4-technical-flows.md) | Step by step, what happens inside for sign-up, auction, pay, delivery, refund, payout, subscriptions, suspension |
| 5 | [5-trust-and-safety.md](5-trust-and-safety.md) | How Ertad stops cheating by households, suppliers, payers, businesses and captains, and how it keeps people's data private |
| 6 | [../../README.md](../../README.md) and [../PRODUCT.md](../PRODUCT.md) section 13 | How to run the app; the demo story to click through in a few minutes |

## Reference: the exact rules

The guide explains; these files decide. When they disagree with the guide, they win.

| Document | What it is for |
|---|---|
| [../BRIEF.md](../BRIEF.md) | The owner's fixed decisions. Everything else follows it |
| [../DECISIONS.md](../DECISIONS.md) | Every later decision, with its reason, newest first |
| [../PRODUCT.md](../PRODUCT.md) | All product rules, screens and numbered criteria (like M-3.2) that can be checked in the app |
| [../TECHNICAL.md](../TECHNICAL.md) | The technical contract: tables, state changes, every API endpoint |
| [../../DESIGN.md](../../DESIGN.md) | Look and feel: colours, type, the parts of the interface |
| [../HANDOFF.md](../HANDOFF.md) | Where the work stands now, what was checked, what is not proven, next steps |
| [../BRIEF_V1.md](../BRIEF_V1.md) | Version 1, for history only |

## Words

The same word means the same thing in the app, the code and every document. From [../PRODUCT.md](../PRODUCT.md) section 1.

| Word | Meaning |
|---|---|
| **Household** | One home: an area, a size, and one or more members. Address and phone are needed only for door delivery. The household is the one that buys. Its kind is **Home** or **Business** (version 5, designed). |
| **Business** | A household that is a cafe, a small restaurant or an office: company name, 9-digit company code, larger and repeating orders. |
| **Member** | A person with a sign-in. Belongs to exactly one household. |
| **Payer** | A person with an own sign-in and own card, often abroad, who pays for one household in Georgia that accepted the link. Not a member of it. |
| **Area** | A neighbourhood with one fixed weekday of delivery. The demo has Green Hill and River Side. |
| **Building** | Street and number inside an area, made from the household's address fields. **Flat label**: the flat number, the only thing a captain sees of a neighbour. |
| **Captain** | A household that is its building's one handover point. **Captain drop**: all orders of one supplier, day and window for the captain's building; it has one **captain code**. **Hand-on**: the captain gives a neighbour its order with the neighbour's code; it counts only for the captain's free Plus. |
| **Product** | One entry of the catalogue, with its unit (kg, l, pack, piece, visit), smallest amount, most per household, "what we accept" and one category. |
| **Category** | A group of products, like "Fresh fruit and vegetables". Each category has its own commission rate and its kind: **Goods** or **Service**. Categories are data: the admin can add one. |
| **Service** | A product of a Service category (boiler service, window cleaning, pest control). Its group is per building or street, and the bid names **service windows** (a day and at most 4 hours) instead of a delivery way. |
| **Seasonal event** | A yearly window (firewood and gas, bottled water, back to school, Easter and New Year feasts, grape harvest) in which wishes for its products are open. |
| **Wish** | A household wants an amount of one product, one time. A wish is in at most one group. |
| **Subscription** | A repeating list (every week, 2 weeks or 4 weeks). It makes one wish per product for each delivery day. |
| **Basket** | A ready list, like "Family basics", to start a subscription with. |
| **Group** | All wishes for one product, in one area (for a service: one building or street), for one delivery day. Being in a group binds nobody. |
| **Auction** | The live reverse auction of one group: suppliers bid prices down, the lowest wins. It opens and ends by itself. |
| **Bid** | One supplier's offer in one auction: price per unit, optional quantity steps, delivery way and delivery day. One per supplier and auction. It can only be lowered. |
| **Price** | What a household pays per unit, everything included, with two decimals. |
| **Quantity step** | "From this quantity, this lower price." It counts for the whole quantity. |
| **Ceiling** | The highest price a bid may have in an auction. It comes from the shop price and the households' own highest prices. |
| **Winning price** | The price of the winning bid at the end of the auction. It never changes afterwards. |
| **Highest price** | The most a household will pay per unit for a wish. |
| **Buy automatically** | A yes given in advance: if the winning price is at or below the highest price, the money is held without asking. |
| **Order** | One household's purchase in one group: amount, winning price, delivery way, payment and delivery code. |
| **Supplier order** | All orders of one group for the winning supplier. |
| **Delivery way** | **Door**: to the household's address, in a time window. **Pickup**: at the supplier's own pickup point named in its bid. Version 5 adds **Collect from my captain** (designed). |
| **Drop** | All orders of one household with one supplier on one delivery day, with the same way and the same door window or pickup point. One card and one code per drop. |
| **Delivery code** | 6 digits of one drop. The household gives it to the supplier at handover; it confirms the orders the supplier ticks. Orders left unticked get a new code. |
| **Confirmed by code** | The household's own delivery code typed by the supplier at the handover. Every trust rule of version 5 counts only this. |
| **Hold** | Money blocked on the card when the household says yes. Nothing is taken yet. |
| **Take** | Held money is taken at the pay deadline, when the order is placed, into the supplier's held account at the provider (a split). So it does not reach Ertad's own account: true with the test provider; with a real provider only if it supports split settlement (not yet confirmed). |
| **Held account** | The supplier's account at the payment provider. Taken money waits there until payout; refunds come out of it. |
| **Release** | A hold is let go, for example when the household says no in time. |
| **Refund** | Taken money goes back to the card. |
| **Payout** | The supplier is paid for an order from its held account, after delivery and the time to report problems; only then does Ertad get the commission. |
| **Early payout** | 80 % of an order's payout paid at 20:00 of the handover day, for a fee; the rest after the report time (designed). |
| **Charge** | A monthly fee is taken: the Pro plan or Plus. |
| **Card dispute** | The household's bank takes a payment back (a chargeback). The provider reports it. |
| **Test provider** | The built-in payment provider of the demo and tests. No real money, no card numbers. Marked "Test payment". |
| **Provider fee** | What a payment provider would charge Ertad per operation and per take. Members and suppliers never see it. Today these are guessed settings of the test provider. |
| **Commission** | Ertad's share of an order. It comes out of the supplier's payout; households never see it. At least 0.15 per order. |
| **Plan** | A supplier's plan: **Free** (a few wins a month without a fee) or **Pro** (monthly fee, more areas, lower commission). |
| **Plus** | The optional monthly membership of a household. Part of what it pays comes back to its card. |
| **Price list** | A supplier's standing bids: per product and area a secret **limit** (the lowest price it will bid), way and day. It bids by itself. |
| **Shop price** | The stored price to compare with, with its source and date. Savings are counted against it. For a service it is a **reference price**. |
| **Shop-price report** | One line of a shop receipt that a household typed and confirmed: product, area, unit price, date. |
| **Privacy minimum** | A public page shows a count, quantity or price only when at least 3 different households are behind it. Below that it says "a few neighbours". |
| **Problem** | A household's report about an order after delivery: missing, damaged, wrong, bad quality or not received. |
| **Claim record** | A household's disputed problems that ended with a refund, and card disputes decided for it, in the last 90 days. It decides a disputed problem the admin leaves open. |
| **Case** | A problem or situation only the admin can decide. The admin's only to-do list. |
| **Rating** | 1 to 5 stars and a text a household gives a supplier once per order, after delivery. Shown on the supplier's public profile without the household's name. |

Letters used in the technical documents:

| Letter | Meaning |
|---|---|
| **D** | The group's delivery day |
| **C** | The group's closing, normally D − 6 at 20:00 |
| **E** | The real end of the auction (C, moved by late bids, at most +60 min) |
| **P** | The winning price |
| **Q1** | The group's quantity at E |
| **Q2** | The quantity taken at the pay deadline (households that said no or did not answer drop out) |
| **S** | The day the demo was seeded, at 10:00. Demo dates are written as S + 12 and so on |
