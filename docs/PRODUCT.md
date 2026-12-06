# Ertad 2.0: product

Works out `BRIEF.md` (version 2). Every numbered criterion (like M-3.2) can be checked in the running app. All times are Asia/Tbilisi, all money is GEL. Version 1 is described in `BRIEF_V1.md` and the backup of its source.

Contents: 0 What changes · 1 Words · 2 Roles · 3 Rules for every screen · 4 Calendar and deadlines · 5 Money · 6 Worked example · 7 States · 8 Member screens · 9 Supplier screens · 10 Admin screens · 11 System · 12 Notifications · 13 Demo · 14 Not in this version

## 0. What changes compared with version 1
| Version 1 | Version 2 |
|---|---|
| The operator asks suppliers by private link, compares, bargains and chooses | Suppliers sign up themselves and bid in a **live reverse auction** that opens and ends by itself. The lowest valid bid wins |
| Fee of 5 % added on top of the supplier's goods price | The bid **is** the all-inclusive price per unit. Ertad's **commission** is taken out of the supplier's payout |
| Cash when collecting, recorded by the operator | Online payment through a payment-provider interface. Built-in **test provider** only: hold at yes, take at order, payout after delivery, refunds by rules |
| Ertad's pickup point, packing, pick lists, collection codes, home delivery fee | The **supplier delivers**: to the door, at its own pickup point, or both, with costs inside the bid. The household confirms with its **delivery code** |
| One order per household and delivery day, many lines | One **order** per household and group: one product, one supplier, one payment |
| Deciding, order check with a promised price, ask once more, counter-offers | Removed. The winning price never changes after the auction |
| Credit, cash payout of credit, block after two orders not collected | Removed. Money goes back to the card. A household that does not collect has paid and gets no refund |
| Merge, split and change of day of groups by the operator | Removed. Groups follow the calendar only |
| Operator with 13 pages and daily tasks | **Admin**: settings, numbers, cases the rules cannot decide. Nothing daily |
| No revenue choices | Commission per category, supplier plans (Free, Pro), household membership (Plus). Each can be switched off |

**Kept as in version 1:** wishes in plain words (English and Georgian search), groups by product, area and delivery day, subscriptions and baskets, highest price and buy automatically, savings against dated shop prices, households and invitations, notifications in the app, the demo clock, a seeded demo, no false urgency.

**Code and tables** (names are decided in `TECHNICAL.md`; this is the scope):
| Removed | Changed | New |
|---|---|---|
| Tables `Request`, `Offer`, `CounterOffer`, `FinalOffer`, `ClosedDay`, `CollectionChoice`, `OrderLine`, `CreditEntry`. Code `Domain/Bargain.cs`, `Domain/OfferRules.cs`, `Flow/OfferFlow.cs`, `Flow/CreditFlow.cs`, `Endpoints/Pick.cs`, `Views/Duties.cs`, `Views/GroupWork.cs`, `Views/OfferViews.cs`, `Views/DeliveryViews.cs`; web `pages/supplier/*` (link pages) and the operator pages Today, Demand, Deliveries, Delivery day, Collect, Problems, Messages | `Role.Operator` becomes `Admin`, `Supplier` is added. `Area` loses pickup point, slots and home window. `Household` loses the block. `Group` gets the auction (opens, ends, ceiling, winner, price). `Order` is one household in one group. `SupplierOrder` gets accept, delivery way and payout. `ProblemReport` gets the supplier's answer and the refund. `Supplier` gets the account, profile and record. `Settings` gets the revenue settings. `Message` stays as the email copy of supplier notifications. Wish, subscription, basket, product, shop price, notification and history keep their meaning | Bid with its steps, supplier pickup point, supplier areas and categories, commission per category, payment (hold, take, release, refund, payout, charge) with the provider's reference, plan and membership periods, rating, suspension |

One migration makes the new schema. Version 1 data is not carried over: areas, catalogue, baskets and shop prices are seeded again, the demo is made again for version 2.

## 1. Words
One name for each thing, in the interface, the code and the documents.

