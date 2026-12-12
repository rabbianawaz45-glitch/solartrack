namespace SolarTrack.Api.Models;

public class CustomerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public int SiteCount { get; set; }
}

public class CustomerRequest
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
}

public class SiteDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string Address { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
}

public class SiteRequest
{
    public int CustomerId { get; set; }
    public string Address { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
}

public class JobTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
}

public class ChecklistItemDto
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsRequired { get; set; }
}
