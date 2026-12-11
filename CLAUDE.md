# Ertad ("together")

People say what they want to buy. Ertad adds the wishes of many households together, and suppliers that signed up themselves compete in a live reverse auction for the order. Households pay online, the supplier delivers, Ertad keeps a share. Things a home needs again and again are subscriptions. Version 3 (self-service marketplace, decisions in `docs/DECISIONS.md`) is built: `docs/BRIEF.md`; version 1: `docs/BRIEF_V1.md`.

- Brief (the decisions everything else follows): `docs/BRIEF.md`
- Product: `docs/PRODUCT.md` · Technical design and API contract: `docs/TECHNICAL.md` · Look and feel: `DESIGN.md`
- Status and next task: `docs/HANDOFF.md`
- Team: `.claude/agents/` · How the team works: `.claude/workflows/`

## Stack
.NET 10 minimal API + EF Core, PostgreSQL 17, TypeScript + React 19 (Vite, Tailwind 4, TanStack Query). Same as its neighbour `../ge-deal-tracker`, which is the example for UI quality. Read it for ideas, **never change it** and never touch its database or port 5080, 5174, 5433.

## Commands (Git Bash)
```bash
# needs a .NET 10 SDK and the PostgreSQL 17 bin folder on PATH, installed by any means (team PC: see CLAUDE.local.md, not in git)
dotnet build Ertad.sln && dotnet test Ertad.sln   # PostgreSQL on 127.0.0.1:5434, own test databases
cd web && npm run lint && npm test && npm run build
```
Run the app (the user does this): `powershell -ExecutionPolicy Bypass -File scripts/start.ps1`, then http://127.0.0.1:5090.

Agents: running the scripts with `-ExecutionPolicy Bypass` was denied on 2026-12-05. Do not try it again and do not change the policy. Check first whether http://127.0.0.1:5090/api/health answers. If not, start the built app as a background task, and the same way with `reset-demo` behind it for fresh demo data (stop the app first):
```bash
cd src/Ertad.Api/bin/Release/net10.0 && dotnet Ertad.Api.dll   # with a .NET 10 SDK on PATH
```
Say in the report that the scripts themselves were not run.

While version 2 is built, the app on 5090 serves `web/dist` and `src/Ertad.Api/bin/Release`. Agents build the web with `npx tsc --noEmit && npx vite build --outDir C:/Users/giorg/ertad-tools/tmp/dist-check` instead of `npm run build`, and build .NET in Debug. For a running app of their own they use `bash C:/Users/giorg/ertad-tools/review/copy.sh <name> <port>` (a Release copy in ertad-tools/tmp/<name> with its own database; never port 5090), start its `run.sh` as a background task and stop it when done.

## Rules
- Simple code. No layers, interfaces or settings without a second use. Match the code around you.
- Money is `decimal` in GEL, rounded in one place. Members see one all-inclusive price; Ertad's commission comes out of the supplier's payout.
- Every change of state of a group, offer or order goes through one domain method with a test.
- The server decides what a person may see or do. A member never sees another household's name, address, phone or order.
- Nothing leaves this PC unless the operator configured email. Without it, messages to suppliers are kept as "not sent". Never contact a real company or a real payment provider from a test or a demo; use the built-in test provider.
- All seeded people, suppliers and prices are made up and labelled so.
- UI and docs in plain English. Search also understands Georgian words.
- Secrets only in `.secrets/`. Commit only when the user asks. No AI attribution in commits or docs.
