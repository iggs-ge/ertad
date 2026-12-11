# Ertad: the guide

Start here if Ertad is new to you. Read the five guide documents in order; they take about 45, 30, 30, 20 and 15 minutes. Go to the reference documents only when you need the exact rule.

## Read in this order

| # | Document | Read it to learn |
|---|---|---|
| 1 | [1-product.md](1-product.md) | What Ertad is, for whom, how each role uses it, and each new feature of version 5. With screenshots |
| 2 | [2-business.md](2-business.md) | How Ertad makes money, the numbers of one order, plans, Plus, provider fees, and the money of each new feature |
| 3 | [3-system-design.md](3-system-design.md) | How the software is built: parts, data model, state machines, worker, security, payments, build and test |
| 4 | [4-technical-flows.md](4-technical-flows.md) | Step by step, what happens inside for sign-up, auction, pay, delivery, refund, payout, subscriptions, suspension |
| 5 | [5-trust-and-safety.md](5-trust-and-safety.md) | How Ertad stops cheating by households, suppliers, payers, businesses and captains, and how it keeps people's data private |
| 6 | [../../README.md](../../README.md) and [../PRODUCT.md](../PRODUCT.md) section 13 | How to run the app; the demo story to click through in a few minutes |

**In a hurry (investor):** 1-product "What Ertad is" and "For whom", then 2-business "The business model in one paragraph", "A worked example in numbers" (with "After the guessed provider fees"), "One area for one month", "What it takes to be worth running" and "Risks".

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

