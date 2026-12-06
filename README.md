# Ertad ("together")

People say what their home needs. Ertad adds the wishes of many households together into groups, and suppliers that signed up themselves compete for each group in a live reverse auction: the lowest price wins. Households pay online, the supplier delivers, and Ertad keeps a share. Things a home needs again and again are subscriptions: skip, pause or cancel them at any time.

- **Members** say what they want, join groups, watch the live price, pay on the page of the payment provider (the money is held at yes and taken when the order is placed), get their goods with a delivery code, report problems and see what they saved.
- **Suppliers** sign up themselves, bid in the auctions of their categories and areas, accept orders, deliver to the door or at their own pickup point, and are paid per order after delivery, minus the commission.
- **The admin** keeps the settings, the catalogue and the areas, and decides the few cases the rules cannot decide (disputed problems, password requests, free text wishes, failed payments). Nothing daily.

This is version 2. It runs on this PC only, at http://127.0.0.1:5090. Other devices cannot open it. **All people, suppliers and prices in it are made up**, and the app says so on each page. There is only a built-in **test payment provider**: no real money moves, and no card or bank number is asked or stored. Nothing is sent to anybody.

## Run

In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1               # start, then open http://127.0.0.1:5090
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1                # stop the app and its database
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase  # stop only the app
powershell -ExecutionPolicy Bypass -File scripts\reset-demo.ps1          # put the demo back to its first day
```

`start.ps1` starts PostgreSQL if needed, installs the web packages if they are missing, builds the web app and the backend, and runs the app in the background. The first start fills the database with the demo, which takes about 2 minutes. After a restart of the PC, run it again. Logs are in `logs/`.

**Moving from version 1.** Stop the app, then run `start.ps1`: it builds version 2, and its first start changes the database. Version 1 data is not carried over: the database is emptied and filled again with the version 2 catalogue and demo. A copy of version 1 is in `%USERPROFILE%\ertad-tools\backups\ertad-v1-source-2026-12-05.tgz`.

It needs Node.js 22, the portable tools in `%USERPROFILE%\ge-deal-tools` (.NET 10 SDK, PostgreSQL 17), a database in `%USERPROFILE%\ertad-tools\pgdata` and the file `.secrets/appsettings.Local.json`. If one is missing, it says which. On this PC all of them exist. On another one, see [First set-up](#first-set-up).

## Look around in the demo

Open http://127.0.0.1:5090/sign-in. One tap signs you in, without a password:

| Button | Who |
|---|---|
| Nino, a member | Four months of orders, Plus, a saved test card, subscriptions, prices to pay, an order to collect |
| Keti, a new neighbour | Has just signed up, no test card, in no group |
| Kartli Fields, a supplier | Fresh fruit and vegetables in Green Hill, Free plan, door delivery and a pickup point |
| Admin | Overview, cases, suppliers, catalogue, areas, payments, settings |

"Sign up as a supplier" on the same page makes a new supplier with made-up data. To be two people at once, use a second browser or a private window.

**The demo has its own clock.** The admin moves it at the top of each page: "One hour on", "One day on", "To the next event". Auctions then open and end, payments are taken, orders are placed and paid out, as they would in real time. The other made-up households and suppliers act by plan; Nino, Keti and Kartli Fields only do what you do.

The story in a few minutes (S is the day of the reset):

1. Nino: Home, "Pay or say no": pay for milk and eggs on the page of the test provider ("Approve (test)"). In "I want", write "tomatoes 3 kg weekly, 1 kg honey".
2. Admin: move the clock to S + 4, 20:00: the potatoes auction opens. Kartli Fields: Auctions, Potatoes: another supplier bids by plan; bid 1.40.
3. Nino: Groups, Potatoes, Share. Open the link in a private window, "I have an account", Keti, and join with 10 kg. Move the clock with "To the next event" until 19:57 of the last day, then bid 1.31 as Kartli Fields: the end moves to 20:02, and Kartli Fields wins.
4. Clock on: Nino's yes is automatic (13.10 held); Keti pays on her "Pay or say no" page. After the pay deadline 133.62 is taken; Kartli Fields accepts the order under Orders.
5. Clock to the delivery day: Kartli Fields types Nino's delivery code under "Hand over with a code" (her code is on her order). Nino reports 2 kg rotten on the order; Kartli Fields accepts it under Problems: 2.62 back.
6. Clock 48 hours on: Kartli Fields' Money shows the payout of 9.96, Nino's Savings 3.92 for the potatoes and a Plus return of 0.26, the admin's Overview the commission.

Kartli Fields does nothing by itself: an order of its delivery list that it does not hand over is refunded to the household as not delivered and counts as missed.

## Settings

| What | Where |
|---|---|
| Commission per category; supplier plans, Plus, deadlines, minimum step, anti-sniping, suspension thresholds; phone and email for Help | Admin, Settings |
| Areas (name and first delivery day) | Admin, Areas |
| Products, Georgian words, shop prices with source and date, baskets | Admin, Catalogue |
| Database, email to suppliers | `.secrets/appsettings.Local.json` (not in git, never share it) |
| Demo on or off, requests per minute, log levels | `src/Ertad.Api/appsettings.json` |

A change in Settings counts for auctions that open and periods that start later. Restart the app after a change in a file.

**Email is optional, and only for suppliers.** Members are told in the app only. Without email, messages to suppliers are kept as "not sent" in the app. In the demo nothing is ever sent. To set it up, add this next to `ConnectionStrings` in the secrets file:

```json
"Email": { "Host": "...", "Port": 587, "User": "...", "Password": "...", "From": "..." }
```

**Payments.** Version 2 has one payment provider: the built-in test provider. Its page shows "Approve (test)" and "Decline (test)" and stores only references. A real Georgian provider is a later step.

**Real data instead of the demo.** Demo data never turns into real data. Set `Demo:Enabled` to `false` and give the app an empty database; with the demo database it does not start. Then make the first admin, in Git Bash:

```bash
source ~/ge-deal-tools/env.sh
cd src/Ertad.Api/bin/Release/net10.0
dotnet Ertad.Api.dll create-admin --name "..." --email "..."   # prints a link to choose the password
```

Start the app, open the link, and fill in Settings, Areas and the shop prices of the Catalogue. Products, categories and baskets are there already. Suppliers sign up themselves at `/sell`.

## Develop

In Git Bash:

```bash
source ~/ge-deal-tools/env.sh                     # portable .NET 10 SDK
dotnet build Ertad.sln && dotnet test Ertad.sln   # needs PostgreSQL on port 5434, makes its own test databases, about 13 minutes
cd web && npm run lint && npm test && npm run build
npm run dev                                       # http://127.0.0.1:5183 with the API of the running app
```

`npm run dev` also shows the parts of the design at http://127.0.0.1:5183/dev/kit. The running app serves `web/dist`, so after `npm run build` a reload shows the new pages. For a new backend, stop and start the app.

An own copy for testing, without touching the app on 5090: build with the default Debug configuration and start the dll with `--Port 5097 --ConnectionStrings:Default "...Database=ertad_copy..." --WebDist <folder of a web build>`; `reset-demo` behind it fills its database.

A Release copy in a folder of its own (as `%USERPROFILE%\ertad-tools\tmp\final`): `dotnet publish src/Ertad.Api -c Release -o <folder>\app` from a copy of the sources (so that `bin/Release` here stays as it is), `npx vite build --outDir <folder>\web\dist`, a copy of `.secrets` in `<folder>\.secrets` with its own database name and `"Port": 5096` next to `ConnectionStrings`, and an empty file `<folder>\Ertad.sln`: the app takes the folder with that file as its root, and reads `.secrets` and `web/dist` from there. Then `dotnet app/Ertad.Api.dll reset-demo` and `dotnet app/Ertad.Api.dll`.

| Folder | What |
|---|---|
| `src/Ertad.Api` | Backend: `Domain` (rules without a database), `Flow` (the only code that changes states), `Payments` (the test provider), `Views` and `Endpoints` (what each role sees), `Worker` (the clock steps), `Seed` (catalogue and demo) |
| `web/src` | React app: `pages` (member, supplier, admin, public), `components`, `api` (types and calls) |
| `web/dev` | Mock backends for working on the web without the app: `npx vite --config dev/member/vite.config.ts` or `dev/supplier/vite.config.ts` |
| `tests` | Backend tests, and `fixtures`: real answers of the API that `web/tests/contract.test.ts` checks against the types of the web app |

Read before you change something: [docs/PRODUCT.md](docs/PRODUCT.md) (what it does, with all rules), [docs/TECHNICAL.md](docs/TECHNICAL.md) (design and API), [DESIGN.md](DESIGN.md) (look and parts), [docs/BRIEF.md](docs/BRIEF.md) (the decisions behind it).

## First set-up

Only on a PC without the database. In Git Bash, with your own passwords:

```bash
PG=~/ge-deal-tools/postgres/pgsql/bin
DATA="$(cygpath -m ~)/ertad-tools/pgdata"
mkdir -p ~/ertad-tools
$PG/initdb.exe -D "$DATA" -U postgres -A scram-sha-256 -W -E UTF8 --locale=C
printf "port = 5434\nlisten_addresses = '127.0.0.1'\n" >> "$DATA/postgresql.conf"
$PG/pg_ctl.exe -D "$DATA" -l "$DATA/../postgres.log" start
$PG/psql.exe -h 127.0.0.1 -p 5434 -U postgres -c "CREATE ROLE ertad LOGIN CREATEDB PASSWORD '...'" -c "CREATE DATABASE ertad OWNER ertad"
```

Then make `.secrets/appsettings.Local.json` and run `start.ps1`:

```json
{ "ConnectionStrings": { "Default": "Host=127.0.0.1;Port=5434;Database=ertad;Username=ertad;Password=..." } }
```
