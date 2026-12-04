using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Raspisanie.Api.Auth;
using Raspisanie.Api.Infrastructure;

namespace Raspisanie.Api.Controllers;

public sealed record LoginRequest([Required, MaxLength(80)] string Login, [Required, MaxLength(1024)] string Password);

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ScheduleDbContext db, JwtSettings jwt) : ControllerBase
{
    [HttpPost("login"), AllowAnonymous]
    public IActionResult Login(LoginRequest request)
    {
        var account = db.Users.AsNoTracking().SingleOrDefault(x => x.Login == request.Login.Trim());
        if (account is null || new PasswordHasher<string>().VerifyHashedPassword(
            account.Login, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return Unauthorized(new ProblemDetails { Title = "Неверный логин или пароль.", Status = 401 });

        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = jwt.Issue(account.Id, account.Role), role = account.Role, login = account.Login });
    }
}
