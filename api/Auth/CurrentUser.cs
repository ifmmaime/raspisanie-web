using System.Security.Claims;

namespace Raspisanie.Api.Auth;

public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    public int Id => int.Parse(accessor.HttpContext!.User.FindFirstValue("sub")!);
}
