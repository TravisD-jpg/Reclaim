# Reclaim — How the Codebase Works

A living description of the code as it is **right now**. Update this file in the same change as any code change: new endpoints, tables, pages, setup steps, deviations from the spec.

The requirements live in [project-spec.md](project-spec.md). AI-use disclosure is tracked in [ai-usage.md](ai-usage.md).

_Last updated: 2026-11-29_

---

## Repository layout

```
Reclaim/
├── backend/Reclaim.Api/        ASP.NET Core Web API (.NET 10)
├── database/
│   ├── tables/                 one CREATE TABLE script per table
│   ├── seed/                   numbered INSERT scripts (run in order)
│   ├── migrations/             one-time fixes for databases loaded from older seeds
│   └── data/                   raw source data (gitignored)
├── frontend/                   React 19 + Vite 8 single-page app
├── tests/Reclaim.Tests/        xUnit tests (Smart Search scoring and accuracy)
├── tools/Reclaim.DataImport/   console app for importing the Kaggle CSV
├── docs/                       spec, roadmap, this file, AI-usage log, demo scripts
├── neon.ts                     Neon branch policy (applied with `neon deploy`)
├── package.json                Neon CLI config deps only (@neon/config, @neon/env)
└── Reclaim.slnx                .NET solution (Api + Tests + DataImport)
```

Local-only files (gitignored):
- `.neon`: links this folder to Neon project `falling-term-25296710`, branch `production`.
- `.env.local`: `DATABASE_URL` (pooled), `DATABASE_URL_UNPOOLED` (direct), and `NEON_BRANCH`, pulled by `neon deploy` or `neon env pull`.

## How the pieces connect

```
React (Vite dev server)  ──HTTP/JSON──▶  Reclaim.Api (ASP.NET Core)  ──Npgsql + Dapper──▶  PostgreSQL 18 on Neon
                                                                                                ▲
                                                 Reclaim.DataImport (CsvHelper + Dapper) ───────┘
```

- The API is the only component the browser talks to. All SQL is hand-written and run through Dapper.
- The app uses the **pooled** `DATABASE_URL`. Schema and seed loads use the **direct** `DATABASE_URL_UNPOOLED`, as Neon recommends for migrations.
- `ItemSecretDetails` must never be sent to non-staff users. The API, not the frontend, enforces this.

---

## Database (`database/`)

