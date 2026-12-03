using System.Security.Claims;
using System.Text;
using EventManagement.API.Data;
using EventManagement.API.DTOs;
using EventManagement.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.API.Controllers;

/// <summary>Dashboard statistics and reports (PPT: Dashboard APIs, Attendance reports).</summary>
[ApiController]
[Route("api")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ReportsController(AppDbContext db) => _db = db;

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? User.FindFirstValue("sub")!);

    /// <summary>Role-aware dashboard numbers.</summary>
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        if (User.IsInRole(AppRoles.Admin))
        {
            return Ok(new
            {
                role = "Admin",
                totalUsers = await _db.Users.CountAsync(),
                totalOrganisers = await CountRole(AppRoles.Organiser),
                totalParticipants = await CountRole(AppRoles.Participant),
                totalEvents = await _db.Events.CountAsync(),
                publishedEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Published),
                totalBookings = await _db.Bookings.CountAsync(b => b.Status != BookingStatus.Cancelled),
                confirmedBookings = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.Confirmed),
                waitlistedBookings = await _db.Bookings.CountAsync(b => b.Status == BookingStatus.Waitlisted)
            });
        }

        if (User.IsInRole(AppRoles.Organiser))
        {
            var myEvents = _db.Events.Where(e => e.OrganiserId == UserId);
            var myEventIds = await myEvents.Select(e => e.Id).ToListAsync();
            return Ok(new
            {
                role = "Organiser",
                myEvents = await myEvents.CountAsync(),
                publishedEvents = await myEvents.CountAsync(e => e.Status == EventStatus.Published),
                draftEvents = await myEvents.CountAsync(e => e.Status == EventStatus.Draft),
                totalBookings = await _db.Bookings.CountAsync(b => myEventIds.Contains(b.EventId) && b.Status != BookingStatus.Cancelled),
                confirmedBookings = await _db.Bookings.CountAsync(b => myEventIds.Contains(b.EventId) && b.Status == BookingStatus.Confirmed),
                waitlistedBookings = await _db.Bookings.CountAsync(b => myEventIds.Contains(b.EventId) && b.Status == BookingStatus.Waitlisted)
            });
        }

        return Ok(new
        {
            role = "Participant",
            myBookings = await _db.Bookings.CountAsync(b => b.ParticipantId == UserId && b.Status != BookingStatus.Cancelled),
            confirmed = await _db.Bookings.CountAsync(b => b.ParticipantId == UserId && b.Status == BookingStatus.Confirmed),
            waitlisted = await _db.Bookings.CountAsync(b => b.ParticipantId == UserId && b.Status == BookingStatus.Waitlisted),
            upcomingEvents = await _db.Events.CountAsync(e => e.Status == EventStatus.Published && e.StartDateTime > DateTime.UtcNow)
        });
    }

    private async Task<int> CountRole(string role)
    {
        var roleEntity = await _db.Roles.FirstOrDefaultAsync(r => r.Name == role);
        if (roleEntity is null) return 0;
        return await _db.UserRoles.CountAsync(ur => ur.RoleId == roleEntity.Id);
    }

    /// <summary>Attendance report for one event: confirmed participants (and waitlist).
    /// Visible to the owning organiser and to admins.</summary>
    [HttpGet("reports/events/{id:guid}/attendance")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Attendance(Guid id)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id);
        if (ev is null) return NotFound(new { error = "Event not found." });
        if (!User.IsInRole(AppRoles.Admin) && ev.OrganiserId != UserId) return Forbid();

        var rows = await _db.Bookings
            .Include(b => b.Participant)
            .Where(b => b.EventId == id && b.Status != BookingStatus.Cancelled)
            .OrderBy(b => b.Status).ThenBy(b => b.BookedAt)
            .Select(b => new AttendanceRow(
                b.Participant!.FullName, b.Participant.Email ?? "", b.Status.ToString(), b.BookedAt))
            .ToListAsync();

        return Ok(new
        {
            eventId = ev.Id,
            eventTitle = ev.Title,
            capacity = ev.Capacity,
            confirmed = rows.Count(r => r.Status == "Confirmed"),
            waitlisted = rows.Count(r => r.Status == "Waitlisted"),
            attendees = rows
        });
    }

    /// <summary>Same attendance report as a downloadable CSV file.</summary>
    [HttpGet("reports/events/{id:guid}/attendance.csv")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> AttendanceCsv(Guid id)
    {
        var result = await Attendance(id);
        if (result is not OkObjectResult ok) return result;

        dynamic data = ok.Value!;
        var sb = new StringBuilder();
        sb.AppendLine("Participant Name,Email,Status,Booked At (UTC)");
        foreach (var r in (IEnumerable<AttendanceRow>)data.attendees)
            sb.AppendLine($"\"{r.ParticipantName}\",\"{r.Email}\",{r.Status},{r.BookedAt:yyyy-MM-dd HH:mm}");
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"attendance-{id}.csv");
    }
}
