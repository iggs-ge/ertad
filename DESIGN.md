# Ertad: look and feel

What the app looks like, why, and how to build a page with it. The parts live in `web/src/components` and can be seen at **http://127.0.0.1:5183/dev/kit** (`npm run dev`, no backend needed). The kit also shows the key screens: `/dev/kit/home`, `/group`, `/answers`, `/operator`, `/supplier`. When this file and the kit differ, the kit is right: fix this file.

## 1. Character

**A house in the evening, and the windows that are lit.** Each lit window is one household that has joined. That is the whole idea of Ertad, and it is the one thing people should remember.

- Aubergine is the wall of the house. Lamp yellow is a lit window. Everything around them is quiet: cool white, thin lines, no card shadows, no gradients.
- Calm, not a discount shop. No countdowns, no red prices, no "only 2 left", no confetti.
- Honest. A window stands for a real household. There are no empty windows to fill, no invented numbers, no bar without a real end.
- The person is never bound by accident. Yes and No look the same, nothing is chosen in advance, and every deadline is written out.

## 2. Tokens

In `web/src/index.css`, each with a light and a dark value (`light-dark()`). Use the Tailwind names (`bg-surface`, `text-muted`), never a hex value in a page. All text pairs reach WCAG AA in both themes.

| Token | Light / dark | For |
|---|---|---|
| `canvas` | #f4f1f4 / #171117 | The page |
| `surface`, `well`, `float` | white / #221a22 and near it | Cards and fields, ground of small things, menus |
| `ink`, `muted` | #2b1729 / #f5eef4, #6b5a69 / #b9a9b7 | Text, and text that can be skipped |
| `line`, `edge` | | Line between things, border of something that can be used |
| `wall`, `wall-more`, `on-wall`, `on-wall-soft` | #4a1d44 / #2a1628 | Header, operator rail, the strip with the windows, the collection code |
| `accent`, `accent-press`, `on-accent`, `accent-soft` | #6f2a66 / #e6b5dd | What can be done, what is chosen, where you are |
| `lamp` | #f7c548 | **Only** a lit window and the logo. The one exception is the focus ring on the wall |
| `good`, `warn`, `bad`, each with `-soft` | | States. Always with an icon or a word, never colour alone |

Space: steps of 4 px. 8 between things that belong together, 16 in and between cards, 32 (desk 40) between sections. `Page` and `Section` set these, so a page needs few margins of its own.
Corners: 12 px cards (`rounded-xl`), 8 px buttons and fields (`rounded-lg`). No pills.
Shadow: only for what lies over the page (menu, dialog, list of a field, toast).

## 3. Type

One family, **FiraGO** (400, 500, 600), because its Latin and Georgian letters were drawn together. Our own files, also for ₾.

| Size | For |
|---|---|
| 40 | The price on a group page, the collection code |
| 28 | The price on a card |
| 26, desk 32 | `h1`, one per page (`Page`) |
| 20 | `h2` (`Section`) |
| 18 | Name of a thing in a card |
| 16, desk 15 | Body. Fields on a phone are 16, or iOS zooms |
| 14 | Hints, sources, labels of numbers. Nothing below it except the words of the phone menu |

Weight makes the difference, not capitals. No text in capitals, no small label above a heading. Numbers in columns: `tabular-nums`, to the right. Reading width at most 65 characters.

## 4. Layout

| | Phone (designed first, 390 px) | Desk (from 1024 px) |
|---|---|---|
| Member, visitor | Header with logo, bell, menu. Bottom menu: Home, Groups, I want, My list, Orders. One column | The five places in the header. 1152 px wide, cards in three columns |
| Operator | Menu button | Rail on the left, the full width for tables |
| Supplier link | One column, no navigation | The same, 720 px |

- **The most important thing is visible without scrolling at 390 px.** Home: what needs an answer. Group: price, own amount, the button. Order: the code. Operator: the first task.
- `Page narrow` for reading, forms and answers. Wide for cards and tables.
- A page with two columns on a desk: what you do on the left, what you look up on the right. On a phone the right side comes below.
- Things you tap are at least 44 px high on a phone.
- Nothing scrolls sideways except a wide `Table` inside its own frame.
- Cards are for things you can open or act on. Facts, text and sections stand on the canvas. Never a card in a card.