### Tables
There are 9 tables, one script each in `database/tables/`. Column for column they match the Stage 3 schema in [project-spec.md](project-spec.md#relational-schema-pks-listed-first), plus `Items.held_at_location_id` (see deviations).

The files are numbered `01_Users.sql` … `09_MatchCandidates.sql` in foreign-key order. Run them in filename order.

`00_Timezone.sql` runs first and sets the database's time zone to `America/New_York`, so timestamps are Akron time. Neon's pooled connections can keep UTC, so **API inserts that default to "now" use `CURRENT_TIMESTAMP AT TIME ZONE 'America/New_York'` explicitly** (see `POST /api/claims`). Applied to Neon on 2026-10-24.

`VerificationAttempts` is an audit log, so it does **not** cascade: an item with attempts can't be deleted.

`MatchCandidates` rows are generated data, so both of its foreign keys use `ON DELETE CASCADE`: deleting a report or an item removes its saved matches.

Table names are unquoted, so Postgres stores them in lowercase (`items`, `lostreports`, …). **Never double-quote identifiers in SQL or Dapper queries**: `"Items"` refers to a different, nonexistent table.

### Seed data (`database/seed/`)

| File | Fills | Rows | Source |
|---|---|---|---|
| `01_Categories.sql` | categories | 13 | Team-defined categories |
| `02_Locations.sql` | locations | 104 buildings (`room_or_area` NULL) + 3 drop-off desks | UA campus map. The desks (`is_dropoff_point = TRUE`) are the Student Union Information Desk, Bierce Library Circulation Desk and UA Police Department Front Desk, one per seeded staff member |
| `03_Items.sql` | items | 400 | Cleaned rows from the Kaggle dataset, with stations mapped to UA buildings; all set to `status = 'stored'`. Dates span 2026-02-19 to 2026-03-21; 10 rows dated Feb 29 (invalid in 2026) were moved to Feb 28. The Kaggle names were generic (114 rows were just "Bag"), so on 2026-10-24 every row got a distinct, realistic name and description (e.g. "Navy JanSport backpack"). Category, building, date and any Kaggle color were kept. New text never gives away the row's secret detail. Pickup desk: wallets, electronics, keys, jewelry, documents and cash go to UAPD; bags go to the Student Union (most room); everything else goes to Bierce |
| `04_Users.sql` | users | 20 | Team-entered accounts: 2 `dev` (Travis, Davonte), 3 `staff` (one per lost-and-found desk), 15 `user` students. UANet-style emails and 7-digit UA IDs. Every demo password is `reclaim`, stored as a salted BCrypt hash from pgcrypto's `crypt(..., gen_salt('bf', 10))`, which BCrypt.Net-Next verifies. Enables the `pgcrypto` extension |
| `05_ItemSecretDetails.sql` | itemsecretdetails | 40 | Hidden details on seeded items (e.g. "Broken zipper"), matched by item name, building and date found |
| `06_LostReports.sql` | lostreports | 6 | Filed by 6 different students: 3 `closed` (item returned), 3 `open`. "Navy blue jacket" describes a real stored item, a known answer for Smart Search |
| `07_Claims.sql` | claims | 4 | Each approved by a staff member: 3 linked to a lost report, 1 walk-in (`report_id` NULL). Sets those items to `claimed` |
| `08_SmartSearchReports.sql` | lostreports | 100 | Smart Search test set: open reports from the 15 students, each describing one stored item in the owner's own words, lost 0–3 days before it was found. Each row's `expected_item` (the item's unique name) is the answer key for measuring accuracy and isn't stored. 12 rows are harder on purpose: a nearby building (8) or another category (4, e.g. a watch filed under Electronics). **Loaded on Neon 2026-11-29** as report ids 11–110 |

How the seed scripts behave:
- Seeds look up related rows by natural keys (category name, building, user email, item name + building + date found), never by hard-coded IDs.
- **Safe to rerun:** `01`, `02`, `04`, `06`, `07`, `08` (they skip rows that already exist).
- **Not safe to rerun:** `03` and `05` insert duplicates.
- Item names are unique, so the name + building + date lookups in `05` and `07` always hit exactly one item.

### Migrations (`database/migrations/`)
One-time scripts for databases loaded from an older seed. Not needed on a fresh load.

| File | What it does |
|---|---|
| `2026-10-24_distinct_item_names.sql` | Updates the 400 seeded items to the new names and descriptions, matching by `item_id` and the old name, so items created, edited or deleted through the app are skipped. Runs in one transaction. **Run on Neon 2026-10-24:** 399 rows updated; item 13 had been deleted during testing |
| `2026-10-25_item_pickup_location.sql` | Adds the 3 drop-off desks, adds `items.held_at_location_id`, fills it for every item with the same rule as `03_Items.sql`, then sets it NOT NULL. One transaction. **Run on Neon 2026-10-25:** desks got ids 105 (UAPD), 106 (Student Union), 107 (Bierce); items split 139 UAPD / 156 Union / 105 Bierce |
| `2026-11-26_bcrypt_passwords.sql` | Enables `pgcrypto`, then replaces every base64 password with a salted BCrypt hash of the decoded password. Skips rows already hashed (`$2…`), so it is safe to rerun. One transaction. **Run on Neon 2026-11-28:** all 20 users hashed; each verifies against `reclaim` |
| `2026-11-29_match_candidates_cascade.sql` | Recreates both `matchcandidates` foreign keys with `ON DELETE CASCADE`. One transaction. **Run on Neon 2026-11-29** |

### Known issues
- `Users.role` allows `user`, `staff` and `dev`.

The schema and seed scripts were tested on PGlite (Postgres 17 compiled to WASM), then loaded into Neon (`reclaimdb`, PostgreSQL 18.6). `01`–`03` were loaded on 2026-10-21 and `05` by Davonte. On 2026-10-24 the original placeholder users were replaced with `04`'s realistic users, and `06`–`07` were loaded. **Neon is fully seeded; don't rerun the unsafe seeds there.**

---

## Backend (`backend/Reclaim.Api`)

**Status:** connected to Neon; every endpoint below is done.

| Concern | Current state |
|---|---|
| Packages | Dapper, Npgsql, BCrypt.Net-Next, FuzzySharp, Microsoft.AspNetCore.OpenApi (the OpenAPI document), Swashbuckle (only its Swagger UI, in Development) |
| `Program.cs` | Loads `.env.local`, registers one `NpgsqlDataSource` singleton, cookie authentication, the `Staff` policy, controllers + OpenAPI. No CORS (Vite proxies `/api`) |
| Auth | Login sets an HttpOnly, SameSite=Strict cookie (`reclaim_session`, 8 hours, sliding) holding the user's id, name, email and role. A fallback policy makes **every endpoint require a signed-in user** unless marked `[AllowAnonymous]` (only `/health/db`, `/api/auth/login` and OpenAPI). `[Authorize(Policy = Policies.Staff)]` allows `staff` and `dev`. No session returns 401 and the wrong role returns 403, never a redirect |
| `Auth/CurrentUser.cs` | `User.GetUserId()` and `User.IsStaff()` for controllers, plus the `Policies.Staff` name |
| `public partial class Program` | Declared at the end of `Program.cs` so the integration tests can start the API with `WebApplicationFactory<Program>` |
| `EnvFile.cs` | Walks up from the working directory to the nearest `.env.local` and loads it into environment variables. Never overrides variables that are already set |
| `Matching/MatchScorer.cs` | Smart Search's scoring algorithm (see below). Pure functions with no database access, so it is unit tested directly |
| `Matching/MatchService.cs` | Runs the scorer against the database and rewrites a report's `matchcandidates` rows (delete, then insert the top 5, in one transaction). Registered as a singleton |
| `Verification/IdentityVerifier.cs` | Identity Verification's answer check and lockout rule (see below). Pure functions, unit tested directly |
| `Data/DatabaseUrl.cs` | Converts Neon's `postgresql://` URL to an Npgsql connection string (SSL required, plus channel binding when the URL asks for it) |
| Connection string | `DATABASE_URL` from `.env.local` or the environment. The API won't start without it. Never put it in `appsettings.json` |
| Ports | http://localhost:5102, https://localhost:7209 |

**Data access pattern:**
- Inject `NpgsqlDataSource`, then `await using var connection = await dataSource.OpenConnectionAsync();` and run Dapper queries on it.
- Each controller holds its own SQL as plain strings, using C# raw strings (`"""`) for multi-line queries.
- `DefaultTypeMap.MatchNamesWithUnderscores = true` (set in `Program.cs`) maps snake_case columns like `category_id` to PascalCase properties like `CategoryId`, so queries select real column names without aliases.
- Response shapes live in `Models/` as records. JSON output is camelCase (`categoryId`).
- Feature routes are prefixed with `api/`.
- Writes that touch several tables (claims) run in one transaction (`BeginTransactionAsync`), so they all succeed or none do. Rules the schema can't express (a linked report must be the claimant's) are checked inside that transaction.

### Endpoints

| Method | Route | Role | Description | Tables |
|---|---|---|---|---|
| GET | `/health/db` | anyone | Returns the Postgres version and item count to prove the API can reach Neon | items |
| GET | `/api/categories` | any | All categories, sorted by name (for dropdowns) | categories |
| GET | `/api/locations` | any | All locations, sorted by building (for dropdowns) | locations |
| GET | `/api/items` | any | Search items. Optional `search` (partial match on name or description), `categoryId`, `locationId`, `status`. Newest first | items, categories, locations |
| GET | `/api/items/{id}` | any | One item with its category and building names and its pickup desk; 404 if missing | items, categories, locations |
| GET | `/api/items/{id}/history` | any | **The multi-table join.** Item details, category, found location, pickup desk, the staff who logged it, its claim (date, claimant, approving staff), the lost report behind the claim, and the failed verification count. Claimant email and failed count are `null` for non-staff. All `LEFT JOIN`s, so unclaimed items still return; 404 if missing | items, categories, locations, users (×3), claims, lostreports, verificationattempts |
| POST | `/api/items` | staff | Create an item, with `logged_by` set to the signed-in staff member; returns 201 with the new item. Optional `secretDetails` (up to 10 strings, 255 characters each) are saved in the same transaction; a missing or null list leaves them unchanged. A stored item is then checked against every open report, and any report it would make the top 5 for is re-matched. `heldAtLocationId` is required. 400 on validation errors, a nonexistent category/location, or a pickup location that isn't a drop-off point | items, locations |
| PUT | `/api/items/{id}` | staff | Replace an item's fields (same checks and matching as POST); 404 if missing, 409 if the change moves the status into or out of `claimed` (only the claims endpoints do that; POST refuses `claimed` with 400) | items, locations |
| DELETE | `/api/items/{id}` | staff | Delete an item (its secret details cascade); 204, 404 if missing, 409 if it has claims or verification attempts | items |
| GET | `/api/items/{id}/secret-details` | staff | The item's hidden details (`detailId`, `detailText`), for the edit form. **The only endpoint that returns them.** 404 if the item is missing | itemsecretdetails |
| GET | `/api/items/{id}/verification?userId=` | staff | Where a claimant stands on an item: `detailCount`, `passed`, `recentFailures` (last 24 hours), `maxFailedAttempts`, `lockedUntil`. Never includes the details | itemsecretdetails, verificationattempts |
| POST | `/api/items/{id}/verification` | staff | Check a claimant's answer (`userId`, `answer` up to 300 characters). Logs the attempt and returns the new status. 400 if the item has no details or the claimant doesn't exist, 409 if the item isn't `stored`, 423 if the claimant is locked out | items, itemsecretdetails, verificationattempts, users |
| GET | `/api/verification-attempts` | staff | Every attempt with item, claimant name and email, time and result. Optional `itemId`, `userId`, `passed`. Newest first | verificationattempts, items, users |

| GET | `/api/users` | staff | All accounts (id, name, email, role), devs then staff then students. Never returns `password_hash` | users |
| POST | `/api/auth/login` | anyone | Checks `email` (case-insensitive) and `password` against the BCrypt hash. Sets the session cookie and returns the account (id, name, email, role), or 401 "Incorrect email or password." for an unknown email or a wrong password alike | users |
| GET | `/api/auth/me` | any | The signed-in account, read from the cookie (lets the frontend restore a session on reload) | — |
| POST | `/api/auth/logout` | any | Clears the session cookie; 204 | — |
| GET | `/api/lost-reports` | any | Search lost reports. Optional `search` (name or description), `userId`, `status`. Newest first. Non-staff always get only their own (`userId` is forced) | lostreports, users, categories, locations |
| GET | `/api/lost-reports/{id}` | owner/staff | One report with reporter, category and building names; 404 if missing, 403 if it isn't yours | lostreports, users, categories, locations |
| POST | `/api/lost-reports` | any | File a report; `userId` required and must be your own unless you're staff (403), status defaults to `open`. Runs Smart Search before returning, so matches are ready right away. 201, or 400 on validation errors or a nonexistent user/category/location | lostreports |
| PUT | `/api/lost-reports/{id}` | owner/staff | Replace a report's fields and re-run Smart Search; 404 if missing, 403 if it isn't yours or you reassign it to someone else | lostreports |
| DELETE | `/api/lost-reports/{id}` | owner/staff | Delete a report; 204, 404 if missing, 403 if it isn't yours, 409 if a claim links to it (close it instead). Its saved matches cascade | lostreports |
| GET | `/api/lost-reports/{id}/matches` | owner/staff | Smart Search results: saved candidates with item name, description, category, building, date found and score. Only items still `stored`, best score first | matchcandidates, items, categories, locations |
| POST | `/api/lost-reports/{id}/matches` | owner/staff | Re-run Smart Search for one open report and return the new matches | matchcandidates, items, lostreports |
| POST | `/api/lost-reports/matches` | staff | Re-run Smart Search for every open report; returns `{ saved }`, the number of rows written. Used to backfill the seeded reports | matchcandidates, items, lostreports |

| GET | `/api/claims` | staff | List claims with item, claimant, approver and report names. Optional `itemId`, `userId`, `approvedBy`. Newest first | claims, items, users (×2), lostreports |
| GET | `/api/claims/{id}` | staff | One claim; 404 if missing | same |
| POST | `/api/claims` | staff | Approve a claim, with the signed-in staff member as the approver. **One transaction:** insert the claim, set the item to `claimed`, close the linked report. 400 if the report isn't the claimant's, the claimant hasn't passed verification for an item with hidden details, or the item/claimant doesn't exist; 409 if the item isn't `stored` | claims, items, lostreports |
| PUT | `/api/claims/{id}` | staff | Change claimant, report or date (not the item or approver). A new claimant must have passed verification, as in POST. If the report changes, the old one reopens and the new one closes | claims, lostreports |
| DELETE | `/api/claims/{id}` | staff | Undo a claim. **One transaction:** delete it, set the item back to `stored`, reopen the linked report | claims, items, lostreports |

**Role column:** _anyone_ needs no login, _any_ means any signed-in user, _staff_ means `staff` or `dev`, and _owner/staff_ means the report's own user or staff. The API enforces all of these.

`Reclaim.Api.http` has a ready-to-send request for every endpoint.

### Identity Verification (`Verification/`)
Staff record **hidden details** when they log or edit an item (e.g. `Initials "JM" on tag`). At the desk, staff ask the claimant what makes the item theirs and type the answer in; the server checks it. Staff never see the details in the claim dialog, so they can't lead the claimant.

- **Answer check** (`IdentityVerifier.Check`): each detail is reduced to its **key words**: lowercased, punctuation and stop words removed, plurals trimmed, and any word already in the item's public name or description dropped (so "luggage tag" can't be guessed from the catalog). A detail counts as identified when the answer mentions at least half its key words. Words match exactly, with small typos (FuzzySharp `Ratio` ≥ 80), or as part of a longer word ("comb" in "haircomb"). The claimant passes by identifying at least half the item's details, rounded up.
- **Lockout** (`IdentityVerifier.LockedUntil`): 3 failed attempts for the same item and claimant within 24 hours lock that claimant out of that item until 24 hours after the oldest of those failures. A pass ends the lockout question for good.
- **Logging:** every check inserts a `verificationattempts` row (Akron time). A locked-out claimant's request is refused with 423 and isn't logged.
- **Claims:** `POST /api/claims` (and a claimant change in `PUT`) is refused with 400 unless the claimant has a passed attempt for the item, when the item has hidden details. Items without details can still be approved; the dialog tells staff to confirm ownership another way.
- **Privacy:** hidden details only leave the API through the staff-only `GET /api/items/{id}/secret-details`. `SecretDetailsAccessTests` starts the real API and checks that a student gets 403 there and that the detail text appears in none of the item responses a student can reach.

