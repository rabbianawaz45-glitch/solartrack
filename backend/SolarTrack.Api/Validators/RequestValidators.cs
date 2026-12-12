using FluentValidation;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Validators;

internal static class Rules
{
    public static readonly string[] AllRoles = { Roles.Planner, Roles.FieldStaff, Roles.Administrator };

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule, string label = "Password") =>
        rule.NotEmpty().WithMessage($"Enter a {label.ToLowerInvariant()}.")
            .MinimumLength(8).WithMessage($"{label} must be at least 8 characters.")
            .MaximumLength(200)
            .Must(p => p.Any(char.IsLetter) && p.Any(char.IsDigit))
            .WithMessage($"{label} must contain at least one letter and one digit.");

    public static IRuleBuilderOptions<T, string?> OptionalRequestId<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(id => string.IsNullOrEmpty(id) || Guid.TryParse(id, out _))
            .WithMessage("The client request id must be a GUID.");
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the name.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Enter the email.")
            .EmailAddress().WithMessage("Enter a valid email address.").MaximumLength(255);
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Role).Must(r => Rules.AllRoles.Contains(r))
            .WithMessage("Role must be planner, field_staff or administrator.");
    }
}

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the name.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Enter the email.")
            .EmailAddress().WithMessage("Enter a valid email address.").MaximumLength(255);
        RuleFor(x => x.Role).Must(r => Rules.AllRoles.Contains(r))
            .WithMessage("Role must be planner, field_staff or administrator.");
    }
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.NewPassword).StrongPassword("New password");
    }
}

public class CustomerRequestValidator : AbstractValidator<CustomerRequest>
{
    public CustomerRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Enter the customer name.").MaximumLength(150);
        RuleFor(x => x.Phone).NotEmpty().WithMessage("Enter a phone number.").MaximumLength(30)
            .Matches(@"^[0-9+\-()\s]{6,30}$").WithMessage("Enter a valid phone number.");
        RuleFor(x => x.Email).NotEmpty().WithMessage("Enter the email.")
            .EmailAddress().WithMessage("Enter a valid email address.").MaximumLength(255);
    }
}

public class SiteRequestValidator : AbstractValidator<SiteRequest>
{
    public SiteRequestValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0).WithMessage("Choose a customer.");
        RuleFor(x => x.Address).NotEmpty().WithMessage("Enter the address.").MaximumLength(300);
        RuleFor(x => x.Latitude).InclusiveBetween(-90m, 90m).WithMessage("Latitude must be between -90 and 90.");
        RuleFor(x => x.Longitude).InclusiveBetween(-180m, 180m).WithMessage("Longitude must be between -180 and 180.");
    }
}

public class CreateJobRequestValidator : AbstractValidator<CreateJobRequest>
{
    public CreateJobRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Enter a title.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(5000);
        RuleFor(x => x.SiteId).GreaterThan(0).WithMessage("Choose a site.");
        RuleFor(x => x.JobTypeId).GreaterThan(0).WithMessage("Choose a job type.");
        RuleFor(x => x.JobDate).Must(d => d != default).WithMessage("Choose a date.");
        RuleFor(x => x.WindowEnd).GreaterThan(x => x.WindowStart).WithMessage("The window must end after it starts.");
        RuleFor(x => x.Priority).Must(p => string.IsNullOrWhiteSpace(p) || JobPriority.All.Contains(p.Trim().ToLowerInvariant()))
            .WithMessage("Priority must be low, normal or high.");
        RuleFor(x => x.AssignedTo).GreaterThan(0).When(x => x.AssignedTo != null).WithMessage("Choose a technician.");
    }
}

public class UpdateJobRequestValidator : AbstractValidator<UpdateJobRequest>
{
    public UpdateJobRequestValidator()
    {
        RuleFor(x => x.Version).GreaterThan(0).WithMessage("The job version is required.");
        RuleFor(x => x.Title).NotEmpty().WithMessage("Enter a title.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(5000);
        RuleFor(x => x.JobTypeId).GreaterThan(0).WithMessage("Choose a job type.");
        RuleFor(x => x.JobDate).Must(d => d != default).WithMessage("Choose a date.");
        RuleFor(x => x.WindowEnd).GreaterThan(x => x.WindowStart).WithMessage("The window must end after it starts.");
        RuleFor(x => x.Priority).Must(p => string.IsNullOrWhiteSpace(p) || JobPriority.All.Contains(p.Trim().ToLowerInvariant()))
            .WithMessage("Priority must be low, normal or high.");
    }
}

public class AssignJobRequestValidator : AbstractValidator<AssignJobRequest>
{
    public AssignJobRequestValidator()
    {
        RuleFor(x => x.Version).GreaterThan(0).WithMessage("The job version is required.");
        RuleFor(x => x.TechnicianId).GreaterThan(0).WithMessage("Choose a technician.");
    }
}

public class StartJobRequestValidator : AbstractValidator<StartJobRequest>
{
    public StartJobRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).OptionalRequestId();
        RuleFor(x => x.Latitude).InclusiveBetween(-90.0, 90.0).When(x => x.Latitude != null);
        RuleFor(x => x.Longitude).InclusiveBetween(-180.0, 180.0).When(x => x.Longitude != null);
        RuleFor(x => x.AccuracyM).InclusiveBetween(0.0, 100000.0).When(x => x.AccuracyM != null);
    }
}

public class CompleteJobRequestValidator : AbstractValidator<CompleteJobRequest>
{
    public CompleteJobRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).OptionalRequestId();
    }
}

public class FailJobRequestValidator : AbstractValidator<FailJobRequest>
{
    public FailJobRequestValidator()
    {
        RuleFor(x => x.ClientRequestId).OptionalRequestId();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Enter the reason the job failed.")
            .MaximumLength(1000).WithMessage("The reason can be at most 1000 characters.");
    }
}

public class PingRequestValidator : AbstractValidator<PingRequest>
{
    public PingRequestValidator()
    {
        RuleFor(x => x.Latitude).InclusiveBetween(-90.0, 90.0).WithMessage("Latitude must be between -90 and 90.");
        RuleFor(x => x.Longitude).InclusiveBetween(-180.0, 180.0).WithMessage("Longitude must be between -180 and 180.");
        RuleFor(x => x.AccuracyM).InclusiveBetween(0.0, 100000.0).WithMessage("Accuracy must be between 0 and 100000 metres.");
    }
}
