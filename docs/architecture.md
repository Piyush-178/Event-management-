# Architecture Notes - Event Management System

## Overview

A single deployable ASP.NET Core 8 application hosts both the REST API and the SPA frontend
(served from `wwwroot`), backed by EF Core. The design follows a layered, separation-of-concerns
structure inside one solution, with a separate test project.

```
Browser (SPA: HTML/CSS/JS, role-based UI)
        |  HTTPS + JWT (Authorization: Bearer ...)
        v
Controllers  (Auth, Events, Bookings, Notifications, Reports, Admin)
        |  request/response DTOs, role + ownership checks
        v
Services     TokenService (JWT issuing), BookingService (booking rules)
        |
        v
Data         AppDbContext (EF Core + ASP.NET Identity), SeedData
        |
        v
Database     SQLite (local dev)  |  SQL Server / Azure SQL (production)
```

## Domain model

- **AppUser** (extends IdentityUser<Guid>) - FullName, IsActive, CreatedAt. Roles are Identity
  roles: `Admin` (Super Admin), `Organiser`, `Participant`.
- **Event** - Title, Description, Category (Conference / Training / Workshop / Webinar /
  Hackathon / Cultural), Start/End, Venue, Capacity, Status, OrganiserId.
- **Booking** - EventId, ParticipantId, Status (Confirmed / Waitlisted / Cancelled),
  WaitlistPosition, BookedAt, CancelledAt.
- **Notification** - UserId, Title, Message, Type, RelatedEventId, IsRead, CreatedAt.

## Event status lifecycle

```
Draft --publish--> Published --(date passes)--> Completed
  |                    |
  +------ cancel ------+--> Cancelled (all active bookings auto-cancelled + notified)
```

Rules enforced in the API: only Draft events can be published; cancelled/completed events cannot
be edited; capacity cannot be reduced below the number of confirmed bookings.

## Booking & waitlist design

All booking rules live in `BookingService` (not in controllers) so they are unit-testable:

1. Event must be **Published** and not yet started.
2. A participant may hold only **one active booking** per event (duplicates rejected).
3. If `confirmedCount < capacity` the booking is **Confirmed**; otherwise it is **Waitlisted**
   with the next queue position.
4. Cancelling a **Confirmed** booking promotes the earliest waitlisted booking to Confirmed
   and sends a promotion notification.
5. After any waitlist change, positions are **re-sequenced** 1..n by booking time.
6. Every state change writes an in-app **Notification** (confirmation, cancellation,
   promotion, reminder, event-cancelled) - the notification centre replaces the old
   email/Teams chaos described in the case study.

## Authentication & authorization

- ASP.NET Core Identity stores users/roles and hashes passwords (PBKDF2).
- Login issues a **JWT** (claims: sub, email, name, role; HMAC-SHA256; 12 h expiry by default).
- `[Authorize]` protects every non-public endpoint; `[Authorize(Roles = ...)]` restricts areas.
- **Ownership checks** in code: organisers can only modify their own events; participants can
  only cancel their own bookings (admins may cancel any).
- Public registration always creates a **Participant** - privileged accounts are created by the
  Super Admin, closing the "anyone can become admin" hole.

## Configuration & environments

- `DatabaseProvider` = `Sqlite` (default, local) or `SqlServer` (Azure) + connection string.
- JWT key, connection strings and other secrets come from configuration / environment variables /
  Azure App Settings - never from source control.
- `/health` endpoint for platform health checks; Swagger UI at `/swagger` for API exploration.

## Testing

`tests/EventManagement.Tests` (xUnit + EF Core InMemory) covers the booking engine:
confirmation, capacity, waitlist positions, duplicate rejection, draft/past rejection,
promotion on cancellation, ownership, and waitlist re-sequencing. The CI workflow fails the
build if any test fails.