Further down: the [words](#words) of Ertad, [where version 5 stands](#where-version-5-stands), and [the two stories](#two-stories-with-the-same-people) the documents tell.

## Words

The same word means the same thing in the app, the code and every document. From [../PRODUCT.md](../PRODUCT.md) section 1.

| Word | Meaning |
|---|---|
| **Household** | One home: an area, a size, and one or more members. Address and phone are needed only for door delivery. The household is the one that buys. Its kind is **Home** or **Business** (version 5). |
| **Business** | A household that is a cafe, a small restaurant or an office: company name, 9-digit company code, larger and repeating orders. Its amount is **sure** (counts for the price) or **maybe** (shown to suppliers apart). |
| **Member** | A person with a sign-in. Belongs to exactly one household. |
| **Payer** | A person with an own sign-in and own card, often abroad, who pays for one household in Georgia that accepted the link. Not a member of it. |
| **Area** | A neighbourhood with one fixed weekday of delivery. The demo has Green Hill and River Side; their weekday follows the seed day S (Green Hill delivers on S − 2, S + 5, S + 12: Sundays when seeded on a Tuesday). |
| **Building** | Street and number inside an area, made from the household's address fields. **Flat label**: the flat number, the only thing a captain sees of a neighbour. |
| **Captain** | A household that is its building's one handover point. **Captain drop**: all orders of one supplier, day and window for the captain's building; it has one **captain code**. **Hand-on**: the captain gives a neighbour its order with the neighbour's code; it counts only for the captain's free Plus. |
| **Product** | One entry of the catalogue, with its unit (kg, l, pack, piece, m³, visit), smallest amount, most per household, "what we accept" and one category. |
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
| **Delivery way** | **Door**: to the household's address, in a time window. **Pickup**: at the supplier's own pickup point named in its bid. Version 5 adds **Collect from my captain**, and **Visit** for a service. |
| **Drop** | All orders of one household with one supplier on one delivery day, with the same way and the same door window or pickup point. One card and one code per drop. |
| **Delivery code** | 6 digits of one drop. The household gives it to the supplier at handover; it confirms the orders the supplier ticks. Orders left unticked get a new code. |
| **Confirmed by code** | The household's own delivery code typed by the supplier at the handover. Every trust rule of version 5 counts only this. |
| **Hold** | Money blocked on the card when the household says yes. Nothing is taken yet. |
| **Take** | Held money is taken at the pay deadline, when the order is placed, into the supplier's held account at the provider (a split). So it does not reach Ertad's own account: true with the test provider; with a real provider only if it supports split settlement (not yet confirmed). |
| **Held account** | The supplier's account at the payment provider. Taken money waits there until payout; refunds come out of it. |
| **Release** | A hold is let go, for example when the household says no in time. |
| **Refund** | Taken money goes back to the card. |
| **Payout** | The supplier is paid for an order from its held account, after delivery and the time to report problems; only then does Ertad get the commission. |
| **Early payout** | 80 % of an order's payout paid at 20:00 of the handover day, for a fee; the rest after the report time. |
| **Charge** | A monthly fee is taken: the Pro plan or Plus. |
| **Card dispute** | The household's bank takes a payment back (a chargeback). The provider reports it. |
| **Test provider** | The built-in payment provider of the demo and tests. No real money, no card numbers. Marked "Test payment". |
| **Provider fee** | What a payment provider would charge Ertad per operation and per take. Members and suppliers never see it. Today these are guessed settings of the test provider. |
| **Commission** | Ertad's share of an order. It comes out of the supplier's payout; households never see it. At least 0.15 per order. |
| **Plan** | A supplier's plan: **Free** (a few wins a month without a fee) or **Pro** (monthly fee, more areas, lower commission). |
| **Plus** | The optional monthly membership of a household. Part of what it pays comes back to its card. |
| **Price list** | A supplier's standing bids: per product and area a secret **limit** (the lowest price it will bid), way and day. It bids by itself. |
| **Shop price** | The stored price to compare with, with its source and date: the admin's entry, or the median of households' receipts ("Households' receipts, 4 households"). Savings are counted against it. For a service it is a **reference price**. |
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

## Where version 5 stands

Updated 11 Dec 2026, at **version 5.2**.

Version 5 is **built**. 11 of the owner's 12 new features run in the app, on the server and in the web, with the demo people who show them. The twelfth, spoken wishes, is not built, by decision. The guide marks each feature **Running** or **Not built (decided)**, and names the few rules that are still only **Designed**.

| Version | Date | What it did |
|---|---|---|
| 5 | 8 Dec | The owner's 12 features designed; the money and cheating rules for them |
| 5.1 | 8 to 10 Dec | The 11 features built one by one, each tested by a tester, then switched on together in one build |
| 5.2 | 10 and 11 Dec | Closed what the 5.1 walk left open: the captain's page while drops are on their way, the payer's recovery code and Plus, full visit windows, and many smaller wording and layout points. No new feature |

| # | Feature | State |
|---|---|---|
| 1 | Payer abroad: "Send groceries home" | Running (demo: Dato pays for Tamar) |
| 2 | Group buying for services | Running (demo: boiler service of 14 Vine Street, Warm Home Service) |
| 3 | Seasonal staples | Running (demo: Firewood and gas, New Year feast) |
| 4 | Small businesses | Running (demo: Corner Cafe, Hill Office) |
| 5 | Building captains | Running (demo: Eka, captain of 14 Vine Street) |
| 6 | Share cards | Running (the link preview in Viber and Facebook needs a public address: not yet) |
| 7 | Public weekly prices | Running |
| 8 | Demand forecast | Running (demo: Mountain Root, Pro) |
| 9 | Early payout | Running (demo: White Cow Dairy) |
| 10 | Check a receipt (typed beside the photo) | Running |
| 11 | Spoken wishes | Not built (decided): speech cannot be recognised without sending audio off the PC |
| 12 | The new look | Running |

**Still designed, not built:** the fairer supplier records and "records follow cards and addresses" of [5-trust-and-safety.md](5-trust-and-safety.md#fair-records-for-suppliers).

**Checked at the last close (11 Dec):** 453 of 453 server tests and 693 of 693 web tests pass; 30 pages were opened in a browser at phone and desk width, light and dark, with no error. The demo story of [../PRODUCT.md](../PRODUCT.md) section 13 was walked with the demo clock from its first day to four weeks later (5.1), and the cheating checks with the demo's captain, business and payer were walked with screenshots before and after (5.2).

**Not proven yet:** a few rules are checked by tests only, because the demo cannot reach them by hand: a captain role that ends after drops without any neighbour's code (the demo plan hands on every drop), a second approved payment for a row already held ("Nothing was held for this payment."), a payer paying over the household's No, and the wording for a payer card that is not saved (the demo's Dato has one). Details and next steps: [../HANDOFF.md](../HANDOFF.md), "Version 5.2, round 1 close" to "round 3 close".


## Two stories with the same people

Nino, Keti, Kartli Fields and the Green Hill potatoes appear in two timelines. The **worked example** ([../PRODUCT.md](../PRODUCT.md) section 6: 120 kg, fixed dates, delivery Sat 26 Dec) is used in docs 2 and 4 and in the household journey of doc 1. The **demo story** (section 13: 110 kg, 13 households) is dated from the seed day S, with delivery on S + 12; seeded Tue 8 Dec that is Sun 20 Dec, and the screenshots, seeded Fri 11 Dec, show Wed 23 Dec. Both end at the same 102 kg and 133.62.
