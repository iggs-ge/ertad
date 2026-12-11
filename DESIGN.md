# Ertad: look and feel (version 5)

**Version 5, ready (2026-12-08).** The supplier and admin pages follow this file as well as the member, payer and public pages. What changed from version 3 is marked *v5*. The parts live in `web/src/components` and can be seen at **/dev/kit** (`npm run dev`, or the member mock: `npx vite --config dev/member/vite.config.ts`, port 5191). When this file and the kit differ, the kit is right: fix this file.

## 1. Character

**A house in the evening, and the windows that are lit.** Each lit window is one household that has joined. That is the whole idea of Ertad, and the one thing people should remember: neighbours buying together, not a shop.

- Aubergine is the wall of the house. Lamp yellow is a lit window. Everything around them is quiet: a soft plaster canvas, thin lines, no card shadows, no gradients.
- **Warm, not loud.** Warmth comes from the words ("your neighbours", "you"), the drawings and the lit windows, never from discount colours. No countdowns, no red prices, no "only 2 left", no confetti, no percent badges in a corner.
- **Honest.** A window stands for a real household. No empty windows, no invented numbers, no bar without a real end. Below the privacy minimum the page says "a few neighbours" and shows no count (G-18).
- **Never bound by accident.** Yes and No look the same, nothing is chosen in advance (also the automatic yes up to the shop price: one clear choice, not ticked), and every deadline is written out.
- **Money and time said at the moment they matter.** The deadline and the total stand once, next to the button that commits; the sentence comes from the server (G-15: no hour number is written by the web).

*v5 places of the house:*
- **Area or building header on Home**: the wall strip under the greeting, "Green Hill · 21 households this week" (`HomePage.header`). A captain's Home shows its building instead.
- **The windows strip of a building** (`Windows variant="building"`): a captain's page shows one window per flat that collects from it.
- **A window lit from abroad** (`Windows` with `far`): a payer's home shows its own window in moonlight blue (`far`) beside the lamp-lit ones, with the words "paid from abroad". Blue is never used for anything else.
- **The season** (`season` token): a seasonal event's chip ("New Year feast", "Opens on 1 Sep") in vine green-gold. It marks a time of year, never a state or a price.

## 2. Tokens

In `web/src/index.css`, each with a light and a dark value (`light-dark()`). Use the Tailwind names (`bg-surface`, `text-muted`), never a hex value in a page. Every text pair below reaches WCAG AA (4.5:1) in both themes; lines of things you can use (`edge`) reach 3:1. Checked 2026-12-08 (muted on canvas 5.7 / 8.4, season on season-soft 5.9 / 9.5, far on wall 8.5 / 10.5, edge on surface 4.0 / 4.2).

| Token | Light / dark | For |
|---|---|---|
| `canvas` | #f4f1f4 / #171117 | The page |
| `surface`, `well`, `float` | white / #221a22 and near it | Cards and fields, ground of small things, menus |
| `ink`, `muted` | #2b1729 / #f5eef4, #6b5a69 / #b9a9b7 | Text, and text that can be skipped |
| `line`, `edge` | | Line between things, border of something that can be used |
| `wall`, `wall-more`, `on-wall`, `on-wall-soft` | #4a1d44 / #2a1628 | Header, the strip with the windows, the area header, the collect code |
| `accent`, `accent-press`, `on-accent`, `accent-soft` | #6f2a66 / #e6b5dd | What can be done, what is chosen, where you are |
| `accent-mid` *v5.2* | #ad6ea1 / #9b5590 | **Only** the second part of a stacked bar in a chart. Solid, 3:1 on the canvas; parts are 2 px apart |
| `lamp` | #f7c548 | **Only** a lit window and the logo. The one exception is the focus ring on the wall |
| `far` *v5* | #9fd3f5 | **Only** the window lit from abroad (a payer's home) |
| `season`, `season-soft` *v5* | #5a5f0f / #d5dc7c | The seasonal chip and mark |
| `good`, `warn`, `bad`, each with `-soft` | | States. Always with an icon or a word, never colour alone |
| `--tile-<drawing>` *v5* | one per `Drawing`, and `--tile-letter` | The painted wall behind a product drawing. Only there |

