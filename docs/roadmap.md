# Reclaim — Roadmap

The ordered plan from now to final submission. Each checkbox is roughly one block of work and one commit. Check items off as they land, and keep [codebase.md](codebase.md) in sync.

Requirements come from [project-spec.md](project-spec.md).

_Last updated: 2026-11-29_

---

## Phase 0 — Setup ✅
- [x] Repo, solution, API, import tool, and React scaffolds
- [x] Schema (9 tables) and seed data (13 categories, 104 locations, 400 items)
- [x] Neon project linked; schema and seed loaded
- [x] API connected to Neon (`/health/db`)
- [x] Project docs (spec, codebase, AI log)

## Phase 1 — Basic functions (due **Oct 23**)
Goal: everything Stage 4 asks us to demo.

**Data**
- [x] Seed 20 team-entered users (2 dev, 3 staff, 15 students), base64 passwords for now
- [x] Seed secret details for 40 items (used later by Identity Verification)
- [x] Seed a handful of lost reports and claims so the history join returns real rows

**API**
- [x] Vite dev-server proxy for `/api` (replaces CORS)
- [x] `GET /api/categories`, `GET /api/locations` (for form dropdowns)
- [x] Items CRUD: `GET /api/items`, `GET /api/items/{id}`, `POST`, `PUT`, `DELETE`
- [x] Item search: name/description (partial match), location, category, and status filters on `GET /api/items`
- [x] Item history join: `GET /api/items/{id}/history`, joining item, category, found location, logged-by staff, claim, claimant, and approving staff
- [x] Lost reports CRUD (`/api/lost-reports`)
- [x] `GET /api/users` for the account switch
- [x] Claims CRUD (`/api/claims`), with item and report statuses kept in sync

**Frontend**
- [x] Mantine setup with UA theme, routing, app layout, and an API client
- [x] Temporary "Acting as" account switch in the header (replaced by login in Phase 3, now removed)
- [x] Catalog page with search and filters
- [x] Item detail page with history
- [x] Add/edit item form (staff), plus delete on the detail page
- [x] Lost report form, plus the lost reports list

## Phase 2 — Stage 4 demo and report (due **Oct 26**) ✅
- [x] Make the seed items realistic: many share the same generic name and description (e.g. "Jewelry" / "Metal jewelry."), so give each a distinct name and description before the demo
- [x] Demo script, 5–8 minutes: talking points in [demo-stage4.md](demo-stage4.md)
- [x] Stage 4 report: title, summary, database and platforms, real data source, function descriptions, advanced-function plan

## Phase 3 — Login and roles (early Nov) ✅
Needed before Identity Verification, because it depends on staff-only permissions.
- [x] `POST /api/auth/login` with BCrypt password check (seed passwords switched from base64 to BCrypt)
- [x] Session or token; the API enforces user vs. staff on every endpoint (cookie session)
- [x] Login page; UI hides staff-only actions from regular users
- [x] Claims UI for staff: **Approve claim** on stored items (pick the claimant and an optional lost report), plus a Claims page listing every claim with **Undo**. Phase 6 adds the verification step in front of Approve

## Phase 4 — Advanced Function 1: Smart Search (due **Nov 13**) ✅
- [x] Write ~100 lost reports that describe known seeded items in the owner's own words (gives a test set with known answers): `08_SmartSearchReports.sql`
- [x] Scoring algorithm (0–100) that combines:
  - FuzzySharp text similarity on name and description;
  - category match;
  - location match;
  - how close the lost date is to the found date
- [x] Save top matches to `MatchCandidates` when a report is filed (and when staff log an item)
- [x] `GET /api/lost-reports/{id}/matches` and a matches view in the UI
- [x] Measure accuracy against the test set (for the Stage 5 report and the demo): right item ranked first for 100/100
- [x] Unit tests for the scoring algorithm (xUnit project): known matches score high, wrong items score low, and each factor is checked separately

## Phase 5 — Stage 5 progress report (due **Nov 25**) ✅
- [x] Current status, real data summary, and how Smart Search is implemented

## Phase 6 — Advanced Function 2: Identity Verification (due **Nov 27**) ✅
- [x] Staff add or edit secret details when logging an item; never returned to non-staff users
- [x] Claim flow: the claimant answers questions and the server checks the answers
- [x] Log every attempt in `VerificationAttempts`, and lock out after repeated failures
- [x] Staff view of failed attempts per item and per user
- [x] On pass: staff approves, `Claims` row created, item status set to `claimed`
- [x] Unit tests for the verification rules: answer checking, lockout after repeated failures, and secret details never returned to regular users

## Phase 7 — Polish and final demo (due **Nov 30**)
- [x] Bug fixes, UI cleanup, readability pass on all code
- [x] ~~_If time:_ replace base64 passwords with BCrypt hashes (seed and login)~~ Done early, in Phase 3
- [x] Slides and a 10–15 minute demo script covering basic functions and both advanced functions: `Reclaim_Final_Demo.pptx` (not in git) and [demo-final.md](demo-final.md)
- [ ] Rehearse against the time limit

## Phase 8 — Final submission (due **Dec 6**)
- [ ] Final report: implementation details, screenshots, contributions, lessons learned, future work
- [ ] Setup instructions (from [codebase.md](codebase.md#local-setup))
- [ ] List of changes made since the demo
- [ ] AI appendix
- [ ] `Stage7_7010607.zip`: report, source, setup instructions, slides

---

## Open decisions
| Question | Why it matters | Decide by |
|---|---|---|
| Finish the CSV import tool, or keep the SQL seed? | Stage 3 promised a C# import tool and ~10,000 records | Oct 26 (explain in the Stage 4 report) |
| ~~What does the Oct 26 demo do without login?~~ | **Decided Oct 24:** a temporary user/staff switch in the header. Real login stays in Phase 3 | — |