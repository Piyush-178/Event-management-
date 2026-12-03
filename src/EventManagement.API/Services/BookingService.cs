using EventManagement.API.Data;
using EventManagement.API.Models;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.API.Services;

public class BookingResult
{
    public bool Success { get; init; }
    public string Error { get; init; } = string.Empty;
    public Booking? Booking { get; init; }
    public static BookingResult Fail(string error) => new() { Success = false, Error = error };
    public static BookingResult Ok(Booking booking) => new() { Success = true, Booking = booking };
}

/// <summary>
/// Core booking rules of the platform (kept in a service so they are unit-testable):
///  - only Published events can be booked, and not after they have started;
///  - a participant may hold only one active booking per event;
///  - when confirmed seats are full, new bookings join the waitlist in order;
///  - cancelling a confirmed booking promotes the first waitlisted participant.
/// </summary>
public class BookingService
{
    private readonly AppDbContext _db;

    public BookingService(AppDbContext db) => _db = db;

    public async Task<BookingResult> BookAsync(Guid eventId, Guid participantId)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId);
        if (ev is null) return BookingResult.Fail("Event not found.");
        if (ev.Status != EventStatus.Published)
            return BookingResult.Fail("This event is not open for booking.");
        if (ev.StartDateTime <= DateTime.UtcNow)
            return BookingResult.Fail("This event has already started.");

        var existing = await _db.Bookings.AnyAsync(b =>
            b.EventId == eventId && b.ParticipantId == participantId &&
            b.Status != BookingStatus.Cancelled);
        if (existing)
            return BookingResult.Fail("You already have an active booking for this event.");

        var confirmed = await _db.Bookings.CountAsync(b =>
            b.EventId == eventId && b.Status == BookingStatus.Confirmed);

        var booking = new Booking { EventId = eventId, ParticipantId = participantId };

        if (confirmed < ev.Capacity)
        {
            booking.Status = BookingStatus.Confirmed;
        }
        else
        {
            var waitlisted = await _db.Bookings.CountAsync(b =>
                b.EventId == eventId && b.Status == BookingStatus.Waitlisted);
            booking.Status = BookingStatus.Waitlisted;
            booking.WaitlistPosition = waitlisted + 1;
        }

        _db.Bookings.Add(booking);
        await NotifyAsync(participantId,
            booking.Status == BookingStatus.Confirmed ? "Booking confirmed" : "Added to waitlist",
            booking.Status == BookingStatus.Confirmed
                ? $"Your seat for '{ev.Title}' is confirmed. See you at {ev.Venue} on {ev.StartDateTime:dd MMM yyyy, hh:mm tt} UTC."
                : $"The event '{ev.Title}' is full. You are waitlisted at position {booking.WaitlistPosition}. We will notify you if a seat opens up.",
            booking.Status == BookingStatus.Confirmed
                ? NotificationType.BookingConfirmation : NotificationType.Waitlisted,
            ev.Id);
        await _db.SaveChangesAsync();
        return BookingResult.Ok(booking);
    }

    public async Task<BookingResult> CancelAsync(Guid bookingId, Guid requesterId, bool requesterIsAdmin)
    {
        var booking = await _db.Bookings
            .Include(b => b.Event)
            .FirstOrDefaultAsync(b => b.Id == bookingId);
        if (booking is null) return BookingResult.Fail("Booking not found.");
        if (!requesterIsAdmin && booking.ParticipantId != requesterId)
            return BookingResult.Fail("You can only cancel your own booking.");
        if (booking.Status == BookingStatus.Cancelled)
            return BookingResult.Fail("This booking is already cancelled.");

        var wasConfirmed = booking.Status == BookingStatus.Confirmed;
        booking.Status = BookingStatus.Cancelled;
        booking.WaitlistPosition = null;
        booking.CancelledAt = DateTime.UtcNow;

        await NotifyAsync(booking.ParticipantId, "Booking cancelled",
            $"Your booking for '{booking.Event!.Title}' has been cancelled.",
            NotificationType.BookingCancellation, booking.EventId);

        // Persist the cancellation BEFORE querying the waitlist. Database queries
        // are evaluated against saved state, so querying first would still see
        // this booking as active and corrupt the promotion / re-sequencing.
        await _db.SaveChangesAsync();

        if (wasConfirmed)
        {
            // Promote the earliest waitlisted participant into the freed seat.
            var next = await _db.Bookings
                .Where(b => b.EventId == booking.EventId && b.Status == BookingStatus.Waitlisted)
                .OrderBy(b => b.WaitlistPosition)
                .ThenBy(b => b.BookedAt)
                .FirstOrDefaultAsync();
            if (next is not null)
            {
                next.Status = BookingStatus.Confirmed;
                next.WaitlistPosition = null;
                await NotifyAsync(next.ParticipantId, "You got a seat!",
                    $"A seat opened up for '{booking.Event.Title}' and your waitlisted booking is now CONFIRMED.",
                    NotificationType.WaitlistPromotion, booking.EventId);
                // Persist the promotion before re-sequencing, for the same reason.
                await _db.SaveChangesAsync();
            }
        }

        await ResequenceWaitlistAsync(booking.EventId);
        await _db.SaveChangesAsync();
        return BookingResult.Ok(booking);
    }

    /// <summary>Re-numbers waitlist positions 1..n in booking order after any change.</summary>
    public async Task ResequenceWaitlistAsync(Guid eventId)
    {
        var waitlist = await _db.Bookings
            .Where(b => b.EventId == eventId && b.Status == BookingStatus.Waitlisted)
            .OrderBy(b => b.WaitlistPosition)
            .ThenBy(b => b.BookedAt)
            .ToListAsync();
        for (var i = 0; i < waitlist.Count; i++)
            waitlist[i].WaitlistPosition = i + 1;
    }

    public async Task NotifyAsync(Guid userId, string title, string message,
                                  NotificationType type, Guid? eventId)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            RelatedEventId = eventId
        });
        await Task.CompletedTask;
    }
}
