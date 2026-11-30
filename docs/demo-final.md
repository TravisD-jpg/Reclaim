# Final Demo (Stage 6) — Script

10–15 minutes: about 7 minutes of slides and two live segments of about 3 minutes each. The deck is `Reclaim_Final_Demo.pptx` (kept out of git, so share it directly); each slide's talking points are in its speaker notes.

Every password is `reclaim`. Before starting, run the API and the frontend (see [codebase.md](codebase.md#local-setup)) and open two browser windows: one signed in as staff, one as a student.

| Role | Account |
|---|---|
| Staff | Maria Lopez, `ml57@uakron.edu` |
| Student | Jordan Kim, `jk214@uakron.edu` |
| Claimant for the verification demo | Hannah Reyes, `hr93@uakron.edu` (no sign-in needed; staff pick her in the dialog) |

## Slides 1–6 (~4 min)
Cover, problem, stack, what changed since Stage 4, E/R model, real data. Talking points are in the notes.

## Part 1 — Basic functions (slide 7, ~3 min)
1. **Login and roles:** sign in as the student. There is no **Log item** button and no Claims or Verification tab. Then use the staff window.
2. **Search:** type `jansport` in the Catalog search. Add a category or building filter, then switch status to **All**. Every filter goes into one SQL `WHERE` clause.
3. **Insert:** **Log item**, fill in the form, add a hidden detail, save. The new item opens.
4. **Update:** **Edit**, change the description, save.
5. **Delete:** **Delete** and confirm. Optional: try to delete a claimed item; the API refuses with a clear message.
6. **Multi-table join:** open **Gray Galaxy Buds2** (claimed). One query joins items, categories, locations (found and pickup desk), claims, users three times (logged by, claimant, approver) and the lost report behind the claim.

## Slides 8–11 (~4 min)
Smart Search scoring and results, then Identity Verification flow and answer checking.

## Part 2 — Advanced functions (slide 12, ~3 min)
**Smart Search**
1. As the student, **Lost Reports → Report lost item**: name `Purple Takeya water bottle`, description `Purple insulated bottle with a spout lid`, date lost `2026-02-25`. Leave category and building blank.
2. Filing opens the report with its matches. **Purple Takeya bottle** should be first, at about 83.
3. Backup if needed: as staff, open the seeded report **Navy blue jacket** (Marcus Bell). It finds **Navy blue Columbia jacket** at about 87.

**Identity Verification**
1. As staff, open **Black canvas duffel** (Dave's Market). Its hidden detail is `Initials "JM" on tag`; don't read it aloud.
2. **Approve claim** → claimant **Hannah Reyes**. The identity check appears, and **Approve claim** is disabled.
3. Wrong answer: `there's a luggage tag on it`. It fails, because "luggage tag" is already in the public description. Shows "1 of 3 attempts used".
4. Right answer: `my initials JM are on the tag`. It shows **Identity verified**. **Approve claim**, and the item becomes claimed.
5. Open **Verification** in the header: both attempts are listed, the failed one first by default.
6. Optional: show an item with no hidden details. The dialog says to confirm ownership another way.

**Don't fail three times** on the same item and claimant: that locks the claimant out of that item for 24 hours.

## Slides 13–14 (~1 min)
Testing, then questions.

## After the demo
- **Claims → Undo** on the Black canvas duffel puts it back in storage. Its verification attempts stay, since they're an audit log.
- The Purple Takeya report can stay open. The UI has no delete button for reports, so to remove it use `DELETE /api/lost-reports/{id}` in Swagger (http://localhost:5102/swagger); its saved matches go with it.
- Delete the item logged in part 1 if it's still there.
