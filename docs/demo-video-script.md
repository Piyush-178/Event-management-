# Demo Video Script — Event Management System (Wipro COE .NET Capstone)

**Deliverable this covers:** PPT slide 12, item 06 — "Demo Video / Walkthrough: 5–10 minute
recording showing registration, booking, roles and deployment."
**Target length:** ~8 minutes. Read the narration aloud at a normal pace; the timings below
assume that, not rushing.
**Status note (28 Nov 2026, evening):** record this only **after** `dotnet restore / build / test`
passes on your machine. The code has not been compiled anywhere yet, so a recording made
before that could show a broken build. See "Before you press record".

## Before you press record

1. Run the three verification commands first:
   `dotnet restore EventManagementSystem.sln` → `dotnet build EventManagementSystem.sln -c Release`
   → `dotnet test EventManagementSystem.sln`. All 8 xUnit tests should pass.
2. Start from a **fresh database** so the numbers on screen are clean. Stop the app, delete
   `src/EventManagement.API/eventmanagement.db` (and `.db-shm` / `.db-wal` if present), then
   start the app again — it re-seeds on first run. Seeded event dates are relative to first
   run (workshop in 7 days, conference in 14), so record soon after that fresh start.
3. Start the app with `dotnet run --project src/EventManagement.API` and open
   http://localhost:5000. Have a second browser window / tab ready on http://localhost:5000/swagger
   for the API section, and the `ci.yml` / `deploy-azure.yml` files open in your editor.
4. Do **not** show `appsettings.json` on screen — its JWT key is the placeholder marked
   `CHANGE_ME`. Do not show any real Azure secret or publish profile either.
5. Record the screen only (no face cam needed). Keep the browser zoom at 100% and close
   unrelated tabs. If a step goes wrong, stop and re-record that section — do not narrate
   around an error.

## Demo accounts (seeded)

| Role | Email | Password |
|---|---|---|
| Super Admin | admin@xyzevents.in | Admin@123 |
| Organiser | organiser@xyzevents.in | Organiser@123 |
| Participant | piyush@demo.in | Demo@123 |
| Participant | aarav@demo.in | Demo@123 |
| Participant | priya@demo.in | Demo@123 |

## Script

### 0:00–0:40 — The problem (show the app's login screen)

> "XYZ Events runs conferences, workshops, webinars and hackathons, but registration was
> manual — Excel sheets, emails and Teams messages. That meant duplicate registrations, seat
> allocation issues, and no central record. This capstone replaces that with a full-stack
> .NET application: an ASP.NET Core 8 Web API with JWT authentication, three roles — Super
> Admin, Event Organiser and Participant — plus bookings, an automatic waitlist, notifications
> and reports."

### 0:40–1:20 — Architecture in 40 seconds (show the solution in your editor)

> "The solution is one ASP.NET Core 8 app serving both the API and the single-page frontend.
> Controllers handle HTTP, the booking rules live in BookingService so they can be unit-tested,
> and Entity Framework Core talks to SQLite locally and SQL Server or Azure SQL in production.
> There are 8 xUnit tests for the booking engine, and two GitHub Actions workflows — one builds
> and tests on every push, the other deploys to Azure App Service."

Show, without reading aloud: `src/` (Controllers / Services / Data / wwwroot), `tests/`,
`.github/workflows/ci.yml`. Then open http://localhost:5000/swagger briefly:
> "Every endpoint is documented here in Swagger, and there is a health endpoint at /health."

### 1:20–2:10 — Organiser: publish a draft event

Log in as **organiser@xyzevents.in / Organiser@123**. Click **Manage Events**.

> "As an organiser I can create, edit, publish, cancel or delete my own events. This training
> event, Corporate Training: Advanced C# and Design Patterns, is still a Draft, so participants
> cannot see it. I publish it — and now it appears in Browse Events with its capacity of 40."

Click **Publish** on that draft. Then click **Browse Events** to show it listed.

### 2:10–3:10 — Participant: register and book

Log out. Click **Register** and create a new participant account with your own name and email
(any password, minimum 6 characters).

> "Public registration only ever creates a Participant — staff accounts are created by the
> Super Admin, so nobody can sign themselves up as an admin."

Log in with the new account, go to **Browse Events**, open
**Hands-on Workshop: GitHub Actions CI/CD** and click **Book Now**.
> "Booking is confirmed instantly while seats are available. This workshop only has capacity
> two, which is deliberate — it is the waitlist demo."

### 3:10–4:30 — The waitlist: fill it, queue, promote

