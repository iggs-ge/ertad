# Handoff

Updated 2026-12-08, version 5 close (scrum master). Nothing is committed. **Version 5 is not closed:** nothing was built after round 3 except a change to `src/Ertad.Api/Seed/Demo.cs` (15:13, after the round 3 close); the re-check below passed with it.

## State
- **Version 5 is still half built.** Running in a build: weekly prices (`/prices`, now reachable from the start page and the menu) and, new this round, the share page and its picture card (`/s/:token`, `G /share/{code}`, `G /share/{code}/card.svg`, Share button on the group page).
- **Still missing on the server:** payer abroad, captain, services and windows, seasons, business, forecast, early payout (with `paidDays`), receipts, the admin Payments `day` filter (A-6), and the v5 demo people (Eka, Dato, Tamar, Corner Cafe, boiler service, firewood and other seasons). So 8 of the owner's 12 features stay hidden in a build (`web/src/lib/v5.ts`, `v5Live = import.meta.env.DEV`). DECISIONS "Version 5, review round 3, backend" #9.
- **Round 3 backend** (DECISIONS "… round 3, backend"): migration floor after the new categories; plan handovers only for seeded suppliers, the presenter's drop by plan at 20:00 (a skipped step gives Kartli no mark); `/prices` and `/share` fixtures; start `line`/`firstDelivery`, Home `header`/`firstDelivery`; Kartli's record at S checked by the seed (10 Done, 2 delivering). Refused: a fixed "3 of 5 counted wins" (depends on the seed day); the code as a notification field.
- **Round 3 web** (DECISIONS "… round 3, web"): short cards and answered rows on /pay, one "Pay or say no" on /list, "Show more" or folds on /notifications, /savings, /household; supplier Money hero and "Paid out" against today's server; month totals from the server; admin Payments without a dead day picker; named ratings on the supplier profile; drop card sentence says who and when only.
- **Close, one seam repaired:** the share card SVG (server) was drawn in green and cream, while the share page and DESIGN.md are plum (`wall` #4a1d44, `canvas` #f4f1f4, `ink` #2b1729, `muted` #6b5a69, `accent` #6f2a66). The downloaded picture posted to Viber now carries the same identity (`Views/ShareViews.cs`, colours only).
- **5090 was not touched**; `scripts/*.ps1` were not run by agents.

## Re-checked at v5 close (2026-12-08; logs in `ertad-tools/tmp/close-v5/`)
| Check | Result |
|---|---|
| `dotnet build Ertad.sln -c Debug` | 0 warnings, 0 errors (`build.log`) |
| `dotnet test --filter DemoTests\|Version5Round3Tests` (story test included) | 5 of 5 passed, 9 min 54 s (`test.log`). The full 288-test run was not repeated. |
| web `npx tsc --noEmit`, `npm run lint`, `npx vite build --outDir .../tmp/dist-check` | exit 0 each |
| web `npx vitest run` | 25 of 25 files, 517 of 517 tests (`vitest.log`) |
| Browser walk | not repeated; the round 3 walk below stands |

## Checked (close of v5 round 3, 2026-12-08; logs in `ertad-tools/tmp/close-v5r3/`)
| Check | Result |
|---|---|
| `dotnet build Ertad.sln -c Debug --no-incremental` | 0 warnings, 0 errors (`build.log`); after the card repair again 0 and 0 (`build2.log`) |
| `dotnet test Ertad.sln --no-build` | 288 of 288 passed, 22 min (`test.log`), including the story test S → S + 28. After the repair: both share tests, the contract fixtures test and the story test passed (`test3.log`) |
| web `npm run lint`, `npx tsc --noEmit`, `npx vite build --outDir .../tmp/dist-check` | exit 0 each |
| web `npm test` | 25 of 25 files, 517 of 517 tests, before and after the repair (fixtures rewritten by the server tests; `vitest.log`, `vitest2.log`) |
| Own Release copy `tmp/close` on 5091 (`copy.sh`, `reset-demo`) | `/api/health` ok. Headless Chrome walk, 42 pages at 390 and 1440 px (84 loads, 4 roles, visitor, Nino's share page): all demo sign-ins 200, every page has its h1, no page errors, no sideways scroll, no "undefined" or NaN. One console line: the browser's own 404 for the made-up code `/s/abc123`, which shows "This group has ended" as intended (`walk.log`, `shots/`). |
| Share on the copy | Group page Share → `/s/<code>` "Bread flour in Green Hill", "a few neighbours" below the privacy minimum; `card.svg` 200 `image/svg+xml`, no names, "made-up demo data". After the rebuild the card has only DESIGN colours (`walk2.log`, `shots2/`). |
| Heights at 390 × 844 on the copy (G-13, `measure.log`) | /list 3.3 screens, first "Show more" at 2,175 px; /notifications 3.5, "Show more" at 2,084; /savings 2.6; /household 2.7; /pay 1.8; /groups 3.0; /orders 1.7; Home 2.1. Same as the web round's own numbers. Supplier Money: hero "Next payout 23.47 ₾ on Tue 8 Dec, 20:00", no contradiction. Supplier profile 5.3 screens (outside G-13, which is for member pages). |

## Not proven
- **The owner's v5 features in the app:** only weekly prices and the share page run. The demo has no payer, captain, business, service group or season, so the cheating checks with the new roles and the PRODUCT 13 v5 steps cannot be walked; no before and after screenshots of them.
- Share previews in Viber and Facebook: the `/s/:code` HTML has no preview tags yet and Facebook does not render SVG (decided: needs a public address, DECISIONS v5).
- The demo story is proven by the story test, not by a demo-clock walk on a copy to S + 28 with the PRODUCT 13 numbers on screen. Seed numbers still differ from PRODUCT 13 in places (start line 15 % vs 16 %, 16 vs 21 households, "1 more needs you"), recorded in DECISIONS round 3 backend #7.
- The rebuilt copy was not reset: a second `reset-demo` hung with no output (twice, the second stopped after 4 min). A process holding the `ertad_close` database is the likely cause (perhaps one left from the first hung reset); listing processes to find it was denied, so I did not look further. The rebuilt app started on the first reset's data and answered. If a later `reset-demo` of `tmp/close` hangs, use another copy name.
- Small things seen, not repaired: the share page says "A few neighbours are buying" and the strip under it "A few neighbours" again; on the payer's orders page the date stands in label and sentence; `ItemsEditor.tsx`, `CheckList.tsx` and `drafts.ts` still name `homeElectronics` for "cannot repeat".
- Older v3 points (demo-clock walk of two disputes, debt checkout, no-answer refund; `ProviderQueue`; `release:orphan` rows; EF `First` without `OrderBy` warning at `reset-demo`) stay open.

## Needs the owner
DECISIONS.md "Version 5, cycle 1: product", "Needs the owner": provider questions (fees, 3-D Secure, card fingerprint, early and partial release, delivery proof, payout legal ID), hosting for share previews, any outside service for speech or receipt reading, business invoice rules, identity checks for payers abroad, lawyer wording of "no direct deals", what "version 4" means, and the six open points of v3 cycle 5.

## Next steps
1. Backend: the 8 remaining v5 flows, each with tests and fixtures, in this order (each unlocks demo rows): captain, payer abroad, business, services and windows, seasons, early payout (`paidDays`), forecast, receipt (manual entry); the admin Payments `day` filter; then the v5 demo people and a seed check of the PRODUCT 13 numbers.
2. Web: switch on each v5 screen as its endpoint lands, then `v5Live` true and `lib/v5.ts` deleted.
3. Close on a copy: browser walk of every v5 page per role, the demo-clock walk S → S + 28, cheating checks with a captain, a business and a payer, before and after screenshots.
4. Independent review of the whole of version 5.

ETA, a wild guess (v5 close; unchanged since round 3, because no feature landed after it): 8 features, the demo people and the Payments filter are left; rounds so far built 1 to 2 features each. About 6 to 9 more agent rounds, roughly 5 to 7 working days, plus about 1 day for the close walk and last review: **Version 5 usable in about 6 to 8 days**, towards two weeks if the payer, captain or early payout flows raise new rule questions for the owner.
