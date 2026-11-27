using System.ComponentModel.DataAnnotations;

namespace Reclaim.Api.Models;

public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; init; } = "";

    [Required]
    public string Password { get; init; } = "";
}