### Smart Search (`Matching/`)
Compares a lost report with every `stored` item and scores each from 0 to 100:

| Factor | Points | How |
|---|---|---|
| Text | 60 | Both sides are lowercased, stripped of punctuation and stop words ("my", "with", "the"…). Score = the higher of FuzzySharp `TokenSortRatio` on the two names, or the average of `TokenSetRatio` and `TokenSortRatio` on name + description |
| Category | 15 | Same category: full points; different: 0; report left it blank: half |
| Location | 15 | Same building (report's last seen vs. item's found location), same rule as category |
| Date | 10 | Full points if found from 1 day before to 2 days after the loss, falling linearly to 0 at 14 days; 0 outside that; half if the report has no date |

An item only becomes a candidate if its text similarity is at least 0.4 (24 of the 60 points) **and** its total is at least 55. Without the text floor, an unrelated item in the same building and category scored about 54 on location and date alone. The top 5 candidates are saved to `matchcandidates`.

**Accuracy** (`SmartSearchAccuracyTests`, run on Neon 2026-11-29): for all 100 test reports in `08_SmartSearchReports.sql` (the test skips any whose item has since been claimed or disposed, and says how many), the right item ranks **first (100/100)**. Text alone ranks it first for 92/100; category, building and date fix the rest. The right item's score averages 89 (lowest 69) and beats the runner-up by 28 points on average. The smallest gap is 7 points, on "Soccer bag", which the owner reported at the wrong building.

