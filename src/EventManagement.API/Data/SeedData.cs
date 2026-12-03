using EventManagement.API.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.API.Data;

/// <summary>Seeds roles, demo accounts and sample events on first run.</summary>
public static class SeedData
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        await db.Database.EnsureCreatedAsync();

        foreach (var role in AppRoles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));

        async Task<AppUser> EnsureUser(string name, string email, string password, string role)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser
                {
                    FullName = name, Email = email, UserName = email, IsActive = true
                };
                await users.CreateAsync(user, password);
                await users.AddToRoleAsync(user, role);
            }
            return user;
        }

        // Demo accounts (see README)
        await EnsureUser("System Administrator", "admin@xyzevents.in", "Admin@123", AppRoles.Admin);
        var organiser = await EnsureUser("Olivia Organiser", "organiser@xyzevents.in", "Organiser@123", AppRoles.Organiser);
        var organiser2 = await EnsureUser("Omar Organiser", "organiser2@xyzevents.in", "Organiser@123", AppRoles.Organiser);
        await EnsureUser("Piyush Chouhan", "piyush@demo.in", "Demo@123", AppRoles.Participant);
        await EnsureUser("Aarav Sharma", "aarav@demo.in", "Demo@123", AppRoles.Participant);
        await EnsureUser("Priya Nair", "priya@demo.in", "Demo@123", AppRoles.Participant);

        if (await db.Events.AnyAsync()) return;

        var now = DateTime.UtcNow;
        var events = new List<Event>
        {
            new()
            {
                Title = ".NET Conf 2026 - Building Cloud-Native Apps",
                Description = "A full-day technical conference on ASP.NET Core, Azure and modern DevOps practices. Keynotes, deep-dive sessions and networking.",
                Category = EventCategory.Conference,
                StartDateTime = now.AddDays(14), EndDateTime = now.AddDays(14).AddHours(8),
                Venue = "XYZ Convention Centre, Bengaluru", Capacity = 200,
                Status = EventStatus.Published, OrganiserId = organiser.Id
            },
            new()
            {
                Title = "Hands-on Workshop: GitHub Actions CI/CD",
                Description = "Bring your laptop. We build a complete CI/CD pipeline with GitHub Actions - build, test and deploy to Azure - in three hours.",
                Category = EventCategory.Workshop,
                StartDateTime = now.AddDays(7), EndDateTime = now.AddDays(7).AddHours(3),
                Venue = "Innovation Lab, XYZ Campus", Capacity = 2,   // small capacity: waitlist demo
                Status = EventStatus.Published, OrganiserId = organiser.Id
            },
            new()
            {
                Title = "Webinar: Cracking the Azure Fundamentals (AZ-900)",
                Description = "A two-hour online webinar covering cloud concepts, core Azure services and exam tips, with live Q&A.",
                Category = EventCategory.Webinar,
                StartDateTime = now.AddDays(5), EndDateTime = now.AddDays(5).AddHours(2),
                Venue = "Online (Teams)", Capacity = 500,
                Status = EventStatus.Published, OrganiserId = organiser2.Id
            },
            new()
            {
                Title = "HackXYZ 2026 - 24 Hour Hackathon",
                Description = "Form a team, pick a problem statement and ship a working prototype in 24 hours. Mentors, food and prizes included.",
                Category = EventCategory.Hackathon,
                StartDateTime = now.AddDays(21), EndDateTime = now.AddDays(22),
                Venue = "Main Auditorium, XYZ Campus", Capacity = 120,
                Status = EventStatus.Published, OrganiserId = organiser2.Id
            },
            new()
            {
                Title = "Corporate Training: Advanced C# and Design Patterns",
                Description = "Three-day intensive training for engineering teams: SOLID, clean architecture, async patterns and testing.",
                Category = EventCategory.Training,
                StartDateTime = now.AddDays(30), EndDateTime = now.AddDays(32),
                Venue = "Training Block B, XYZ Campus", Capacity = 40,
                Status = EventStatus.Draft, OrganiserId = organiser.Id
            },
            new()
            {
                Title = "XYZ Annual Cultural Fest - Udaan 2026",
                Description = "Music, dance, theatre and food stalls - the annual celebration of the XYZ community. Open to all employees and families.",
                Category = EventCategory.Cultural,
                StartDateTime = now.AddDays(45), EndDateTime = now.AddDays(45).AddHours(6),
                Venue = "Central Amphitheatre, XYZ Campus", Capacity = 1000,
                Status = EventStatus.Published, OrganiserId = organiser2.Id
            }
        };
        db.Events.AddRange(events);
        await db.SaveChangesAsync();
    }
}
