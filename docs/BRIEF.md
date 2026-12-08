# Brief, version 2: a self-service marketplace

Fixed decisions (user, 2026-12-05). `PRODUCT.md` and `TECHNICAL.md` work them out and may not contradict them. Version 1 is in `BRIEF_V1.md` and in the backup `%USERPROFILE%\ertad-tools\backups\ertad-v1-source-2026-12-05.tgz`.

## What changes
Ertad becomes **only the service in the middle**. It never buys, stores, packs or delivers goods, and never handles cash. Households say what they want; their wishes are added up into groups; **suppliers that signed up themselves compete in a live reverse auction**; the lowest price wins; households pay online; the supplier delivers; Ertad keeps its share automatically. Once live, nobody at Ertad needs to do daily work: the system runs itself, and people only do marketing and rare exceptions.

## Who uses it
| Role | Wants |
|---|---|
| **Household** (member) | One clear all-inclusive price, lower than the shop, little effort, safe payment, money back when something goes wrong. |
| **Supplier** (distributor, producer, wholesaler, shop) | Sign up in minutes, see demand in its categories and areas, win large sure orders, get paid without chasing anyone. |
| **Admin** (Ertad, rare) | Settings, numbers, and the few cases the rules cannot decide. No buying, no choosing offers, no packing. |

## Fixed rules
**Suppliers sign up themselves.** Company name, Georgian identification code (9 digits, format checked), contact, categories, areas it serves, how it delivers (to the door, its own pickup point, or both, with costs inside the bid), payout account details through the payment provider (Ertad stores no bank or card numbers). Accepts the terms and can bid at once. Public profile with rating and record from real orders. Automatic suspension after missed or late deliveries and bad ratings, by written thresholds; the supplier sees why and what lifts it.

**Groups and auctions run by themselves.** Wishes form groups as in version 1. A group opens a **live reverse auction** automatically on a schedule, for every supplier that serves its category and area. Suppliers bid an all-inclusive price per unit for the group's quantity (with optional lower prices for larger quantity steps), a delivery way and day. Every supplier sees the current lowest price, never who bid it. A new bid must be lower by at least the minimum step. A bid in the last minutes extends the end (anti-sniping). The bid may never be above the reference shop price or the highest prices the households gave. No valid bid: the group does not happen, nobody pays, wishes wait for the next round.

**Households confirm and pay online.** After the auction the winning price goes to the households: automatic yes up to their highest price, otherwise asked, with a deadline. Payment by a hosted page of the payment provider: the money is **held** at yes, **taken** only when the order is placed, **paid out** to the supplier after delivery is confirmed (by the household's code, or automatically after a set time), minus Ertad's share. Problems: the household reports within a set time; clear rules give money back automatically from the held amount; only unclear cases go to the admin. A payment-provider interface with a built-in **test provider** (clearly marked, no real money, no real card numbers) for the demo and tests; a real Georgian provider is connected later.

**Revenue, all configurable, each can be switched off:**
- Commission: a percentage of each order, set per category, taken out of the supplier's payout. Suppliers see it before they bid.
- Supplier plans: Free (limited auctions per month, normal commission) and paid plans (more auctions, more areas, lower commission), billed monthly through the provider.
- Household membership (optional): a monthly fee with clear benefits, for example a part of the commission returned as savings or free door delivery paid from the commission. Shown with what it saved the household so far.
- The household always sees **one all-inclusive price** and what it pays in total. No fee line is needed, and nothing is charged that the household did not see before paying.

**Kept from version 1:** wishes in plain words (English and Georgian), groups with lit windows, subscriptions and baskets, savings against dated shop prices, households, notifications, the demo clock, the seeded demo, no false urgency, leaving as easy as joining until payment is taken.

**Removed from version 1:** the operator choosing offers and bargaining, Ertad's pickup points, packing, pick lists and collection codes run by Ertad, cash on collection, supplier links without accounts (suppliers now have accounts).

## Technical frame
Same stack, one backend project, one web app, local only (127.0.0.1:5090, PostgreSQL 5434). The database is changed by migrations; demo data is made again for version 2. The live auction updates without reloading (Server-Sent Events or short polling, whichever is simpler and testable). Bids are checked and ordered in the database so two bids at the same moment are both handled correctly. All seeded people, companies and prices stay made up. Agents never stop or restart the app on 5090; they use own copies on other ports.

## Team decisions since (not the owner's; reasons in `DECISIONS.md`)
The text above is the owner's and unchanged. Inside his lines the team decided: the money taken goes into the winning supplier's held account at the provider, so of the order money only the commission reaches Ertad, if a real provider can split (DECISIONS cycle 5, #1); Free has no monthly lockout but a fee per counted win above 5 a month (cycle 5, #6). The owner may take either back.

Version 5 (DECISIONS "Version 5, cycle 1"): a household is a **home** or a **business**; a **payer** abroad can pay for one household in Georgia; a **building captain** can be the one handover point of a building; **services** (per building or street, with a service window) and **seasonal events** use the same auction; categories become data; suppliers may take **early payout** for a fee; households' receipts can set shop prices; Ertad models provider fees and keeps a minimum commission per order, so two category rates rise (Food basics and Home and electronics to 4.5 %). Members still see one all-inclusive price and nothing of Ertad's earnings.
