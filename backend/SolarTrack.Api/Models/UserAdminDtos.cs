namespace SolarTrack.Api.Models;

/// <summary>A user as the administrator sees them (never includes the password hash).</summary>
public class UserAdminDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateUserRequest
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    /// <summary>planner, field_staff or administrator</summary>
    public string Role { get; set; } = "";
}

public class UpdateUserRequest
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
}

public class SetActiveRequest
{
    public bool IsActive { get; set; }
}

public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = "";
}

/// <summary>A job that blocks deactivating its technician.</summary>
public class OpenJobRef
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Status { get; set; } = "";
    public DateOnly JobDate { get; set; }
}
