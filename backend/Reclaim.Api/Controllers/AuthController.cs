using System.Security.Claims;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Reclaim.Api.Auth;
using Reclaim.Api.Models;
using Claim = System.Security.Claims.Claim;

namespace Reclaim.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(NpgsqlDataSource dataSource) : ControllerBase
{
    private record Account(int UserId, string Name, string Email, string Role, string PasswordHash);

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<User>> Login(LoginRequest request)
    {
        await using var connection = await dataSource.OpenConnectionAsync();
        var account = await connection.QuerySingleOrDefaultAsync<Account>(
            "SELECT user_id, name, email, role, password_hash FROM users WHERE LOWER(email) = LOWER(@Email)",
            request);

        // Same message for an unknown email and a wrong password, so logins can't probe which emails exist.
        if (account == null || !BCrypt.Net.BCrypt.Verify(request.Password, account.PasswordHash))
        {
            return Unauthorized("Incorrect email or password.");
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, account.UserId.ToString()),
            new(ClaimTypes.Name, account.Name),
            new(ClaimTypes.Email, account.Email),
            new(ClaimTypes.Role, account.Role),
        ];
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));

        return new User(account.UserId, account.Name, account.Email, account.Role);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return NoContent();
    }

    // Lets the frontend restore the signed-in account after a page reload.
    [HttpGet("me")]
    public User Me() => new(
        User.GetUserId(),
        User.FindFirstValue(ClaimTypes.Name)!,
        User.FindFirstValue(ClaimTypes.Email)!,
        User.FindFirstValue(ClaimTypes.Role)!);
}
