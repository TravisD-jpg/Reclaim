using System.Security.Claims;

namespace Reclaim.Api.Auth;

public static class Policies
{
    public const string Staff = "Staff";
}

// Reads the signed-in account from the session cookie's claims.
public static class CurrentUser
{
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static bool IsStaff(this ClaimsPrincipal user) =>
        user.IsInRole("staff") || user.IsInRole("dev");
}
