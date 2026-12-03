using EventManagement.API.DTOs;
using EventManagement.API.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.API.Controllers;

/// <summary>Super Admin functions: user & role management, system overview.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = AppRoles.Admin)]
public class AdminController : ControllerBase
{
    private readonly UserManager<AppUser> _users;

    public AdminController(UserManager<AppUser> users) => _users = users;

    private async Task<UserDto> ToDto(AppUser u)
    {
        var roles = await _users.GetRolesAsync(u);
        return new UserDto(u.Id, u.FullName, u.Email ?? "", roles.FirstOrDefault() ?? "",
                           u.IsActive, u.PhoneNumber, u.CreatedAt);
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users([FromQuery] string? role)
    {
        var list = await _users.Users.OrderBy(u => u.CreatedAt).ToListAsync();
        var dtos = new List<UserDto>();
        foreach (var u in list)
        {
            var dto = await ToDto(u);
            if (role is null || dto.Role.Equals(role, StringComparison.OrdinalIgnoreCase))
                dtos.Add(dto);
        }
        return Ok(dtos);
    }

    /// <summary>Create an Organiser or Admin account (staff accounts are admin-created).</summary>
    [HttpPost("users")]
    public async Task<IActionResult> CreateStaff(CreateStaffRequest req)
    {
        if (!AppRoles.All.Contains(req.Role))
            return BadRequest(new { error = "Unknown role." });
        if (await _users.FindByEmailAsync(req.Email) is not null)
            return BadRequest(new { error = "An account with this email already exists." });

        var user = new AppUser
        {
            FullName = req.FullName, Email = req.Email, UserName = req.Email, IsActive = true
        };
        var result = await _users.CreateAsync(user, req.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });
        await _users.AddToRoleAsync(user, req.Role);
        return Ok(await ToDto(user));
    }

    [HttpPut("users/{id:guid}/role")]
    public async Task<IActionResult> ChangeRole(Guid id, ChangeRoleRequest req)
    {
        if (!AppRoles.All.Contains(req.Role))
            return BadRequest(new { error = "Unknown role." });
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound(new { error = "User not found." });

        var current = await _users.GetRolesAsync(user);
        await _users.RemoveFromRolesAsync(user, current);
        await _users.AddToRoleAsync(user, req.Role);
        return Ok(await ToDto(user));
    }

    [HttpPut("users/{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, SetActiveRequest req)
    {
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound(new { error = "User not found." });
        user.IsActive = req.IsActive;
        await _users.UpdateAsync(user);
        return Ok(await ToDto(user));
    }

    [HttpDelete("users/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var user = await _users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound(new { error = "User not found." });
        await _users.DeleteAsync(user);
        return Ok(new { message = "User deleted." });
    }
}
