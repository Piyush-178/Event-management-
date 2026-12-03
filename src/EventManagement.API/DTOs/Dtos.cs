using System.ComponentModel.DataAnnotations;
using EventManagement.API.Models;

namespace EventManagement.API.DTOs;

// ---------- Auth ----------
public record RegisterRequest(
    [Required, MinLength(2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record ForgotPasswordRequest([Required, EmailAddress] string Email);

public record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required, MinLength(6)] string NewPassword);

public record UpdateProfileRequest([Required, MinLength(2)] string FullName, string? PhoneNumber);

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

public record UserDto(Guid Id, string FullName, string Email, string Role, bool IsActive,
                      string? PhoneNumber, DateTime CreatedAt);

// ---------- Events ----------
public record EventRequest(
    [Required, MinLength(3)] string Title,
    [Required] string Description,
    [Required] EventCategory Category,
    [Required] DateTime StartDateTime,
    [Required] DateTime EndDateTime,
    [Required] string Venue,
    [Range(1, 100000)] int Capacity);

public record EventDto(
    Guid Id, string Title, string Description, string Category,
    DateTime StartDateTime, DateTime EndDateTime, string Venue,
    int Capacity, int ConfirmedCount, int WaitlistCount, int SeatsLeft,
    string Status, Guid OrganiserId, string OrganiserName, DateTime CreatedAt);

// ---------- Bookings ----------
public record BookRequest([Required] Guid EventId);

public record BookingDto(
    Guid Id, Guid EventId, string EventTitle, DateTime EventStart,
    string EventVenue, string Status, int? WaitlistPosition, DateTime BookedAt);

// ---------- Notifications ----------
public record NotificationDto(Guid Id, string Title, string Message, string Type,
                              Guid? RelatedEventId, bool IsRead, DateTime CreatedAt);

// ---------- Admin / Reports ----------
public record ChangeRoleRequest([Required] string Role);
public record SetActiveRequest(bool IsActive);
public record CreateStaffRequest(
    [Required, MinLength(2)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(6)] string Password,
    [Required] string Role);

public record AttendanceRow(string ParticipantName, string Email, string Status, DateTime BookedAt);