## 5. Components

| Need | Use |
|---|---|
| Frame of a page | `Page` (sets the browser title too), `Section`, `back` for pages below another one |
| Something needs the person now | `Due`: title, deadline, one action. At most one on a page, at the top |
| Information that stays | `Notice` with a tone. One line of state next to a thing: `StatusText`. One word in a list: `Tag` |
| Main action | `Button kind="primary"`: one per page or dialog (in a list, one per card). All others are secondary. `danger` only where something is lost |
| Go somewhere | `ButtonLink`, `LinkRow`, `linkClass`. A link is never a button with `navigate` |
| Yes or No to a price | `YesNo` |
| List of things | `RowList` with `LinkRow` or `<li className={rowClass}>`. `across` puts two or three short ones side by side on a desk |
| Label and value | `Facts`. Amounts that add up: `Sum`. Comparing many things: `Table` |
| A group | `GroupCard` in lists; on its page `Price size="large"`, `PriceParts`, `ComparisonText`, `Windows`, `PriceSteps`, `Timeline` |
| Search a product | `ProductPicker`. Other suggestions: `Combobox` |
| Fields | `TextField`, `TextArea`, `AmountField` (steps of the product), `MoneyField`, `NumberField`, `SelectField` |
| Choose one | 2 to 4 short words: `Segmented`. With consequences to read: `ChoiceCards`, without a default. More: `SelectField` |
| On and off | `Switch` acts at once. `Checkbox` counts when the form is saved |
| Small form or question | `Dialog`, `ConfirmDialog`, buttons in `Actions` |
| It worked | `useToast`, with "Undo" where the API can undo. Never for mistakes |
| Share, collect | `CopyField`, `QrCode`, `CollectCode` |
| Numbers over time, by name | `MonthBars`, `NameBars`. One colour, values written next to the bars |
| Picture of a product | `CategoryTile`. Own drawings, one per category. No photos |
| Icon | `Icon`, 20 px. Next to a word. Alone only in `IconButton`, which needs a label |

A part that only one page needs stays in that page. A part that two pages of one side need goes to `components/member` or `components/operator`.

## 6. States of a page

Every page has all of them. `Loaded` gives the first two.

- **Loading:** `Skeleton`. A page that was seen before shows its old content while it asks again.
- **Could not load:** what happened and "Try again". 404: the thing is not there, with a way back.
- **Empty:** `EmptyState` says what will be here and gives the button that fills it.
- **An action failed:** `Actions error` or `ActionError`, next to the button. What was typed stays. Mistakes of one field stand at the field (`error={fieldError(error, 'email')}`).
- **Too late (409):** the sentence of the server. The page asks again by itself, so the old button goes away.
- **Busy:** the button keeps its place and shows `busy`. No page is blocked.
- **Late, stopped, missing:** normal states with their own sentence from the server, what it means for the money, and what comes next.

## 7. Motion

- 150 ms for colours. A dialog rises on a phone and appears on a desk, about 200 ms. Nothing moves by itself and nothing fades in on scroll.
- One special moment: after a person has joined, the own window lights up (`Windows justJoined`, 900 ms). Only directly after the join, not at each visit.
- With "reduce motion" nothing moves.

## 8. Words

- Plain English, short sentences, "you" and "we". Headings and buttons start with a capital and go on small.
- A button says what happens: "Join for 10 kg", "Leave the group". Never "OK" or "Submit". The word stays the same in button, title and toast.
- **The server writes the sentences with money, deadlines and duties** (`status`, `texts`, `stepsText`). Show them as they are. The web app writes labels and headings.
- **The web app never calculates a price, a saving or a deadline.** It only shows them, with `lib/format.ts`.
- Prices always include fee and delivery, with the unit: "1.31 ₾ per kg". A comparison names its source and day.
- Time in full: "Sun 20 Dec, 20:00". Never "in 3 hours".
- Names of states come from `lib/labels.ts`.
- No exclamation marks, no "Oops", no sorry. Say what to do.

