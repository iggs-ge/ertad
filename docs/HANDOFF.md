# Handoff

Updated 2026-12-06, after the release check of version 2. Nothing is committed.

## State
- Version 2 is complete: backend (`src/Ertad.Api`, `tests/Ertad.Tests`) and web (`web/`) follow TECHNICAL.md. The whole demo story of PRODUCT.md 13 was walked by clicks on a Release copy and every number matched section 6.
- Last round fixed:
  - Supplier order page: new field `waitingForPayout` on `SupplierOrderPage` (server, `Views/SupplierViews.cs` `NothingToDeliver`); the page tags such an order "Delivered" like the list does (`web/src/lib/labels.ts` `deliveredState`).
  - Supplier Money: `totals.waiting` = sum of the payouts still to come, shown beside "Waiting for payout" ("at most" when one is held).
  - Admin supplier page: the state tag is left out when the sentence repeats it (no more "Done Done").
  - Savings (lead's decision, PRODUCT.md P-19 updated): a month (`months[].saved`, `thisMonth`) counts order savings and Plus returns only; `months[].plusFees` is the month's fee, shown as its own row under the bars. `total` still subtracts the fees. No bar is negative on the first day.
  - `OrderViews.Steps`: the household read `"…right.". Ertad decides…` (two full stops) when the supplier's reason ended with one. Found in the walk.
  - EF1002 warning in `tests/Ertad.Tests/Worker/WorkerTests.cs` gone (the trigger SQL is built first, then run).
  - Tests: `ViewTests` (waitingForPayout, totals.waiting, Plus fee not in a month, dispute sentence); web tests for each of the above.
  - TECHNICAL.md 14.3 and 15 and `web/src/api/types.ts` have the new fields.
- **5090** was not stopped, rebuilt or touched (it answers `/api/health`).
- **Release copy** (stopped): `C:/Users/giorg/ertad-tools/tmp/final`. `app/` = `dotnet publish -c Release` of a copy of the sources (`build/`), `web/dist` = vite build, `.secrets/` = copy with database `ertad_final` and `"Port": 5096`, and an empty `Ertad.sln` that makes the folder the app's root. Start: `bash C:/Users/giorg/ertad-tools/tmp/final/run.sh` (`run.sh reset-demo` for a fresh demo). Its demo clock is now at Thu 24 Dec, after the story. Walk scripts in `tmp/final/js` (`story.sh` replays the whole story by clicks), log `tmp/final/story-walk2.log`, screenshots in `tmp/final/shots`.

## Checked, with results
| Check | Result |
|---|---|
| `dotnet build Ertad.sln --no-incremental` (Debug) | 0 warnings, 0 errors |
| `dotnet test Ertad.sln` | 132 of 132 passed, 12 min 36 s (`tmp/final/fulltest.log`) |
| web `npx tsc --noEmit`, `npm run lint`, `npx vitest run` | exit 0, exit 0, 14 files and 187 tests passed |
| `dotnet publish -c Release` of the copy, `vite build` into the copy | ok, no warnings shown |
| `run.sh reset-demo` on `ertad_final` | "The demo is as on the first day." |
| PRODUCT.md 13 story by clicks on 5096 (second, clean walk after the fix) | Nino: pay for all 20.58 on the test provider page, Approve; "Change to no" on sugar (held 28.21 → 26.19); "tomatoes 3 kg weekly, 1 kg honey" saved. Thu 10 Dec 20:00 the auction opens: 110 kg, 13 households, ceiling 1.60; 20:30 Mountain Root 1.45 by plan; Kartli 1.40 (door 17–20 and pickup, Fri 18 Dec). Fri 12:00 Nino shares the link, Keti opens it signed out, "I have an account", one tap, joins 10 kg asked: 120 kg, 14 households. Valley Harvest 1.36, Mountain Root 1.33 by plan; "To the next event" stops at 19:57; Kartli 1.31: end moves to 20:02; Kartli wins at 1.31 for 120 kg. Nino automatic yes 13.10 held; Keti pays 13.10 herself. Sun 20:02: 102 kg, 12 households, 133.62 taken, commission 6.68, Kartli gets 126.94; Kartli accepts. Fri 18 Dec: Kartli types Nino's code, hands over 10 kg; Nino reports 2 kg bad quality; Kartli accepts: 2.62 back. Report time ends: payout 9.96 to Kartli, Plus return 0.26 to Nino (notification), Savings: Potatoes 8 kg 3.92 and Plus return 0.26, Plus fee as its own row; admin Overview shows commission 80.01 for the last 30 days |
| Also seen in the first walk | A disputed problem decided by the admin ("Refuse the refund") from Cases; Kartli Money "Waiting for payout 9.96 ₾" with the new total; admin supplier page shows one "Done" per past order |

The scripts (`scripts/*.ps1`) were not run.

## Not proven
- `scripts/start.ps1` with version 2 (the Release build itself was proven in the copy).
- The "Delivered" tag on the supplier order page and the Money total with several rows were seen only in tests: in the story Kartli hands over only Nino's order.
- The first-day savings bars were proven by tests, not seen in the browser (the walk moved the clock).

## Open
- `web/src/api/types.ts` and a few web files were reformatted by Prettier by mistake in this round (one property per line instead of the compact form that mirrors TECHNICAL.md). Content and types are the same, all checks pass; the compact form could not be restored automatically (no git, and reading old transcripts for it was denied). Files: `src/api/types.ts`, `src/lib/labels.ts`, `src/pages/supplier/MoneyPage.tsx`, `src/pages/member/SavingsPage.tsx`, `tests/member/pages.test.tsx`, `tests/supplier/pages.test.tsx`, `tests/admin/pages.test.tsx`, `tests/member/savings.test.ts`.
- PRODUCT.md 13 says Tomatoes in Green Hill have no supplier ("No supplier for this yet"), but Kartli Fields and Mountain Root serve fresh produce there, so its auction opens. Either the table or the seed should change (product decision).
- Once, after several fast "To the next event" clicks, the clock at the top showed the time before the last jump; it could not be repeated (it updates in about 0.2 s in 8 tries).
- From before: slow demo seed (about 1.5 to 3 minutes), not one transaction; EF warning 10103 during the seed; databases `ertad_v2`, `ertad_integ`, `ertad_r2`, `ertad_final` on 5434 belong to own copies.

## Next steps
1. Decide the Tomatoes row of PRODUCT.md 13.
2. The user runs `scripts/start.ps1` once to move 5090 to version 2.
