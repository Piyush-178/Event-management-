using System.Security.Claims;
using EventManagement.API.Data;
using EventManagement.API.DTOs;
using EventManagement.API.Models;
using EventManagement.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/events")]
[Authorize]
public class EventsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BookingService _bookings;

    public EventsController(AppDbContext db, BookingService bookings)
    {
        _db = db;
        _bookings = bookings;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? User.FindFirstValue("sub")!);
    private bool IsAdmin => User.IsInRole(AppRoles.Admin);
    private bool IsOrganiser => User.IsInRole(AppRoles.Organiser);

    private async Task<EventDto> ToDto(Event e)
    {
        var confirmed = await _db.Bookings.CountAsync(b => b.EventId == e.Id && b.Status == BookingStatus.Confirmed);
        var waitlisted = await _db.Bookings.CountAsync(b => b.EventId == e.Id && b.Status == BookingStatus.Waitlisted);
        return new EventDto(e.Id, e.Title, e.Description, e.Category.ToString(),
            e.StartDateTime, e.EndDateTime, e.Venue, e.Capacity,
            confirmed, waitlisted, Math.Max(0, e.Capacity - confirmed),
            e.Status.ToString(), e.OrganiserId, e.Organiser?.FullName ?? "", e.CreatedAt);
    }

    private async Task<List<EventDto>> ToDtos(List<Event> events)
    {
        var list = new List<EventDto>();
        foreach (var e in events) list.Add(await ToDto(e));
        return list;
    }

    /// <summary>Browse published events (participants). Admins/organisers also see drafts via /mine.</summary>
    [HttpGet]
    public async Task<IActionResult> Browse([FromQuery] string? category, [FromQuery] string? search)
    {
        var q = _db.Events.Include(e => e.Organiser)
            .Where(e => e.Status == EventStatus.Published);
        if (!string.IsNullOrWhiteSpace(category) &&
            Enum.TryParse<EventCategory>(category, true, out var cat))
            q = q.Where(e => e.Category == cat);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(e => e.Title.Contains(search) || e.Description.Contains(search));
        var events = await q.OrderBy(e => e.StartDateTime).ToListAsync();
        return Ok(await ToDtos(events));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var e = await _db.Events.Include(x => x.Organiser).FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (e.Status == EventStatus.Draft && !IsAdmin && e.OrganiserId != UserId)
            return NotFound(new { error = "Event not found." });
        return Ok(await ToDto(e));
    }

    /// <summary>Events created by the logged-in organiser (all statuses). Admins see all events.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Mine()
    {
        var q = _db.Events.Include(e => e.Organiser).AsQueryable();
        if (!IsAdmin) q = q.Where(e => e.OrganiserId == UserId);
        var events = await q.OrderByDescending(e => e.CreatedAt).ToListAsync();
        return Ok(await ToDtos(events));
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Create(EventRequest req)
    {
        if (req.EndDateTime <= req.StartDateTime)
            return BadRequest(new { error = "End time must be after start time." });

        var e = new Event
        {
            Title = req.Title,
            Description = req.Description,
            Category = req.Category,
            StartDateTime = req.StartDateTime,
            EndDateTime = req.EndDateTime,
            Venue = req.Venue,
            Capacity = req.Capacity,
            Status = EventStatus.Draft,
            OrganiserId = UserId
        };
        _db.Events.Add(e);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = e.Id }, await ToDto(e));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Update(Guid id, EventRequest req)
    {
        var e = await _db.Events.Include(x => x.Organiser).FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (!IsAdmin && e.OrganiserId != UserId)
            return Forbid();
        if (e.Status == EventStatus.Cancelled || e.Status == EventStatus.Completed)
            return BadRequest(new { error = "A cancelled or completed event cannot be edited." });
        if (req.EndDateTime <= req.StartDateTime)
            return BadRequest(new { error = "End time must be after start time." });

        var confirmed = await _db.Bookings.CountAsync(b => b.EventId == id && b.Status == BookingStatus.Confirmed);
        if (req.Capacity < confirmed)
            return BadRequest(new { error = $"Capacity cannot be lower than the {confirmed} confirmed bookings." });

        e.Title = req.Title; e.Description = req.Description; e.Category = req.Category;
        e.StartDateTime = req.StartDateTime; e.EndDateTime = req.EndDateTime;
        e.Venue = req.Venue; e.Capacity = req.Capacity;
        await _db.SaveChangesAsync();
        return Ok(await ToDto(e));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var e = await _db.Events.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (!IsAdmin && e.OrganiserId != UserId) return Forbid();
        _db.Events.Remove(e);
        await _db.SaveChangesAsync();
        return Ok(new { message = "Event deleted." });
    }

    /// <summary>Status lifecycle: Draft -> Published.</summary>
    [HttpPost("{id:guid}/publish")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Publish(Guid id)
    {
        var e = await _db.Events.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (!IsAdmin && e.OrganiserId != UserId) return Forbid();
        if (e.Status != EventStatus.Draft)
            return BadRequest(new { error = "Only a draft event can be published." });
        e.Status = EventStatus.Published;
        await _db.SaveChangesAsync();
        return Ok(new { message = "Event published." });
    }

    /// <summary>Status lifecycle: Published/Draft -> Cancelled. All active bookings are
    /// cancelled and every booked participant is notified.</summary>
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var e = await _db.Events.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (!IsAdmin && e.OrganiserId != UserId) return Forbid();
        if (e.Status == EventStatus.Cancelled || e.Status == EventStatus.Completed)
            return BadRequest(new { error = "This event is already closed." });

        e.Status = EventStatus.Cancelled;
        var active = await _db.Bookings
            .Where(b => b.EventId == id && b.Status != BookingStatus.Cancelled)
            .ToListAsync();
        foreach (var b in active)
        {
            b.Status = BookingStatus.Cancelled;
            b.WaitlistPosition = null;
            b.CancelledAt = DateTime.UtcNow;
            await _bookings.NotifyAsync(b.ParticipantId, "Event cancelled",
                $"The event '{e.Title}' has been cancelled by the organiser. Your booking was automatically cancelled.",
                NotificationType.EventCancelled, e.Id);
        }
        await _db.SaveChangesAsync();
        return Ok(new { message = "Event cancelled and participants notified." });
    }

    /// <summary>Sends an event reminder notification to all confirmed participants.</summary>
    [HttpPost("{id:guid}/remind")]
    [Authorize(Roles = $"{AppRoles.Organiser},{AppRoles.Admin}")]
    public async Task<IActionResult> Remind(Guid id)
    {
        var e = await _db.Events.FirstOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound(new { error = "Event not found." });
        if (!IsAdmin && e.OrganiserId != UserId) return Forbid();

        var confirmed = await _db.Bookings
            .Where(b => b.EventId == id && b.Status == BookingStatus.Confirmed)
            .ToListAsync();
        foreach (var b in confirmed)
            await _bookings.NotifyAsync(b.ParticipantId, "Event reminder",
                $"Reminder: '{e.Title}' is scheduled at {e.Venue} on {e.StartDateTime:dd MMM yyyy, hh:mm tt} UTC. Please arrive 15 minutes early.",
                NotificationType.EventReminder, e.Id);
        await _db.SaveChangesAsync();
        return Ok(new { message = $"Reminder sent to {confirmed.Count} confirmed participant(s)." });
    }
}