## 9. Key screens

```
Home, phone                      Group, phone                     Answers, phone
┌──────────────────────────┐     ┌──────────────────────────┐     ┌──────────────────────────┐
│▒ Ertad          bell menu▒│     │▒ Ertad          bell menu▒│     │▒ Ertad          bell menu▒│
│ Hello Nino               │     │ < Groups                 │     │ < Home                   │
│ ╔══════════════════════╗ │     │ Potatoes         [Share] │     │ Your answers, Sat 26 Dec │
│ ║ 2 prices need your   ║ │     │ ┌──────────────────────┐ │     │ ╔══════════════════════╗ │
│ ║ answer. Until Sat ...║ │     │ │ 1.31 ₾ per kg   (pic)│ │     │ ║ 1 price needs your   ║ │
│ ║ [    Answer now     ]║ │     │ │ 27% below the shop   │ │     │ ║ answer. Until Sat ...║ │
│ ╚══════════════════════╝ │     │ │ You want 10 kg       │ │     │ ╚══════════════════════╝ │
│ ┌ Next order          > ┐│     │ │ You are not bound ...│ │     │ ┌ Milk        12.48 ₾ ─┐ │
│ ├ Next delivery       > ┤│     │ │ [Change] [Leave]     │ │     │ │ 4 l at 3.12 ₾ per l  │ │
│ └ Saved in December   > ┘│     │ │▒ n n n n n n n  120kg▒│ │     │ │ [Yes, buy it] [ No ] │ │
│ Open groups in Green Hill│     │ └──────────────────────┘ │     │ └──────────────────────┘ │
│ ┌ card ────────────────┐ │     │ More households, lower   │     │ You pay when you collect │
│ home groups (+) list ord │     │ price: bar and steps     │     │                  12.48 ₾ │
└──────────────────────────┘     └──────────────────────────┘     └──────────────────────────┘
n = a lit window, one household
```

- **Group card:** picture, name and day; price and comparison; the way to the next step; own amount or closing time with the one button; the wall with its windows. The whole product in the order of the questions: what, how much, is it good, what do I do, who is with me.
- **Order:** the code first, on the wall, large enough to read out. Then where and when, then the list with the sum.
- **Operator, Today:** rows of tasks, the nearest deadline first: what, why, until when, one button that goes to the place where it is done. No tiles with numbers above them.
- **Operator, offers:** the recommendation with its reason in a `Due`, then the table of all offers with the price for the member, then the offers that cannot be used and why.
- **Supplier:** what, how much, where and until when; then one price per step; then "Check the totals" before anything is sent. It must work in two minutes on a phone.

## 10. Building pages side by side

| Who | Files |
|---|---|
| Member developer | `pages/member`, `components/member`, `tests/member` |
| Operator developer | `pages/operator`, `pages/supplier`, `components/operator`, `tests/operator` |
| Shared: ask before you change | all else in `web`, above all `App.tsx`, `index.css`, `api`, `layouts`, `lib`, and the files directly in `components` |

- Every route exists already and loads its page file. Fill the file, keep its default export.
- Every call of the contract has a hook in `api/account.ts` (visitor and account), `member.ts`, `supplier.ts`, `operator.ts`. Pages never call `fetch`.
- Who is here: `useMe()`; behind the member gate also `useMyHousehold()`. "Now" and "today" are `useMe().now` and `.today`, never `new Date()`, because the demo has its own clock.
- Actions are mutations from `useAction`. It keeps the idempotency key when an action is sent again, shows the answer at once and asks the rest again. Pages do not invalidate anything.
- Tests: `renderApp(path, sessions.member, { 'GET /member/home': … })` in `tests/app.tsx` opens the whole app with your answers.
- Made-up answers for the tests are in `tests/member/data.ts` and `tests/operator/data.ts`. To see a page, run the app with its demo data (README.md).
- Before you say "finished": look at the page at 390 and 1440 px, light and dark, with the keyboard, with a long name, with nothing in it, and with an error.
