using Dapper;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Reclaim.Api.Models;

namespace Reclaim.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(NpgsqlDataSource dataSource) : ControllerBase
{
    private record Account(int UserId, string Name, string Email, string Role, string PasswordHash);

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

        return new User(account.UserId, account.Name, account.Email, account.Role);
    }
}
