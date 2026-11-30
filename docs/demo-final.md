# Final Demo (Stage 6) — Script

10–15 minutes: about 8 minutes of slides on the new features, then one live demo of about 5 minutes, then questions. The deck is `Reclaim_Final_Demo.pptx` (10 slides, kept out of git, so share it directly); each slide's talking points and timing are in its speaker notes.

Every password is `reclaim`. Before starting, run the API and the frontend (see [codebase.md](codebase.md#local-setup)) and open two browser windows, both on the login page.

| Role | Account |
|---|---|
| Staff | Maria Lopez, `ml57@uakron.edu` |
| Student | Jordan Kim, `jk214@uakron.edu` |
| Claimant for the verification demo | Hannah Reyes, `hr93@uakron.edu` (no sign-in needed; staff pick her in the dialog) |

## Slides (~8 min)
| # | Slide | Time |
|---|---|---|
| 1 | Cover | 15 s |
| 2 | Recap of Stage 4 | 1 min |
| 3 | Login: hashed passwords, session cookie, roles | 1 min |
| 4 | Staff approve claims at the desk | 1 min |
| 5–6 | Smart Search: scoring, then results | 2.5 min |
| 7–8 | Identity Verification: flow, then answer checking | 2 min |
| 9 | 38 automated tests | 45 s |
| 10 | Live demo (stay on it for questions) | — |

## Live demo (~5 min)
**Login and roles**
1. In one window, try a wrong password: the error says "Incorrect email or password" and doesn't say which part was wrong. Then sign in as the student.
2. The student has no **Log item** button and no Claims or Verification tabs. Sign in as staff in the other window; those appear.

**Smart Search**
1. As the student, go to **Lost Reports → Report lost item**: name `Purple Takeya water bottle`, description `Purple insulated bottle with a spout lid`, date lost `2026-02-25`. Leave category and building blank.
2. Filing opens the report with its matches. **Purple Takeya bottle** should be first, at about 83. Click it to show the pickup desk.
3. Backup if needed: as staff, open the seeded report **Navy blue jacket** (Marcus Bell). It finds **Navy blue Columbia jacket** at about 87.

**Identity Verification and approving a claim**
1. As staff, open **Black canvas duffel** (Dave's Market). Its hidden detail is `Initials "JM" on tag`; don't read it aloud. **Edit** shows it under Hidden details if you want to prove it's there.
2. **Approve claim**, then claimant **Hannah Reyes**. The identity check appears, and **Approve claim** is disabled.
3. Wrong answer: `there's a luggage tag on it`. It fails, because "luggage tag" is already in the public description. Shows "1 of 3 attempts used".
4. Right answer: `my initials JM are on the tag`. It shows **Identity verified**. Click **Approve claim**: the item becomes claimed, and its page shows the claimant, the approver and the time.
5. Open **Verification** in the header: both attempts are listed, failed first by default. Then **Claims**, which has the new claim with **Undo**.

**If time allows:** the Stage 4 basics in 30 seconds. Search `jansport` in the Catalog, then **Log item**, **Edit** and **Delete**.

**Don't fail three times** on the same item and claimant: that locks the claimant out of that item for 24 hours.

## After the demo
- **Claims → Undo** on the Black canvas duffel puts it back in storage. Its verification attempts stay, since they're an audit log.
- The Purple Takeya report can stay open. The UI has no delete button for reports, so to remove it use `DELETE /api/lost-reports/{id}` in Swagger (http://localhost:5102/swagger); its saved matches go with it.
