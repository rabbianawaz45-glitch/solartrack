using System.Security.Claims;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Infrastructure;

/// <summary>The signed-in user as services see it. The role comes from the database (see Program.cs), not from the token.</summary>
public record Actor(int UserId, string Role, string Name)
{
    public bool IsOffice => Role == Roles.Planner || Role == Roles.Administrator;
    public bool IsFieldStaff => Role == Roles.FieldStaff;
    public bool IsAdministrator => Role == Roles.Administrator;
}

public static class ClaimsExtensions
{
    public static Actor ToActor(this ClaimsPrincipal user) => new(
        int.Parse(user.FindFirst("sub")?.Value ?? "0"),
        user.FindFirst("role")?.Value ?? "",
        user.FindFirst("name")?.Value ?? "");
}
