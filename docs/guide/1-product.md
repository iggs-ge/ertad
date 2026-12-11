# 1. The product

First of five guide documents. Start with [README.md](README.md) for the map, the state of version 5 and the words. Next: [2-business.md](2-business.md).

The exact rules, with numbers for every case, are in [../PRODUCT.md](../PRODUCT.md). This guide explains them in words. Where they differ, PRODUCT.md is right.

## What Ertad is

Ertad means "together" in Georgian.

A household says what it wants to buy, for example "10 kg potatoes every two weeks". Ertad adds the wishes of many households in the same neighbourhood together into one **group**. Suppliers compete for the group in a **live reverse auction**: they bid prices downwards, and the lowest price wins. The households pay online. The winning supplier delivers. Ertad keeps a share of each order, out of the supplier's payout.

Ertad is only the service in the middle. It never buys, stores, packs or delivers goods, and it never handles cash. Once it runs, the system moves everything forward by itself. The admin only keeps shop prices current and decides the few cases the rules cannot.

```mermaid
flowchart LR
    H1[Household] -->|wish| G[Group: one product,<br/>one area, one delivery day]
    H2[Household] -->|wish| G
    H3[Household] -->|wish| G
    G --> A[Live reverse auction]
    S1[Supplier] -->|bid| A
    S2[Supplier] -->|bid| A
    A -->|lowest price wins| P[Households pay online]
    P --> D[Winner delivers]
    D --> M[Winner is paid,<br/>minus Ertad's commission]
```