| Word | Meaning |
|---|---|
| **Household** | One home with an area, a size, an address and phone (needed for door delivery) and one or more members. Everything is bought by the household. |
| **Member** | A person with a sign-in who belongs to exactly one household. |
| **Area** | A neighbourhood with one fixed weekday of delivery. |
| **Product** | A catalogue entry with unit (kg, l, pack, piece), smallest amount, most per household, "what we accept", one category. |
| **Category** | Group of products. Has the **commission** rate. |
| **Wish** | A household wants an amount of one product one time. It is in at most one group. |
| **Subscription**, **Basket** | As in version 1: a repeating list (every week, 2 weeks, 4 weeks) that makes one wish per product per delivery day; a basket is a ready list to start one. |
| **Group** | All wishes for one product, in one area, for one **delivery day** (D). |
| **Auction** | The live reverse auction of one group. Opens and ends by itself. |
| **Bid** | One supplier's price in one auction: price per unit, optional quantity steps, delivery way, delivery day. One bid per supplier and auction; it can only be lowered. |
| **Price** | What a household pays per unit, everything included. Always two decimals. In an auction, the price of a bid at the present quantity. |
| **Quantity step** | "From this quantity, this lower price". It applies to the whole quantity. |
| **Ceiling** | The highest price a bid may have in this auction (P-3). |
| **Winning price** | The price of the winning bid at the end. It never changes afterwards. |
| **Highest price**, **Buy automatically** | As in version 1: the most a household pays per unit; yes in advance at or below it. |
| **Order** | One household's purchase in one group: amount, winning price, delivery way, payment, delivery code. |
| **Supplier order** | All orders of one group for the winning supplier. |
| **Delivery way** | **Door** (to the household's address, in a time window) or **Pickup** (at the one pickup point of the supplier that its bid names). |
| **Delivery code** | 6 digits of one order. The household gives it to the supplier at handover. |
| **Hold**, **Take**, **Release**, **Refund**, **Payout**, **Charge** | Payment operations of the provider: reserve money on the card; take held money; let a hold go; give taken money back; pay a supplier; take a monthly fee. |
| **Test provider** | The built-in payment provider for demo and tests. No real money, no card numbers. Marked "Test payment" everywhere. |
| **Commission** | Ertad's share of an order, taken out of the payout. |
| **Plan** | A supplier's plan: **Free** or **Pro**. |
| **Plus** | The optional household membership. |
| **Shop price** | The stored price to compare with, with source and date (the brief's reference price). |
| **Problem** | A household's report about an order after delivery. **Case**: a problem or situation that only the admin can decide. |

## 2. Roles
| Role | Enters with | May see and do |
|---|---|---|
| Visitor | Nothing, a share link, an invitation | Start page, how it works, a shared group without household data, public supplier profiles |
| **Member** | Email and password | The own household; groups of the own area (number of households, total quantity, price); public supplier profiles; for its own door orders, the supplier's phone |
| **Supplier** | Email and password of its account | Groups and auctions of its categories and areas (quantities, ceiling, lowest price, never who bid); its own bids, orders, payouts. For its own orders only: household name, and for door delivery address and phone |
| **Admin** | Email and password | Everything, read. Changes only settings, catalogue, areas, shop prices, cases, suspensions. Never bids, chooses or delivers |

The server enforces this. A thing a person may not see answers as if it does not exist. A member never sees another household's name, address, phone or order. A supplier never sees another supplier's bid owner.

## 3. Rules for every screen
| No. | Criterion |
|---|---|
| G-1 | Each page has a state for loading, empty (says why and the next step), error (with "Try again") and a thing that no longer exists. |
| G-2 | Each price shown to a member is the all-inclusive price per unit with the unit. No fee line. Before paying, the member sees the exact total that will be held. |
| G-3 | Each wish says in one line if the household is bound and what happens if it does nothing (texts of 7.1). A group without an own wish says "Joining does not bind you." |
| G-4 | Each deadline shows weekday, date and time. No running countdown, except the live auction end for suppliers (shown as a time, updated without reload). |
| G-5 | A double tap or a repeated request does nothing twice. If the state changed, the person sees what is true now. |
| G-6 | Wrong input is explained at the field; the rest of the form is kept. |
| G-7 | Usable at 390 px without sideways scrolling, with keyboard only, with a screen reader (WCAG AA), light and dark, reduced motion. State never by colour alone. |
| G-8 | Member navigation: Home, Groups, I want, My list, Orders; menu: Savings, Household, Plus, How it works, Help, Sign out; bell always visible. |
| G-9 | Supplier navigation: Auctions, Orders, Money, Profile; bell. Admin navigation: Overview, Cases, Suppliers, Catalogue, Areas, Payments, Settings. |
| G-10 | With demo data on, every page shows "Demo data: people, suppliers and prices are made up". Every payment screen shows "Test payment: no real money". |
| G-11 | Delivery day: before E every member screen and notice says "Delivery between Thu 24 and Sat 26 Dec; the day and time are known after the auction" (D − 2 to D). From E on, everywhere the day, way and window or point of the order's supplier (the winner, or the supplier that took over). |

## 4. Calendar and deadlines
**Delivery days.** As version 1: an area has a first delivery day and every 7 days after it. Subscriptions use shared days (every week = all, every 2 weeks = even numbers, every 4 weeks = divisible by 4). D is the group's delivery day, **C** its planned closing, **E** the real end of its auction.

| Deadline | Default (admin can change the default in Settings) | When it passes |
|---|---|---|
| Closing C | D − 6 days, 20:00. Home and electronics: D − 13 days, 20:00 | The auction ends (E = C, or later by anti-sniping) |
| Auction opens | C − 48 h | Group becomes Auction, if it can (7.2) |
| Anti-sniping | A bid in the last 5 minutes sets E = bid time + 5 min, at most C + 60 min | Joining and bidding end together at E |
| Households answer and pay | E + 24 h | Missing answer = No; holds of No are released. A one-time wish of No waits for the next group if "Keep my wish for the next group" is ticked (the default), else ends; a subscription wish of No ends |
| Order placed, money taken | At the answer deadline | 7.5 |
| Supplier accepts the order | 12 h after it was placed | Next bid is offered the order (P-14) |
| Next bid takes over | 6 h for each offered supplier, at most 2 | Supplier order Cancelled, all orders refunded |
| Delivery day of a bid | The supplier chooses D − 2, D − 1 or D. Never after D, never before the order is placed + 24 h | |
| On time | Door: handover or Nobody at home on the delivery day. Pickup: Ready for pickup marked on the delivery day | |
| Delivered late | After the end of the delivery day, until the next day 12:00 | Counts as late |
| Not delivered | No handover, Nobody at home or Ready for pickup by the next day 12:00 | Order refunded in full, counts as missed (R-2) |
| Collect at a pickup point | From Ready for pickup until the end of D + 2 days (D = the order's delivery day), in the point's hours | Not collected by itself (T); the report time starts |
| Door: nobody at home | Second try the next day in the same window (the 12:00 rule does not apply). Second miss: S marks Nobody at home again = Not collected | No handover and no second mark by the end of the second-try day: Not delivered (R-2, counts as missed) |
| Cancel after a takeover | 12 h after "Your supplier changed", only when the order's day, door window or pickup point changed; never after the start of the delivery day | Not possible any more |
| Confirmed without code | 48 h after "Handed over without code" | Confirmed by itself |
| Report a problem | 48 h after the order is Confirmed or Not collected | Only through Help |
| Supplier answers a problem | 24 h | Refund by itself (R-5) |
| Admin decides a disputed problem | 7 days | Refund of the quantity the household claimed (R-6) |
| Payout | When the report time ends and no problem of the order is open | |
| Rate the order | 14 days after it is confirmed | Not possible any more |
| Wish without "needed by" | 60 days, "Keep for 60 more days" | Wish ends if Waiting or InGroup |
| Invitation 7 days, password link 24 h | Used once | "Ask for a new link" |
| Plan and Plus | 30-day periods from the start | Charged at the start of each period |

The normal week (D Saturday): subscriptions make wishes Sunday 20:00 (D − 13) → auction opens Friday 20:00 (D − 8) → auction ends Sunday 20:00 (D − 6), joining too → pay until Monday 20:00 → money taken, supplier accepts by Tuesday 08:00 → delivery Thursday, Friday or Saturday.

**Late start.** Deadlines after an event count from the moment it really happened. The server compares with the clock at every action. An auction that could not open in time (app off) opens at once with its end at C if at least 12 h are left; otherwise the group stops ("too late") and one-time wishes look for the next group. The same stop happens later, with all money returned and nothing counted against the supplier, when after a break the supplier could no longer learn of the order 24 h before its delivery day.

## 5. Money
### 5.1 Price and ceiling
| No. | Rule |
|---|---|
| P-1 | A bid has a price per unit for any quantity, and up to 3 quantity steps "from Q: price". Larger steps have lower prices, and every step is below the base price; when a bid is lowered, steps not below the new base price are removed and the form says so. Two decimals, more than 0. Includes goods, delivery in its delivery ways, taxes and the commission. |
| P-2 | **Price of a bid at quantity Q** = the price of the step with the largest "from" ≤ Q, else its base price. |
| P-3 | **Ceiling** = the lower of (a) the shop price, if it is at most 45 days old when the auction opens, and (b) the **middle highest price** of the group at that moment: sort the wishes that have a highest price from high to low, add up their amounts; it is the highest price at which the sum reaches half of their total amount. Only one of them exists: that one. Neither: the auction does not open (7.2). The ceiling is fixed when the auction opens. Why the middle and not the largest: suppliers see the ceiling, and one household with a high limit must not let a single bidder price everyone else out. |
| P-4 | A bid is refused when its price at the present quantity is above the ceiling, or any step price is above the ceiling. The reason is shown. |
| P-5 | **Minimum step:** a new or lowered bid must have a price at the present quantity ≤ lowest price − step; step = 1 % of the lowest price, rounded up to a tetri, at least 0.01. The first bid needs only P-4. |
| P-6 | **Lowest price** = the lowest price of all active bids at the present quantity. Equal prices: the bid whose present version (price and steps) was placed first leads, whatever the quantity was then. The quantity can change while the auction runs (joining is open); the lowest price and the leader are then calculated again. |
| P-7 | **Winner** = the leader at E, at the quantity Q1 at E. Winning price P = its price at Q1. Every order of the group pays P, also if fewer households pay than Q1 expected and the paid quantity is below the step that gave P: the supplier carries that risk, and its minimum to deliver is its protection. |
| P-8 | A bid may have a **minimum to deliver**. It is checked at each placing and lowering: at most the amount of the group's wishes that buy automatically with a highest price at or above the highest allowed price now (the form shows this number), at that moment. If the paid quantity is below the winner's minimum, nothing is ordered (7.2). |

### 5.2 What households pay
| No. | Rule |
|---|---|
| P-9 | Order amount = P × amount, rounded half up to a tetri. Held at yes, taken at the answer deadline. Each order has its own hold, with its own amount, key and deadline, also when several are approved on one hosted page (M-6.2); a no, a lower amount or a stop changes only that order's hold. Lowering the amount of a Yes lowers its hold to the new amount at once; no new approval is needed and the yes stays. Nothing else is charged; door and pickup cost the same. |
| P-10 | An amount can be lowered, not raised, after the auction ends (the price was won for that quantity). |
| P-11 | Plus fee (when on): 4.00 per 30 days, charged to the saved test card at the start of each period. Joining needs a saved test card. A failed charge ends Plus at once; nothing is owed. |

### 5.3 What suppliers get
| No. | Rule |
|---|---|
| P-12 | **Commission rate** = rate of the category, minus the plan reduction (Pro: 1 point, not below 0). The category rate is fixed on the group when the auction opens. The plan reduction is the one of the supplier's plan when it first bids in the auction, and stays when the bid is lowered. The bid form shows the rate and says this; that rate counts for its orders. |
| P-13 | Per order: kept = order amount − refunds. Commission = kept × rate, rounded half up. **Payout** = kept − commission. One payout per order. |
| P-14 | **Takeover:** when the winner does not accept in time or declines, the Lost bids (not Removed) in order of price at Q1 (at most 2) are offered the order **at the winning price P**, one after the other. A bid is skipped if its supplier is suspended, its delivery day is after the winner's, it lacks the delivery way of an order, or its minimum is above the paid quantity. Each order keeps its way; the new supplier's day, door window or pickup point apply, and members are told ("Your supplier changed"). When the day, window or point changed, the household may cancel with a full refund (R-2) within the time of section 4; this does not count against the supplier. Accepting makes it the supplier; declining does not count against it. |
| P-15 | Plans: Free 0.00, at most 10 auctions with a bid per calendar month and at most 2 areas. Pro 49.00 per 30 days, no limits, 1 point lower commission. "Switch to Pro" opens the test provider's hosted page ("Approve (test)", "Decline (test)"); approving charges the first period and saves a test payment method for the next periods. Decline: stays Free, nothing charged. A later charge fails when the supplier removed the saved method (S-6). A failed charge makes the plan Free at once, and the supplier is told. On a change to Free, existing bids and orders stay, the auctions it bid in this month count, and before its next bid in a new auction it must keep only 2 areas; until then it can bid only in auctions it is already in. |

### 5.4 Shop price and savings
| No. | Rule |
|---|---|
| P-16 | Shop price: stored per product by the admin with source and date. The newest counts. Usable for 45 days from its date; older or missing: "No recent shop price to compare with", no claim. Copied to the group when the auction ends. |
| P-17 | Saving of an order = (shop price − P) × amount kept (amount − refunded quantity), rounded half up. Can be negative ("costs 0.40 more"). Counted when the order is paid out, in that month. |
| P-18 | **Plus return** = 50 % of the commission of an order, rounded down to a tetri, refunded to the household's card at payout, out of Ertad's commission. An order gets it if the household had Plus when the money was taken, even if Plus ends before payout. |
| P-19 | Saved total = order savings + Plus returns − Plus fees paid. A month (the bars of M-9, "this month", Home) counts order savings and Plus returns only; the Plus fees of the month are their own row below it, so no month is ever below zero because of the fee. Orders without a comparison are listed as "not compared". |

### 5.5 Money back
| No. | Case | What happens, automatically |
|---|---|---|
| R-1 | Household says no, or the group stops, before money is taken | Hold released in full |
| R-2 | Supplier declines or cancels the order and no takeover, the order is not delivered (section 4), or the household cancels after a takeover changed its terms (P-14) | Full refund of each order concerned |
| R-3 | Supplier hands over less (enters the amount at handover) | Refund of P × missing amount |
| R-4 | Household reports a problem; supplier accepts it | Refund of P × amount concerned |
| R-5 | Supplier does not answer a problem in 24 h | As R-4 |
| R-6 | Supplier disputes a problem | Case for the admin: refund P × a quantity (up to the quantity kept) or refuse, with a reason both read. No decision in 7 days: refund of the claimed quantity |
| R-7 | Household did not collect, or was not at home twice | No refund; the supplier is paid when the report time ends. Within 48 h the household can report "I was at home" or "The goods were not there" (problem, quantity = all, R-4 to R-6) |

All problems of one order together concern at most what is left: amount − quantity refunded by R-3 − quantity of its other problems that are not refused (open, accepted, disputed, or decided with a refund: the decided amount). The problem form caps the amount and says so (M-8.5).

A refund comes from the taken money before payout. After payout no refund is possible in the app; the household uses Help.

## 6. Worked example (all made up)
Potatoes, kg, Green Hill, D = Saturday 26 Dec, C = Sunday 20 Dec 20:00. Shop price 1.80 ("Demo price check", 10 Dec). Fresh fruit and vegetables: commission 5 %. Nino Lomidze's household has Plus.

| When | What | Numbers |
|---|---|---|
| Sun 13, 20:00 | Nino's subscription makes a wish: 10 kg, highest price 1.60, buy automatically, saved test card | Group is Open |
| Fri 18, 20:00 | Auction opens. 13 households, 110 kg. Highest prices from high to low reach half of the amount at 1.60 (largest given: 1.70) | Ceiling = lower of 1.80 and 1.60 = **1.60** |
| Fri 18, 20:30 | Mountain Root (Pro) bids 1.45, from 160 kg 1.35 | Lowest 1.45 |
| Sat 19, 10:00 | Kartli Fields (Free) bids 1.40 | Step 1 % of 1.45 = 0.0145 → 0.02; needed ≤ 1.43. Lowest 1.40 |
| Sat 19, 12:00 | Keti joins with 10 kg, ask me | 120 kg, 14 households. Below 160: no step applies |
| Sat 19, 18:00 | Valley Harvest (new) bids 1.36 | needed ≤ 1.38. Lowest 1.36 |
| Sun 20, 19:00 | Mountain Root lowers to 1.33 | needed ≤ 1.34. Lowest 1.33. Its step "from 160 kg 1.35" is not below 1.33 and is removed |
| Sun 20, 19:57 | Kartli Fields lowers to 1.31, delivery Sat 26, door 17–20 or its pickup point | needed ≤ 1.31. In the last 5 min: E = **20:02** |
| Sun 20, 20:02 | Auction ends. Q1 = 120 kg. Winner Kartli Fields, P = **1.31** | Commission for Kartli 5 % (Free) |
| same moment | 9 households with 78 kg buy automatically (1.31 ≤ their highest price): holds on saved test cards. Nino: 10 × 1.31 = **13.10 held** | 5 households with 42 kg are asked |
| Mon 21, 20:02 | 3 paid (24 kg, Keti one of them), 1 said no (8 kg), 1 did not answer (10 kg) | Q2 = 102 kg, 12 orders. **133.62** taken. Members read "Paid. Waiting for Kartli Fields to confirm by Tue 22 Dec, 08:02" |
| Mon 21, 21:00 | Kartli Fields accepts | Members get "Ordered" with day, way and delivery code |
| Sat 26, 18:10 | At Nino's door she gives code 482 913; Kartli types it | Nino's order confirmed |
| Sun 27 | Nino reports 2 kg rotten; Kartli accepts | Refund 2 × 1.31 = **2.62** (R-4) |
| Mon 28, 18:10 | Report time ends | Kept 13.10 − 2.62 = 10.48. Commission 10.48 × 5 % = 0.524 → **0.52**. Payout **9.96** |
| same moment | Plus return 50 % × 0.52 = **0.26** to Nino's card; Ertad keeps 0.26 | Saving (1.80 − 1.31) × 8 = **3.92**, plus 0.26 returned |

The group's commission is the sum of its 12 order commissions, each rounded alone.

**If the winner had not accepted by Tue 22, 08:02:** Mountain Root (next lowest at 120 kg: 1.33) is offered the order at 1.31 until 14:02, then Valley Harvest (1.36) until 20:02, each only if it delivers on Sat 26 or earlier, has door and pickup (orders chose both) and its minimum is at most 102 kg; otherwise it is skipped. Members are told the new supplier, day, window and pickup point. If neither accepts: all 12 orders are refunded in full (R-2), the group stops, Kartli Fields gets a missed order.

## 7. States
Who moves: M member, S supplier, A admin, T time (the worker).

### 7.1 Wish
| State | Shown as | Moves to |
|---|---|---|
| **Waiting** | "Waiting for a group. You are not bound." Free text: "We are looking for this. You are not bound." | InGroup: T when a group fits (W-1 to W-4), or M joins · Ended: M cancels, A "We cannot get this", T 60 days or needed by |
| **InGroup** | Ask me: "You are not bound. The auction ends Sun 20 Dec, 20:00 (a little later if bids come at the end). Then you have 24 hours to pay. Without paying we buy nothing for you." Automatic: "You are not bound yet. When the auction ends on Sun 20 Dec, 20:00 or a little later, we hold the price on your saved test card if it is at or below 1.60. You then have 24 hours to change it. Otherwise we ask you." | Asked or Yes: T at E · Waiting: group stops (one-time) · Ended: M leaves, group stops (subscription), T 60 days |
| **Asked** | "1.31 per kg, 13.10 in total. Pay until Mon 21 Dec, 20:02 to say yes. No answer means no." | Yes: M pays and the hold succeeds · No: M, or T at the deadline (no answer, then as No) |
| **Yes** | "You said yes. 13.10 is held on your test card, not taken. You can change to no until Mon 21 Dec, 20:02; the hold is then let go." | No: M until the deadline · Ordered: T at the deadline (order placed) · Waiting or Ended: group stops |
| **No** | "You said no. Nothing is held. Your wish waits for the next group." (or "Your wish ends." when not kept, and always for a subscription) | Yes: M pays until the deadline · at the deadline: Waiting if "Keep my wish for the next group" is ticked (one-time only, ticked by default), else Ended |
| **Ordered** | Until a supplier accepts: "Paid 13.10. Waiting for Kartli Fields to confirm by Tue 22 Dec, 08:02." After: "Ordered. 13.10 paid. Kartli Fields brings it on Sat 26 Dec, 17–20." | Received: order confirmed · Waiting: one-time wish, order refunded in full by R-2 (looks for the next group, never the same day) · Ended: subscription wish refunded in full, or not collected |
| **Received** | "Received" | end |
| **Ended** | with the reason | end. "Wish again" |

- At E a wish becomes Yes by itself only if: buy automatically, P ≤ highest price, the bid's day is not after "needed by", the household has a saved test card, the hold succeeds, the winner offers the household's preferred delivery way (else the other way is used only after asking), and for door the household has an address and phone. Otherwise Asked, with the reason ("0.12 above your highest price", "The hold on your card failed", "Add your address for door delivery").
- Amount: free while Waiting or InGroup; Asked and Yes only lower (lowering a Yes lowers its hold to the new amount at once; no new approval is needed and the yes stays); fixed from Ordered.
- Skip, pause or cancel of a subscription ends its wishes that are InGroup, Asked, Yes or No (holds released). Only a skip can be undone, until E.
- A household has at most one one-time wish per product that is Waiting or InGroup (as version 1).

### 7.2 Group
| State | For members | Moves to |
|---|---|---|
| **Open** | "No price yet. You can join until Sun 20 Dec, 20:00." | Auction: T at C − 48 h if it has a wish, a ceiling and at least one active supplier that serves its category and area · else stays Open with the reason ("No supplier for this yet", or "Suppliers can bid once someone gives a highest price. Add yours?" with a link to edit the wish); at C: Stopped |
| **Auction** | "Live price 1.33. You can join until Sun 20 Dec, 20:00 (a little later if bids come at the end)." No bids: "Waiting for the first bid." | Answering: T at E with a valid bid · Stopped: no valid bid, or no wish left |
| **Answering** | "Final price 1.31. Pay until Mon 21 Dec, 20:02." | Ordered: T at the deadline when paid quantity ≥ the winner's minimum and > 0 (if the winner is suspended then, it is passed on at once, not counted as missed again, and the takeover of P-14 starts) · Stopped: otherwise (all holds released) |
| **Ordered** | Until a supplier accepts: "Paid. Waiting for the supplier to confirm by Tue 22 Dec, 08:02." After: "Ordered. Kartli Fields delivers on Sat 26 Dec" (G-11) | Done: T when every order has ended · Stopped: supplier order Cancelled (all refunded) |
| **Done**, **Stopped** | with result or reason | end |

Stop reasons: no supplier, no price limit, no valid bid, nobody paid, below the supplier's minimum, supplier failed, too late. When a group stops, one-time wishes look for the next group at once (never the same day); subscription wishes end; members are told, and money held or taken comes back in full (R-1, R-2). The same holds for one order refunded in full by R-2. A stop for no supplier or no price limit is told once per wish, or per product of a subscription: the wish shows the reason and one notice is sent; when a later group of it stops for the same reason, no new notice is sent.

### 7.3 Bid
| State | Moves to |
|---|---|
| **Active** (leading or not is shown, not stored) | Active: S lowers it (P-5) · Won: T at E when it leads · Lost: T at E otherwise · Removed: A, or T when its supplier is suspended (the lowest price is then calculated again) |
| **Won** | end (the supplier order follows) |
| **Lost** | Offered: T in a takeover (P-14) · end otherwise |
| **Offered** | Took over: S accepts · Declined: S, or T after 6 h |
| **Took over**, **Declined**, **Removed** | end |

A bid cannot be withdrawn by the supplier. It binds until the auction ends; after that only the winner is bound.

### 7.4 Supplier order
| State | Moves to |
|---|---|
| **Waiting to accept** | Accepted: S, the winner or an offered supplier (the supplier order then has that supplier) · stays Waiting to accept: the winner declines or T after 12 h (counts as missed), or the winner is suspended (7.8, not counted again): the winner is passed on and the takeover starts; an offered supplier declines or T after 6 h: the next bid is offered · Cancelled: T when no bid is left to offer (the group stops, R-2) |
| **Accepted** | Delivering: T on its delivery day · Cancelled: S "I cannot deliver" (counts as missed, R-2) |
| **Delivering** | Done: T when each of its orders has ended (paid out or refunded) |
| **Done**, **Cancelled** | end |

"Passed on" is not a state: the supplier order keeps the winner that passed it on, with the reason and time, as a record for SU-1 and the admin.

### 7.5 Order
| State | Moves to |
|---|---|
| **Held** (made at yes) | Released: M says no, the group stops · Ordered: T at the answer deadline (money taken) |
| **Ordered** | Confirmed: S enters the delivery code · Handed over: S "Handed over without code" · Nobody at home: S (door) · Ready for pickup: S (pickup) · Refunded: R-2, or M cancels after a takeover (P-14) |
| **Ready for pickup** | Confirmed: S enters the code · Not collected: T at the end of the pickup time (section 4) |
| **Handed over** | Confirmed: T after 48 h · Problem: M "I did not get it" (as R-4 to R-6, amount = all) |
| **Nobody at home** | Confirmed or Handed over: second try · Not collected: S marks Nobody at home again on the second try · Refunded: T at the end of the second-try day without either (Not delivered, R-2) |
| **Confirmed**, **Not collected** | Paid out: T when the report time ends (48 h) and no problem is open. Not collected: problem "I was at home" or "The goods were not there" (R-7) |
| **Paid out**, **Released**, **Refunded** | end |

A partial refund (R-3 to R-6) does not change the state; the order shows it. A refund of the whole amount makes it Refunded.

### 7.6 Problem
**Open** (supplier answers in 24 h) → **Accepted** (S, or T after 24 h: refund) · **Disputed** (S, with a reason) → **Decided** (A: refund P × a quantity or refuse, with a reason; T after 7 days: refund of the claimed quantity). Both sides read every step.

### 7.7 Subscription
As version 1: **Active** ⇄ **Paused** (M, or T at the resume date) → **Cancelled** (M). T makes the wishes of D at C − 7 days.

### 7.8 Supplier account
| State | Moves to |
|---|---|
| **Active** | Suspended: T when a threshold is reached (SU-1), or A with a reason |
| **Suspended** | Active: T 30 days later, or A lifts it early. Counting starts again after the lift |

| No. | Threshold (in the last 90 days, counted at each event) |
|---|---|
| SU-1a | 2 missed supplier orders |
| SU-1b | 3 late supplier orders out of its last 10 supplier orders |
| SU-1c | Average rating below 3.0 over its last 10 rated orders, with at least 5 ratings |

A supplier order counts as **missed** if it was passed on (not by suspension), cancelled by the supplier, or at least one of its orders was Not delivered. It counts as **late** if at least one of its orders was delivered late and it is not missed.

One step before a threshold the supplier gets a warning. On suspension it cannot bid, its active bids are Removed, its Offered bids are Declined, and each of its supplier orders Waiting to accept, or placed later on one of its Won bids, is passed on at once (not counted as missed again) and the takeover starts. Its accepted orders must still be delivered.

### 7.9 How a wish finds its group
W-1 to W-6 of version 1 stay: subscription wish → the Open or Auction group of exactly its day, else a new group; one-time wish → the earliest group not after "needed by" that still takes wishes (Open or Auction), else a new group on the first day whose closing is at least 2 days away (14 for Home and electronics); no such day → Waiting with "The first possible delivery day is ... Change your date?"; at most one group per product, area and day; being in a group binds nobody. W-7 and W-8 (merge, split, change of day) are removed.

## 8. Member screens
| No. | Criterion |
|---|---|
| **M-1** | **Start, sign-up, onboarding**. As version 1 (M-1.2 to M-1.8: account, 3 steps, baskets, sign-in limits, password link from the admin). "Forgot password" on the sign-in page asks the email, makes an A-2 case and always says "We will make you a new link; ask at <Help contact>" (also for an unknown email). |
| M-1.1 | The start page says in one screen: what Ertad does, that suppliers compete for the household's order, that the shown price is all it pays, that money is held at yes and taken only at the order, and shows up to three groups with real numbers. |
| **M-2** | **Home** |
| M-2.1 | First: what needs a payment or answer: "3 prices to pay by Mon 21 Dec, 20:02". If nothing: "Nothing needs you today." |
| M-2.2 | Then: the next deliveries (product, supplier, day, way, window or point), saved this month, live auctions of the own groups with the live price, up to three groups of the chosen categories that the household is not in. |
| **M-3** | **I want**. As version 1 M-3.1 to M-3.8 (one field, search in English and Georgian, list splitting, checking rows, free text, subscriptions per rhythm). M-3.7 says: "We tell you here in the app." |
| **M-4** | **Groups**. As version 1, with the card states: (a) no auction yet: "No price yet", shop price; (b) live auction: live price, and if the leading bid has a lower price for more: "From 160 kg: 1.35 (40 kg more needed)", "auction ends ..."; (c) Answering: final price. Always households, quantity, delivery day (G-11). Member screens never use the word "step". "X % below the shop price" only with a recent shop price, rounded down, from 1 %. |
| M-4.1 | The live price on cards and the group page updates within 5 seconds without reload. |
| **M-5** | **Group page** |
| M-5.1 | Top: product and what we accept, state sentence (7.2), own amount, bound or not, one main button. |
| M-5.2 | Price: before the auction "No price yet. Suppliers bid from Fri 18 Dec, 20:00."; live: lowest price, number of bids, ceiling as "Never above 1.60", delivery as in G-11; after: winning price, supplier name with its profile link, the winning bid's delivery day and ways. The supplier name is never shown before E. |
| M-5.3 | Comparison with the shop price, source, date, difference per unit and for the own amount. |
| M-5.4 | Timeline: joining and auction until, pay until, ordered, delivery. Past steps with their real time. |
| M-5.5 | Change amount and leave: at most two taps, no reason asked, until the money is taken. |
| M-5.6 | Share: a link (no QR in this version); the dialog says the link works only on this PC. A visitor sees the page without own data. |
| **M-6** | **Answer and pay** |
| M-6.1 | One page lists all orders to answer: product, amount, price, total, comparison, highest price if exceeded, supplier with rating, delivery day, way (choice if both: door window or the bid's pickup point with address and hours), pay until. Next to "No", for one-time wishes: "Keep my wish for the next group", ticked by default. |
| M-6.2 | "Pay" and "No" are the same size. "Pay for all" shows the total. Pay opens the test provider's hosted page with the exact total; one approval makes one hold per order (P-9); it shows "Test payment: no real money" and two buttons "Approve (test)" and "Decline (test)", and "Save this test card for automatic yes". No card number is asked or stored. |
| M-6.3 | Back from the provider: approved → each order is Yes with "13.10 is held, not taken"; declined → "The test payment was declined. Nothing is held.", still Asked. |
| M-6.4 | Automatic yeses are in the list: "Yes, because 1.31 is at or below your 1.60. 13.10 is held.", with the sentence of M-6.5 about being at home or collecting, and "Change to no". |
| M-6.5 | Text before paying: "We hold this amount now and take it on Mon 21 Dec, 20:02 when we order. You can say no until then; the hold is let go. After the order you cannot cancel. Be at home on Sat 26 Dec, 17–20 (door), or collect by Mon 28 Dec at Kartli Fields shop, 5 Market Street (pickup). If you are not at home twice or do not collect, the money is not returned. If the goods do not come, are missing or bad, you get the money back by the rules in How it works." |
| M-6.6 | The amount can be lowered here, not raised (P-10). A lowered Yes shows its new hold: "10.48 is held now, not taken." Door delivery needs address and phone; the page asks for them if missing. |
| M-6.7 | After the deadline the page shows the result and no buttons, with what happens to the wish ("Your wish waits for the next group" or "Your wish ended"). |
| **M-7** | **My list**: wishes and subscriptions, baskets, skip, pause, change, cancel, as version 1 M-7.1 to M-7.8. M-7.4: the choice "Buy automatically at or below my highest price" says that it needs a saved test card and offers to save one. |
| **M-8** | **Orders** |
| M-8.1 | List of orders with product, supplier, day, state, amount paid, refunds. |
| M-8.2 | Order page: amount, price, paid, the delivery way with window or point (address, hours, until when), the **delivery code** and its QR once a supplier accepted, for door orders the supplier's phone, the state sentence, refunds with reason, "Report a problem" while allowed, and after a takeover that changed its day, window or point "Cancel and get 13.10 back" until the time of section 4. |
| M-8.3 | Handed over without code: "Kartli Fields says it delivered on Sat 26 Dec, 18:10. Did you get it?" with "Yes, I got it" (confirms) and "I did not get it" (problem, all of the amount). No answer: confirmed on Mon 28 Dec, 18:10. |
| M-8.4 | Nobody at home: "Kartli Fields was at your door. It comes again on Sun 27 Dec, 17–20. If that time does not suit you, call Kartli Fields: <phone>." After the second miss: "Not collected. The money is not refunded. If you were at home, tell us by Tue 29 Dec, 18:10." Pickup, not collected: the same last sentence. |
| M-8.5 | Problem: kind (missing, damaged, wrong, bad quality, did not get it), amount concerned (at most what is left by 5.5; the form says "You can report at most 8 kg for this order"), text. Shows the steps (7.6), the refund and when it reaches the card ("Test payment: shown at once"). |
| M-8.6 | Rating: 1 to 5 stars and text, once, within 14 days. It counts for the supplier's public profile; the text is shown without the household's name. |
| M-8.7 | "Order again" makes one-time wishes after a check page. |
| **M-9** | **Savings**: this month, total, 12 months, by category, Plus returns and fees as own rows; all follow 5.4 and open to the orders. "How we calculate this" in five sentences. |
| **M-10** | **Household, Plus, help** |
| M-10.1 | Household as version 1 M-10.1 to M-10.7 and M-10.10, without pickup slot, credit and block: name, people, baby, pets, address, phone, preferred delivery way, invitations, change of area (refused while a wish is Asked, Yes or Ordered), delete account (refused while an order is not ended). |
| M-10.2 | Saved test card: shown as "Test card, saved 5 Dec", with "Remove". Removing turns automatic yes into asking until a new one is saved, and ends Plus at the end of the paid period; the page says so. |
| M-10.3 | **Plus** (only when switched on): what it gives ("50 % of Ertad's commission on your orders back to your card"), the fee (4.00 per 30 days), and so far: "Paid 8.00, got back 1.30". Join needs a saved test card and offers to save one; then one tap. Cancel with one tap; it runs to the end of the paid period. Orders paid while you had Plus still get their return after it ends (P-18). A failed charge ends Plus at once and the page says "Plus ended: the charge failed. You owe nothing." |
| M-10.4 | Help: admin contact from Settings. How it works answers: how do I say what I need, what does it cost, when is money held and taken, am I bound, who delivers and when, what if it goes wrong (R-1 to R-7), how do I stop. |

## 9. Supplier screens
| No. | Criterion |
|---|---|
| **S-1** | **Sign-up**. Start page "Sell to many households at once" → form → test provider → bidding. |
| S-1.1 | Asks: company name, identification code (exactly 9 digits, unique; else the field says so), contact person, email, phone, password (10+), categories, areas (at most 2 on the Free plan; the field says so and that Pro, S-6, has no limit), delivery ways: door (areas and a usual window) and/or pickup points (name, address, opening hours). At least one way. |
| S-1.2 | "Connect payout account" opens the test provider's page ("Test payout account, no real money") and returns a reference. Ertad stores the reference only, never bank or card numbers. Required before the first bid. |
| S-1.3 | Before "Accept and start" it shows: commission per chosen category, the plans (P-15), payout timing (48 h after delivery is confirmed), the refund rules R-1 to R-7, the suspension thresholds with what counts as missed and late (7.8). |
| S-1.4 | After sign-up the supplier lands on Auctions and can bid at once. Plan: Free. |
| **S-2** | **Auctions** |
| S-2.1 | Lists groups of its categories and areas: coming (opens at ...), live, ended in the last 7 days. Per group: product, what we accept, area, delivery day, households, quantity, **of it buying automatically at the lowest price**, ceiling, lowest price, own bid and whether it leads. Text: "Interested households are not yet bound. You are paid for what households pay for." |
| S-2.2 | Free plan: "You used 3 of 10 auctions this month." At the limit, bidding in a new auction is refused with a link to Pro. |
| **S-3** | **Live auction page** |
| S-3.1 | Shows S-2.1 for one group, the end time, the bid history as prices and times without names ("1.33 at 19:00"), and own bids marked "you". Updates within 5 seconds without reload. |
| S-3.2 | Bid form: price per unit, up to 3 steps, minimum to deliver (optional, P-8), delivery day (D − 2 to D), delivery way (its ways, one or both), door window, and for pickup exactly one of its pickup points; households of that group collect only there. The form shows the highest allowed price now (lowest − step, or the ceiling), the commission rate ("holds for this auction", P-12), and for the present quantity: total, commission, payout. |
| S-3.3 | A refused bid says why and keeps the form: "Your price must be 1.31 or lower", "Above the ceiling 1.60", "Someone bid 1.31 first. Your bid must be 1.29 or lower.", "Your minimum can be at most 120 kg" (the number the form shows, P-8). |
| S-3.4 | Rules box: lowest price at the end wins, ties go to the bid whose present version was placed first (P-6), a bid in the last 5 minutes moves the end, a bid cannot be withdrawn, the winning price holds for any paid quantity at or above your minimum, also below the quantity of your lower price (P-7). |
| S-3.5 | After the end: Won with the order to come after payments; Lost: "Another supplier won at 1.31. Your bid may still be offered the order at that price if the winner cannot take it." Never the winner's name. |
| **S-4** | **Orders** |
| S-4.1 | Waiting to accept: quantity, households, price, total, commission, payout, delivery day and ways. "Accept" and "Decline" (decline says it counts as a missed order). Takeover offer: the same, at the winning price, with "Take this order" and "No, thanks" (does not count). |
| S-4.2 | Accepted: the delivery list per order: household name, amount, way; door: address, phone, window. Printable and usable on a phone. |
| S-4.3 | Handover: type the delivery code or scan its QR → order and amount; "Delivered 10 kg" or a smaller amount (R-3). A wrong or other-order code says so. Also "Handed over without code", "Nobody at home", for pickup "Ready for pickup" (from the delivery day until the next day 12:00; after the delivery day it counts as late). An order not collected by the end of the pickup time becomes Not collected by itself. |
| S-4.4 | "I cannot deliver" asks a reason and says what happens: all households get their money back and it counts as missed. Possible until the delivery day starts. |
| **S-5** | **Problems**: the report, amount, refund it would mean; "Accept" or "Dispute" with a reason, until the deadline shown. |
| **S-6** | **Money**: per order and in total for a chosen time: taken, refunds, commission, payout, state of the payout (waiting until ..., paid on ...); plan with its charges; switch to Pro (charged now on the test provider's page, P-15) or back to Free (from the next period); the saved test payment method with "Remove" (the next Pro charge then fails). |
| **S-7** | **Profile** |
| S-7.1 | Edits all of S-1.1 except the identification code. Changes of areas and categories count for auctions that open later. On Free at most 2 areas (P-15). |
| S-7.2 | Public profile (visible to members and visitors): name, categories, areas, delivery ways, orders delivered, on time %, average rating and texts. Below 3 orders: "New supplier". |
| S-7.3 | Record: counts of SU-1 with the thresholds and what counts as missed and late (7.8), a warning one step before, and while suspended: why, until when, what lifts it. |

## 10. Admin screens
| No. | Criterion |
|---|---|
| A-1 | **Overview** for a chosen time: households with an order, groups that ended Ordered vs Stopped with stop reasons, bids per auction, suppliers active and suspended, money taken, refunded, paid out, Ertad revenue by source (commission, plans, Plus fees, minus Plus returns), savings of households. Each number says how it is counted. |
| A-2 | **Cases**, the only to-do list: disputed problems (R-6, with the date they refund by themselves), requests for a new password (M-1), free text wishes to match or answer "We cannot get this", groups without a supplier or without a price limit, products in groups whose shop price is older than 45 days, failed provider operations. With nothing: "Nothing needs you." |
| A-3 | **Suppliers**: list with plan, state, record. Supplier page as S-7 plus its bids and orders. Suspend with a reason or lift early; the supplier reads the reason. |
| A-4 | **Catalogue**: products, Georgian words, categories with commission rate (0 to 20 %), shop prices with source and date, baskets. As version 1 O-11.1 to O-11.3. |
| A-5 | **Areas**: name, weekday by first delivery day (not changeable once it has a group). |
| A-6 | **Payments**: every provider operation with order or supplier, amount, state, reference, time. Retry a failed one. Shows "Test provider" as the provider. |
| A-7 | **Settings**: commission on or off; plans on or off (off = everyone has Pro limits at Free price and category commission); Plus on or off, fee and return share; Pro fee, Free limits, Pro reduction; deadlines of section 4; minimum step %; anti-sniping minutes; suspension thresholds; contact for Help. A change counts for auctions that open later and periods that start later, and the page says so. |
| A-8 | Make a one-time password link for a member or supplier. |

## 11. System
| No. | Criterion |
|---|---|
| Y-1 | The worker runs at start and every minute: open auctions, end auctions, make holds of automatic yeses, end answer deadlines and place orders, accept deadlines and takeovers, delivery and confirmation deadlines, problem deadlines, payouts, plan and Plus charges, suspensions and lifts, subscription wishes, wish ends, reminders. |
| Y-2 | Each step can run twice without a second effect; each provider operation has its own key and is never made twice. One broken group does not stop the others; it becomes a case. |
| Y-3 | Two bids at the same moment are ordered in the database: the first is checked against the lowest price, the second against the new lowest price, and gets the reason of S-3.3 if it no longer passes. |
| Y-4 | A bid and the end of the auction at the same moment: either it is in time and counts (and may extend the end), or it is refused with "The auction has ended". The same for a join. |
| Y-5 | The live auction is sent to open pages without reload (server-sent events or polling, the technical document decides) within 5 seconds. |
| Y-6 | Never a real provider: the payment interface has one implementation in this version, the test provider. A real Georgian provider is a later step (14). |
| Y-7 | After days off: missed subscription days are not made up; late start as in section 4; reminders whose event passed are not sent. |

## 12. Notifications
In the app for members and suppliers; for suppliers also by email if the PC has email set up (else kept as "not sent"). Events of the same kind and day are one notification.

| To | Event | Text in short |
|---|---|---|
| Member | Auction opened in an own group | "Potatoes: suppliers bid until Sun 20:00" (once) |
| Member | Asked to pay | "Potatoes: 1.31 per kg, 13.10. Pay until Mon 20:02" |
| Member | Automatic yes | "Potatoes: 13.10 held" with the line "Potatoes: yes, because 1.31 is at or below your 1.60. Change until Mon 20:02" (grouped lines each start with the product), and the sentence of M-6.5 about being at home or collecting |
| Member | 4 h before the pay deadline, not answered | Reminder, once |
| Member | Money taken | "13.10 paid. Waiting for Kartli Fields to confirm by Tue 22 Dec, 08:02" |
| Member | Ordered (a supplier accepted) | Paid amount, supplier, day, way, window or point, delivery code |
| Member | Your supplier changed (takeover) | New supplier, day, window or pickup point; same price and code. If the day, window or point changed: "Does this not suit you? Cancel until <time> and get 13.10 back." |
| Member | Not ordered for you, group stopped, order refunded in full | Once per wish for no supplier or no price limit (7.2). Why, "Nothing was taken" or "13.10 refunded to your card", and "Your wish waits for the next group" (one-time) or "Your wish ended" (subscription) |
| Member | Day before delivery, 10:00 | "Tomorrow 17–20 Kartli Fields brings potatoes. Your code: 482 913" or the pickup point with hours |
| Member | Ready for pickup | "Potatoes: ready at Kartli Fields shop, 5 Market Street, <hours>. Collect by Mon 28 Dec, <closing time>. Your code: 482 913" |
| Member | Handed over without code, nobody at home, not collected | M-8.3, M-8.4 |
| Member | Refund, problem answered, payout with Plus return | Amount and reason |
| Member | Subscription: 2 days before closing; wish ends in 7 days | As version 1 |
| Member | Plus charged or failed | Amount; failed: "Plus ended. You owe nothing." |
| Supplier | Auction opens in its categories and areas | Product, area, quantity, opens and ends (one per day for all) |
| Supplier | Outbid (once per hour per auction), auction won or lost | Lowest price, never a name |
| Supplier | Order to accept, takeover offered | Deadline |
| Supplier | Day before delivery | The delivery list |
| Supplier | Problem reported, decided; payout made | Amount, deadline |
| Supplier | Warning, suspended, lifted; plan charged or failed | Why, until when, what lifts it |

No pressure words, no invented demand, no countdown in texts.

## 13. Demo
All people, companies, codes, addresses and prices are made up. Seeded emails cannot receive mail; with demo on nothing is ever sent. Only the test provider exists.

| No. | Criterion |
|---|---|
| D-1 | With `Demo:Enabled` the sign-in page has one-tap sign-in as Nino (member), Keti (new neighbour), Kartli Fields (supplier) and Admin, and "Sign up as a new supplier" works with made-up data. |
| D-2 | Demo clock as version 1: seed sets 10:00 of the seed day S; "One hour on", "One day on", "To the next event" pass every event on the way in order; only forward; reset puts it back. For the demo only, "3 minutes before an auction ends" (E − 3 min of a live auction) is an event, so a bid in the last 5 minutes can be shown. |
| D-3 | Seeded households answer by plan (pay, no, none) 1 h after being asked. Seeded suppliers bid by plan at fixed times and accept orders 1 h after placement. Nino, Keti and Kartli Fields never act by plan, except Kartli's past orders. |
| D-4 | A command resets the demo to the same data relative to the day; refuses when demo is off. |
| D-5 | All numbers (savings, records, money, revenue) come from seeded rows by the normal rules. |

**Areas.** Green Hill: delivery days S − 2, S + 5, S + 12 (S + 12 is divisible by 4: all rhythms meet). River Side: delivery days S, S + 7.

**The family.** Nino and Levan Lomidze, Green Hill, 4 people, a baby, a cat, Plus member since S − 60, saved test card. Subscriptions: "My 2-week list" (potatoes 10 kg at most 1.60, onions 2 kg, automatic), Family basics weekly (ask me), Cleaning every 4 weeks (automatic). 24 more households: 18 in Green Hill, 6 in River Side. Keti Maisuradze, Green Hill, 2 people, no card, nothing yet.

**Suppliers.**
| Name | Categories | Plan | Record at S |
|---|---|---|---|
| Kartli Fields | Fresh fruit and vegetables | Free | 12 orders, all on time, 4.7 stars. Door 17–20 and pickup "Kartli Fields shop, 5 Market Street" |
| Mountain Root | Fresh fruit and vegetables | Pro | 8 orders, 1 late, 4.3 |
| Valley Harvest | Fresh fruit and vegetables, Food basics | Free | Signed up S − 1: "New supplier" |
| Big Barn Wholesale | Food basics, Fresh fruit and vegetables, Pets | Free | **Suspended**: 2 missed in 90 days, lifts at S + 18 |
| White Cow Dairy | Dairy and breakfast | Pro | 10 orders, reliable |
| Sunny Pantry | Food basics, Dairy and breakfast | Free | 6 orders, 1 warning (2 late of 10) |
| Clean Corner Supply | Cleaning, Baby | Free | 9 orders |
| Little Steps Trade | Baby, Pets | Free | 2 orders: "New supplier" |
| Bright Screen House | Home and electronics | Pro | 4 orders |

Commission: Fresh fruit and vegetables 5 %, Food basics 4 %, Dairy and breakfast 5 %, Cleaning 6 %, Baby 6 %, Pets 6 %, Home and electronics 3 %. Catalogue and baskets as version 1 (about 40 products, 6 baskets).

**Groups at S.**
| Group | Day | State | What it shows |
|---|---|---|---|
| Potatoes, Green Hill | S + 12 | Open, auction opens S + 4, 20:00 | 13 households, 110 kg, highest prices seeded so that the ceiling will be 1.60 (largest 1.70). Planned bids of section 6 by Mountain Root and Valley Harvest. **The story** |
| Washing powder, Green Hill | S + 12 | Open | Shop price recent, two suppliers serve it |
| Honey, Green Hill | S + 12 | Open | No recent shop price and no highest price: "Suppliers can bid once someone gives a highest price. Add yours?", a case for the admin |
| Tomatoes, Green Hill | S + 12 | Open | Served by Kartli Fields and Mountain Root; its auction opens on its own schedule |
| Other subscription products, Green Hill | S + 12 | Open | Made the evening before |
| Rice and cat food, River Side | S + 7 | Auction until S + 1, 20:00 | Rice: 2 bids (Valley Harvest, Sunny Pantry). Cat food: no bid yet. Kartli Fields does not serve them; Valley Harvest's view shows them |
| Milk, eggs, Green Hill | S + 5 | Answering until S − 1 + 24 h = S, 20:00 | Nino is asked to pay |
| Rice, bread flour, sugar, Green Hill | S + 5 | Answering | Nino is an automatic yes, held; she can change to no |
| Sunflower oil, Green Hill | S + 5 | Stopped | No valid bid; its one-time wishes are in the S + 12 group |
| Television, 55 inch, Green Hill | S + 5 | Ordered, accepted | Bright Screen House, door S + 5; Nino paid |
| Onions, Green Hill | S − 2 | Ordered, Delivering | Nino's order confirmed by code at S − 2, report time open until S, 18:00 |
| Apples, Green Hill | S − 2 | Ordered, Delivering | Nino's order is Ready for pickup at Kartli Fields shop until S, closing time; two neighbours collected |
| About 50 groups of 4 months | past | Done | Savings, Plus returns, ratings, one refund by R-3, one problem accepted, one **disputed** problem for the admin, one supplier order passed on to the next bid |

Also three free text wishes ("gluten free flour", "Christmas tree, about 2 m", "dish soap without smell") as admin cases.

**Story of the video:**
1. Nino pays for milk and eggs on the test provider page, and writes "tomatoes 3 kg weekly, 1 kg honey".
2. Clock to S + 4, 20:00: the auction opens. Signed in as Kartli Fields: the live page; Mountain Root bids by plan; Kartli bids 1.40.
3. Nino shares the potatoes link. At S + 5, 12:00 Keti opens it on the same PC, signs in with one tap and joins with 10 kg (120 kg). Valley Harvest and Mountain Root bid by plan; "To the next event" stops at 19:57 on the last day (3 minutes before the end); Kartli bids 1.31; the end moves to 20:02; Kartli wins.
4. Clock on: Nino is an automatic yes (13.10 held), Keti pays herself, the deadline passes, 133.62 is taken, Kartli accepts.
5. Delivery day: Kartli types Nino's code. Nino reports 2 kg rotten, Kartli accepts: 2.62 back.
6. Clock on 48 h: payout 9.96 to Kartli, 0.26 Plus return to Nino, her savings page shows 3.92 for potatoes. The admin's Overview shows the commission.

## 14. Not in this version
| Not included | Instead, or why |
|---|---|
| A real payment provider (a Georgian bank or payment company) | Later step: a second implementation of the payment interface, with its own agreement and checks. Never contacted from this version |
| Real card or bank numbers anywhere | The test provider's buttons and references |
| Cash, invoices, credit balance | Card payment and refunds to the card |
| Free door delivery as a Plus benefit | Delivery is inside every bid; Plus returns commission |
| Ertad pickup points, packing, Ertad couriers | Suppliers deliver |
| Several products per group, supplier catalogues, suppliers adding products | The admin keeps the catalogue; free text wishes are cases |
| Bargaining, sealed bids, choosing a bid that is not the lowest | Lowest valid bid wins |
| Several users per supplier account | One sign-in per supplier |
| Disputes between households and suppliers outside the rules | Admin case (R-6) |
| Collecting shop prices from the internet | The admin enters them |
| Email, SMS or push to members; access from other devices | In the app, on this PC only |
| Georgian interface | The search understands Georgian words |
