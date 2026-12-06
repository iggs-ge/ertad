# Brief

Fixed decisions. `PRODUCT.md` and `TECHNICAL.md` work them out in detail and may not contradict them.

## The idea
1. A household says what it wants to buy: "10 kg potatoes every two weeks", "washing powder monthly, at most 25 GEL", "a 55 inch TV before New Year".
2. Ertad adds equal wishes in the same area together into one **group**.
3. It asks several **suppliers** for prices for the whole quantity, and bargains.
4. Every household sees the final price before it is bound, and says yes or has said yes in advance ("buy if it is at or below my price").
5. Ertad orders once, the supplier delivers once, households collect at a pickup point or get it at the door.
6. What a home needs again and again is a **subscription**: family food, cleaning, baby, pets. Skip, pause, change at any time.

## Who uses it
| Role | Wants |
|---|---|
| **Member** (household, often on a phone) | Spend less and think less about shopping. Trust. |
| **Supplier** (wholesaler, producer, shop) | Large sure orders, little work. Opens a private link from the email, no account needed. |
| **Operator** (runs Ertad, at a desk) | See demand, ask suppliers, bargain, choose, order, solve problems. Little manual work per group. |

## Must be in version 1
**Member**
- Onboarding: area, household size, what to save on; suggested starting basket.
- Say what you want: search the catalogue, or write/paste a list ("milk 4 l weekly, 2 kg rice"), also something not in the catalogue. Quantity, how often, highest price, needed by.
- Browse open groups: price now, price at the next step, how many households, what is missing, when it closes. Join in two taps.
- Group page: quantity steps and prices, progress, comparison with the normal shop price **with its source and date**, timeline, share link/QR to invite neighbours.
- Final offer: yes / no, or automatic up to my price. Clear until when it can be changed.
- Subscriptions: ready baskets (Family basics, Cleaning, Baby, Pets, Breakfast, Fresh fruit and vegetables) and own ones; next delivery, skip, pause, change quantity, cancel.
- Orders: status, pickup point and time slot or home delivery, collection code/QR, pay on collection, report a problem with one item, rate.
- Savings: saved this month and in total, by category, honest method.
- Household: other people in the home share the list. Notifications in the app. Home page that says what needs an answer today.

**Operator**
- Today: what waits for a decision. Demand board (wishes → groups, unmatched free text to map to the catalogue, merge or split).
- Request for prices to chosen suppliers (suggested by category and area), with a message preview, deadline, outbox with sent / not sent.
- Compare offers on the final price per unit for a member, at the present quantity and at the next steps; a recommendation with its reason.
- Bargain: counter-offer with a suggested target and text; history of all rounds. Never reveals the name of a competitor and never claims an offer that does not exist.
- Choose an offer → members answer → order → arrived → packed per household (pick list) → collected. Money per group: to collect, to pay, fee.
- Suppliers (categories, areas, reliability from real orders), catalogue, pickup points, problems and credits, numbers (households, saved, groups that worked).

**Supplier**
- Private link: what is needed, quantity, steps, delivery place and day. Give prices by quantity step, minimum, delivery cost, valid until. Answer a counter-offer. Say no with a reason. See the order when won, confirm it, set delivery day.

**System**
- A worker moves things in time: closes groups, ends deadlines, makes the wishes of the next subscription cycle, sends reminders. Runs the same when the app was off for days.

## Rules of trust
- No card payments and no real money in version 1: pay on collection. Nothing in the interface suggests otherwise.
- Every "you save" compares with a stored reference price that has a source and a date. No reference, no claim.
- No false urgency, no invented numbers, no dark patterns. Leaving is as easy as joining, until the order is placed.
- One price for all households in a group. The fee is shown.
- Unfinished steps fail safely: not enough households or no good offer → nobody owes anything, and the wish can wait for the next group.

## Technical frame
- One backend project `src/Ertad.Api`, one test project `tests/Ertad.Tests`, one `web/`. No microservices, no message bus, no CQRS library, no repository layer.
- Cookie sign-in with email and password; roles member and operator. Suppliers use long random links (only a hash is stored).
- Listens on 127.0.0.1:5090 only. PostgreSQL on 127.0.0.1:5434, database `ertad`, tests make their own `ertad_test_*` databases. Dev server of Vite 5183.
- Demo data: a setting `Demo:Enabled` (on in this local version) seeds a believable made-up neighbourhood in Tbilisi with members, suppliers (invented names), groups in every state, orders and a few months of savings, and shows a "Demo data" mark and one-tap sign-in as member or operator. Dates are relative to the day of seeding. There is a command to reset it.
- Email through SMTP only when configured; otherwise "not sent", with the supplier link to copy.
- Light and dark, 390 px to wide screens, keyboard and screen reader usable (WCAG AA), reduced motion respected.
