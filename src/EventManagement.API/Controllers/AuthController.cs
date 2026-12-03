using System.Security.Claims;
using EventManagement.API.DTOs;
using EventManagement.API.Models;
using EventManagement.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _users;
    private readonly TokenService _tokens;

    public AuthController(UserManager<AppUser> users, TokenService tokens)
    {
        _users = users;
        _tokens = tokens;
    }

    private async Task<UserDto> ToDto(AppUser user)
    {
        var roles = await _users.GetRolesAsync(user);
        return new UserDto(user.Id, user.FullName, user.Email ?? "", roles.FirstOrDefault() ?? "",
                           user.IsActive, user.PhoneNumber, user.CreatedAt);
    }

    /// <summary>Public registration. Always creates a Participant account;
    /// Organiser/Admin accounts are created by the Super Admin only.</summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest req)
    {
        if (await _users.FindByEmailAsync(req.Email) is not null)
            return BadRequest(new { error = "An account with this email already exists." });

        var user = new AppUser
        {
            FullName = req.FullName,
            Email = req.Email,
            UserName = req.Email,
            IsActive = true
        };
        var result = await _users.CreateAsync(user, req.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await _users.AddToRoleAsync(user, AppRoles.Participant);
        var (token, exp) = _tokens.CreateToken(user, AppRoles.Participant);
        return Ok(new AuthResponse(token, exp, await ToDto(user)));
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        if (user is null || !await _users.CheckPasswordAsync(user, req.Password))
            return Unauthorized(new { error = "Invalid email or password." });
        if (!user.IsActive)
            return Unauthorized(new { error = "This account has been deactivated. Contact the administrator." });

        var roles = await _users.GetRolesAsync(user);
        var (token, exp) = _tokens.CreateToken(user, roles.FirstOrDefault() ?? AppRoles.Participant);
        return Ok(new AuthResponse(token, exp, await ToDto(user)));
    }

    /// <summary>Step 1 of password reset. In production the token is emailed;
    /// for the capstone demo it is returned in the response so the flow can be tested.</summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        if (user is null)
            return Ok(new { message = "If the account exists, a reset token has been generated." });

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        return Ok(new
        {
            message = "Password reset token generated (demo mode: shown here instead of emailed).",
            resetToken = token
        });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        if (user is null) return BadRequest(new { error = "Account not found." });

        var result = await _users.ResetPasswordAsync(user, req.Token, req.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });
        return Ok(new { message = "Password has been reset. You can now log in." });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var user = await _users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)
                                              ?? User.FindFirstValue("sub") ?? "");
        if (user is null) return Unauthorized();
        return Ok(await ToDto(user));
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest req)
    {
        var user = await _users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)
                                              ?? User.FindFirstValue("sub") ?? "");
        if (user is null) return Unauthorized();
        user.FullName = req.FullName;
        user.PhoneNumber = req.PhoneNumber;
        await _users.UpdateAsync(user);
        return Ok(await ToDto(user));
    }
}