Ertad runs on one PC only (http://127.0.0.1:5090). All people, suppliers and prices in it are made up. Payments go through a built-in **test provider**: no real money moves, and no card or bank number is ever asked for.

**Version 5** adds twelve features the owner chose, so that Ertad serves more kinds of buyers (families abroad, small businesses, whole buildings) and more kinds of things (services, seasonal goods), and so that it looks and reads better. Eleven of them run in the app today, each with demo people who show it. Spoken wishes (11) are not built, by decision. The table in [README.md](README.md#where-version-5-stands) lists them. **Version 5.2** (11 Dec 2026) added no feature: it closed the points that testers found in the version 5 features, so this document describes the app as it is after 5.2.

## For whom

| Who | Example | What they want |
|---|---|---|
| **Household** | A family of four in a Tbilisi neighbourhood | One clear price that is lower than the shop. Little effort. Safe payment. Money back when something goes wrong |
| **Small business** (v5) | A cafe that needs 20 l of milk and 25 kg of flour every week | The same, for larger, repeating orders, with the supplier's invoice |
| **Payer abroad** (v5) | A son in Germany who pays for his mother's groceries in Tbilisi | Pay from abroad without sending cash; see what was bought, delivered and saved |
| **Building captain** (v5) | A neighbour at home in the evening | Take in the building's orders at one door; Plus for free in return |
| **Supplier** | A farm, a distributor, a wholesaler, a shop, a service company | Sign up in minutes. See demand in its products and areas. Win large, sure orders. Get paid without chasing anyone |
| **Admin** | The person who runs Ertad | Settings, numbers, and the few cases the rules cannot decide. No daily work |

## The roles

| Role | Signs in with | Can see and do | Never sees |
|---|---|---|---|
| **Member** (a person in a household) | Email and password | The own household, its wishes, orders and savings. The groups of its area: number of households, total quantity, price. Public supplier profiles. The supplier's phone for its own orders | Other households' names, addresses, phones or orders. The commission, its rate, or anything Ertad earns |
| **Payer** (v5) | Email and password | The list, orders, delivery states and savings of the one household it pays for; its own card, limit and claim record | That household's address, phone, members or delivery code. The commission |
| **Captain** (a member, v5) | As a member | As a member, and for its captain drops: flat label, product and amount of each neighbour's order | A neighbour's name or phone |
| **Supplier** | Email and password of its account | Auctions in its categories and areas: quantity, ceiling, lowest price. Its own bids, price list, orders and payouts. For its own orders: the household's name, and for door delivery the address and phone from 10:00 the day before delivery until the time to report problems ends | Who placed the other bids. The name of the winner when it lost |
| **Admin** | Email and password | Everything, read only. Changes settings, the catalogue, areas, seasons, shop prices, cases and suspensions | Nothing is hidden. But the admin never bids, never chooses a winner and never delivers |

A **visitor** without a sign-in sees the start page, "How it works", Help, the weekly prices, a shared group without household data, public supplier profiles, the **Sell** page for suppliers, and **Send groceries home** for a payer abroad.

A **business** (a cafe, a small restaurant, an office) is a household of the kind Business. It signs in and uses the app as a member, with larger amounts and a few extra rules (feature 4 below).

The server enforces all of this. A thing a person may not see answers as if it does not exist.

| Role | Navigation (in the app today) |
|---|---|
| Member | **Home, Groups, I want, My list, Orders**. Menu: Savings, Check a receipt, Captain (for a captain), Household, Payer (when someone pays for the household), Plus, How it works, Weekly prices, Help, Sign out. A bell for notices |
| Payer | **Home** (the household it pays for), **Orders, Savings, Card**. A bell |
| Supplier | **Auctions, Orders, Money, Profile**. Menu: Price list, Demand ahead (the forecast), Delivery list, Hand over, Problems, Help. A bell |
| Admin | **Overview, Cases, Suppliers, Catalogue, Areas, Seasons, Payments, Settings**. "Cases" is the only to-do list |

## What it looks like

Version 5 gave Ertad one look for every role, written down in [../../DESIGN.md](../../DESIGN.md): **a house in the evening, and the windows that are lit**. Each lit window is one household that joined. The house wall is aubergine, a lit window is lamp yellow, everything else is quiet. Warmth comes from the words and the drawings, never from discount colours: no countdowns, no red prices, no "only 2 left".

All pictures below are **from the app**: the version 5.2 build of 11 Dec 2026, on a fresh copy of the demo. Most show its first day; the demo was seeded on Fri 11 Dec, so the dates are three days later than in the story of [../PRODUCT.md](../PRODUCT.md) section 13 (seeded on a Tuesday): the story's delivery day S + 12 is Wed 23 Dec in these pictures and Sun 20 Dec in the story. The pictures of the captain's hand-on and the service visit were taken after the demo clock was moved to that delivery day, 21:00. Every page says "Demo data: people, suppliers and prices are made up".

### Household (Nino, on a phone, 390 px wide)

| Home | Pay or say no | My list |
|---|---|---|
| <img src="img/member-home.png" width="250" alt="Home: Green Hill, 25 households this week; one card: apples, last day to collect today at Kartli Fields shop, with code 416 751, See the order and Add to my calendar; 1 more needs you; next delivery a television from Bright Screen House on Wed 16 Dec with its code"> | <img src="img/member-pay.png" width="250" alt="Pay or say no: test payment, the card is only held; eggs 8.18 and milk 11.36, each 16 % below the shop price, Pay and No of the same size; already answered: bread flour, rice and sugar with Change"> | <img src="img/member-list.png" width="250" alt="My list: 2 prices need your answer, one Pay or say no button, pay until today 20:00, no answer means no; then wishes by delivery day with one sentence that joining binds nothing"> |
| The area header, then **one** card for what needs her first (the last day to collect her apples, with the code as a chip and "Add to my calendar"), the rest as one line "1 more needs you", then the next delivery | One short card per price: total, amount and price once, the comparison with the shop, **Pay** and **No** the same size. Answered items shrink to one row with "Change" | One "Pay or say no" for the prices to answer; the binding sentence once per delivery day |

| I want | Groups | An order |
|---|---|---|
| <img src="img/member-want.png" width="250" alt="I want: one field for one thing or a whole list, in English or Georgian, and Check it"> | <img src="img/member-groups.png" width="250" alt="Groups in Green Hill: search, category and sort; short cards with the shop price and when bidding opens"> | <img src="img/member-order.png" width="250" alt="Apples order: delivery code 416 751 for all Kartli Fields orders of this delivery at its shop; ready for pickup, collect by today 20:00"> |
| One field for one thing or a whole list. Search knows Georgian words also in Latin letters ("kartofili") | Short cards: the shop price first, when bidding opens, households and quantity. Below 3 households a card says "A few neighbours" | The delivery code as a chip and a QR code, one code for all her orders with this supplier that day |

| Start page | Home, dark | A new neighbour |
|---|---|---|
| <img src="img/start.png" width="190" alt="Start page: Buy together with your neighbours, Start and How it works, and the promises: suppliers compete, the price you see is all you pay, money is only held"> | <img src="img/member-home-dark.png" width="190" alt="Nino's Home in the dark theme, same content as the light one"> | <img src="img/keti-home.png" width="190" alt="Keti's Home: your first delivery about Wed 23 Dec, then every week on Wednesday; Write your list; Choose a basket"> |
| What Ertad does in one screen, one line from Ertad's own orders and a link to last week's prices | Every page has a light and a dark theme | A new household sees when its first delivery would come, and two ways to start |

### New in version 5, for households, payers, captains and businesses

| Share page | The share picture | Weekly prices |
|---|---|---|
| <img src="img/share.png" width="250" alt="Share page: Potatoes in Green Hill, 110 kg wanted together, bidding ends Thu 17 Dec 20:00, last time 1.53, shop 1.80, 13 households as lit windows; Join your neighbours; Copy, Copy text, Download picture; the preview shows once Ertad is on the internet"> | <img src="img/share-card.png" width="250" alt="Share picture: Potatoes, Green Hill, 110 kg, 13 households, bidding ends Thu 17 Dec 20:00, last time 1.53, shop 1.80, Ertad made-up demo data"> | <img src="img/prices.png" width="250" alt="Last week's prices in Green Hill, Mon 30 Nov to Sun 6 Dec: bread flour 1.36 against shop 1.60, 15 % less, 4 households; milk 2.89 against 3.40, 15 % less, 11 households"> |
| A public page per group: the households as lit windows, when bidding ends, the last price against the shop | Made by Ertad itself, 1200 × 630, for posting in Viber or Facebook groups | What an area paid last week beside the shop price of the same day; only rows with 3 or more households |

| Payer abroad (Dato) | Paid for (Tamar) | Check a receipt |
|---|---|---|
| <img src="img/payer-home.png" width="250" alt="Dato's page for Tamar's home, Green Hill, paid from abroad: 190.16 left of 200.00 in the last 30 days; You have no recovery code, Make a recovery code; milk held on his card at 2.84; potatoes 5 kg, Tamar not bound yet"> | <img src="img/tamar-home.png" width="250" alt="Tamar's Home: nothing needs you today; Dato Lomidze pays for your orders, up to 200.00 in any 30 days; groups in Green Hill with Firewood and its season"> | <img src="img/receipt.png" width="250" alt="Check a receipt: choose a photo; it stays on this computer beside the form; shop, day and lines to type"> |
| The household's window "paid from abroad", the limit left, the recovery-code notice (5.2), and each row in the payer's words | The household reads who pays and up to how much; it never sees the card | The photo stays in the browser; the household types the lines |

| Captain (Eka) | Captain's hand-on | A service visit | A business (Corner Cafe) |
|---|---|---|---|
| <img src="img/captain.png" width="190" alt="Your building: 14 Vine Street, 4 flats; free Plus this period: 4 of 4 neighbours, 316.68 of 300.00 handed on by their code; Reached: Plus is free for your next period; flats 15 and 17 do not count toward free Plus"> | <img src="img/captain-handon.png" width="190" alt="Deliveries to your door: White Cow Dairy, Wed 23 Dec 17-20, confirmed with your captain code at 18:05; flats 5, 7, 9 and 12, yoghurt 1 kg each, hand on by Fri 25 Dec 18:05, a Hand on button per flat"> | <img src="img/visit.png" width="190" alt="Boiler service: Done. Confirmed by your code at 11:00; Visit on Tue 22 Dec 10:00-14:00 from Warm Home Service; 58.00 per visit, 22 % below the shop price"> | <img src="img/cafe-home.png" width="190" alt="Corner Cafe's Home: River Side, next delivery White Cow Dairy, milk 20 l, 57.80, its code"> |
| The building, the free-Plus progress and its outcome | After the captain code, each flat's order with "Hand on" | Confirmed by the household's code before the work | A business uses the same Home, with larger amounts |

**Changed in version 5.2**

| Savings (Nino) | Plus, paid for from abroad (Tamar) | The payer's card and limit (Dato) |
|---|---|---|
| <img src="img/member-savings.png" width="250" alt="Savings: this month 6.09, in total 105.19 after Plus fees of minus 6.00; saved each month as bars; where it comes from by category"> | <img src="img/tamar-plus.png" width="250" alt="Plus: Not offered now. Orders your payer pays get no Plus return. Every order of your last 30 days was paid by Dato Lomidze, so Plus would return nothing on them. Plus is offered again once your household pays an order with its own card. Fee 2.00 per 30 days, 1.5 % back"> | <img src="img/payer-card.png" width="250" alt="Card and limit: foreign test card; limit for Tamar 9.84 used of 200.00 in the last 30 days; Stop paying for Tamar; Pay for another home"> |
| One total, the same as on Home, after the Plus fees paid | The reason comes first; Plus is not sold where it can return nothing | The limit that applies now; a recovery code can be made here too |

### Supplier (on a computer)

![Kartli Fields' Auctions: Next is potatoes in Green Hill, bidding opens Tue 15 Dec 20:00, Bid by price list; counted wins this month 0 of 5 without a fee](img/supplier-auctions.png)

**Auctions** (Kartli Fields): one **Next** card at the top with one button ("Bid by price list"), then the plan line ("Counted wins this month: 0 of 5"), live auctions and coming ones. Groups of the same area and day stand together as "One trip".

![Kartli Fields' auction page: potatoes in Green Hill, bidding opens Tue 15 Dec 20:00, the ceiling is fixed then, Bid by price list; 110 kg from 13 households; 43 kg would buy automatically at the ceiling](img/supplier-auction.png)

**One auction**: "Bidding opens …" (or the lowest price once it is live), the group's quantity and households, how much would buy automatically, the other groups of the same trip, the bids and the rules.

![White Cow Dairy's Auctions: milk in River Side, you lead, 32 l for 7 households plus 15 l maybe from businesses, not counted for the price](img/whitecow-auctions.png)

**A business amount that may not be paid** (White Cow Dairy): "+ 15 l maybe from businesses, not counted for the price". That is Hill Office's milk.

![Kartli Fields' Money: next payout 23.47 on Fri 11 Dec 20:00, waiting on a handover or a problem 6.45; Early payout off with its example from the last order](img/supplier-money.png)

**Money** (Kartli Fields, early payout off): the next payout first, in large type, then what waits on handover or problems, the early-payout switch with an example from its own last order, coming payouts by day and every order's money.

![White Cow Dairy's Money: next payout 12.40; Early payout on, fee 1 %, only goods confirmed by a household's or captain's code; coming payouts; what you owe](img/supplier-money-early.png)

**Early payout on** (White Cow Dairy, Pro, fee 1 %): who qualifies, what happens to a refund, and "What you owe".

![Mountain Root's Demand ahead: onions, potatoes and tomatoes in Green Hill, four weeks each as a range, for example potatoes from Mon 21 Dec 78-110 kg: 110 kg already wished in the coming group](img/forecast.png)

**Demand ahead** (Mountain Root, Pro): four weeks per product and area as a range. On Free the same page shows next week only ([picture](img/forecast-free.png)).

![Warm Home Service's Auctions: Next is boiler service, 14 Vine Street, bidding opens Tue 15 Dec 20:00, Bid by price list](img/service-auctions.png)

**A service supplier** (Warm Home Service): its groups are per building, here 14 Vine Street.

The **price list** and **Hand over with a code** are pictured in the supplier journey: [Bidding](#3-bidding) and [Delivery](#5-delivery).

### Admin (on a computer)

![Admin Overview: the demo clock at the top; 1 case needs you, 4 more answer themselves; after provider fees, a guess: 194.60 from 247.75 revenue less about 53.15 in fees; per order paid out 0.26; why groups stopped; Ertad's revenue by source](img/admin-overview.png)

**Overview**: cases first, then Ertad's revenue **after the guessed provider fees** (in total and per order) with "Why groups stopped" beside it (the number that hurts most when it grows: groups that ended with no bid), revenue by source, what households saved, and the numbers of a period. The demo clock ("One hour on", "One day on", "To the next event") is at the top of every admin page.

![Admin Cases: needs you (1): Honey, no recent shop price](img/admin-cases.png)

**Cases**: only what the rules cannot decide. "Needs you" comes first; cases that will answer themselves on a date are listed below with that date.

![Admin Seasons: Firewood and gas open now, 1 Sep to 31 Dec every year; Bottled water closed, next 1 Jun to 31 Aug 2027; Back to school](img/admin-seasons.png)

**Seasons**: the seasonal events. They open and close every year by themselves; the admin only changes them.

### Before and after the new look

| Before (version 3, 7 Dec) | After (version 5.2, 11 Dec) |
|---|---|
| <img src="img/before-member-home.png" width="250" alt="Version 3 Home: a long sentence with the code at its end, a Needs you card, a long delivery sentence"> | <img src="img/member-home.png" width="250" alt="Version 5 Home: area header, one card with a code chip, one line for the rest"> |
| <img src="img/before-member-pay.png" width="250" alt="Version 3 Pay page"> | <img src="img/member-pay.png" width="250" alt="Version 5 Pay page"> |

Measured at 390 px wide (heights in phone screens of 844 px; before from [../DECISIONS.md](../DECISIONS.md) "Version 5, cycle 1" decision 12, after from the close of review round 3 in [../HANDOFF.md](../HANDOFF.md)):

| Page | Before | After | What changed |
|---|---|---|---|
| My list | 6,471 px (7.7 screens) | 3.3 screens, first "Show more" at 2,175 px | The binding sentence once per delivery day, not on every row; one "Pay or say no" for the block |
| Notifications | 22,918 px (27 screens) | 3.5 screens, "Show more" at 2,084 px | 8 notices, then "Show more"; older than 7 days folded by week |
| Pay or say no | 534 words, "Pay for all" off screen | 1.8 screens; "Pay for all" fixed above the bottom menu | Deadline and total once, short cards, answered items as one row |
| Group card | 399 px | about 270 px | Shop price first, no delivery sentence on the card |
| Home | a code at the end of a sentence | 2.1 screens, one Due, code chips | One main action; other needs as one line |

Other changes everyone sees: text never smaller than 14 px, every button at least 44 × 44 px, light and dark themes, focus always visible, one main button per screen, a drawing per product family (no more honey with a milk picture), and every hour number in a sentence ("24 hours") taken from the Settings, so a changed setting changes every text.

The words used here (wish, group, ceiling, highest price, hold, take ...) are explained in [README.md](README.md#words).

## The journey of a household

This follows Nino, a made-up mother in Green Hill, through one order of potatoes. The numbers and dates are those of the worked example in [../PRODUCT.md](../PRODUCT.md) section 6: the auction opens Fri 18 Dec, delivery is Sat 26 Dec. The demo tells the same story dated from the day it was seeded.

```mermaid
flowchart TD
    A[Sign up and set up the household] --> B["Say what you want: 'I want'"]
    B --> C[Wish joins a group. Not bound]
    C --> D[Auction runs: the live price falls]
    D --> E{Price at or below my highest price<br/>and buy automatically on?}
    E -->|yes| F[Money is held on the card by itself]
    E -->|no| G[Asked to pay within 24 hours]
    G -->|pays| F
    G -->|says no or does nothing| X[Nothing held. Wish waits for the next group or ends]
    F --> H[Pay deadline: money is taken into the<br/>supplier's held account. Order placed]
    H --> I[Supplier accepts. Household gets day, way and delivery code]
    I --> J[Delivery: household gives the code]
    J --> K[48 hours to report a problem]
    K --> L[Supplier paid at the next 20:00.<br/>Saving counted; with Plus, money back]
```

The hours in this document are the default settings; the admin can change each of them, and every text follows.

### 1. First visit and sign-up

The start page says in one screen what Ertad does: suppliers compete for the household's order, the price shown is all it pays, money is held when it says yes and taken only when the order is placed. It shows one line from Ertad's own orders ("Last 30 days: 24 households in Green Hill paid on average 15 % less than the shop price", linked to the weekly prices) and when the first delivery would be ("Your first delivery: about Sun 20 Dec", the story's S + 12; the pictures, seeded three days later, say Wed 23 Dec). It shows up to three real groups.

The member creates an account and sets up the household in three steps: area, household size, what to save on. A ready basket is suggested. A one-time **recovery code** is shown after the household's first join or first saved list ("Your recovery code"), to print or save; it replaces a forgotten password without the admin. Other people in the home can be invited; they share the same list.

### 2. Saying what you want

On **I want** there is one field. The member types or pastes a list, like "potatoes 10 kg every 2 weeks, 2 kg onions". Search understands English and Georgian words, also Georgian written in Latin letters ("kartofili", "khakhvi"). Size, brand and pack words are ignored. A word that only starts a product name ("bread" for Bread flour) is shown as "Did you mean Bread flour?" and must be chosen; a guess never offers automatic buying. Something that is not in the catalogue is kept as free text, for the admin to match; after 7 days without a match it is answered by itself.

"Check it" shows each row. Each row offers, not ticked: **"Buy automatically up to 1.80 (shop price, 10 Dec)"**. Without a recent shop price, the member types a limit. Ticking needs a saved test card. One line explains what it binds: the money is held when the price is at or below the limit, and the member can still say no until the pay deadline.

That limit is the household's **highest price**. Nino's potatoes come from her subscription "My 2-week list", with buy automatically at most **1.60**.

### 3. The wish finds a group

The wish joins the group of its product, area and delivery day. If no group exists, a new one is made. The wish says plainly: "Waiting for a group. You are not bound." or "You are not bound yet."

Members see each group on **Groups**: the shop price, when bidding opens, how many households and the total quantity, and the last price paid. A group too small for a supplier's trip waits and says so: "about 16 kg more. Share it?" **Share** opens the group's share page (see [Share cards](#6-share-cards-for-viber-and-facebook-groups)).

### 4. The auction

The auction opens by itself 48 hours before the group closes. The live price updates on screen within 5 seconds. The member sees the ceiling ("Never above 1.60"), the number of bids and the lowest price. It does not see a supplier's name until the end.

A bid in the last 5 minutes moves the end to 5 minutes after that bid (never more than 60 minutes past the planned end), so nobody wins by bidding at the last second. In the example the auction ends at 20:02 instead of 20:00. Kartli Fields wins at **1.31 per kg**.

### 5. Paying

- Nino had "buy automatically" up to 1.60. 1.31 is lower, so **13.10 is held** on her saved test card by itself. She can still change to no until the pay deadline.
- Keti, a neighbour without a saved card, is **asked**: "1.31 per kg, 13.10 in total. Pay until Mon 21 Dec, 20:02 to say yes. No answer means no."

Paying opens the test provider's page with "Approve (test)" and "Decline (test)". "Pay" and "No" are the same size. At the button the member reads the exact total and one line: held on the card now, taken at the pay deadline, back if not delivered. "What happens to my money" opens the full text: until delivery the money waits in the supplier's held account at the payment provider, not with Ertad (true of the test provider; a real provider must split, not yet confirmed).

Paying twice cannot happen: a second approved payment for a row already held holds nothing and says so ("Nothing was held for this payment."). When no price is waiting, the page says "Nothing to pay now" and when the next price comes.

A household that says no, or does nothing, pays nothing. A one-time wish then waits for the next group, if "Keep my wish for the next group" is ticked (the default). A subscription item goes on next time. After paying by hand, a subscription item offers "Next time buy automatically up to this price", so the household need not answer every week.

### 6. The order

At the pay deadline (24 hours after the auction ended) the money is **taken** and the order is placed. Most suppliers accept automatically, so the member reads at once: "Ordered. 13.10 paid. Kartli Fields brings it on Sat 26 Dec, 17–20."

The order page shows the **delivery code** and its QR code. There is one code per **drop**: all of a household's orders with one supplier on one day, in one window or at one pickup point. Nino's potatoes and onions from Kartli Fields share one code.

Before the auction, the member sees a window of three days ("Delivery between Thu 24 and Sat 26 Dec"). The exact day comes from the winning bid. "Add to my calendar" saves deadlines and delivery times to this computer's calendar.

### 7. Delivery

| Way | What happens |
|---|---|
| **Door** | The supplier comes in its time window. The member gives the code; the supplier ticks what it hands over, and the screen shows it in large print for the member to read. If nobody is at home, the supplier tries once more the next day. After a second miss, the order is "Not collected" and the money is not returned |
| **Pickup** | The supplier marks the order "Ready for pickup" at its own pickup point. The member collects until the end of the delivery day + 2 days (moved to the next open day if the point is closed). A reminder comes at 10:00 on the last day. Not collected means the money is not returned |
| **Collect from my captain** (v5) | The supplier brings the building's orders to the captain's door; the captain checks each flat's amount, gives the captain code, and later hands each order on with the neighbour's own code |
| **Visit** (v5, a service) | The worker comes in the chosen window and asks for the household's code on arrival, before starting |

Door and pickup cost the same. If the supplier hands over without the code, the member is asked "Did you get it?". Without an answer, the order is confirmed by itself after 48 hours.

### 8. Problems and money back

For 48 hours after delivery the member can report a problem: missing, damaged, wrong, bad quality, or not received. The supplier has 24 hours to answer.

| The supplier | Result |
|---|---|
| Accepts, or does not answer in 24 hours | The price times the amount concerned is refunded, by itself |
| Offers a part ("1 kg of the 2 kg") | The member accepts in one tap, or by not answering in 24 hours. If the member says no, the claim is disputed and never ends below the part |
| Disputes | The admin may decide within 3 days, but nothing waits for the admin. Otherwise the household's **claim record** decides: refunded disputes in the last 90 days. 0 or 1 → the claim is refunded in full; 2 → half; 3 or more → nothing. A supplier that lost disputes to 3 or more households in 90 days has its disputes refunded in full |

The problem form states this rule before sending. Nino reports 2 kg rotten. Kartli Fields accepts. **2.62** goes back to her card.

After the 48 hours no problem can be reported in the app. The household's own route is then a card dispute at its bank; Ertad sends the order's delivery record to the provider by itself. How these rules stop cheating is in [5-trust-and-safety.md](5-trust-and-safety.md).

### 9. After the report time

At the first 20:00 after the 48 hours end, with no problem open, the supplier is paid. At that moment the member's **saving** is counted: (shop price − price) × amount kept = (1.80 − 1.31) × 8 = **3.92**. Nino has **Plus**, so 1.5 % of what she kept comes back to her card: **0.15**.

The **Savings** page adds every saving up. Home and Savings show the same one total; with Plus it is counted after the Plus fees paid ("105.19 ₾ in total, after Plus fees"), so a household is never told it saved more than it did. A refunded order shows no saving.

Within 14 days the member can rate the supplier from 1 to 5 stars.

### Subscriptions

A subscription is a repeating list: every week, 2 weeks or 4 weeks. It makes a wish for each of its delivery days by itself. The member can skip one delivery, pause, change or cancel at any time. With "buy automatically" it needs no answer each week.

## The journey of a supplier

This follows Kartli Fields, a made-up farm.

```mermaid
flowchart TD
    A["Opens the 'Sell' page: sees live demand"] --> B[Signs up: company, 9-digit code,<br/>categories, areas, delivery ways]
    B --> C[Connects a payout account at the test provider:<br/>its held account]
    C --> D[Bids at once, by hand or with a price list]
    D --> E{Lowest at the end?}
    E -->|no| L[Lost. May still be offered the order<br/>at the winning price if the winner fails]
    E -->|yes| F[Households pay within 24 hours]
    F --> G[Order placed and accepted automatically]
    G --> H[Delivers on its day: types each drop's code]
    H --> I[48 hours for problems]
    I --> J[Daily payout at 20:00:<br/>kept minus commission]
```

### 1. Finding Ertad

The public **Sell** page ("Sell to many households at once") explains how it works, that a commission per category comes out of the payout, and the plans. It shows the demand now, from real groups: open groups and their households per area and category, and groups that stopped in the last 30 days because no supplier bid. It shows no prices and no commission rate.

### 2. Sign-up

The supplier enters: company name, Georgian identification code (exactly 9 digits), contact person, email, phone, password, categories, areas (at most 2 on Free), and delivery ways. A delivery way is door delivery (with a usual time window), its own pickup points (name, address, open days and hours), or both; a supplier of services only gives none, because its bids name visit windows instead. Before "Accept and start" it reads the commission rules, the plans, when payouts come, that the money waits at the payment provider and not with Ertad (true of the test provider; a real provider must split, not yet confirmed), the refund rules and the suspension thresholds. Version 5 adds the term "No direct deals with households met through Ertad".

It then connects a **payout account** on the test provider's page. That account is its **held account**: money taken from households waits there until payout. Ertad stores only a reference, never bank numbers. Now it can bid at once, also in auctions that are already live. It starts on the **Free** plan.

A new supplier has an **order limit** until it has a short record (3 deliveries of 50.00 or more, or 3 or more deliveries worth 150.00 together): its open bids and orders may be worth at most a limit per category: 300.00 in most, 3,000.00 in Home and electronics and in Fuel and water, 1,500.00 in Home services, 1,000.00 in Feasts and school.

### 3. Bidding

**Auctions** starts with one **Due**: the next thing to do, with one button (an order to accept, the soonest live auction, or the next opening). Then the groups of its categories and areas: coming, live, and ended in the last 7 days. Each shows the product, area, delivery day, households, quantity, how much of it buys automatically, the ceiling, the lowest price, and whether its own bid leads. A business amount that is not sure to be paid is shown apart, for example "+ 15 l maybe from businesses, not counted for the price". Groups of the same area, category and day form **one trip**, so a supplier can win them together and deliver them in one drive.

The bid form asks:

| Field | Meaning |
|---|---|
| Price per unit | All-inclusive: goods, delivery, taxes and commission |
| Up to 3 quantity steps | "From 160 kg: 1.35". A lower price for a larger quantity |
| Minimum to deliver | Optional. Below it, nothing is ordered |
| Delivery day | Two days before the group's day, one day before, or the day itself |
| Delivery way | Door, one of its pickup points, or both. For a service: 1 to 3 service windows with the most visits in each |

The form shows the highest price allowed now, the commission rate with its minimum ("5 %, at least 0.15 per household order"), and for the present quantity the total, the commission and the payout. A bid that breaks a rule is refused with the reason, for example "Your price must be 1.31 or lower". A bid far below the lowest price asks once: "You bid 1.04, 28 % below the lowest price 1.45. You cannot take this back."

During the live auction the supplier sees the bid history as prices and times, never names.

A **price list** saves the work: per product and area, a secret limit. When an auction opens, the row bids by itself, and each time it is outbid it bids again just under the lowest price, never below the limit. With no bid yet, a row opens at the ceiling, or at the last winning price of the product in the area within 90 days if that is lower; so a lone row wins at that price, not at its limit. It binds like a bid by hand.

![Price list (from the app): Kartli Fields' one row, onions in Green Hill, limit 1.10 per kg, door 17–20 on the delivery day, switched on](img/supplier-price-list.png)

### 4. Winning and the order

At the end, the lowest bid wins. Losers read "Another supplier won at 1.31", never the winner's name. After the households have paid, the order arrives. With "Accept my won orders automatically" on (the default) it is accepted at once.

The supplier sees a delivery list: each household's name, its orders and amounts, and the way; for door delivery the address, phone and window from 10:00 the day before. It prints well and works on a phone. A captain drop is one stop with lines per flat, an order of a payer says "Paid from abroad", and a business order says "Issue your invoice to: Corner Cafe, ID 4xxxxxxxx".

If the supplier cannot deliver, it presses "I cannot deliver". This counts against its record. The order is offered to the next-lowest bids at the **winning price**, at most two offers. If nobody takes it, the households get all their money back.

### 5. Delivery

At handover the supplier types the drop's code or scans its QR code, then ticks each order it hands over. It can enter a smaller amount if it hands over less; the household then gets the difference back. Orders left unticked get a new code. Other buttons: "Handed over without code", "Nobody at home", and for pickup "Ready for pickup".

![Hand over with a code (from the app): one field for the 6-digit delivery code, read out or scanned from the QR code, and Find the delivery](img/supplier-handover.png)

### 6. Payout

Every day at 20:00 the supplier gets one payout for all its orders whose 48-hour report time has ended and that have no open problem. Per order: **amount kept − commission**, and the commission is at least 0.15. In the example: 13.10 − 2.62 refund = 10.48 kept; commission 5 % = 0.52; payout **9.96**. What the supplier owes comes off first: extra-win fees on Free (3.00 per counted win after the 5th in a month) and card disputes after payout. The first 20:00 after the report time is 2 days after the household's code, on a captain drop 2 days after each neighbour's hand-on (which may come up to 48 h after the captain code, so up to about 2 days later), 4 days after a handover without code, and 3 days after the last collect day when the goods were not collected; a day later when the report time ends after 20:00. **Money** opens with the next payout in large type and shows coming payouts by day and every order's money.

### 7. Record and suspension

Each supplier has a public profile: orders delivered, on-time %, average rating and texts. Below 3 orders it says "New supplier". On-time % counts both late and missed supplier orders, so a supplier whose visits were not done cannot show 100 %. The supplier's own record names both ratings in one sentence: "Rating: 4.7 over your last 10 rated orders; households see 4.7 from 82 ratings in all. Below 3.0 over the last 10, with at least 5 ratings, suspends you." Each count of the record (missed, late, disputes) is said once, with what would suspend it.

A supplier is suspended for 30 days by itself when, in the last 90 days, it reaches:

| Threshold | |
|---|---|
| 2 missed supplier orders | Missed: passed on, not delivered, or a non-delivery claim refunded against it |
| 3 late of its last 10 supplier orders | Late: delivered after its delivery day |
| An average rating below 3.0 over its last 10 rated orders | Needs at least 5 ratings |

It gets a warning one step before. While suspended it cannot bid, and it sees why and when it ends. Orders it already accepted must still be delivered. A card-dispute debt not repaid within 30 days also stops new bids until it is paid. Fairer thresholds for large suppliers and for ratings are designed but not built yet; see [5-trust-and-safety.md](5-trust-and-safety.md#fair-records-for-suppliers).

## The new features of version 5

Each feature below: what it is for, how it works for each person, and how the demo shows it. All eleven run in the app; spoken wishes are not built. The money of each one is in [2-business.md](2-business.md#the-money-of-the-new-features), and how each is protected against cheating in [5-trust-and-safety.md](5-trust-and-safety.md).

The demo dates below are those of the demo story in [../PRODUCT.md](../PRODUCT.md) section 13 (seeded on Tue 8 Dec). A demo seeded on another day shows the same story moved by the same number of days.

### 1. Payer abroad: "Send groceries home"

**For:** a family member abroad who wants to pay for a home in Georgia without sending cash.

```mermaid
flowchart LR
    D["Dato (payer, abroad)<br/>own sign-in, foreign card"] -- "link accepted<br/>by both sides" --> T["Tamar's household<br/>in Green Hill"]
    T -- "wishes, subscriptions" --> G[Groups and auctions as usual]
    G -- "automatic yes held<br/>on Dato's card, within his limit" --> D
    S[Supplier] -- "delivers; Tamar gives<br/>her own code" --> T
    D -. "sees orders, deliveries,<br/>savings; never the code" .-> T
```

- **Linking.** The household invites a payer from Household ("Someone pays for us from abroad"), or the payer signs up at **Send groceries home** and invites a household by a member's email. The other side accepts; until then nothing is shared. A payer may pay for more than one household, each by its own link. Either side ends the link with one tap. Then holds of orders not yet placed are let go and those rows ask the household again, with their normal deadline: "Dato no longer pays for you. Milk 2 l: pay 3.40 by Tue 15 Dec, 20:00, or it is not bought."
- **One waiting link at a time.** While an invitation waits, the household's button reads "Withdraw the invitation" (the payer's: "Decline the offer"), and no second link can be made. Withdrawing a link that nobody accepted shares nothing and lets nothing go.
- **Recovery code.** A payer abroad gets no email, so its recovery code is its only way back in after a forgotten password. A new payer sees the code once at the top of every payer page until it taps "I saved it". A payer without a code reads "You have no recovery code" on its pages and can make one there or on **Card**.
- **Card and limit.** The payer saves a card on the test provider's page, marked "Foreign test card", with a "3-D Secure (test)" step. It sets a monthly limit per household. A new payer may have at most 150.00 taken in 30 days, over all the homes it pays for, until 2 of its deliveries were confirmed by the household's code with no dispute. The Card page shows the limit that applies now: "While you are new: 0.00 ₾ used of 150.00 ₾", and the payer's own higher limit only once it applies.
- **Paying.** The household's automatic yeses are held on the payer's card while what was taken and held in the last 30 days stays within the limit. Above it the row is asked, and the payer (on its own Pay page for that household) or the household (with its own card) can pay. The household reads "Paid by Dato Lomidze" (the payer's name) and never sees the card; the payer's order page reads "Paid by you". Refunds go to the payer's card. When the household has said no to a row, the payer cannot pay over it: "Tamar's home said no. Nothing is held. The wish waits for the next group."
- **What the payer sees.** The household's name and area, its list (it may add wishes and subscriptions; the household sees them as "Added by Dato" with Remove until the money is taken), orders with states ("Confirmed by code at 18:10", never the code), savings, and one line a month: "December: you sent 84.20 ₾ and saved 12.40 ₾." Never the address, phone, members or delivery code. The household, not the payer, reports problems. If the payer's bank opens a card dispute, the household's order page names the payer as the one whose bank opened it, so the household does not read it as its own.
- **What the supplier sees.** "Paid from abroad", and nothing else.
- **Plus.** Orders paid by a payer get no Plus return (foreign card fees leave no room for it). So the household's Plus page counts only orders paid by its own card, says "Orders your payer pays get no Plus return", and does not offer Plus at all when the payer paid every order of the last 30 days: it reads "Not offered now" with that reason first, and "Plus is offered again once your household pays an order with its own card". The server refuses such a join too.
- **Demo.** Dato Lomidze pays for Tamar Lomidze in Green Hill, limit 200.00 per 30 days, no longer new. Tamar's 5 kg of the story's potatoes are held on his card; signed in as Dato you see "Sun 20 Dec, 17–20 at Tamar's door" and what he sent and saved this month.

### 2. Group buying for services

**For:** a building or a street that needs the same service at the same time: boiler service before winter, window cleaning, pest control.

- A category **Home services** (kind Service) with three products: Boiler service and Window cleaning, grouped per **building**, and Pest control, grouped per **street**. A service group needs at least 3 households. The building comes from the household's address fields (street, number, flat), so "14 Vine St" and "Vine street 14" are one building. A household without an address and phone is asked for them in place when it joins.
- The bid names 1 to 3 **service windows** (a day from D − 2 to D, at most 4 hours each) with the most visits in each, instead of a delivery way. A household picks a window when it says yes; an automatic yes takes the first window with room, in the order the wishes joined. When all windows are full, every row still asked ends at once as a No that keeps the wish: "This supplier can visit 12 homes. Your wish waits for the next group." It has no Pay button, so nobody is asked to pay for a visit that cannot be booked. A booked household can change to another window with room. A bid's money line counts only the visits its windows have room for ("At 7 visits (your windows' room; 8 visits wanted)").
- By 10:00 the day before, the supplier names the worker's first name, shown only to that household ("Giorgi from Warm Home Service comes Sat 19 Dec, 10:00–14:00.").
- **The code comes first.** The visit card says "Have your code ready: the worker asks for it before starting." The worker types it on arrival: "Arrived by your code". After that "No one came" is no longer possible, and bad work is reported as "Not finished" or "Done badly". A household that does not give its code is not at home for the visit: "Nobody at home", a second visit the next day in the same hours, and a second miss is not refunded. The supplier's row then reads "Nobody home twice", not "Missed", because the miss is the household's.
- **Words of a visit.** A coming visit is listed under "Visit at your home" on Orders and as "Next visit" on Home. After the visit the order page keeps the history line "Visit on Sat 19 Dec, 10:00–14:00. Worker: Giorgi." A service group never offers "Collect from my captain" and never shows the captain sentence: captains do not hand on visits.
- Services have no shop price. The admin stores a **reference price** with source and date, usable for 180 days. Without one, each wish must give its own highest price.
- No early payout for services: work cannot be taken back like goods.
- **Internet and mobile plans** are not in this version: they are monthly contracts billed by the operator, with no one-time handover to confirm with a code.
- **Demo.** Warm Home Service and the boiler group of 14 Vine Street: 6 households, reference price 75.00, ceiling 71.25; its price list bids 58.00 when the auction opens, window Sat 19 Dec, 10:00–14:00. Eka's own visit reads "Confirmed by your code at 11:00: boiler service 1 visit" and "Done."

### 3. Seasonal staples

**For:** things a home buys once a year, together: firewood and gas before winter, bottled water in summer, school things, feast food.

| Event (seeded) | Open | Products |
|---|---|---|
| Firewood and gas | 1 Sep – 31 Dec | Firewood (per m³), Gas cylinder refill |
| Bottled water | 1 Jun – 31 Aug | Bottled water (pack of 6 × 1.5 l) |
| Back to school | 15 Aug – 15 Sep | School supplies set |
| Easter feast | 21 days before Orthodox Easter until the day before (the app computes Easter) | Paska bread |
| New Year feast | 1 – 31 Dec | Churchkhela |
| Grape harvest | 1 Sep – 31 Oct | Wine grapes |

Firewood, gas and water are in the category **Fuel and water**, the feast and school products in **Feasts and school**, wine grapes in Fresh fruit and vegetables. Outside its event a product reads "Opens on 1 Sep", and a wish for it waits and binds nobody. Inside it, groups form on the area's normal delivery days and close by the normal rule (D − 6), never earlier, so money is never held longer before delivery than for any other order. Seasonal groups carry the event's name as a mark. When the event ends, waiting wishes ask "The season is over. Keep your wish for next year?". The admin only changes events on the **Seasons** page; they open and close every year by themselves.

**Demo.** Firewood and gas and New Year feast are open on the demo's first day. Firewood in Green Hill: 7 households, 14 m³, shop price 180.00, ceiling 171.00, and Forest Edge Wood's price list bids 171.00 when it opens. Churchkhela: 4 households, 6 kg, Sunny Pantry's price list bids 30.40.

### 4. Small businesses buying together

**For:** cafes, small restaurants and offices that need larger, repeating amounts.

- At sign-up (or in Household) the household is **Home** or **Business**. A business gives its company name and 9-digit code, and its usual order size instead of people. It may wish up to **10 × the most per household** of a product.
- **Large amounts must be real.** A business amount counts in the quantity suppliers bid on only while it is sure to be paid, and once it counted and is a Yes at the auction end it is **bound**; suppliers see the rest apart, as "maybe" (the exact conditions: [5-trust-and-safety.md](5-trust-and-safety.md#a-business)). The join form says it before: "Your 100 kg counts for the price. When bidding ends and your card holds it, you cannot lower it or say no."
- In the ceiling a business counts like one typical household (the median rule), so its size can lower the price through quantity steps but never lift it.
- The supplier's delivery list says "Issue your invoice to: Corner Cafe, ID 4xxxxxxxx". Ertad makes no tax documents; each order page has "Print statement".
- **Business Plus**: 10.00 per 30 days, the same 1.5 % back, capped at 50.00 per period.
- **Demo.** Corner Cafe in River Side buys 20 l of milk and 25 kg of bread flour each week on automatic yes, with Business Plus; its 20 l count as sure in the milk auction. Hill Office has a card but no address or phone: its counted 15 l were not bought for that reason, so its next 15 l show to White Cow Dairy as "maybe".

### 5. Building captains

**For:** a building where one neighbour is at home in the evening. The supplier drives to one door instead of five, so over time bids can be lower.

```mermaid
sequenceDiagram
    actor S as Supplier
    actor C as Eka (captain, flat 3)
    actor N as Neighbour (flat 7)
    S->>C: one stop: all orders of the building that chose "Collect from my captain"
    C->>C: checks each flat's amount
    C->>S: captain code
    Note over S: the supplier's part is done: it counts for its record and early payout. The payout waits for each neighbour's hand-on
    N->>C: comes by within 48 h, gives her own code
    C->>C: types it: "Handed on by your code"
    Note over N: her 48 h to report problems start now
```

- A home household with an address and flat may become its building's captain, one per building ("Be the captain of 14 Vine Street"). Before starting it reads what it takes on: receive the neighbours' orders in the supplier's window, check each flat's amount before giving the captain code, hand them on with their codes within 48 hours.
- Neighbours see **"Collect from your building's captain (flat 3)"** next to door and pickup, with the sentence: "If your captain does not hand it on, a refund depends on your captain, not on Ertad or the supplier."
- The captain sees flat label, product and amount only, never names or phones. The supplier sees the captain's name, address and phone only.
- **Her page and Home.** Her captain page names each flat once, with its orders under it and one "Hand on" per order. Home names every captain drop of the next day with its own captain code ("Sun 20 Dec: 2 captain drops. White Cow Dairy: … captain code …. Mountain Root: …"), so she gives the supplier the right code.
- **Captain not at home.** The neighbours are told at once ("Your captain was not at home. Second try tomorrow, 17–20. Want it at your own door instead?") and can switch to their own door. After a second miss they get a full refund from Ertad's commissions, and the supplier, who came twice, is paid with no missed mark.
- **Free Plus by rule**: the next period's Plus is free when at least 4 other households of the building, each with its own card and flat and at least 2 earlier orders confirmed by its own code in 2 different weeks, had orders handed on with their own code worth 300.00 or more together. The captain page shows the progress: "3 of 4 neighbours, 214.00 of 300.00 ₾", and once both goals are met "Reached: Plus is free for your next period." When two households share a flat or a card, the page says so by flat only: "Flats 15 and 17 do not count toward free Plus".
- **The role ends by itself** after repeated captain claims, drops without any neighbour's code, or drops where the captain was not at home twice (the counts: [5-trust-and-safety.md](5-trust-and-safety.md#a-building-captain)). Neighbours then go back to their own door and are told ("Your order of potatoes for Sun 10 Jan comes to your door, 17–20."). Free Plus already earned stays.
- **Stopping.** "Stop being captain" is one tap. Drops already ordered still come to her: her captain page stays, with the captain code and the hand-ons, until every such drop is done. If she starts again, what happens to those older drops counts on the new role, so stopping and starting cannot wipe a record.
- **Demo.** Eka Beridze, flat 3 of 14 Vine Street, captain with 4 neighbours (flats 5, 7, 9, 12); free Plus earned for this period (4 of 4 neighbours, 316.68 of 300.00). Two more households, on flats 15 and 17, collect their milk from her but do not count toward free Plus: one shares a flat with a neighbour, the other a card. On the story's delivery day her drop is confirmed with the captain code at 18:05 and she hands on with each neighbour's code.

### 6. Share cards for Viber and Facebook groups

**For:** neighbours inviting neighbours where they already talk.

Share on a group page opens a public share page (`/s/` and a code). It shows the product's drawing, the area, the households as lit windows (only from 3 households: below that "a few neighbours"), when bidding ends, and the last price against the shop price. It has "Copy link", "Copy text" (one line for a chat) and "Download picture". The picture is made by Ertad itself (1200 × 630, turned into a PNG by the browser) with product, area, quantity, households, when bidding ends and the prices; no outside service is called, and it names no household and no supplier. The product drawing is not in the picture yet ([the picture](#new-in-version-5-for-households-payers-captains-and-businesses)). A visitor's "Join" goes through sign-up and back to the group.

Not yet: the automatic preview when a link is pasted in Viber or Facebook. That needs Ertad on a public address on the internet, and we are in building mode. Until then the dialog says "The preview shows once Ertad is on the internet. Until then, post the picture with the link."

### 7. Public weekly prices

**For:** an honest answer to "what would it cost me, compared with what?".

`/prices`, open to everyone: per area and product, what households paid on average last full week (Monday to Sunday, weighted by the amount kept), beside the newest shop price of that week (at most 45 days old) and "16 % less". Only from Ertad's own orders, only goods, only rows with 3 or more households, and no names of households or suppliers. The start page shows one line from the same data and links to it. Without enough households it says "No product had 3 or more households last week."

### 8. Demand forecast for Pro suppliers: "Demand ahead"

**For:** suppliers who plan stock and staff ahead.

Per product, area (for a service: building or street) and week, the next 4 weeks as a **range**: "40–55 kg, from 9 subscriptions". The low end is what subscriptions with automatic yes and a saved card are likely to pay, judged by the share that was really paid in the last 4 rounds. The high end is all subscription amounts due plus the average one-time quantity of the last 4 rounds. A week with a coming group uses what is already wished in it: "50–80 kg: 80 kg already wished in the coming group, plus 1 subscription". Paused subscriptions count from their resume date. No household data: a week with fewer than 3 households reads "Too few households to show a number". On Free the supplier sees only next week's high number ("up to 9 kg for deliveries from Mon 14 Dec") with "Pro shows 4 weeks with a range".

**Demo.** One tap "Mountain Root, Pro supplier: demand ahead" shows potatoes in Green Hill over 4 weeks.

### 9. Early payout for a fee

**For:** a supplier that needs its money sooner.

A supplier switches it on in **Money**. Then for an order **confirmed by the household's or the captain's code**, 80 % of its payout is paid at 20:00 of the handover day, in that day's payout. The rest and the commission wait until the report time ends, so refunds still have money to come from. Fee: 1.5 % of the order payout (Pro 1.0 %), taken from the rest.

Before switching on, Money shows the supplier's own example from its last order, for instance "Paid tonight at 20:00 instead of Mon 28 Dec: 9.95 now, 2.30 on Mon 28 Dec (fee 0.19)." (Nino's potatoes of the worked example if nothing were refunded; with her 2 kg refund see [2-business.md](2-business.md#early-payout)).

Only a supplier with a record qualifies, and only for goods confirmed by a code; the full list is in [5-trust-and-safety.md](5-trust-and-safety.md#early-payout).

When an order does not qualify, Money says why. A refund after an early payout reaches the household in full at once: first from what the order still holds, the rest fronted from Ertad's own balance. The supplier then owes that rest off its next payouts ("Early payout settled, Potatoes: −0.14"). What a real provider must support for this is in [2-business.md](2-business.md#early-payout).

**Demo.** White Cow Dairy (Pro) has early payout on; one of its milk orders had 1 l refunded after its early payout, so its Money shows an "Early payout settled" line. Kartli Fields has it off.

### 10. Receipt photo: "Check a receipt"

**For:** a household that wants to see what it would have saved, and for Ertad, shop prices without the admin.

The household chooses a photo of a shop receipt (or takes one). The photo is shown in the browser beside a short form and **never sent or stored**: "Your photo stays on this computer. Only the prices you typed are saved, without your name." It types the shop, the date, and each line (product, amount, price paid). Per line Ertad shows what the area paid in its last group of the last 90 days ("Here on Sat 12 Dec: 1.31 ₾ per kg. On 3 kg you would have saved 1.47 ₾.", or "Not in a group yet"), with "Wish for it" and "Add to my subscription", and a total. "Save prices" keeps each line as a **shop-price report**.

The median of reports of the last 45 days from 3 or more different trusted households can become a product's shop price, shown as "Households' receipts, 4 households". It counts only while it is within 25 % of the admin's own latest price; further away it becomes a case for the admin. Services never take a price from receipts.

**Why the app does not read the photo itself:** a text reader that runs on this PC (for example Tesseract in the browser) needs its English and Georgian language data bundled, tens of MB, and reads thermal receipts poorly enough that every line would have to be checked by hand anyway (both unverified). A price that sets ceilings must be one a person confirmed. A cloud reader would send the photo off the PC, which the owner ruled out.

**Demo.** The onions shop price comes from 4 Green Hill households' receipts. In the story Keti types potatoes, 3 kg, 5.40 and reads "Here on Sun 29 Nov: 1.53 ₾ per kg. On 3 kg you would have saved 0.81 ₾."

### 11. Spoken wishes (not built, decided)

Chrome's built-in speech recognition sends the audio to a speech service outside the PC, and on-device recognition for Georgian is unverified. A local model in the browser (for example Whisper) needs a large model bundled, and its Georgian is unverified. Both break the owner's rule "only if no audio leaves the PC" or cannot be checked now. It comes back when a local model with checked Georgian exists ([../DECISIONS.md](../DECISIONS.md) "Version 5, cycle 1", decision 11).

### 12. The new look

Shown [above](#before-and-after-the-new-look). The rules behind it are criteria G-13 to G-18 of [../PRODUCT.md](../PRODUCT.md): one job and one main action per screen, long lists that end, every time number from the Settings, readable and reachable (14 px text, 44 px targets, focus, screen-reader names, AA contrast in light and dark), pictures that fit the product, and the privacy minimum on public pages.

## A normal week

Delivery day Saturday:

```mermaid
flowchart LR
    A["Sun 20:00<br/>Subscriptions<br/>make wishes"] --> B["Fri 20:00<br/>Auction opens"]
    B --> C["Sun 20:00<br/>Auction ends,<br/>joining ends"]
    C --> D["Mon 20:00<br/>Pay deadline.<br/>Money taken,<br/>order accepted"]
    D --> E["Thu, Fri or Sat<br/>Delivery on the<br/>bid's day"]
    E --> F["+48 h<br/>Report time ends"]
    F --> G["Next 20:00<br/>Supplier paid"]
```

| When | What happens |
|---|---|
| Sunday 20:00, 13 days before | Subscriptions make their wishes |
| Friday 20:00, 8 days before | The auction opens |
| Sunday 20:00, 6 days before | The auction ends (a little later if bids come in the last 5 minutes). Joining ends too |
| Monday 20:00 | Pay deadline. Money is taken, the order is placed and accepted |
| Thursday, Friday or Saturday | The supplier delivers on the day of its bid |
| 48 hours after delivery, then the next 20:00 | Report time ends, the supplier is paid (with early payout: 80 % already at 20:00 of the delivery day) |

Categories marked "long lead" (Home and electronics) close 13 days before the delivery day instead of 6.

## The main rules in words

**Price**
- A household sees one price per unit, everything included. There is no fee line. Door and pickup cost the same.
- All households of a group pay the same winning price.
- The winning price never changes after the auction.

**Auction**
- The lowest bid at the end wins. On equal prices, the bid placed first wins.
- A new bid must be at least 1 % below the lowest price.
- A bid may not be above the **ceiling**. The ceiling is the lower of two numbers: (a) the shop price less 5 %; and (b) the middle of the households' own highest prices, where each household counts with at most the typical (median) amount, so one large buyer cannot set the price for everyone. Without a shop price of the last 45 days, a recent winning price of the same product and area plus 5 % stands in for (a). If neither exists, the auction does not open. So a single bidder can never win at the shop price and save the households nothing.
- A bid may not be below half the ceiling.
- A group's auction opens only if it has a ceiling, at least one supplier that serves it, and is worth at least 30.00 at the ceiling, alone or together with its trip. Otherwise it waits for more households.
- A bid cannot be withdrawn.

**Being bound**
- Joining a group binds nobody.
- A household is bound only when it says yes (or the automatic yes holds its money). Until the pay deadline it can still say no; the hold is let go. (Exception: a business amount that counted for the price is bound once it is a Yes at the auction end.)
- After the money is taken, the order cannot be cancelled. Exception: when another supplier takes over and changes the day, window or pickup point, the household may cancel with a full refund.

**Money**
- Held at yes, taken at the pay deadline into the supplier's held account at the payment provider, paid out after delivery and the report time. Of the order money only the commission reaches Ertad: true with the test provider; with a real provider only if it supports split settlement (not yet confirmed).
- Money back goes to the card. There is no credit or cash.
- A household that does not collect, or is not at home twice, gets no refund.
- Refunds, payouts and Plus returns that fail are tried again by themselves after 15 minutes, 2 hours and 24 hours. Only then does the admin see a case. A refund is called "refunded" only once the provider has done it.

**Privacy**
- A member never sees another household's name, address, phone or order.
- A supplier never sees who placed another bid.
- No member screen shows the commission or what Ertad earns.
- A public page shows a count or a price only with 3 or more households behind it.

**No pressure**
- No running countdowns for members, no invented demand, no pressure words.
- Leaving a group is as easy as joining, until the money is taken.

**The new roles of version 5**
- A payer pays only within its monthly limit (150.00 per 30 days while new) and never sees the household's address, phone, members or code.
- A captain sees only flat, product and amount. A neighbour's loss after the captain code is never charged to the supplier.
- A business amount counts for the price only when it is sure to be paid, and is bound once it counted.
- A service visit starts only with the household's code.
- A seasonal wish waits outside its event and binds nobody.
- Early payout is only for orders confirmed by a code, and never for services.

## The demo

The demo has made-up households, suppliers and prices, labelled so on every page. A **demo clock** on the admin pages moves time forward ("One hour on", "One day on", "To the next event"), so a whole round can be shown in minutes; it names every event it stops at ("Auctions open: Potatoes, Onions, Boiler service, +19").

On the sign-in page one tap signs in as:

| Person | Role | Shows |
|---|---|---|
| **Nino** | Member, Green Hill, Plus | The story: Home, pay, potatoes, share, a refund, savings |
| **Keti** | A new neighbour, no card yet | Joining from a share page, the door asked in place, Check a receipt |
| **Eka** | Member and captain of 14 Vine Street | Captain drops, hand-on, free Plus; her own boiler visit |
| **Dato** | Payer abroad | Paying for Tamar from a foreign test card, his limit |
| **Tamar** | The household Dato pays for | "Paid by Dato Lomidze" |
| **Corner Cafe**, **Hill Office** | Businesses in River Side | Sure and "maybe" amounts, Business Plus, statements |
| **Kartli Fields** | Supplier, Free | Auctions, price list, handover by code, payout |
| **White Cow Dairy** | Supplier, Pro | Early payout on, Dato's deliveries, business milk |
| **Warm Home Service** | Supplier of services | Visit windows, the worker's name, the code before work |
| **Mountain Root** | Supplier, Pro | Demand ahead |
| **Admin** | Admin | Overview after provider fees, Cases, Seasons, the demo clock |

**Every seeded supplier hands over by plan**: door drops with each drop's code at 18:05 on the delivery day, pickup orders marked ready, captain drops by the captain code, service visits by the household's code. Only the presenter's own steps wait for the presenter (Nino's potato and onion drop, Keti's choices, Dato's choices, Kartli's bid of the story); if the presenter skips Nino's drop, the plan hands it over at 20:00 of its day, so no supplier gets a missed or late mark. Eka's hand-ons are done by plan every round, so she stays captain for the whole story; on the story's hand-on day the plan waits until 19:00 the next day, so the presenter can hand on first. A test walks the demo clock from the first day to four weeks later and checks the story's numbers: all 12 potato orders confirmed or paid out, none refunded as not delivered, Kartli Fields active with nothing missed, Eka still captain with no captain order handed on without code.

The numbers of the story in [../PRODUCT.md](../PRODUCT.md) section 13 are now the numbers the seed gives by the rules (start line "24 households … 15 % less", Home "25 households this week", "1 more needs you", Eka "316.68 of 300.00", the share card "last time 1.53"). The story itself and how to start the app are in [../PRODUCT.md](../PRODUCT.md) section 13 and [../../README.md](../../README.md).

## What is not in this version

| Not included | Instead, or why |
|---|---|
| A real payment provider | Only the test provider. A real Georgian provider comes later and must support a split to the supplier's held account |
| Blocking the money on the card until the supplier's first delivery mark | The owner's choice after a provider's answers (see [2-business.md](2-business.md#the-owners-question-can-we-only-block-the-money)) |
| Real card or bank numbers | The test provider's buttons and references |
| Cash, credit balance, tax documents made by Ertad | Card payment and refunds to the card. A business order shows the supplier whom to invoice, and both sides can print a statement |
| Choosing a winner by rating or quality | The lowest bid wins. Changing that is the owner's decision |
| Photos with problems | Needs file storage; the claim record decides disputes |
| Reading a receipt photo by the app | The household types the lines beside its photo (feature 10) |
| Spoken wishes | No local speech recognition with checked Georgian (feature 11) |
| Internet and mobile plans as services | Monthly contracts, no one-time handover (feature 2) |
| Link previews in Viber and Facebook | Need Ertad on a public address; the picture is posted with the link (feature 6) |
| Ertad pickup points, packing or couriers | Suppliers deliver |
| Several products per group, suppliers adding products | The admin keeps the catalogue |
| Bargaining, sealed bids | The lowest valid bid wins |
| Several sign-ins per supplier | One sign-in per supplier |
| Email, SMS or push to members | Notices in the app, Home's one Due, and "Add to my calendar" |
| Access from other devices | It runs on this PC only |
| Collecting shop prices from the internet | The admin enters them, or households' typed receipts set them (feature 10) |
| A Georgian interface | The interface is English; search understands Georgian words |

Next: [2-business.md](2-business.md), how Ertad makes money.