Space: steps of 4 px. 8 between things that belong together, 16 in and between cards, 32 (desk 40) between sections. `Page` and `Section` set these.
Corners: 12 px cards (`rounded-xl`), 8 px buttons and fields (`rounded-lg`), chips full round (`rounded-full`, the only pills, and they are never buttons).
Shadow: only for what lies over the page (menu, dialog, list of a field, toast, the fixed pay bar).

## 3. Type

One family, **FiraGO** (400, 500, 600), because its Latin and Georgian letters were drawn together. Our own files in `public/fonts`, also for ₾; nothing is loaded from another host.

| Size | For |
|---|---|
| 40 | The price on a group page, the collect code |
| 28 | The price on a card, the total on the pay bar |
| 26, desk 32 | `h1`, one per page (`Page`) |
| 20 | `h2` (`Section`) |
| 18 | Name of a thing in a card |
| 16, desk 15 | Body. Fields on a phone are 16, or iOS zooms |
| 14 | Hints, sources, labels of numbers, chips, the words of the phone menu. **Nothing is smaller (v5).** |

Weight makes the difference, not capitals. No text in capitals, no small label above a heading. Numbers in columns: `tabular-nums`, to the right. Reading width at most 65 characters.

## 4. Layout

| | Phone (designed first, 390 px) | Desk (from 1024 px) |
|---|---|---|
| Member, visitor | Header with logo, bell, menu. Bottom menu: Home, Groups, I want, My list, Orders. One column | The five places in the header. 1152 px wide, cards in three columns |
| Payer *v5* | Header with logo, bell, menu. Bottom menu: Home, Orders, Savings, Card. One column | The four places in the header |
| Supplier, admin | Menu button | Rail on the left, the full width for tables |

- **One main action per screen** (v5): one `primary` button in view, the rest `secondary` or links. In a list, one per card at most, and only when the card is the thing to act on.
- **The most important thing is visible without scrolling at 390 px.** Home: the one Due. Group: price, own amount, the button. Order: the code. Pay: the total and "Pay for all".
- **Pay on a phone** (v5): a fixed bar at the bottom (`PayBar`) with the total, the deadline once and "Pay for all", above the bottom menu. The rows above are short: name, amount, price, saving, Pay or No.
- `Page narrow` for reading, forms and answers. Wide for cards and tables.
- Things you tap are at least **44 px** high and wide, on a phone **and** a desk (v5: the 40 px desk size is gone).
- Nothing scrolls sideways except a wide `Table` inside its own frame.
- Cards are for things you can open or act on. Facts, text and sections stand on the canvas. Never a card in a card.
- **Long lists fold** (v5, G-14): past orders by month (`MonthGroups`, the newest open), notifications older than 7 days by week, closed.

## 5. Components

