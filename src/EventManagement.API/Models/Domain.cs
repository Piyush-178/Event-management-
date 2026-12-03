using Microsoft.AspNetCore.Identity;

namespace EventManagement.API.Models;

/// <summary>Application roles (PPT: Super Admin, Event Organiser, Participant).</summary>
public static class AppRoles
{
    public const string Admin = "Admin";             // Super Admin
    public const string Organiser = "Organiser";     // Event Organiser
    public const string Participant = "Participant"; // Participant
    public static readonly string[] All = { Admin, Organiser, Participant };
}

public class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum EventCategory
{
    Conference = 1,
    Training = 2,
    Workshop = 3,
    Webinar = 4,
    Hackathon = 5,
    Cultural = 6
}

/// <summary>Event status lifecycle: Draft -> Published -> (Cancelled | Completed).</summary>
public enum EventStatus
{
    Draft = 1,
    Published = 2,
    Cancelled = 3,
    Completed = 4
}

public class Event
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public EventCategory Category { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string Venue { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Draft;

    public Guid OrganiserId { get; set; }
    public AppUser? Organiser { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

public enum BookingStatus
{
    Confirmed = 1,
    Waitlisted = 2,
    Cancelled = 3
}

public class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid EventId { get; set; }
    public Event? Event { get; set; }

    public Guid ParticipantId { get; set; }
    public AppUser? Participant { get; set; }

    public BookingStatus Status { get; set; }
    /// <summary>1-based position when Status == Waitlisted; null otherwise.</summary>
    public int? WaitlistPosition { get; set; }

    public DateTime BookedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CancelledAt { get; set; }
}

public enum NotificationType
{
    BookingConfirmation = 1,
    BookingCancellation = 2,
    WaitlistPromotion = 3,
    EventReminder = 4,
    EventCancelled = 5,
    EventPublished = 6,
    Waitlisted = 7
}

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationType Type { get; set; }
    public Guid? RelatedEventId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
