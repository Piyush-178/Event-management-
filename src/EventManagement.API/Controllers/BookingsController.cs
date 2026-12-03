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
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly BookingService _service;

    public BookingsController(AppDbContext db, BookingService service)
    {
        _db = db;
        _service = service;
    }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)
                                      ?? User.FindFirstValue("sub")!);

    /// <summary>Book the logged-in participant into an event.
    /// Confirms a seat if capacity allows, otherwise joins the waitlist.</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Participant)]
    public async Task<IActionResult> Book(BookRequest req)
    {
        var result = await _service.BookAsync(req.EventId, UserId);
        if (!result.Success) return BadRequest(new { error = result.Error });

        var b = result.Booking!;
        var ev = await _db.Events.FindAsync(b.EventId);
        return Ok(new BookingDto(b.Id, b.EventId, ev?.Title ?? "", ev?.StartDateTime ?? default,
                                 ev?.Venue ?? "", b.Status.ToString(), b.WaitlistPosition, b.BookedAt));
    }

    /// <summary>The logged-in participant's booking history (all statuses, newest first).</summary>
    [HttpGet("mine")]
    public async Task<IActionResult> Mine()
    {
        var bookings = await _db.Bookings
            .Include(b => b.Event)
            .Where(b => b.ParticipantId == UserId)
            .OrderByDescending(b => b.BookedAt)
            .ToListAsync();
        return Ok(bookings.Select(b => new BookingDto(
            b.Id, b.EventId, b.Event?.Title ?? "", b.Event?.StartDateTime ?? default,
            b.Event?.Venue ?? "", b.Status.ToString(), b.WaitlistPosition, b.BookedAt)));
    }

    /// <summary>Cancel a booking. If it was confirmed, the first waitlisted
    /// participant is promoted automatically.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _service.CancelAsync(id, UserId, User.IsInRole(AppRoles.Admin));
        if (!result.Success)
            return result.Error.Contains("only cancel your own")
                ? StatusCode(403, new { error = result.Error })
                : BadRequest(new { error = result.Error });
        return Ok(new { message = "Booking cancelled." });
    }
}
