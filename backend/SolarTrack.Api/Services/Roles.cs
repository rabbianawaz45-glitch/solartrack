namespace SolarTrack.Api.Services;

/// <summary>Role names exactly as stored in users.role.</summary>
public static class Roles
{
    public const string Administrator = "administrator";
    public const string Planner = "planner";
    public const string FieldStaff = "field_staff";

    /// <summary>An administrator can do everything a planner can.</summary>
    public const string PlannerOrAdmin = Planner + "," + Administrator;
}