---

## Data import tool (`tools/Reclaim.DataImport`)

**Status:** `Console.WriteLine("Hello, World!")`. CsvHelper, Dapper and Npgsql are referenced. The raw CSV is expected under `database/data/`, which is gitignored.

---

## Frontend (`frontend/`)

React 19 + Vite 8, with **Mantine 9** (components, plus `@mantine/form` for form state and validation), **React Router 8** (pages), and **Tabler icons**. Plain JavaScript, no TypeScript.

| File / folder | Purpose |
|---|---|
| `vite.config.js` | Dev server proxies `/api` to http://localhost:5102, so the browser only talks to one origin and the API needs no CORS setup |
| `src/main.jsx` | Wraps the app in `MantineProvider` (theme), `Notifications` (toasts), `BrowserRouter`, and `AuthProvider` |
| `src/App.jsx` | Route table. `/login` stands alone; every other page sits behind `RequireAuth` and renders inside `AppLayout`. The item form and claims routes also need staff |
| `src/theme.js` | UA navy (`akronBlue`, #041E42) and gold (`akronGold`, #A89968) as Mantine colors; navy is the primary color |
| `src/api.js` | `api.get/post/put/delete(path, body)`. Prefixes `/api`, sends JSON, and throws an `Error` with a readable message from the API's validation or plain-text errors. Any 401 calls the handler set with `onUnauthorized`, which signs the user out |
| `src/auth/` | `AuthProvider` asks `GET /api/auth/me` who is signed in on load (the session is an HttpOnly cookie, so the browser can't read it) and clears the account on any 401. `useAuth()` returns `{ account, isStaff, loading, login, logout }`. `RequireAuth` sends signed-out visitors to `/login` (remembering the page they wanted) and, with `staffOnly`, sends non-staff to the catalog. `UserMenu` is the header's role badge and name, with the email and **Log out** in its dropdown |
| `src/layout/AppLayout.jsx` | Navy header with gold underline: logo, nav links (Claims and Verification show only for staff/dev), user menu. Pages render in a gray content area |
| `src/layout/PageHeader.jsx` | Shared page title, description, and action buttons |
| `src/pages/` | One component per route |
| `src/components/StatusBadge.jsx` | Colored badge for item and lost report statuses |
| `src/components/DetailSection.jsx` | `Section` (titled card) and `Field` (label over a value), shared by the item and lost report detail pages |
| `src/components/ApproveClaimModal.jsx` | Staff dialog that hands an item to its owner: searchable claimant (`GET /api/users`), an optional link to one of that claimant's **open** lost reports, then the **identity check** from `GET /api/items/{id}/verification`. If the item has hidden details, staff type the claimant's answer and **Check answer** posts it; **Approve claim** stays disabled until it passes. Shows attempts used, a lockout alert with the time it lifts, or a note when the item has no details. Then `POST /api/claims`, with the signed-in staff member as the approver |
| `src/hooks/useLookups.js` | Loads categories and locations as Select options (`categoryOptions`, `locationOptions`) for filters and forms |
| `src/format.js` | `formatDate` ("Mar 21, 2026") and `formatDateTime`; dates are parsed by parts so time zones can't shift the day |

**Conventions:**
- Use Mantine components and theme colors (`akronBlue`, `akronGold`) instead of custom CSS. Custom CSS goes in a `*.module.css` next to its component.
- Pages call the API through `api.js`, never `fetch` directly.
- Hide staff-only actions with `isStaff` from `useAuth()`, and wrap staff-only routes in `<RequireAuth staffOnly />`. This only tidies the UI; the API enforces the real rules.
- Show failures with `notifications.show({ color: 'red', ... })`.

### Pages
| Route | Page | Who | Status |
|---|---|---|---|
| `/login` | `LoginPage` | signed out | Done. Email and password, posted to `POST /api/auth/login`. A wrong login shows the API's message in a red alert. On success, or if already signed in, goes to the page that sent you here (or the catalog) |
| `/` | `CatalogPage` | everyone | Done. Search box (debounced 300 ms), category, building and status filters, all sent to `GET /api/items`. Shows `stored` items by default; table of 25 per page. Clicking a row opens its detail page. Staff see a **Log item** button |
| `/items/:id` | `ItemDetailPage` | everyone | Done. Shows `GET /api/items/{id}/history`. Stored items show a **Pick up at** banner with the drop-off desk and a note to bring a UA ID. Item details (category, building and room, held at, date found, logged by) and its claim (date, claimant, approving staff, linked lost report). Claimant email and failed verification count show only for staff; the count links to the Verification page filtered to this item. Staff also get **Edit** and **Delete** (with a confirm dialog; the API's 409 message shows if the item has claims), and on stored items **Approve claim**, which opens `ApproveClaimModal` and reloads the page when it succeeds |
| `/items/new`, `/items/:id/edit` | `ItemFormPage` | staff/dev (route guarded, buttons hidden) | Done. One form for both: name, description, category, building, held at (required; drop-off desks only), date found (native date input), status, photo URL, and **Hidden details** (add/remove rows, up to 10; loaded from `GET /api/items/{id}/secret-details` when editing). `POST` or `PUT /api/items`, then opens the item. Status offers only stored/disposed; `claimed` is set by the claims endpoints, so a claimed item's status is locked |
| `/lost-reports` | `LostReportsPage` | everyone | Done. Table of reports from `GET /api/lost-reports`, newest first. Staff see every report with a "Reported by" column; everyone else sees only their own (the API filters them). Clicking a row opens the report. **Report lost item** button for everyone |
| `/lost-reports/new` | `LostReportFormPage` | everyone | Done. Name, description, category, last-seen building, date lost. `POST /api/lost-reports` as the signed-in user, then opens the new report so its matches show right away. Status starts `open` |
| `/lost-reports/:id` | `LostReportDetailPage` | owner/staff (the API returns 403 otherwise) | Done. The report's details beside **Possible matches** from `GET /api/lost-reports/{id}/matches`: item, found at, date found, and a score badge (teal 80+, gold 65+, gray below). Clicking a match opens the item. Open reports get **Search again** (`POST .../matches`) |
| `/claims` | `ClaimsPage` | staff/dev (route guarded, nav link hidden) | Done. Table of every claim from `GET /api/claims`, newest first: item (links to its page), claimant, lost report (or "Walk-in"), approver, claim date. **Undo** asks for confirmation, then `DELETE /api/claims/{id}` puts the item back to stored and reopens its report |
| `/verification` | `VerificationPage` | staff/dev (route guarded, nav link hidden) | Done. Verification attempts from `GET /api/verification-attempts`: time, item (links to it), claimant and email, Passed/Failed badge. Filters: result (Failed by default, Passed, All), claimant, and item via `?itemId=` (shown as a removable chip) |

---

## Local setup

1. **Neon CLI:** `npm i -g neon`, then `neon login`.
2. **Connection string:** from the repo root, run `neon link --project-id falling-term-25296710` (once per machine), then `neon env pull`. This writes `.env.local`.
3. **Database** (only for a fresh branch; `production` is already loaded): run `database/tables/*.sql`, then `database/seed/*.sql`, each in filename order, over `DATABASE_URL_UNPOOLED` (pgAdmin 4 or `psql`).
4. **API:** `dotnet run --project backend/Reclaim.Api --launch-profile http`, then open http://localhost:5102/health/db to check the connection. In Development, OpenAPI is at `/openapi/v1.json` and Swagger UI at http://localhost:5102/swagger (log in with `POST /api/auth/login` there first).
5. **Frontend:** `cd frontend && npm install && npm run dev`, then open http://localhost:5173. The API must be running too, since Vite forwards `/api` calls to it.

6. **Tests:** `dotnet test tests/Reclaim.Tests`. `MatchScorerTests` and `IdentityVerifierTests` need nothing. `SmartSearchAccuracyTests` and `SecretDetailsAccessTests` read Neon through `.env.local` (read-only) and pass without checking anything when `DATABASE_URL` isn't set.

_These steps become the Stage 7 setup instructions, so keep them accurate._

### New teammate checklist
1. Accept the Neon organization invite.
2. Install Node.js 24 and the .NET 10 SDK, then `npm i -g neon` and `neon login`.
3. Pull the `dev` branch, then run from the repo root:
   `neon link --org-id org-cold-lab-38223341 --project-id falling-term-25296710 --branch production -y`
   and then `neon env pull`.
4. Start the API from the repo root with `dotnet run --project backend/Reclaim.Api --launch-profile http`, then open http://localhost:5102/health/db. It should return `itemCount: 400`.

Everyone shares the `production` database, so writes are visible to the whole team. Never rerun the seed scripts against it.

---

## Feature status vs. spec

| Feature (from spec) | Status |
|---|---|
| Schema (9 tables) | Done; loaded on Neon |
| Real data: categories, locations, items | Loaded on Neon (13 / 107 / 400), including the 3 drop-off desks |
| API ↔ Neon connection | Done (`/health/db`) |
| Test users / secret details | Seeded (20 users, 40 details) |
| Test lost reports / claims | Seeded (6 reports, 4 claims) |
| Smart Search test set (~100 reports with known answers) | Loaded on Neon (`08_SmartSearchReports.sql`, 100 reports) |
| Insert/update/delete (users: lost reports; staff: everything) | Done for items, lost reports and claims (API) |
| Search by name / location / category | Done (`GET /api/items`) |
| Item-history join (status, claim date, approving staff, found location) | Done (`GET /api/items/{id}/history`, shown on the item detail page) |
| Login (BCrypt) | Done: BCrypt check, cookie session, roles enforced on every endpoint, login page and guarded routes |
| Smart Search (FuzzySharp scoring → MatchCandidates) | Done: scoring, matches saved on report and item writes, matches view, unit tests; right item ranked first for 100/100 test reports |
| Identity Verification (ItemSecretDetails, VerificationAttempts) | Done: hidden details on the item form, answer check and lockout, attempt log and staff Verification page, claims require a pass, unit and access tests |

## Deviations from spec
Report these in the next stage report.

| Spec says | Code does | Why / action |
|---|---|---|
| Items loaded by C# CsvHelper import tool (Stage 3 §3.1) | Items loaded from hand-written `03_Items.sql` | Finish the import tool, or explain the change in the Stage 4 report |
| ~10,000 Kaggle records | 400 items seeded | Explain in Stage 4 if it stays this way |
| Item data comes from the Kaggle dataset (Stage 3 §3) | Category, location and date come from Kaggle, but names and descriptions were rewritten (AI-assisted) because the originals were too generic to tell items apart | Generic names made the catalog unusable and would break Smart Search's text matching. Explain in the Stage 4 report |
| `Users.role` is `user` or `staff` (Stage 3 schema) | Adds a third role, `dev` | A real deployment needs an admin role above staff to manage staff accounts and the system |
| `Items` has no pickup location (Stage 3 schema) | Adds `held_at_location_id` NOT NULL, FK to a `Locations` row with `is_dropoff_point = TRUE` (checked by the API) | Users had no way to know where to collect an item; this also puts the unused `is_dropoff_point` column to work. Explain in the Stage 4 report |