| Need | Use |
|---|---|
| Frame of a page | `Page` (sets the browser title too), `Section`, `back` for pages below another one |
| Something needs the person now | `Due`: title, deadline, one action. **At most one on a page**, at the top. Other needs: one line "2 more need you" that opens the list (v5) |
| Information that stays | `Notice` with a tone. One line of state next to a thing: `StatusText`. One word in a list: `Tag` |
| A short fact on a thing *v5* | `Chip`: `SeasonChip` (event name or "Opens on 1 Sep"), `WindowChip` (a service window "Sat 19 Dec, 10:00–14:00"), `CodeChip` (a collect or captain code "681 173", large digits, readable aloud) |
| Main action | `Button kind="primary"`: one per screen or dialog. All others are secondary. `danger` only where something is lost |
| Go somewhere | `ButtonLink`, `LinkRow`, `linkClass`. A link is never a button with `navigate` |
| Yes or No to a price | `YesNo` |
| List of things | `RowList` with `LinkRow` or `<li className={rowClass}>`. `across` puts two or three short ones side by side on a desk |
| Label and value | `Facts`. Amounts that add up: `Sum`. Comparing many things: `Table` |
| A group | `GroupCard` in lists: it leads with the shop price and "Bidding opens …" before the auction (v5), then the price and the button. Households and quantity stand in one line under the name behind one small lit window (`HouseholdsLine`); the full wall with a window per household stands only on the group page. A weak group says so with Share as the main button. A long list shows 8 cards, then "Show n more" (`useShowMore`, G-13). On its page `Price size="large"`, `ComparisonText`, `Windows`, `Timeline` |
| Picture of a product *v5* | `ProductTile` (the product's `drawing`), `CategoryTile` where only a category key is known, `DrawingTile` underneath. Own drawings per product family; an unknown one is the neutral tile with the first letter. No photos |
| Households | `Windows`: `households`, `mine`, `far` (a payer's window), `variant="building"` (a captain's flats) |
| Search a product | `ProductPicker`: a guess shows "Did you mean …?" and must be chosen; nothing is bought on a guess |
| Fields | `TextField`, `TextArea`, `AmountField` (steps of the product), `MoneyField`, `NumberField`, `SelectField`, `AddressFields` (street, number, flat, v5) |
| Choose one | 2 to 4 short words: `Segmented`. With consequences to read: `ChoiceCards`, without a default. More: `SelectField`. A service window: `ChoiceCards` of `WindowChoice`, the full ones disabled with "Full" |
| On and off | `Switch` acts at once. `Checkbox` counts when the form is saved |
| Small form or question | `Dialog`, `ConfirmDialog`, buttons in `Actions` |
| It worked | `useToast`, with "Undo" where the API can undo. Never for mistakes |
| Share, collect | `CopyField`, `QrCode`, `CollectCode`, `CodeChip`; the share page's three buttons (Copy link, Copy text, Download picture: `lib/shareCard.ts`) |
| Numbers over time, by name | `MonthBars`, `NameBars`, `PriceBars` (paid against the shop price, v5), `WeekBars` (admin stops per week: the largest reason dark, the rest light, a two-line key, v5.2). One colour, values written next to the bars (dataviz rules: no legend where a label can stand at the mark) |
| Icon | `Icon`, 20 px. Next to a word. Alone only in `IconButton`, which needs a label |

A part that only one page needs stays in that page. A part that two pages of one side need goes to `components/member`, `components/supplier` or `components/admin`.

## 6. States of a page

Every page has all of them. `Loaded` gives the first two.

- **Loading:** `Skeleton` in the shape of what comes. A page that was seen before shows its old content while it asks again.
- **Could not load:** what happened and "Try again". 404: the thing is not there, with a way back.
- **Empty:** `EmptyState` says what will be here and gives the button that fills it.
- **An action failed:** `Actions error` or `ActionError`, next to the button. What was typed stays. Mistakes of one field stand at the field. A button is not greyed out for a missing field.
- **Too late (409):** the sentence of the server, then the page asks again by itself, so the old button goes away. `addressNeeded` opens the address fields in place; `windowFull` shows the windows with room.
- **Busy:** the button keeps its place and shows `busy`. No page is blocked.

## 7. Motion

- 150 ms for colours. A dialog rises on a phone and appears on a desk, about 200 ms. Nothing moves by itself and nothing fades in on scroll.
- One moment: after a person has joined, the own window lights up (`Windows justJoined`, 900 ms). Only directly after the join.
- Folding (months, weeks) uses the browser's `<details>`: no animation of height.
- With "reduce motion" nothing moves (`index.css`).

## 8. Words

- Plain English, short sentences, "you" and "we". Headings and buttons start with a capital and go on small.
- A button says what happens: "Join for 10 kg", "Pay for all", "Download picture". Never "OK" or "Submit". The word stays the same in button, title and toast.
- **Fewer words** (v5): a rule is said once per page, where it binds (the binding sentence once per delivery day on My list; the deadline once on Pay).
- **The server writes the sentences with money, deadlines and duties.** The web shows them as they are and writes labels and headings. **No hour number in the web** (G-15): "within the report time" or the number from `session.terms`.
- **The web never calculates a price, a saving or a deadline.** Money is written with "₾" (`lib/format.ts`).
- Time in full: "Sun 20 Dec, 20:00". Never "in 3 hours".
- A payer's pages never show the household's address, phone, members, problems or a code: "Confirmed by code at 18:10".
- No exclamation marks, no "Oops", no sorry. Say what to do.

## 9. Key screens

```
Home, phone                      Pay, phone                       Payer home, phone
┌──────────────────────────┐     ┌──────────────────────────┐     ┌──────────────────────────┐
│▒ Ertad          bell menu▒│     │▒ Ertad          bell menu▒│     │▒ Ertad          bell menu▒│
│ Hello Nino               │     │ Pay or say no            │     │ Tamar's home, Green Hill │
│▒ Green Hill · 21 homes  ▒│     │ ┌ Potatoes 10 kg ──────┐ │     │▒ n n n n b n n  paid from▒│
│ ╔══════════════════════╗ │     │ │ 1.31 ₾/kg · 13.10 ₾  │ │     │▒              abroad    ▒│
│ ║ 2 prices to pay by   ║ │     │ │ 0.49 less than shop  │ │     │ 34.20 ₾ left of 200.00   │
│ ║ Mon 21 Dec, 20:02    ║ │     │ │ [Pay]   [No]         │ │     │ ┌ To pay: 2 ─────────── ┐ │
│ ║ [      Pay now      ]║ │     │ └──────────────────────┘ │     │ │ [ Pay for Tamar ]     │ │
│ ╚══════════════════════╝ │     │ ┌ Milk 4 l ... ────────┐ │     │ └───────────────────────┘ │
│ 2 more need you        > │     │┌────────────────────────┐│     │ Sent and saved in Dec    │
│ Next delivery: chip 681 1│     ││ 26.20 ₾ until Mon 20:02││     │ 84.10 ₾ sent, 9.40 saved │
│ home groups want list ord│     ││ [    Pay for all     ] ││     │ home orders savings card │
└──────────────────────────┘     └──────────────────────────┘     └──────────────────────────┘
n = a lit window, one household; b = the window lit from abroad
```

- **Group card:** picture, name and day; before the auction the shop price and "Bidding opens Sat 12 Dec"; then price and comparison; own amount or closing time with the one button. Households and quantity in one line under the name, behind one small lit window. About 230 px at 390 px.
- **Order:** the code first, as a chip on the wall, large enough to read out. Then where and when (or the service window and the worker's first name), then the list with the sum.
- **Captain:** the building's wall with one window per flat, the captain code as a chip, then the drops with one row per flat ("Flat 7: potatoes 10 kg") and "Hand on" with the neighbour's code. Never a name or phone.
- **Share page:** the card picture as it will be posted, then Copy link (main), Copy text, Download picture.
- **Weekly prices:** one row per product, paid against the shop price as two bars on one scale, the values written at the bars.

## 10. Building pages side by side

| Who | Files |
|---|---|
| Member developer | `pages/member`, `pages/payer`, the public pages but Sell, `components/member`, top-level `components`, `components/drawings`, `lib`, `layouts` (member, payer, app), `tests/member` |
| Supplier and admin developer | `pages/supplier`, `pages/admin`, Sell pages, `components/supplier`, `components/admin`, `tests/supplier`, `tests/admin` |
| Shared: name the change | `App.tsx` (each adds its own routes), `api/types.ts` (own chapters), `components/charts.tsx` |

- Every call of the contract has a hook in `api/account.ts`, `member.ts`, `payer.ts`, `supplier.ts`, `admin.ts`. Pages never call `fetch`.
- Who is here: `useMe()`; behind the member gate also `useMyHousehold()`. "Now" and "today" are `useMe().now` and `.today`, never `new Date()`.
- Category names and drawings come from `useMe().categories`; there is no fixed list of categories in the web any more (v5).
- Actions are mutations from `useAction`. Pages do not invalidate anything.
- Before you say "finished": look at the page at 390 and 1440 px, light and dark, with the keyboard, with a long name, with nothing in it, and with an error.
