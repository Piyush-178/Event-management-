using EventManagement.API.Data;
using EventManagement.API.Models;
using EventManagement.API.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventManagement.Tests;

/// <summary>Unit tests for the core booking rules: capacity validation,
/// waitlist ordering and automatic promotion on cancellation.</summary>
public class BookingServiceTests
{
    private static AppDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static Event PublishedEvent(AppDbContext db, int capacity)
    {
        var ev = new Event
        {
            Title = "Test Event",
            Description = "desc",
            Category = EventCategory.Workshop,
            StartDateTime = DateTime.UtcNow.AddDays(3),
            EndDateTime = DateTime.UtcNow.AddDays(3).AddHours(2),
            Venue = "Lab",
            Capacity = capacity,
            Status = EventStatus.Published,
            OrganiserId = Guid.NewGuid()
        };
        db.Events.Add(ev);
        db.SaveChanges();
        return ev;
    }

    [Fact]
    public async Task Book_Confirmed_WhenSeatsAvailable()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 2);
        var svc = new BookingService(db);

        var result = await svc.BookAsync(ev.Id, Guid.NewGuid());

        Assert.True(result.Success);
        Assert.Equal(BookingStatus.Confirmed, result.Booking!.Status);
    }

    [Fact]
    public async Task Book_Waitlisted_WithPosition_WhenFull()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 1);
        var svc = new BookingService(db);

        await svc.BookAsync(ev.Id, Guid.NewGuid());
        var second = await svc.BookAsync(ev.Id, Guid.NewGuid());
        var third = await svc.BookAsync(ev.Id, Guid.NewGuid());

        Assert.Equal(BookingStatus.Waitlisted, second.Booking!.Status);
        Assert.Equal(1, second.Booking.WaitlistPosition);
        Assert.Equal(BookingStatus.Waitlisted, third.Booking!.Status);
        Assert.Equal(2, third.Booking.WaitlistPosition);
    }

    [Fact]
    public async Task Book_DuplicateActiveBooking_Rejected()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 5);
        var svc = new BookingService(db);
        var user = Guid.NewGuid();

        await svc.BookAsync(ev.Id, user);
        var dup = await svc.BookAsync(ev.Id, user);

        Assert.False(dup.Success);
        Assert.Contains("already", dup.Error);
    }

    [Fact]
    public async Task Book_DraftEvent_Rejected()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 5);
        ev.Status = EventStatus.Draft;
        db.SaveChanges();
        var svc = new BookingService(db);

        var result = await svc.BookAsync(ev.Id, Guid.NewGuid());

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Book_PastEvent_Rejected()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 5);
        ev.StartDateTime = DateTime.UtcNow.AddHours(-1);
        db.SaveChanges();
        var svc = new BookingService(db);

        var result = await svc.BookAsync(ev.Id, Guid.NewGuid());

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Cancel_Confirmed_PromotesFirstWaitlisted()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 1);
        var svc = new BookingService(db);
        var first = Guid.NewGuid();

        var confirmed = await svc.BookAsync(ev.Id, first);
        var waitlisted = await svc.BookAsync(ev.Id, Guid.NewGuid());
        Assert.Equal(BookingStatus.Waitlisted, waitlisted.Booking!.Status);

        var cancel = await svc.CancelAsync(confirmed.Booking!.Id, first, requesterIsAdmin: false);

        Assert.True(cancel.Success);
        var promoted = await db.Bookings.FindAsync(waitlisted.Booking.Id);
        Assert.Equal(BookingStatus.Confirmed, promoted!.Status);
        Assert.Null(promoted.WaitlistPosition);
    }

    [Fact]
    public async Task Cancel_ByAnotherParticipant_Rejected()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 5);
        var svc = new BookingService(db);
        var owner = Guid.NewGuid();

        var booking = await svc.BookAsync(ev.Id, owner);
        var result = await svc.CancelAsync(booking.Booking!.Id, Guid.NewGuid(), requesterIsAdmin: false);

        Assert.False(result.Success);
    }

    [Fact]
    public async Task Cancel_Waitlisted_ResequencesPositions()
    {
        using var db = NewDb();
        var ev = PublishedEvent(db, 1);
        var svc = new BookingService(db);

        await svc.BookAsync(ev.Id, Guid.NewGuid());               // confirmed
        var w1 = await svc.BookAsync(ev.Id, Guid.NewGuid());      // waitlist #1
        var w2 = await svc.BookAsync(ev.Id, Guid.NewGuid());      // waitlist #2

        await svc.CancelAsync(w1.Booking!.Id, w1.Booking.ParticipantId, requesterIsAdmin: false);

        var second = await db.Bookings.FindAsync(w2.Booking.Id);
        Assert.Equal(1, second!.WaitlistPosition);
    }
}
