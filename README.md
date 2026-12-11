# Ertad ("together")

People say what their home needs. Ertad adds the wishes of many households together into groups, and suppliers that signed up themselves compete for each group in a live reverse auction: the lowest price wins. Households pay online, the supplier delivers, and Ertad keeps a share. Things a home needs again and again are subscriptions: skip, pause or cancel them at any time.

- **Members** say what they want, join groups, watch the live price, pay on the page of the payment provider (the money is held at yes and taken when the order is placed), get their goods with a delivery code, report problems and see what they saved.
- **Suppliers** sign up themselves and can bid at once, also in auctions that are already live. Won orders are accepted by themselves (they can switch that off). They deliver to the door or at their own pickup point and are paid per order after delivery, minus the commission. Households never see the commission.
- **The admin** keeps the settings, the catalogue and the areas, and decides the few cases the rules cannot decide (disputed problems, password requests, free text wishes, payments that failed after three automatic tries). Nothing daily.

This is version 5.2: 11 of the 12 new features of version 5 run, each with demo people who show it; spoken wishes are not built, by decision (see [docs/guide/README.md](docs/guide/README.md#where-version-5-stands)). It runs on this PC only, at http://127.0.0.1:5090. Other devices cannot open it. **All people, suppliers and prices in it are made up**, and the app says so on each page. There is only a built-in **test payment provider**: no real money moves, and no card or bank number is asked or stored. Nothing is sent to anybody.

**New to Ertad?** Start with the guide: [docs/guide/README.md](docs/guide/README.md). It says which document to read in which order (product, business, system design, technical flows) and explains the words.

## Run

In PowerShell, in this folder:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start.ps1               # start, then open http://127.0.0.1:5090
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1                # stop the app and its database
powershell -ExecutionPolicy Bypass -File scripts\stop.ps1 -KeepDatabase  # stop only the app
powershell -ExecutionPolicy Bypass -File scripts\reset-demo.ps1          # put the demo back to its first day
```

`start.ps1` starts PostgreSQL if needed, installs the web packages if they are missing, builds the web app and the backend, and runs the app in the background. The first start fills the database with the demo, which takes about 2 minutes. After a restart of the PC, run it again. Logs are in `logs/`.

**Moving from an older version.** Stop the app, then run `start.ps1`: it builds the new version, and its first start moves the database (the data stays; new rules are written into Settings). For fresh demo data run `reset-demo.ps1` afterwards. Version 1 data is never carried over; a copy of version 1 is in `%USERPROFILE%\ertad-tools\backups\ertad-v1-source-2026-12-05.tgz`.

It needs Node.js 22, a .NET 10 SDK, PostgreSQL 17, a database in `%USERPROFILE%\ertad-tools\pgdata` and the file `.secrets/appsettings.Local.json`. If one is missing, it says which. Install the .NET 10 SDK, PostgreSQL 17 and Node.js 22 any way you like and put their `bin` folders on PATH. The scripts are written for the team PC and look for .NET and PostgreSQL in a fixed tools folder (the paths at the top of `scripts/start.ps1`). On another PC, do the [First set-up](#first-set-up) and use the Git Bash commands under [Develop](#develop), or change those paths.

## Look around in the demo

Open http://127.0.0.1:5090/sign-in. One tap signs you in, without a password:

| Button | Who |
|---|---|
| Nino, a member | Four months of orders, Plus, a saved test card, subscriptions, prices to pay, an order to collect |
| Keti, a new neighbour | Has just signed up: no test card, no address yet, in no group |
| Eka, a building captain | Captain of 14 Vine Street: her neighbours collect from her, free Plus, her own boiler visit |
| Dato, paying from abroad | Pays for Tamar from a foreign test card, within his limit |
| Tamar, paid for from abroad | The household Dato pays for |
| Corner Cafe, Hill Office | Small businesses in River Side: sure and "maybe" amounts |
| Kartli Fields, a supplier | Fresh fruit and vegetables in Green Hill, Free plan, door delivery and a pickup point |
| White Cow Dairy, a supplier | Pro plan, early payout on, milk for Dato and the businesses |
| Warm Home Service | A service supplier: boiler visits in time windows |
| Mountain Root | Pro supplier: demand ahead |
| Admin | Overview, cases, suppliers, catalogue, areas, payments, settings |

"Sign up as a new supplier" on the same page makes a new supplier with made-up data. Each new account gets a recovery code, shown once (a household sees it after its first join or first saved list); with it and the email, "Forgot your password?" sets a new one. A member can also make a one-time password link for another member of the household. To be two people at once, use a second browser or a private window.

**The demo has its own clock.** The admin moves it at the top of each page: "One hour on", "One day on", "To the next event". Auctions then open and end, payments are taken, orders are placed and paid out, as they would in real time. The other made-up households and suppliers act by plan, every handover included. Nino, Keti and Kartli Fields only do what you do, with one exception: if you have not handed over Nino's potatoes and onions with Kartli Fields by 20:00 of their delivery day, the plan does it, so no order is refunded as not delivered and Kartli Fields gets no missed mark.

The story to click through, with its numbers, is [docs/PRODUCT.md](docs/PRODUCT.md) section 13 (S is the day of the reset). Who shows what is listed in [docs/guide/1-product.md](docs/guide/1-product.md#the-demo).

## Settings

| What | Where |
|---|---|
| Commission per category; supplier plans (Free: wins and areas a month, the extra-win fee), Plus (fee, return %), ceiling margin below the shop price, deadlines, minimum step, anti-sniping, suspension thresholds; phone and email for Help | Admin, Settings |
| Areas (name and first delivery day) | Admin, Areas |
| Products, Georgian words, shop prices with source and date, baskets | Admin, Catalogue |
| Database, email to suppliers | `.secrets/appsettings.Local.json` (not in git, never share it) |
| Demo on or off, requests per minute, log levels | `src/Ertad.Api/appsettings.json` |

A change in Settings counts for auctions that open and periods that start later. Plus can only be on while every category rate (minus the Pro reduction) is at least the Plus return; Settings refuses a change that breaks this, so Plus never pays out more than the commission. Restart the app after a change in a file.

**Email is optional, and only for suppliers.** Members are told in the app only. Without email, messages to suppliers are kept as "not sent" in the app. In the demo nothing is ever sent. To set it up, add this next to `ConnectionStrings` in the secrets file:

```json
"Email": { "Host": "...", "Port": 587, "User": "...", "Password": "...", "From": "..." }
```

**Payments.** There is one payment provider: the built-in test provider. Its page shows "Approve (test)" and "Decline (test)" and stores only references. A refund, payout or Plus return that fails is tried again by itself after 15 minutes, 2 hours and 24 hours; only then is it a case for the admin. A real Georgian provider is a later step.

**Real data instead of the demo.** Demo data never turns into real data. Set `Demo:Enabled` to `false` and give the app an empty database; with the demo database it does not start. Then make the first admin, in Git Bash with .NET 10 on PATH:

```bash
cd src/Ertad.Api/bin/Release/net10.0
dotnet Ertad.Api.dll create-admin --name "..." --email "..."   # prints a link to choose the password
```

Start the app, open the link, and fill in Settings, Areas and the shop prices of the Catalogue. Products, categories and baskets are there already. Suppliers sign up themselves at `/sell`.

## Develop

In Git Bash, with a .NET 10 SDK and the PostgreSQL 17 `bin` folder on PATH (on the team PC a local env script, not in the project, does this):

```bash
dotnet build Ertad.sln && dotnet test Ertad.sln   # needs PostgreSQL on port 5434, makes its own test databases, about 10 to 13 minutes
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
| `web/dev` | A mock backend for working on the member pages without the app: `npx vite --config dev/member/vite.config.ts`. Its data is also used by the web tests in `web/tests`; supplier and admin pages are worked on against a copy of the app |
| `tests` | Backend tests, and `fixtures`: real answers of the API that `web/tests/contract.test.ts` checks against the types of the web app |

Read before you change something: [docs/PRODUCT.md](docs/PRODUCT.md) (what it does, with all rules), [docs/TECHNICAL.md](docs/TECHNICAL.md) (design and API), [DESIGN.md](DESIGN.md) (look and parts), [docs/BRIEF.md](docs/BRIEF.md) and [docs/DECISIONS.md](docs/DECISIONS.md) (the decisions behind it, with the reasons).

## First set-up

Only on a PC without the database. Install a .NET 10 SDK, PostgreSQL 17 and Node.js 22 any way you like (the database is made below, not by the installer) and put their `bin` folders on PATH. In Git Bash, with your own passwords:

```bash
DATA="$(cygpath -m ~)/ertad-tools/pgdata"
mkdir -p ~/ertad-tools
initdb -D "$DATA" -U postgres -A scram-sha-256 -W -E UTF8 --locale=C
printf "port = 5434\nlisten_addresses = '127.0.0.1'\n" >> "$DATA/postgresql.conf"
pg_ctl -D "$DATA" -l "$DATA/../postgres.log" start
psql -h 127.0.0.1 -p 5434 -U postgres -c "CREATE ROLE ertad LOGIN CREATEDB PASSWORD '...'" -c "CREATE DATABASE ertad OWNER ertad"
```

Then make the file `.secrets/appsettings.Local.json` with the password of the `ertad` role, and start the app: `start.ps1`, or in Git Bash `(cd web && npm install && npm run build)` and then `dotnet run --project src/Ertad.Api`. The first start fills the database with the demo. The file:

```json
{ "ConnectionStrings": { "Default": "Host=127.0.0.1;Port=5434;Database=ertad;Username=ertad;Password=..." } }
```
