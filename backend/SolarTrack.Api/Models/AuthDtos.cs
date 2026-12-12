namespace SolarTrack.Api.Models;

public class LoginRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}

public class UserDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
}

public class LoginResponse
{
    public string Token { get; set; } = "";
    public DateTime ExpiresAtUtc { get; set; }
    public UserDto User { get; set; } = new();
    /// <summary>The page Angular should open after login (the correct landing page for the role).</summary>
    public string LandingPath { get; set; } = "";
}

public class TechnicianDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
}

public class HealthResponse
{
    public string Status { get; set; } = "ok";
    public string Database { get; set; } = "ok";
}