Log out, log in as **piyush@demo.in / Demo@123**, book the same workshop — confirmed, seat 2 of 2.
Log out, log in as **aarav@demo.in / Demo@123**, book it —

> "The workshop is now full, so Aarav is not rejected — he joins the waitlist at position 1,
> and he can see that in My Bookings."

Now log in as **piyush@demo.in** again, go to **My Bookings** and click **Cancel** on the workshop.

> "Cancelling a confirmed booking promotes the first waitlisted participant automatically."

Log in as **aarav@demo.in**, open **My Bookings** (now Confirmed) and **Notifications** — the
promotion notification is there. Say this line while the notification is visible:
> "Every state change writes a notification — confirmation, cancellation, promotion and
> reminders — so nobody has to chase updates over email."

(If you skip the live registration in the previous section, the same flow works with the
seeded accounts alone: piyush@demo.in books seat 1, aarav@demo.in books seat 2, and
priya@demo.in joins the waitlist at #1 — then cancel piyush's booking to promote priya.)

### 4:30–5:20 — Organiser: attendance report and reminder

Log in as **organiser@xyzevents.in**, go to **Manage Events**, click **Attendance** on the
workshop.

> "The organiser sees exactly who is confirmed and who is waitlisted, and can download the
> same list as a CSV for the door."

Click **Download CSV**. Then click **Send Reminder** on the same event.
> "Reminders go to all confirmed participants as in-app notifications."

### 5:20–6:20 — Super Admin: dashboard and user management

Log in as **admin@xyzevents.in / Admin@123**.

> "The Super Admin sees system-wide numbers on the Dashboard — total events, published events,
> active, confirmed and waitlisted bookings — and manages users under User Management: creating
> organiser and admin accounts, changing roles, and deactivating accounts. Participants can
> only ever manage their own bookings, and organisers only their own events — that ownership
> check is enforced in the API, not just hidden in the UI."

Show the Dashboard cards, then **User Management** (do not change anyone's role live on camera).

### 6:20–7:30 — CI/CD and Azure, then close

Show `.github/workflows/ci.yml` in the editor:

> "On every push or pull request to main or develop, GitHub Actions restores packages, builds
> in Release, runs the 8 tests and fails the workflow if any test fails. On a successful run
> on main, the deploy workflow publishes and deploys to Azure App Service. Configuration —
> the JWT key and the database connection string — comes from App Settings, never from source
> control, and the deployment guide in docs/azure-deployment.md walks through the App Service
> and Azure SQL setup step by step, including a staging slot."

End on the Dashboard screen:
> "That is the full journey: register, log in, browse, book, waitlist and promotion, reports
> and reminders, admin control, and a pipeline that builds, tests and deploys it. Thank you."

## If you run short or long

- **Under 5 minutes:** you skipped a role — add the Admin section (5:20–6:20); it is the
  easiest minute to gain and evaluators weight all three roles.
- **Over 10 minutes:** cut the Swagger detour and the CSV download, not the waitlist
  promotion — the waitlist is the feature that separates this from a plain CRUD demo.

## Pre-submission checklist (against the deck's evaluation, slide 13)

| Weight | Area | Status on 28 Nov 2026 evening |
|---|---|---|
| 30% | Functionality — all three roles, booking & capacity logic correct | Code complete; **unverified** until `dotnet test` passes on your machine |
| 25% | Architecture & code — structure, naming, tests present | Code + `docs/architecture.md` + 8 tests present (see honest gaps below) |
| 15% | GitHub practice — branching, commits, README, organisation | **Not started** — repo still needs creating under your account; needs your repo name + public/private choice |
| 15% | CI/CD — pipeline exists, reliable, understood | `ci.yml` + `deploy-azure.yml` present; reliability proven only once the first GitHub run goes green |
| 15% | Azure deployment — deployed, config/secrets handled properly | Guide present; **not deployed** — needs your Azure app name + publish profile secret |

**Honest gaps to be ready to defend, not to hide:**
- The deck's *suggested* stack (slide 7) names Angular / React / Blazor and Repository +
  Unit of Work. This build uses a plain HTML/CSS/JS single-page app served by the API, and
  booking rules in `BookingService` over `AppDbContext` directly. If asked: the SPA is
  role-based as the deck requires, and the service layer is where the testable rules live.
- Data is SQLite locally, SQL Server / Azure SQL in production via the `DatabaseProvider`
  switch — say that explicitly in the video rather than calling it "a SQL Server app".
- Do not commit `eventmanagement.db`, `obj/`, `bin/` or any real secret. The `.gitignore`
  already excludes them; check `git status` before the first push.
